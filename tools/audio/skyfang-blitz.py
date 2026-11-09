"""Original synthesized cues for the Air skill Skyfang Blitz (mono, 16-bit, 44.1 kHz).

charge   wind gathers and rises as the monster crouches and leaps
release  the monster vanishes inside a spinning tornado
impact   the dive-kick lands with a sonic boom
block    a guarded hit skids off in a crisp air crack
recovery the wind settles as the monster lands

Run from the repository root:  python tools/audio/skyfang-blitz.py
"""
import os
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
OUT = os.path.join("Assets", "_Aevareth_Monster_Realm", "Audio", "Skills", "V2")
rng = np.random.default_rng(20261109)


def tt(d):
    return np.arange(int(SR * d)) / SR


def noise(n):
    return rng.standard_normal(n)


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], btype="band", fs=SR, output="sos"), x)


def sweep_noise(t, f0, f1, q=.45):
    """Noise whose pass band slides from f0 to f1 (a wind whoosh)."""
    n = len(t)
    out = np.zeros(n)
    steps = 24
    edges = np.linspace(0, n, steps + 1, dtype=int)
    src = noise(n)
    for i in range(steps):
        f = f0 * (f1 / f0) ** ((i + .5) / steps)
        seg = band(src, f * (1 - q), min(f * (1 + q), SR / 2 - 100))
        a, b = edges[i], edges[i + 1]
        out[a:b] = seg[a:b]
    return out


def env(t, attack, hold, release):
    d = t[-1] + 1 / SR
    e = np.minimum(1, t / max(attack, 1e-4))
    e *= np.where(t > attack + hold, np.exp(-(t - attack - hold) * (4.6 / max(release, 1e-3))), 1)
    e *= np.minimum(1, (d - t) / .04)          # never click at the end
    return e


def norm(x, peak):
    return x / np.max(np.abs(x)) * peak


def save(name, x):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "air-skyfang-blitz-%s.wav" % name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print("wrote", path, "%.2fs" % (len(x) / SR), "rms %.3f" % np.sqrt((x ** 2).mean()))


def charge():
    t = tt(1.05)
    whoosh = sweep_noise(t, 260, 2600) * (t / t[-1]) ** 1.4
    swirl = np.sin(2 * np.pi * np.cumsum(180 + 520 * (t / t[-1]) ** 2) / SR) * .25 * (t / t[-1])
    flutter = 1 + .35 * np.sin(2 * np.pi * (5 + 9 * t / t[-1]) * t)
    x = (whoosh * 1.0 + swirl) * flutter * env(t, .08, .6, .22)
    return norm(x, .78)


def release():
    t = tt(.95)
    spin = sweep_noise(t, 700, 1500, q=.6) * (1 + .6 * np.sin(2 * np.pi * 11 * t))
    low = band(noise(len(t)), 90, 340) * (1 + .5 * np.sin(2 * np.pi * 6 * t)) * 1.4
    vanish = np.sin(2 * np.pi * np.cumsum(900 * np.exp(-t * 2.2) + 140) / SR) * .35 * np.exp(-t * 2.6)
    x = (spin * .9 + low + vanish) * env(t, .05, .45, .3)
    return norm(x, .8)


def impact():
    t = tt(.9)
    boom = np.sin(2 * np.pi * np.cumsum(70 * np.exp(-t * 7) + 34) / SR) * np.exp(-t * 6.5) * 1.5
    crack = np.diff(noise(len(t)) * np.exp(-t * 90), prepend=0) * 2.2
    shock = band(noise(len(t)), 600, 5200) * np.exp(-t * 11) * 1.3
    ring = sum(np.sin(2 * np.pi * f * t + i) * np.exp(-t * (8 + i * 3)) * a
               for i, (f, a) in enumerate(((820, .45), (1230, .3), (1910, .2))))
    tail = band(noise(len(t)), 200, 1800) * np.exp(-t * 4.2) * .55
    x = (boom + crack * .7 + shock + ring + tail) * np.minimum(1, t / .002) * np.minimum(1, (t[-1] - t) / .06 + .0)
    x = np.tanh(x * 0.6)          # soft-clip so the boom carries body, not just a spike
    return norm(x, .85)


def block():
    t = tt(.6)
    crack = np.diff(noise(len(t)) * np.exp(-t * 70), prepend=0) * 1.8
    whistle = np.sin(2 * np.pi * np.cumsum(2100 * np.exp(-t * 6) + 620) / SR) * np.exp(-t * 9) * .6
    thud = np.sin(2 * np.pi * np.cumsum(120 * np.exp(-t * 14) + 70) / SR) * np.exp(-t * 14) * .7
    air = band(noise(len(t)), 900, 4200) * np.exp(-t * 14) * .6
    x = (crack * .6 + whistle + thud + air) * np.minimum(1, t / .002) * np.minimum(1, (t[-1] - t) / .05)
    return norm(x, .5)


def recovery():
    t = tt(.85)
    wind = sweep_noise(t, 1700, 280) * (1 + .25 * np.sin(2 * np.pi * 4 * t))
    settle = band(noise(len(t)), 120, 520) * np.exp(-t * 3.4) * .8
    x = (wind * .9 + settle) * env(t, .06, .12, .4)
    return norm(x, .55)


if __name__ == "__main__":
    for name, fn in (("charge", charge), ("release", release), ("impact", impact),
                     ("block", block), ("recovery", recovery)):
        save(name, fn())
