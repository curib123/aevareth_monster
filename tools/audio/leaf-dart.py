"""Original Leaf Dart leaf flutter, taut air whistle and dry pinpoint snap.

Deterministic offline Foley synthesis; stdlib only, no borrowed samples.
"""
from pathlib import Path
import math
import random
import struct
import wave
from skill_cue_polish import polish

RATE = 44100
ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Aevareth_Monster_Realm/Audio/Skills/LeafDart'
CUES = [('charge', 1.2, .29), ('release', .4, .46), ('impact', .31, .58),
        ('block', .34, .43), ('recovery', .44, .19)]


def render(kind, duration, ceiling, seed):
    rng = random.Random(seed)
    low = middle = phase = 0.0
    samples = []
    # Six distinct leaf flutters accelerate into the sharpened leaf.
    flutter_times = [.0, .19, .39, .58, .74, .87]
    for i in range(round(duration * RATE)):
        t = i / RATE
        u = t / duration
        noise = rng.uniform(-1, 1)
        low += .018 * (noise - low)
        middle += .22 * (noise - middle)
        paper = noise - middle
        air = middle - low
        if kind == 'charge':
            value = 0.0
            for start in flutter_times:
                age = t - start
                if 0 <= age < .22:
                    flutter = math.sin(math.pi * min(1, age / .22)) ** 2
                    value += (.22 * paper + .36 * air) * flutter * (1 + .48 * math.sin(math.tau * 43 * age))
            phase += math.tau * (480 + 1150 * u ** 1.7) / RATE
            value += (.09 * air + .022 * math.sin(phase)) * u ** 1.2
        elif kind == 'release':
            phase += math.tau * (2700 - 2050 * min(1, t / .27)) / RATE
            envelope = math.sin(math.pi * min(1, t / .36)) ** .65 if t < .36 else 0
            value = (air * .44 + math.sin(phase) * .16 + paper * .025) * envelope * math.exp(-t * 5)
            value += .18 * paper * math.exp(-t * 85)
        elif kind == 'impact':
            # Pinpoint dry snap with small splinter ticks, intentionally no bass explosion.
            value = (.56 * paper + .12 * air) * math.exp(-t * 100)
            for start, frequency in [(0, 3280), (.019, 4510), (.043, 2720)]:
                age = t - start
                if age >= 0:
                    value += .10 * math.sin(math.tau * frequency * age) * math.exp(-age * 95)
            value += .07 * air * math.exp(-t * 15)
        elif kind == 'block':
            value = (.3 * paper + .3 * air) * math.exp(-t * 52)
            value += (.13 * math.sin(math.tau * 1160 * t) + .06 * math.sin(math.tau * 1970 * t)) * math.exp(-t * 30)
        else:
            flutter = (.65 + .35 * math.sin(math.tau * 18 * t))
            value = (.21 * air + .07 * paper) * flutter * math.exp(-t * 8)
        fade = max(0, min(1, t / .0015, (duration - t) / .018))
        samples.append(value * fade)
    samples = polish(samples, RATE, 'leaf-dart', kind)
    peak = max(abs(x) for x in samples)
    assert peak > 0 and all(math.isfinite(x) for x in samples)
    gain = ceiling / peak
    pcm = [round(x * gain * 32767) for x in samples]
    assert max(abs(x) for x in pcm) < 32767 and pcm[0] == 0 and len(pcm) == round(RATE * duration)
    ROOT.mkdir(parents=True, exist_ok=True)
    path = ROOT / (kind + '.wav')
    with wave.open(str(path), 'wb') as output:
        output.setparams((1, 2, RATE, len(pcm), 'NONE', 'not compressed'))
        output.writeframes(struct.pack('<' + 'h' * len(pcm), *pcm))
    with wave.open(str(path), 'rb') as check:
        assert check.getparams()[:3] == (1, 2, RATE) and check.getnframes() == len(pcm)
    rms = math.sqrt(sum((x * gain) ** 2 for x in samples) / len(samples))
    print(f'{kind}: {duration:.2f}s peak={20*math.log10(ceiling):.2f}dBFS rms={20*math.log10(rms):.2f}dBFS')


if __name__ == '__main__':
    for index, (kind, duration, ceiling) in enumerate(CUES):
        render(kind, duration, ceiling, 1001 + index)
