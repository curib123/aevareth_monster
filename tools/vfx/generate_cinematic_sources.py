"""Reproducible original masks and layered mono cues for the six cinematic demos.

No downloaded media, sampled recordings, or gameplay data. Unity's explicit
authoring command configures importers and turns these sources into assets.
"""
import math
import random
import struct
import wave
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Aevareth_Monster_Realm'
SIZE = 512


def clamp(value):
    return max(0.0, min(1.0, value))


def masks():
    target = ROOT / 'Art/VFX/Cinematic/Textures'
    target.mkdir(parents=True, exist_ok=True)
    names = ['Circle', 'Streak', 'Noise', 'Ring', 'Slash', 'Spark', 'Cloud', 'Sigil']
    outputs = [Image.new('RGBA', (SIZE, SIZE)) for _ in names]
    data = [[] for _ in names]
    for iy in range(SIZE):
        y = (iy + .5) / SIZE * 2 - 1
        for ix in range(SIZE):
            x = (ix + .5) / SIZE * 2 - 1
            r, a = math.hypot(x, y), math.atan2(y, x)
            edge = clamp((.98 - r) * 32)
            noise = sum(math.sin(x * f + math.sin(y * f * .71) * 2.3 + j) *
                        math.cos(y * f * 1.17 - x * 2.1) / (2 ** j)
                        for j, f in enumerate([9, 19, 43, 83]))
            circle = math.exp(-r * r * 8) * edge
            streak = math.exp(-y * y * 450) * clamp(1 - abs(x)) ** .5
            ring = math.exp(-((r - .67) * 65) ** 2) * edge
            slash = math.exp(-((y - .30 * x * x + .12) * 55) ** 2) * clamp(1 - abs(x)) ** .45
            ray = math.exp(-abs(x * y) * 210) * math.exp(-r * 4) * edge
            cloud = clamp(.55 + noise * .28) * clamp((.88 - r) * 3) ** 1.5
            glyph = max(math.exp(-((r - .72) * 100) ** 2),
                        math.exp(-((r - .57) * 120) ** 2) * clamp(math.cos(a * 12) * 7),
                        clamp(1 - abs(math.sin(a * 3)) * 70) * clamp((r - .26) * 20) * clamp((.65 - r) * 20))
            for values, alpha in zip(data, [circle, streak, clamp(.5 + noise * .25), ring, slash, ray, cloud, glyph]):
                values.append((255, 255, 255, round(clamp(alpha) * 255)))
    for name, output, values in zip(names, outputs, data):
        output.putdata(values)
        output.save(target / (name + '.png'), optimize=True)


def cues():
    target = ROOT / 'Audio/Skills/Cinematic'
    target.mkdir(parents=True, exist_ok=True)
    rate = 24000
    # Each design layers pitched body, filtered movement and its own transient.
    designs = [('Grass', 173, .7), ('Water', 271, .3), ('Fire', 97, .9),
               ('Poison', 137, .55), ('Psychic', 432, .15), ('Electric', 659, .45)]
    for design_index, (name, fundamental, roughness) in enumerate(designs):
        for phase, duration in enumerate([.65, .38, .62, .28, .72]):
            rng = random.Random(20261106 + design_index * 100 + phase)
            samples, filtered, angle = [], 0.0, 0.0
            for i in range(round(duration * rate)):
                t = i / rate
                u = t / duration
                attack = clamp(t / .012)
                decay = (1 - u) ** (1.3 if phase in (0, 4) else 3)
                swell = (.2 + .8 * u) if phase == 0 else 1
                pitch = fundamental * (1.8 - u if phase == 1 else 1 + .12 * math.sin(u * 8))
                angle += math.tau * pitch / rate
                filtered += .16 * (rng.uniform(-1, 1) - filtered)
                body = math.sin(angle) + .26 * math.sin(angle * 2.01) + .12 * math.sin(angle * 3.98)
                air = filtered * (1.7 + roughness * 4) * (.4 + .6 * math.sin(t * 45) ** 2)
                sub = math.sin(math.tau * (51 * t - 22 * t * t)) * math.exp(-t * 13) if phase == 2 else 0
                crack = rng.uniform(-1, 1) * math.exp(-t * 180) * roughness if phase in (1, 2, 3) else 0
                shimmer = math.sin(angle * 5.017) * .13 * (1 - roughness)
                if name == 'Grass':
                    # Dry leaf combs, a short woody body and a fast vine whip.
                    air *= .55 + .45 * math.sin(t * 131) ** 8
                    body *= .65
                    crack += filtered * math.exp(-((u - .16) * 17) ** 2) * 1.8
                elif name == 'Water':
                    # Falling droplet resonances followed by a hollow pressure wash.
                    body = sum(math.sin(math.tau * (fundamental * k * t - 140 * t * t)) * math.exp(-t * (4 + k)) / k for k in (1, 2, 3))
                    air *= .6 + .4 * math.sin(t * 23 + math.sin(t * 37)) ** 2
                    sub *= .6
                elif name == 'Fire':
                    # Low combustion body, rolling roar and scattered dry crackle.
                    air *= 1.2
                    body *= .6
                    crack += rng.uniform(-1, 1) * .18 * math.sin(t * 83) ** 24
                elif name == 'Poison':
                    # Uneven wet bubbles and unstable, detuned low gurgles.
                    body = math.sin(angle + math.sin(t * 37) * 2.5) * .65 + math.sin(angle * .503) * .3
                    air *= .45
                    shimmer = math.sin(angle * 2.17) * math.sin(t * 19) ** 12 * .35
                elif name == 'Psychic':
                    # Three inharmonic ward bells with a soft reverse halo.
                    body = sum(math.sin(angle * ratio) / (j + 1) for j, ratio in enumerate((1, 1.498, 2.831))) * .7
                    air *= .12
                    crack = 0
                    shimmer *= 1.8
                elif name == 'Electric':
                    # Stepped capacitor chirps, narrow-band buzz and restrained arcs.
                    body = math.sin(angle * (1 + int(u * 7) * .125)) * .5
                    crack += rng.uniform(-1, 1) * math.sin(t * 113) ** 32 * .3
                    air *= .35
                samples.append(math.tanh((body * .27 + air * .45 + sub * .65 + crack + shimmer) * attack * decay * swell))
            peak = max(abs(s) for s in samples)
            gain = .71 / max(1, peak)
            with wave.open(str(target / f'{name}-{["Charge", "Release", "Impact", "Block", "Recovery"][phase]}.wav'), 'wb') as output:
                output.setnchannels(1)
                output.setsampwidth(2)
                output.setframerate(rate)
                output.writeframes(b''.join(struct.pack('<h', round(s * gain * 32767)) for s in samples))


if __name__ == '__main__':
    masks()
    cues()
    print('Generated eight 512px masks and thirty original layered mono cues.')
