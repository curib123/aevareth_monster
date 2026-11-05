"""Original Pressure Needle Foley score. Offline asset production; never runtime synthesis.

Layer design: filtered turbulent water, accelerating resonant droplets, a narrow
pressure harmonic, a falling release chirp, and a short low impact body. No samples.
"""
from pathlib import Path
import math
import random
import struct
import wave
from skill_cue_polish import polish

RATE = 44100
ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Aevareth_Monster_Realm/Audio/Skills/PressureNeedle'


def render(phase, duration, seed):
    rng = random.Random(seed)
    count = round(RATE * duration)
    samples = []
    low = medium = angle = 0.0
    drops = [(rng.uniform(0, duration), rng.uniform(900, 2600), rng.uniform(.025, .07))
             for _ in range(24 if phase == 'charge' else 9)]
    for index in range(count):
        t = index / RATE
        u = t / duration
        noise = rng.uniform(-1, 1)
        low += .025 * (noise - low)
        medium += .19 * (noise - medium)
        fizz = noise - medium
        wet = medium - low
        if phase == 'charge':
            pressure = max(0, min(1, (t - .4) / 2))
            angle += math.tau * (180 + 690 * pressure ** 1.7) / RATE
            body = .11 * math.sin(angle) + .035 * math.sin(angle * 2.003)
            value = (wet * .9 + fizz * .045 + body) * (.25 + .75 * pressure)
            value += .35 * math.exp(-t * 40) * math.sin(math.tau * (260 * t - 90 * t * t))
        elif phase == 'release':
            angle += math.tau * (2100 * math.exp(-t * 16) + 180) / RATE
            value = (wet * 1.8 + fizz * .2 + math.sin(angle) * .14) * math.exp(-t * 9)
        elif phase in ('impact', 'block'):
            value = (wet * 2 + fizz * .4) * math.exp(-t * 22)
            value += .38 * math.sin(math.tau * (100 * t - 28 * t * t)) * math.exp(-t * 13)
            value += .08 * math.sin(math.tau * 3400 * t) * math.exp(-t * 65)
            if phase == 'block':
                value += .18 * math.sin(math.tau * 680 * t) * math.exp(-t * 12)
        else:
            value = wet * .38 * math.exp(-t * 5)
        for start, frequency, length in drops:
            age = t - start
            if 0 <= age < length * 4:
                value += .09 * math.sin(math.tau * (frequency * age + 1300 * age * age)) * math.exp(-age / length)
        fade = min(1, t / .004, (duration - t) / .025)
        samples.append(math.tanh(value * 1.4) * fade)
    samples = polish(samples, RATE, 'pressure-needle', phase)
    peak = max(abs(x) for x in samples)
    # Preserve deliberate dynamics between phases, with at least 4 dB headroom.
    ceiling = {'charge': .32, 'release': .5, 'impact': .62, 'block': .5, 'recovery': .23}[phase]
    gain = ceiling / max(peak, .001)
    pcm = b''.join(struct.pack('<h', round(x * gain * 32767)) for x in samples)
    ROOT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(ROOT / (phase + '.wav')), 'wb') as output:
        output.setparams((1, 2, RATE, count, 'NONE', 'not compressed'))
        output.writeframes(pcm)
    rms = math.sqrt(sum((x * gain) ** 2 for x in samples) / count)
    print(f'{phase}: {duration:.2f}s, peak {20*math.log10(ceiling):.1f} dBFS, RMS {20*math.log10(rms):.1f} dBFS')


if __name__ == '__main__':
    for index, (phase, duration) in enumerate([('charge', 2.4), ('release', .5), ('impact', .7), ('block', .6), ('recovery', .8)]):
        render(phase, duration, 1900 + index)
