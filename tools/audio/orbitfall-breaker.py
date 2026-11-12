"""Original synthesized cues for the Psychic skill Orbitfall Breaker (mono, 16-bit, 44.1 kHz).

charge   a gravity hum swells while glassy rings form around the monster (0.03 - 0.28 of the cast)
release  the rush: a phasing, doppler-bent whoosh as the monster curves across the arena (0.28)
impact   the three strikes (starts at the contact marker, 0.56 of the cast): the spiral strike at 0.00 s, the crescent
         sweep at 0.16 s and the gravity smash at 0.42 s
block    a guarded hit: a muffled thud and a dull glass tick
recovery the reformation: rings collapse inward, then the monster settles with a soft chime

Timing contract with Editor/Skills/OrbitfallBreakerAuthoring.cs: the cast lasts 2.6 s; the crescent frames start 0.156 s
and 0.325 s after the contact marker and the smash frame 0.416 s after it.

Run from the repository root:  python tools/audio/orbitfall-breaker.py
"""
import os
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
OUT = os.path.join("Assets", "_Aevareth_Monster_Realm", "Audio", "Skills", "V2")
rng = np.random.default_rng(20261111)


def tt(d):
    return np.arange(int(SR * d)) / SR


def noise(n):
    return rng.standard_normal(n)


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, min(hi, SR / 2 - 100)], btype="band", fs=SR, output="sos"), x)


def low(x, hz, order=2):
    return sosfilt(butter(order, hz, btype="low", fs=SR, output="sos"), x)


def high(x, hz, order=2):
    return sosfilt(butter(order, hz, btype="high", fs=SR, output="sos"), x)


def sweep_noise(t, f0, f1, q=.45):
    n = len(t)
    out = np.zeros(n)
    steps = 24
    edges = np.linspace(0, n, steps + 1, dtype=int)
    src = noise(n)
    for i in range(steps):
        f = f0 * (f1 / f0) ** ((i + .5) / steps)
        seg = band(src, f * (1 - q), f * (1 + q))
        out[edges[i]:edges[i + 1]] = seg[edges[i]:edges[i + 1]]
    return out


def env(t, attack, hold, release):
    d = t[-1] + 1 / SR
    e = np.minimum(1, t / max(attack, 1e-4))
    e *= np.where(t > attack + hold, np.exp(-(t - attack - hold) * (4.6 / max(release, 1e-3))), 1)
    e *= np.minimum(1, (d - t) / .04)
    return e


def norm(x, peak):
    return x / np.max(np.abs(x)) * peak


def fm_bell(t, at, f, ratio=2.7, index=3.0, decay=7.0, gain=.3):
    """A glassy, slightly inharmonic ping."""
    s = np.clip(t - at, 0, None)
    gate = (t >= at).astype(float)
    return np.sin(2 * np.pi * f * s + index * np.exp(-s * decay) * np.sin(2 * np.pi * f * ratio * s)) * np.exp(-s * decay) * gate * gain


def phased(x, rate, depth=.7, base=.0025):
    """A swept short delay mixed back in (flanger), for a telekinetic shimmer."""
    n = len(x)
    t = np.arange(n) / SR
    delay = (base * (1 + depth * np.sin(2 * np.pi * rate * t))) * SR
    idx = np.clip(np.arange(n) - delay, 0, n - 1).astype(int)
    return x + x[idx]


def save(name, x):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "psychic-orbitfall-breaker-%s.wav" % name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print("wrote", path, "%.2fs" % (len(x) / SR), "peak %.2f" % np.abs(x).max(), "rms %.3f" % np.sqrt((x ** 2).mean()))


def charge():
    t = tt(1.05)
    k = t / t[-1]
    hum = sum(a * np.sin(2 * np.pi * np.cumsum(f * (1 + .6 * k ** 1.4)) / SR) for f, a in ((92, .5), (138, .45), (184.6, .4), (277, .25)))
    orbit = 1 + .45 * np.sin(2 * np.pi * (5 + 7 * k) * t)
    pings = sum(fm_bell(t, at, f, gain=.34) for at, f in ((.14, 880), (.31, 1175), (.48, 1568), (.66, 2093)))
    breath = sweep_noise(t, 250, 2600, q=.6) * k ** 2 * .35
    x = (hum * orbit * .9 + pings + breath) * env(t, .1, .6, .22)
    return norm(high(low(x, 8000), 60), .72)


def release():
    t = tt(.9)
    k = t / t[-1]
    whoosh = sweep_noise(t, 300, 2800, q=.5) * np.exp(-((t - .3) / .22) ** 2) * 1.2
    whoosh += sweep_noise(t, 2800, 500, q=.55) * np.exp(-((t - .58) / .2) ** 2) * .8
    bend = np.sin(2 * np.pi * np.cumsum(1250 * np.exp(-k * 2.2) + 210) / SR) * np.exp(-((t - .3) / .3) ** 2) * .38
    pull = np.sin(2 * np.pi * np.cumsum(58 + 90 * np.exp(-((t - .2) / .2) ** 2)) / SR) * np.exp(-k * 2.4) * .9
    x = phased(whoosh, 7.5, .8) * .75 + bend + pull
    x *= np.minimum(1, t / .004) * np.minimum(1, (t[-1] - t) / .08)
    return norm(low(x, 9000), .78)


def impact():
    t = tt(1.35)
    # 0.00 s spiral strike: a twisting upward glide with a snapping hit
    s0 = np.clip(t, 0, None)
    spiral = np.sin(2 * np.pi * np.cumsum(420 + 1500 * np.minimum(t / .22, 1) ** 1.6) / SR) * np.exp(-s0 * 7) * .5
    spiral += fm_bell(t, 0, 1320, index=4, decay=9, gain=.4)
    hit0 = band(noise(len(t)), 900, 6500) * np.exp(-s0 * 34) * .9 + np.sin(2 * np.pi * np.cumsum(150 * np.exp(-s0 * 25) + 70) / SR) * np.exp(-s0 * 20) * .9
    # 0.16 s crescent sweep: an airy slice that bends down
    s1 = np.clip(t - .16, 0, None); g1 = (t >= .16).astype(float)
    sweep = sweep_noise(t, 4200, 700, q=.5) * np.exp(-s1 * 9) * g1 * .95
    edge = band(noise(len(t)), 2500, 7000) * np.exp(-s1 * 40) * g1 * .55 + fm_bell(t, .16, 1760, decay=11, gain=.3)
    # 0.42 s gravity smash: sub boom, a collapsing whirr, a shock ring and glass
    s2 = np.clip(t - .42, 0, None); g2 = (t >= .42).astype(float)
    boom = np.sin(2 * np.pi * np.cumsum(72 * np.exp(-s2 * 6) + 30) / SR) * np.exp(-s2 * 4.6) * 1.35 * g2
    body = np.sin(2 * np.pi * np.cumsum(180 * np.exp(-s2 * 10) + 84) / SR) * np.exp(-s2 * 8) * 1.0 * g2
    whirr = sweep_noise(t, 1500, 160, q=.55) * np.exp(-s2 * 5) * g2 * .85
    ring = band(noise(len(t)), 700, 3800) * np.exp(-s2 * 14) * g2 * .8
    glass = sum(fm_bell(t, .42 + d, f, decay=6, gain=.26) for d, f in ((0, 1046), (.04, 1568), (.09, 2349)))
    x = spiral + hit0 + sweep + edge + boom + body + whirr + ring + glass
    x *= np.minimum(1, t / .0015) * np.minimum(1, (t[-1] - t) / .09)
    return norm(np.tanh(x * .5), .85)


def block():
    t = tt(.6)
    thud = np.sin(2 * np.pi * np.cumsum(120 * np.exp(-t * 16) + 60) / SR) * np.exp(-t * 13) * .9
    tick = low(band(noise(len(t)), 800, 4500), 3500) * np.exp(-t * 28) * .5
    bell = fm_bell(t, 0, 640, ratio=2.2, index=2, decay=14, gain=.35)
    x = (thud + tick + bell) * np.minimum(1, t / .002) * np.minimum(1, (t[-1] - t) / .05)
    return norm(x, .5)


def recovery():
    t = tt(.95)
    k = t / t[-1]
    suck = sweep_noise(t, 220, 2400, q=.6) * np.exp(-((t - .28) / .2) ** 2) * .9
    rings = sum(fm_bell(t, at, f, decay=8, gain=.28) for at, f in ((.05, 2093), (.14, 1568), (.23, 1175)))
    settle = (fm_bell(t, .42, 784, ratio=2.0, index=1.2, decay=4.2, gain=.55) + fm_bell(t, .5, 1175, ratio=2.0, index=1.0, decay=4.2, gain=.4))
    sigh = np.sin(2 * np.pi * np.cumsum(86 - 20 * k) / SR) * np.exp(-k * 3) * .5
    x = (suck + rings + settle + sigh) * env(t, .05, .2, .4)
    return norm(low(x, 7000), .55)


if __name__ == "__main__":
    for name, fn in (("charge", charge), ("release", release), ("impact", impact),
                     ("block", block), ("recovery", recovery)):
        save(name, fn())
