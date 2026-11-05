"""Verdant Surge: original deterministic canopy/branch score, no recordings.

Offline only. Stereo 44.1 kHz PCM16; seeded wind filters, fluttering leaves,
woody modal transients and divergent reflected branches. No runtime synthesis.
"""
from pathlib import Path
import math
import random
import struct
import wave
from skill_cue_polish import polish

RATE = 44100
ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Aevareth_Monster_Realm/Audio/Skills/VerdantSurge'
CUES = [('charge', 2.23, .31), ('release', .71, .44), ('impact', .68, .52),
        ('block', .43, .36), ('recovery', .71, .20)]


def render(name, duration, peak, seed):
    rng = random.Random(seed)
    low = broad = air = phase = 0.0
    samples = []
    delay = [0.0] * 1499
    frames = round(duration * RATE)
    for i in range(frames):
        t = i / RATE
        u = t / duration
        white = rng.uniform(-1, 1)
        low += .008 * (white - low)
        broad += .095 * (white - broad)
        air += .43 * (white - air)
        leaf = air - broad
        wind = broad - low
        if name == 'charge':
            # A widening canopy breath; two accelerating leaf-flutter bands.
            phase += math.tau * (245 + 510 * u * u) / RATE
            flutter = .55 + .22 * math.sin(math.tau * (7 * t + 2.6 * t * t))
            flutter += .18 * math.sin(math.tau * 19.3 * t)
            body = (.30 * wind + .10 * leaf * flutter) * (.2 + .8 * u)
            body += .055 * math.sin(phase) * (u ** 1.5)
            body += .032 * math.sin(math.tau * 69 * t) * math.sin(math.pi * u)
        elif name == 'release':
            # Broad wind-front unfurls, rather than a needle or whip crack.
            phase += math.tau * (420 - 265 * u) / RATE
            swell = (1 - math.exp(-t * 65)) * math.exp(-t * 3.5)
            body = (.65 * wind + .20 * leaf + .06 * math.sin(phase)) * swell
            body += .12 * math.sin(math.tau * (65 * t - 18 * t * t)) * math.exp(-t * 6)
        elif name == 'impact':
            # One woody boom with irregular branching micro-cracks, one game hit.
            body = (.31 * math.sin(math.tau * 48 * t) + .14 * math.sin(math.tau * 86.7 * t)) * math.exp(-t * 8)
            body += .46 * low * math.exp(-t * 5)
            for onset, pitch, weight in [(0, 164, .25), (.029, 247, .19), (.067, 319, .14), (.113, 388, .10), (.171, 443, .07)]:
                age = t - onset
                if age >= 0:
                    body += weight * (math.sin(math.tau * pitch * age) + .65 * leaf) * math.exp(-age * 38)
            body += .13 * wind * math.exp(-t * 4)
        elif name == 'block':
            body = (.25 * math.sin(math.tau * 173 * t) + .10 * math.sin(math.tau * 511 * t)) * math.exp(-t * 24)
            body += .24 * leaf * math.exp(-t * 38) + .16 * wind * math.exp(-t * 11)
        else:
            # Descending seed hiss and three dry leaf falls, no continuous idle.
            body = (.22 * wind + .07 * leaf) * math.exp(-t * 5)
            for onset in (.07, .22, .39):
                body += .11 * leaf * math.exp(-abs(t - onset) * 50)
            body += .024 * math.sin(math.tau * (284 * t - 83 * t * t)) * math.exp(-t * 7)
        envelope = max(0, min(1, t / .004, (duration - t) / .045))
        body *= envelope
        reflected = delay[i % len(delay)]
        delay[i % len(delay)] = body
        pan = .15 * math.sin(t * (7 if name == 'charge' else 11))
        # Fade the reflected stereo tail too, so every file ends at exact zero.
        terminal = max(0, min(1, i / (RATE * .004), (frames - 1 - i) / (RATE * .045)))
        left = (body * (.88 - pan) + reflected * .12) * terminal
        right = (body * (.88 + pan) - reflected * .11) * terminal
        samples.append((left, right))
    samples = polish(samples, RATE, 'verdant-surge', name)
    gain = peak / max(abs(v) for pair in samples for v in pair)
    pcm = b''.join(struct.pack('<hh', *(round(v * gain * 32767) for v in pair)) for pair in samples)
    ROOT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(ROOT / (name + '.wav')), 'wb') as out:
        out.setparams((2, 2, RATE, len(samples), 'NONE', 'not compressed'))
        out.writeframes(pcm)
    rms = math.sqrt(sum(v * v for pair in samples for v in pair) / (2 * len(samples))) * gain
    print(f'{name}: {duration:.2f}s stereo, peak {20 * math.log10(peak):.2f} dBFS, RMS {20 * math.log10(rms):.2f} dBFS')


if __name__ == '__main__':
    for index, (cue, seconds, ceiling) in enumerate(CUES):
        render(cue, seconds, ceiling, 6006 + index)
