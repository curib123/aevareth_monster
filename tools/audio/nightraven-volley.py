"""Original synthesized cues for the Dark skill Nightraven Volley (mono, 16-bit, 44.1 kHz).

charge   a low eclipse drone swells with wind and a rising shimmer as the sigil winds up (0.02 - 0.28 of the cast)
release  the flock bursts out: a wing-beat rush, three caws and a dark whoosh (starts at 0.30)
impact   three starburst hits with a low thump, glassy sparkle and scattering wing-beats (starts at the contact marker, 0.58)
block    a guarded hit: a muffled thump and a feather rustle
recovery the smoke thins away: a soft falling whoosh and one distant caw

Timing contract with Editor/Skills/NightravenVolleyAuthoring.cs: the cast lasts 2.2 s, so the cues start at 0 s, 0.66 s,
1.28 s, at the guard check and at 1.76 s.

Run from the repository root:  python tools/audio/nightraven-volley.py
"""
import os
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
OUT = os.path.join("Assets", "_Aevareth_Monster_Realm", "Audio", "Skills", "V2")
rng = np.random.default_rng(20261112)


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


def caw(t, at, f0=620, f1=380, length=.24, gain=.6):
    """A harsh, voiced bird call: a glottal pulse train gliding down through two vowel formants."""
    s = np.clip(t - at, 0, None)
    gate = ((t >= at) & (t < at + length)).astype(float)
    k = np.clip(s / length, 0, 1)
    f = f0 + (f1 - f0) * k
    phase = np.cumsum(np.where(gate > 0, f, 0)) / SR
    pulses = (phase % 1.0 < .22).astype(float) - .22
    voice = band(pulses, 560, 900) * 1.0 + band(pulses, 1250, 1900) * .7 + band(noise(len(t)), 1500, 4200) * .25
    shape = np.sin(np.pi * k) ** .6 * gate
    return voice * shape * gain


def flaps(t, start, end, rate=16, gain=.5):
    """Wing beats: a train of soft noise thumps."""
    gate = ((t >= start) & (t < end)).astype(float)
    beat = (np.sin(2 * np.pi * rate * (t - start)) * .5 + .5) ** 3
    return band(noise(len(t)), 180, 1400) * beat * gate * gain


def sparkle(t, at, f, decay=9, gain=.3):
    s = np.clip(t - at, 0, None)
    gate = (t >= at).astype(float)
    return np.sin(2 * np.pi * f * s + 2.5 * np.exp(-s * decay) * np.sin(2 * np.pi * f * 2.7 * s)) * np.exp(-s * decay) * gate * gain


def save(name, x):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "dark-nightraven-volley-%s.wav" % name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print("wrote", path, "%.2fs" % (len(x) / SR), "peak %.2f" % np.abs(x).max(), "rms %.3f" % np.sqrt((x ** 2).mean()))


def charge():
    t = tt(1.1)
    k = t / t[-1]
    drone = np.sin(2 * np.pi * np.cumsum(70 + 40 * k ** 1.4) / SR) * (.4 + .6 * k) + .5 * np.sin(2 * np.pi * np.cumsum(140 + 80 * k ** 1.4) / SR)
    wind = sweep_noise(t, 250, 2200, q=.6) * k ** 1.8 * .55
    shimmer = sum(sparkle(t, at, f, decay=6, gain=.26) for at, f in ((.3, 1568), (.5, 1976), (.7, 2637), (.9, 3136)))
    flutter = 1 + .3 * np.sin(2 * np.pi * (4 + 9 * k) * t)
    x = (drone * .55 * flutter + wind + shimmer) * env(t, .12, .6, .22)
    return norm(high(low(x, 8000), 55), .70)


def release():
    t = tt(.95)
    k = t / t[-1]
    burst = np.sin(2 * np.pi * np.cumsum(140 * np.exp(-t * 8) + 60) / SR) * np.exp(-t * 7) * .8
    rush = sweep_noise(t, 300, 2400, q=.55) * np.exp(-((t - .22) / .2) ** 2) * 1.0
    wings = flaps(t, .03, .62, rate=15, gain=.75)
    calls = caw(t, .05, 640, 400, gain=.55) + caw(t, .17, 700, 430, gain=.5) + caw(t, .29, 600, 360, length=.28, gain=.55)
    x = burst + rush + wings + calls
    x *= np.minimum(1, t / .003) * np.minimum(1, (t[-1] - t) / .08)
    return norm(low(x, 9000), .78)


def impact():
    t = tt(1.1)
    x = np.zeros(len(t))
    for at, f, gain in ((0, 1318, 1.0), (.09, 1760, .9), (.19, 2093, 1.1)):          # the three starbursts
        s = np.clip(t - at, 0, None); g = (t >= at).astype(float)
        crash = band(noise(len(t)), 700, 6500) * np.exp(-s * 28) * g * .95
        thump = np.sin(2 * np.pi * np.cumsum(170 * np.exp(-s * 22) + 66) / SR) * np.exp(-s * 16) * g * 1.0
        x += (crash + thump + sparkle(t, at, f, decay=8, gain=.34)) * gain
    smoke = sweep_noise(t, 1400, 180, q=.55) * np.exp(-np.clip(t - .3, 0, None) * 5) * (t >= .3) * .75
    scatter = flaps(t, .25, .8, rate=13, gain=.55) * np.exp(-np.clip(t - .25, 0, None) * 4)
    x += smoke + scatter
    x *= np.minimum(1, t / .0015) * np.minimum(1, (t[-1] - t) / .09)
    return norm(np.tanh(x * .55), .85)


def block():
    t = tt(.6)
    thump = np.sin(2 * np.pi * np.cumsum(120 * np.exp(-t * 15) + 62) / SR) * np.exp(-t * 13) * .9
    feathers = low(band(noise(len(t)), 700, 3800), 3200) * np.exp(-t * 14) * .5
    x = (thump + feathers) * np.minimum(1, t / .002) * np.minimum(1, (t[-1] - t) / .05)
    return norm(x, .5)


def recovery():
    t = tt(.9)
    k = t / t[-1]
    fall = sweep_noise(t, 1300, 200) * np.exp(-k * 2.4) * .85
    distant = caw(t, .22, 520, 330, length=.3, gain=.45) * .5
    sigh = np.sin(2 * np.pi * np.cumsum(84 - 18 * k) / SR) * np.exp(-k * 3) * .45
    x = (fall + distant + sigh) * env(t, .05, .12, .42)
    return norm(low(x, 5200), .55)


if __name__ == "__main__":
    for name, fn in (("charge", charge), ("release", release), ("impact", impact),
                     ("block", block), ("recovery", recovery)):
        save(name, fn())
