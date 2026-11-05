"""Original Seed Lance score: seed-ratchet, tension whistle and dry timber crack.

Deterministic stdlib-only offline synthesis. No samples or runtime synthesis.
"""
from pathlib import Path
import math
import random
import struct
import wave
from skill_cue_polish import polish

RATE = 44100
ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Aevareth_Monster_Realm/Audio/Skills/SeedLance'
PHASES = [('charge', 1.49, .32), ('release', .68, .52),
          ('impact', .37, .63), ('block', .37, .48), ('recovery', .56, .20)]


def woody_tick(age, pitch, strength):
    if age < 0 or age > .105:
        return 0.0
    # Inharmonic seed-husk modes; each mode has its own short natural decay.
    return strength * sum(gain * math.sin(math.tau * pitch * ratio * age) * math.exp(-age * decay)
                          for ratio, gain, decay in [(1, .55, 65), (2.71, .26, 103), (4.13, .14, 150)])


def render(name, duration, ceiling, seed):
    rng = random.Random(seed)
    count = round(RATE * duration)
    events = []
    if name == 'charge':
        start = 0.0
        while start < duration - .025:
            events.append((start, rng.uniform(1300, 2400), .32 + start * .14))
            start += .19 - .135 * (start / duration)
    elif name == 'impact':
        events = [(0, 410, .9), (.016, 1700, .65), (.048, 2800, .35), (.081, 1900, .18)]
    elif name == 'block':
        events = [(0, 235, .9), (.021, 590, .5), (.083, 380, .18)]
    elif name == 'recovery':
        events = [(.018, 1750, .14), (.096, 2480, .12), (.19, 1300, .09), (.31, 2100, .06)]
    low = middle = phase = 0.0
    samples = []
    for index in range(count):
        t = index / RATE
        u = t / duration
        noise = rng.uniform(-1, 1)
        low += .032 * (noise - low)
        middle += .24 * (noise - middle)
        grain = middle - low
        if name == 'charge':
            tension = max(0, (t - .4) / 1.09)
            phase += math.tau * (195 + 380 * tension ** 1.5) / RATE
            value = (.024 * math.sin(phase) + grain * .08) * tension
        elif name == 'release':
            # Fast, taut wood bow launch, then a rising needle whistle across flight.
            phase += math.tau * (1550 + 2100 * u - 1100 * u * u) / RATE
            attack = 1 - math.exp(-t * 95)
            value = math.sin(phase) * .14 * attack * (1-u) ** .8
            value += grain * .32 * math.exp(-t * 10)
            value += noise * .25 * math.exp(-t * 65)
            value += woody_tick(t, 760, .6)
        elif name == 'impact':
            value = noise * .65 * math.exp(-t * 110)
            value += grain * .34 * math.exp(-t * 28)
            value += .2 * math.sin(math.tau * 138 * t) * math.exp(-t * 39)
        elif name == 'block':
            value = grain * .25 * math.exp(-t * 55)
            value += .22 * math.sin(math.tau * 305 * t) * math.exp(-t * 24)
        else:
            value = grain * .12 * math.exp(-t * 9)
        for start, pitch, strength in events:
            value += woody_tick(t-start, pitch, strength)
        fade = min(1, t/.0015, (duration-t)/.012)
        samples.append(value * fade)
    samples = polish(samples, RATE, 'seed-lance', name)
    peak = max(abs(value) for value in samples)
    gain = ceiling / peak
    pcm = [round(value * gain * 32767) for value in samples]
    assert len(pcm) == count and max(abs(value) for value in pcm) < 32767
    assert pcm[0] == 0 and abs(pcm[-1]) < 100
    ROOT.mkdir(parents=True, exist_ok=True)
    path = ROOT / (name + '.wav')
    with wave.open(str(path), 'wb') as output:
        output.setparams((1, 2, RATE, count, 'NONE', 'not compressed'))
        output.writeframes(struct.pack('<' + 'h' * count, *pcm))
    with wave.open(str(path), 'rb') as check:
        assert check.getparams()[:4] == (1, 2, RATE, count)
    rms = math.sqrt(sum((value * gain) ** 2 for value in samples)/count)
    print(f'{name}: {duration:.2f}s; peak {20*math.log10(ceiling):.2f} dBFS; RMS {20*math.log10(rms):.2f} dBFS')


if __name__ == '__main__':
    for index, (name, duration, ceiling) in enumerate(PHASES):
        render(name, duration, ceiling, 7007 + index)
