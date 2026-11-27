"""Read-only access to the saved skill prefabs.

The audio generators take every timing decision from the authored prefab,
which is the definitive animation reference: the five phase markers of
`BattleSkillPresentation` and the sprite tracks, particle tracks and actor
curves of `SkillAuthoredSequence`. Nothing here writes Unity assets.

Unity's serialized YAML is a small, regular subset (block mappings,
sequences whose dashes sit at the parent key's indentation, scalars and
one-line flow maps), so a compact parser keeps the tools dependency-free.
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
ROOT = os.path.join(REPO, 'Assets', '_Aevareth_Monster_Realm')
PREFABS = os.path.join(ROOT, 'Prefabs', 'Skills')

_HEADER = re.compile(r'^--- !u!(\d+) &(-?\d+)')


def _scalar(text):
    text = text.strip()
    if text.startswith('{') and text.endswith('}'):
        body = text[1:-1].strip()
        result = {}
        for part in body.split(','):
            if ':' in part:
                key, value = part.split(':', 1)
                result[key.strip()] = _scalar(value)
        return result
    if text == '[]':
        return []
    if text == '{}':
        return {}
    try:
        if re.fullmatch(r'-?\d+', text):
            return int(text)
        if re.fullmatch(r'-?(\d+\.?\d*|\.\d+)([eE][-+]?\d+)?', text):
            return float(text)
    except ValueError:
        pass
    return text


def _parse_block(lines, start, indent):
    """Parse a mapping or a sequence that starts at `lines[start]` with `indent` spaces."""
    if start < len(lines) and lines[start][indent:indent + 2] == '- ':
        items = []
        i = start
        while i < len(lines):
            line = lines[i]
            pad = len(line) - len(line.lstrip(' '))
            if pad != indent or line[indent:indent + 2] != '- ':
                break
            rest = line[indent + 2:]
            if ':' in rest and not rest.lstrip().startswith('{'):
                # A mapping item: the first key shares the dash line.
                virtual = [' ' * (indent + 2) + rest]
                j = i + 1
                while j < len(lines):
                    nxt = lines[j]
                    npad = len(nxt) - len(nxt.lstrip(' '))
                    if npad <= indent:
                        break
                    virtual.append(nxt)
                    j += 1
                value, _ = _parse_block(virtual, 0, indent + 2)
                items.append(value)
                i = j
            else:
                items.append(_scalar(rest))
                i += 1
        return items, i
    result = {}
    i = start
    while i < len(lines):
        line = lines[i]
        if not line.strip():
            i += 1
            continue
        pad = len(line) - len(line.lstrip(' '))
        if pad < indent:
            break
        if pad > indent:
            i += 1
            continue
        if ':' not in line:
            i += 1
            continue
        key, value = line.strip().split(':', 1)
        value = value.strip()
        if value:
            result[key] = _scalar(value)
            i += 1
            continue
        # Nested block: a sequence may sit at this indentation, a mapping deeper.
        j = i + 1
        if j < len(lines) and lines[j][indent:indent + 2] == '- ':
            result[key], i = _parse_block(lines, j, indent)
        elif j < len(lines):
            npad = len(lines[j]) - len(lines[j].lstrip(' '))
            if npad > indent:
                result[key], i = _parse_block(lines, j, npad)
            else:
                result[key] = None
                i = j
        else:
            result[key] = None
            i = j
    return result, i


def read_documents(path):
    """Return {fileID: (classID, typeName, body)} for every object in a Unity YAML file."""
    with open(path, encoding='utf8') as handle:
        text = handle.read()
    documents = {}
    current = None
    buffer = []

    def flush():
        if current is None or not buffer:
            return
        type_name = buffer[0].rstrip(':')
        body, _ = _parse_block(buffer[1:], 0, 2)
        documents[current[1]] = (current[0], type_name, body)

    for line in text.splitlines():
        match = _HEADER.match(line)
        if match:
            flush()
            current = (int(match.group(1)), int(match.group(2)))
            buffer = []
        elif current is not None:
            buffer.append(line)
    flush()
    return documents


class Curve:
    """An AnimationCurve sampled with Unity's Hermite tangents (non-weighted keys)."""

    def __init__(self, node):
        keys = (node or {}).get('m_Curve') or []
        self.keys = [(float(k['time']), float(k['value']), _slope(k.get('inSlope')), _slope(k.get('outSlope')))
                     for k in keys]

    def __call__(self, t):
        keys = self.keys
        if not keys:
            return 0.0
        if t <= keys[0][0]:
            return keys[0][1]
        if t >= keys[-1][0]:
            return keys[-1][1]
        for (t0, v0, _, m0), (t1, v1, m1, _) in zip(keys, keys[1:]):
            if t0 <= t <= t1:
                span = t1 - t0
                if span <= 0:
                    return v1
                if not (_finite(m0) and _finite(m1)):
                    return v0  # Stepped (constant) tangent.
                s = (t - t0) / span
                h00 = 2 * s ** 3 - 3 * s ** 2 + 1
                h10 = s ** 3 - 2 * s ** 2 + s
                h01 = -2 * s ** 3 + 3 * s ** 2
                h11 = s ** 3 - s ** 2
                return h00 * v0 + h10 * span * m0 + h01 * v1 + h11 * span * m1
        return keys[-1][1]

    def times(self):
        return [k[0] for k in self.keys]


def _slope(value):
    if isinstance(value, str):
        return float('inf')
    return float(value or 0)


def _finite(value):
    return value not in (float('inf'), float('-inf'))


class SkillTimeline:
    """Everything the score needs from one saved skill prefab."""

    def __init__(self, skill_id):
        self.skill_id = skill_id
        path = os.path.join(PREFABS, skill_id + '.prefab')
        docs = read_documents(path)
        self._docs = docs
        presentation = next(body for _, _, body in docs.values() if isinstance(body, dict) and '_skillId' in body)
        self.kind = int(presentation['_kind'])
        self.duration = min(8.0, max(1.0, float(presentation['_duration'])))
        self.preparation = float(presentation['_preparationTime'])
        self.release = float(presentation['_releaseTime'])
        self.contact = float(presentation['_contactTime'])
        self.recovery = float(presentation['_recoveryTime'])
        self.cue_guids = [ref.get('guid') if isinstance(ref, dict) else None for ref in presentation.get('_cues') or []]
        recovery = presentation.get('_recoveryCue') or {}
        self.recovery_guid = recovery.get('guid') if isinstance(recovery, dict) else None
        combo = presentation.get('_comboImpactCue') or {}
        self.combo_impact_guid = combo.get('guid') if isinstance(combo, dict) else None
        sequences = [body for _, _, body in docs.values() if isinstance(body, dict) and 'CasterAnimatesAfterContact' in body]
        self.sequence = sequences[0] if sequences else {}
        seq = self.sequence
        self.strike_markers = [float(time) for time in seq.get('StrikeMarkers') or []]
        self.caster_after_contact = bool(seq.get('CasterAnimatesAfterContact', 0))
        curve = lambda name: Curve(seq.get(name))
        self.caster_advance = curve('CasterAdvance')
        self.caster_lift = curve('CasterLift')
        self.caster_opacity = curve('CasterOpacity')
        self.caster_scale_y = curve('CasterScaleY')
        self.camera_shake = curve('CameraShake')
        self.projectile = curve('ProjectileProgress')
        self.target_recoil = curve('TargetRecoil')
        self.sprites = [self._sprite(track) for track in seq.get('Sprites') or [] if isinstance(track, dict)]
        self.particles = [self._particle(track) for track in seq.get('Particles') or [] if isinstance(track, dict)]
        self.impact_particles = [self._particle(track) for track in seq.get('ImpactParticles') or [] if isinstance(track, dict)]

    # --- names ---------------------------------------------------------
    def _object_name(self, reference):
        if not isinstance(reference, dict):
            return ''
        component = self._docs.get(int(reference.get('fileID', 0)))
        if not component:
            return ''
        owner = component[2].get('m_GameObject') if isinstance(component[2], dict) else None
        game_object = self._docs.get(int(owner.get('fileID', 0))) if isinstance(owner, dict) else None
        return game_object[2].get('m_Name', '') if game_object else ''

    def _sprite(self, track):
        frames = track.get('Frames') or []
        return {
            'name': self._object_name(track.get('Image')),
            'start': float(track.get('Start', 0)), 'end': float(track.get('End', 1)),
            'fps': float(track.get('FramesPerSecond', 12)), 'frames': len(frames),
            'suppressed': bool(track.get('Suppressed', 0)), 'end_at_contact': bool(track.get('EndAtContact', 0)),
            'anchor': int(track.get('Anchor', 0)), 'loop': bool(track.get('Loop', 0)),
            'opacity': Curve(track.get('Opacity')), 'scale': Curve(track.get('Scale')),
        }

    def _particle(self, track):
        return {
            'name': self._object_name(track.get('System')),
            'start': float(track.get('Start', 0)), 'end': float(track.get('End', 1)),
            'impact': bool(track.get('Impact', 0)), 'suppressed': bool(track.get('Suppressed', 0)),
            'only_blocked': bool(track.get('OnlyWhenBlocked', 0)), 'skip_blocked': bool(track.get('SuppressWhenBlocked', 0)),
        }

    # --- clock ---------------------------------------------------------
    def seconds(self, normalized):
        """Cast-local seconds of a normalized presentation time."""
        return normalized * self.duration

    def frame_time(self, track, frame):
        """Normalized time at which `track` shows `frame` (0-based)."""
        return track['start'] + frame / (track['fps'] * self.duration)

    def sprite(self, fragment):
        for track in self.sprites:
            if fragment.lower() in track['name'].lower():
                return track
        raise KeyError(self.skill_id + ' has no sprite track named like ' + fragment +
                       ': ' + ', '.join(t['name'] for t in self.sprites))

    def summary(self):
        lines = [f"{self.skill_id}: kind={self.kind} duration={self.duration}s prep={self.preparation:.3f} "
                 f"release={self.release:.3f} contact={self.contact:.3f} recovery={self.recovery:.3f} "
                 f"afterContact={self.caster_after_contact}"]
        for track in self.sprites:
            flags = ('S' if track['suppressed'] else '') + ('C' if track['end_at_contact'] else '') + ('L' if track['loop'] else '')
            lines.append(f"  sprite {track['name'][:38]:38s} {track['start']:.3f}-{track['end']:.3f} "
                         f"fps={track['fps']:.2f} frames={track['frames']} anchor={track['anchor']} {flags}")
        for group, tracks in (('part', self.particles), ('hit', self.impact_particles)):
            for track in tracks:
                flags = ('I' if track['impact'] else '') + ('S' if track['suppressed'] else '') + \
                        ('B' if track['only_blocked'] else '') + ('b' if track['skip_blocked'] else '')
                lines.append(f"  {group:6s} {track['name'][:38]:38s} {track['start']:.3f}-{track['end']:.3f} {flags}")
        for name in ('caster_advance', 'caster_lift', 'caster_opacity', 'camera_shake', 'projectile', 'target_recoil'):
            keys = getattr(self, name).keys
            if len(keys) > 2 or any(abs(k[1] - keys[0][1]) > 1e-6 for k in keys):
                lines.append(f"  {name:15s} " + ' '.join(f"{t:.3f}:{v:.2f}" for t, v, _, _ in keys))
        return '\n'.join(lines)
