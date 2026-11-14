"""Score a skill's five cast cues, optional combo impact and status cues against its saved animation.

How a cast plays (Runtime/UI/Skills/BattleCinematicPlayer.cs):

* charge   starts with the cast (t = 0) on voice 0 and fades out by the contact marker;
* release  starts on the frame that reaches the release marker (voice 1);
* impact / block start at contact on voice 2. Authored multi-strike casts keep the
  baked 0.065 s hold in every mode and play saved per-strike slices at accepted
  markers. Other attacks retain their critical/reduced-motion timing;
* an optional combo-impact replaces impact on the same voice and clock;
* recovery starts at the recovery marker (voice 0, replacing the faded charge);
* when the cast ends every voice is stopped.

Consequently each cue is authored to exactly fill the time between its trigger and
the end of its phase (charge until release, release until contact, impact until the
end of the cast, recovery until the end), with beats baked at the real-time offsets
of their visual frames. A cue never needs to be cut: it has decayed to silence by
the time the cast stops it.
"""
import json
import math
import os
import wave

import numpy as np

from . import dsp
from .dsp import SR
from .unity_yaml import REPO, ROOT, SkillTimeline

PHASES = ('charge', 'release', 'impact', 'block', 'recovery')
OPTIONAL = ('combo-impact',)
STATUS = ('status-hit', 'status-exit')
IMPACT_HOLD = 0.065          # BattleCinematicPlayer.ImpactHoldSeconds
CRITICAL_HOLD = 0.10         # BattleCinematicPlayer.CriticalImpactHoldSeconds
CEILING_DB = -3.2            # Sample-peak ceiling (headroom for three overlapping voices)
CEILING = 10 ** (CEILING_DB / 20)

# Loudness targets of the files: (window seconds, LUFS). A single hit is judged over a short
# window (a 400 ms window would make a short, sharp strike read quieter than a long flurry);
# beds and tails over the 400 ms momentary window. BattleSoundMix then sets each phase's level
# in the game (impact loudest, release and block lower, charge and recovery quieter), so
# comparable skills land at comparable loudness. Cue.trim scales a hit to its visible size.
TARGETS = {'charge': (0.4, -21.5), 'release': (0.25, -17.5), 'impact': (0.15, -14.5), 'block': (0.15, -18.0),
           'recovery': (0.4, -20.5), 'status-hit': (0.15, -19.0), 'status-exit': (0.4, -22.5),
           'combo-impact': (0.15, -14.5)}


def _guid_paths():
    paths = {}
    for folder, _, files in os.walk(os.path.join(ROOT, 'Audio')):
        for name in files:
            if name.endswith('.wav.meta'):
                path = os.path.join(folder, name)
                with open(path, encoding='utf8') as handle:
                    for line in handle:
                        if line.startswith('guid:'):
                            paths[line.split()[1]] = path[:-5]
                            break
    return paths


class SkillScore:
    """Timing authority for one skill; creates cues and writes the finished files."""

    def __init__(self, skill_id, timeline=None, paths=None):
        """`timeline` and `paths` let a code-ready pipeline skill compose its first cues from its spec before its
        prefab exists (anime_sfx.pipeline); every saved skill reads both from its prefab, as before."""
        self.skill_id = skill_id
        self.tl = timeline if timeline is not None else SkillTimeline(skill_id)
        tl = self.tl
        # Ranged (0), Direct (1) and damaging Debuffs (4) hold at contact; Buff (2) and Shield (3) do not.
        self.attacking = tl.kind in (0, 1, 4)
        self.hold = IMPACT_HOLD if self.attacking else 0.0
        self.cues = {}
        if paths is not None:
            self.paths = dict(paths)
        else:
            paths = _guid_paths()
            guids = list(tl.cue_guids) + [tl.recovery_guid]
            self.paths = {phase: paths.get(guid) for phase, guid in zip(PHASES, guids)}
            if tl.combo_impact_guid:
                self.paths['combo-impact'] = paths.get(tl.combo_impact_guid)
            for phase, guid in zip(STATUS, self._status_guids()):
                if guid:
                    self.paths[phase] = paths.get(guid)
        missing = [p for p, path in self.paths.items() if not path]
        if missing:
            raise RuntimeError(skill_id + ' has no saved clip for ' + ', '.join(missing))

    def _status_guids(self):
        for _, _, body in self.tl._docs.values():
            if isinstance(body, dict) and 'HitCue' in body and 'ExitCue' in body:
                hit, exit_ = body.get('HitCue') or {}, body.get('ExitCue') or {}
                return (hit.get('guid') if isinstance(hit, dict) else None,
                        exit_.get('guid') if isinstance(exit_, dict) else None)
        return (None, None)

    @property
    def has_status(self):
        return bool(self.paths.get('status-hit'))

    # --- clock -----------------------------------------------------------
    def trigger(self, phase):
        tl = self.tl
        return {'charge': 0.0, 'release': tl.release, 'impact': tl.contact, 'combo-impact': tl.contact, 'block': tl.contact,
                'recovery': tl.recovery}[phase]

    def window(self, phase):
        """Seconds between the cue's trigger and the end of its phase (no hold assumed)."""
        tl = self.tl
        d = tl.duration
        if phase == 'charge':
            return tl.release * d
        if phase == 'release':
            return (tl.contact - tl.release) * d
        if phase in ('impact', 'combo-impact', 'block'):
            return (1 - tl.contact) * d
        if phase == 'recovery':
            return (1 - tl.recovery) * d
        return {'status-hit': 0.42, 'status-exit': 0.62}[phase]

    def offset(self, phase, normalized):
        """Real seconds from `phase`'s trigger to the frame at `normalized` cast time."""
        start = self.trigger(phase)
        seconds = (normalized - start) * self.tl.duration
        if phase in ('impact', 'combo-impact', 'block') and normalized > start + 1e-6:
            seconds += self.hold
        return seconds

    def normalized(self, phase, seconds):
        """Inverse of `offset`: the cast time shown on screen `seconds` after the phase's cue started."""
        if phase in STATUS:
            return -1.0          # Status cues follow combat events, not the cast clock.
        start = self.trigger(phase)
        if phase in ('impact', 'combo-impact', 'block') and seconds > 1e-6:
            seconds = max(0.0, seconds - self.hold)
        return start + seconds / self.tl.duration

    def cue(self, phase):
        cue = Cue(self, phase, self.window(phase))
        self.cues[phase] = cue
        return cue

    def space(self, rt60, seed, **kw):
        """The skill's shared room. Every layer of a skill sits in one space so they fuse."""
        return dsp.reverb_ir(min(1.6, rt60 * 1.3), rt60, seed, **kw)

    # --- output ----------------------------------------------------------
    def finish(self, out_dir=None, write=True):
        report = {'skill': self.skill_id, 'kind': self.tl.kind, 'duration': self.tl.duration,
                  'markers': {'preparation': self.tl.preparation, 'release': self.tl.release,
                              'contact': self.tl.contact, 'recovery': self.tl.recovery},
                  'hold': self.hold, 'cues': {}}
        for phase in PHASES + OPTIONAL + STATUS:
            cue = self.cues.get(phase)
            if cue is None:
                if phase in self.paths or phase in STATUS and self.has_status:
                    raise RuntimeError(self.skill_id + ' did not score ' + phase)
                continue
            data = cue.master()
            path = self.paths[phase]
            rel = os.path.relpath(path, REPO).replace('\\', '/')      # Assets/... as Unity names it.
            if write:
                target = path if out_dir is None else os.path.join(out_dir, os.path.basename(rel))
                write_wav(target, data)
                if cue.segment_boundaries:
                    edges = [0] + [round(t * SR) for t in cue.segment_boundaries] + [len(data)]
                    for index, (start, end) in enumerate(zip(edges, edges[1:]), 1):
                        write_wav(target[:-4] + '-hit-' + str(index) + '.wav', data[start:end])
            report['cues'][phase] = cue.describe(data, rel)
        return report


class Cue:
    def __init__(self, score, phase, length):
        self.score = score
        self.phase = phase
        self.length = length
        self.n = dsp.samples(length)
        self.x = np.zeros(self.n)
        self.beats = []
        self.segment_boundaries = ()
        self.layers = []
        self.notes = ''
        # Charge and release hand over to the next phase's transient; cues the cast end stops
        # finish with a longer, natural-sounding fade.
        self.tail_fade = 0.03 if phase in ('charge', 'release') else 0.1

    # --- timing ------------------------------------------------------------
    def at(self, normalized):
        return self.score.offset(self.phase, normalized)

    def frame(self, track_fragment, frame):
        tl = self.score.tl
        return self.at(tl.frame_time(tl.sprite(track_fragment), frame))

    def beat(self, name, seconds, normalized=None, verify=True):
        if not (-1e-6 <= seconds <= self.length + 1e-6):
            raise ValueError(f'{self.score.skill_id} {self.phase}: beat {name} at {seconds:.3f}s is outside the '
                             f'{self.length:.3f}s window')
        if normalized is None:
            normalized = self.score.normalized(self.phase, seconds)
        self.beats.append({'name': name, 'seconds': round(seconds, 4), 'normalized': round(normalized, 6),
                           'verify': verify})
        return seconds

    # --- building ------------------------------------------------------------
    def add(self, signal, at=0.0, gain=1.0, layer=None):
        dsp.place(self.x, signal, at, gain)
        if layer:
            self.layers.append(layer)
        return self

    def duck_before(self, at, depth_db=-7.0, lead=0.028):
        """A tiny cinematic pre-impact reduction: existing material dips just before a strike."""
        t = dsp.times(self.n)
        dip = np.clip((t - (at - lead)) / lead, 0, 1)
        dip = np.where(t < at, dip, 0.0)
        gain = 1 - (1 - 10 ** (depth_db / 20)) * np.sin(dip * math.pi / 2) ** 2
        self.x *= gain

    def hit(self, name, at, attack, body, tail, normalized=None, space=None, send=0.18, duck=True,
            verify=True, gain=1.0):
        """Place one three-layer event: attack (transient), body (texture), tail (space).

        The layers are summed on a short bus with gentle glue compression and a shared
        room send fed from body and tail only (never the transient), so they fuse into
        one sound rather than three files.
        """
        n = max(len(attack), len(body), len(tail))
        # Layers are relative to the event: the transient must start at their own zero.
        level = np.abs(attack)
        if level.max() <= 0 or np.argmax(level > 0.1 * level.max()) > dsp.samples(0.006):
            raise ValueError(f'{self.score.skill_id} {self.phase} {name}: the attack layer must begin at 0 s')
        bus = dsp.fit(attack, n) + dsp.fit(body, n) + dsp.fit(tail, n)
        if space is not None and send > 0:
            bus += send * dsp.convolve(dsp.fit(body, n) + dsp.fit(tail, n), space)
        peak = np.max(np.abs(bus)) + 1e-12
        glued = dsp.compress(bus / peak, threshold_db=-14, ratio=2.2, attack=0.0015, release=0.07, knee_db=8) * peak
        if duck:
            self.duck_before(at)
        self.add(glued, at, gain, layer={'event': name, 'attack': dsp.rms_db(attack), 'body': dsp.rms_db(body),
                                          'tail': dsp.rms_db(tail)})
        self.beat(name, at, normalized, verify)
        return glued

    # --- finishing -------------------------------------------------------------
    def master(self):
        x = dsp.dc_block(self.x, 20.0)
        # Phone speakers: no sub rumble, weight comes from 90-250 Hz and its harmonics.
        x = dsp.biquad(x, 'hp', 45.0, 0.6)
        # Dynamic de-harshing: tame 2.5-7 kHz only when it gets loud.
        band = dsp.bp(x, 4200, 0.8)
        peak = np.max(np.abs(x)) + 1e-12
        tamed = dsp.compress(band / peak, threshold_db=-20, ratio=3.0, attack=0.001, release=0.05, knee_db=6) * peak
        x = x + (tamed - band)
        x = dsp.shelf(x, 11000, -2.5, high=True)
        window, target = TARGETS[self.phase]
        target += self.trim
        source = x
        gain_db = first = target - dsp.momentary_lufs(x, window)
        for _ in range(3):
            # The limiter lowers loudness a little on transient-heavy hits; re-aim once or twice,
            # but never buy loudness with more than 2.5 dB of extra limiting (keep the punch).
            x = dsp.limit(source * 10 ** (gain_db / 20), CEILING)
            miss = target - dsp.momentary_lufs(x, window)
            if abs(miss) < 0.15 or gain_db + miss > first + 2.5:
                break
            gain_db += miss
        x = dsp.fit(x, self.n)
        # A 10-sample fade-in only guarantees a silent first sample; a hit at 0 s keeps its edge.
        x = dsp.fade(x, 0.0002, self.tail_fade)
        x[0] = 0.0
        x[-1] = 0.0
        # Saved strike clips split here. Apply this after every filter and master stage
        # so neither side can regain a DC offset or a ringing sample.
        for seconds in self.segment_boundaries:
            boundary = int(round(seconds * SR))
            if not 0 < boundary < len(x):
                raise ValueError('Segment boundary outside ' + self.score.skill_id + ' ' + self.phase)
            lead = min(boundary, dsp.samples(0.006))
            attack = min(len(x) - boundary, dsp.samples(0.001))
            x[boundary - lead:boundary] *= np.linspace(1.0, 0.0, lead)
            x[boundary:boundary + attack] *= np.linspace(0.0, 1.0, attack)
        if not np.all(np.isfinite(x)):
            raise ValueError('Non-finite samples in ' + self.score.skill_id + ' ' + self.phase)
        return x

    trim = 0.0          # Per-cue loudness offset (dB) for visibly smaller or larger events.
    tail_fade = 0.03    # Final safety fade; the design itself should already have decayed.

    def describe(self, data, path):
        onsets = [verify_onset(data, b['seconds']) if b['verify'] else None for b in self.beats]
        return {
            'path': path, 'seconds': round(len(data) / SR, 4), 'window': round(self.length, 4),
            'peak_db': round(dsp.peak_db(data), 2), 'rms_db': round(dsp.rms_db(data), 2),
            'lufs_m': round(dsp.momentary_lufs(data), 2),
            'loudness': round(dsp.momentary_lufs(data, TARGETS[self.phase][0]), 2),
            'target': round(TARGETS[self.phase][1] + self.trim, 2), 'notes': self.notes,
            'beats': [dict(b, rise_db=None if o is None else round(o[0], 1),
                           error_ms=None if o is None else round(o[1] * 1000, 1)) for b, o in zip(self.beats, onsets)],
            'layers': self.layers,
            'end_db': round(dsp.rms_db(data[-dsp.samples(0.02):]), 1),
        }


# ---------------------------------------------------------------------------
# Onset verification (the EditMode test implements the same measure in C#)
# ---------------------------------------------------------------------------
FRAME = 96      # 2 ms at 48 kHz


def onset_energy(x):
    y = np.diff(x, prepend=0.0)
    frames = len(y) // FRAME
    e = (y[:frames * FRAME].reshape(frames, FRAME) ** 2).mean(axis=1)
    return e


PAD = 0.04      # A cue starts from silence: analyse it with the silence that precedes it.


def verify_onset(x, seconds, pre=(0.030, 0.006), post=(0.002, 0.012), search=0.016):
    """Return (rise_db, error_s): how much high-passed energy jumps at `seconds`, and where it jumps."""
    x = np.concatenate([np.zeros(int(PAD * SR)), x])
    seconds = seconds + PAD
    e = onset_energy(x)
    k = int(round(seconds * SR / FRAME))

    def frames(a, b):
        lo = max(0, k + int(round(a * SR / FRAME)))
        hi = max(lo + 1, min(len(e), k + int(round(b * SR / FRAME)) + 1))
        return e[lo:hi]

    before = frames(-pre[0], -pre[1])
    after = frames(-post[0], post[1])
    rise = 10 * math.log10((after.max() + 1e-14) / (before.mean() + 1e-14)) if len(before) else 99.0
    lo = max(1, k - int(search * SR / FRAME))
    hi = min(len(e) - 1, k + int(search * SR / FRAME))
    flux = np.diff(e[lo - 1:hi + 1])
    best = lo + int(np.argmax(flux)) if len(flux) else k
    return rise, (best - k) * FRAME / SR


def write_wav(path, data):
    pcm = np.clip(np.round(data * 32767), -32768, 32767).astype('<i2')
    with wave.open(path, 'wb') as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(SR)
        handle.writeframes(pcm.tobytes())


def read_wav(path):
    with wave.open(path, 'rb') as handle:
        rate = handle.getframerate()
        channels = handle.getnchannels()
        width = handle.getsampwidth()
        raw = handle.readframes(handle.getnframes())
    if width != 2:
        raise ValueError(path + ' is not 16-bit PCM')
    x = np.frombuffer(raw, dtype='<i2').astype(float) / 32768
    return x.reshape(-1, channels).mean(axis=1), rate
