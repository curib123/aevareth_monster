"""Original synthesized cues for the Electric direct skill Lightning Dash (mono, 16-bit, 48 kHz), replacing the generic element-wide clips.

charge   static builds around the monster: a rising electric whine, crackle ticks and a deepening hum (0 - 0.34 of the cast, 0.83 s)
release  the dash: a sharp electric snap, a fast doppler whoosh and a crackling trail (starts at 0.34, 0.44 s long)
impact   the strike: a thunder-crack transient, branching sparks, a low thump and a ringing decay (starts at the contact marker, 0.52)
block    a guarded hit: a muffled zap and a deflecting clank
recovery the charge bleeds off: decaying static, a fading hum and a few last crackles (starts at 0.83)

Timing contract (docs/lightning-dash-contact.md, Editor/Skills/LightningDashAuthoring.cs): the cast lasts 2.45 s.
Run from the repository root:  python tools/audio/lightning-dash.py
"""
import os
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 48000
OUT = os.path.join("Assets", "_Aevareth_Monster_Realm", "Audio", "Skills", "LightningDash")
rng = np.random.default_rng(20261113)


def tt(d):
    return np.arange(int(SR * d)) / SR


def noise(n):
    return rng.standard_normal(n)


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, min(hi, SR / 2 - 200)], btype="band", fs=SR, output="sos"), x)


def low(x, hz, order=2):
    return sosfilt(butter(order, hz, btype="low", fs=SR, output="sos"), x)


def high(x, hz, order=2):
    return sosfilt(butter(order, hz, btype="high", fs=SR, output="sos"), x)


def expdec(t, tau):
    return np.exp(-t / tau)


def attack(t, a):
    return np.minimum(1.0, t / max(a, 1e-4)) ** 2


def sweep(t, f0, f1):
    f = f0 * (f1 / f0) ** (t / max(t[-1], 1e-6))
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def sweep_noise(t, f0, f1, q=.45, steps=28):
    n = len(t)
    out = np.zeros(n)
    edges = np.linspace(0, n, steps + 1, dtype=int)
    src = noise(n)
    for i in range(steps):
        f = f0 * (f1 / f0) ** ((i + .5) / steps)
        out[edges[i]:edges[i + 1]] = band(src, f * (1 - q), f * (1 + q))[edges[i]:edges[i + 1]]
    return out


def place(total, parts):
    out = np.zeros(int(SR * total))
    for start, x, g in parts:
        i = int(SR * start)
        if i >= len(out):
            continue
        n = min(len(x), len(out) - i)
        out[i:i + n] += g * x[:n]
    return out


def crackles(total, count, lo, hi, gain, spread=1.0, curve=1.0):
    out = np.zeros(int(SR * total))
    for _ in range(count):
        i = int(SR * total * spread * rng.random() ** curve)
        d = int(SR * rng.uniform(.004, .02))
        c = band(noise(d), lo, hi) * np.exp(-np.arange(d) / (d / 4)) * rng.uniform(.3, 1) * gain
        out[i:i + d] += c[:len(out) - i]
    return out


def verb(x, wet=.2):
    out = x.copy()
    for delay, gain, cut in ((.009, .5, 6000), (.017, .38, 4200), (.029, .27, 3000), (.043, .18, 2200)):
        i = int(SR * delay)
        out[i:] += wet * gain * low(x, cut)[:len(x) - i] * 2
    return out


def finish(x, peak_db=-3.0, rms_db=-17.0, fade_out=.05):
    x = x - x.mean()
    x[:int(SR * .002)] *= np.linspace(0, 1, int(SR * .002))
    x[-int(SR * fade_out):] *= np.linspace(1, 0, int(SR * fade_out)) ** 1.5
    active = x[np.abs(x) > np.abs(x).max() * .05]
    x = x * (10 ** (rms_db / 20) / max(np.sqrt((active ** 2).mean()), 1e-9))
    ceil = 10 ** (peak_db / 20)
    x = np.tanh(x / ceil) * ceil
    x[-1] = 0
    return x


def write(name, x):
    os.makedirs(OUT, exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    return len(x) / SR


def charge():
    d = .82
    t = tt(d)
    swell = (t / d) ** 1.6
    whine = sweep(t, 220, 2100) * swell * .4
    hum = np.sin(2 * np.pi * 60 * t) * .5 + np.sin(2 * np.pi * 120 * t) * .3 + np.sign(np.sin(2 * np.pi * 180 * t)) * .1
    hum = low(hum, 900) * swell
    ticks = crackles(d, 70, 1800, 9000, .6, curve=.55) * (.3 + swell)
    static = band(noise(len(t)), 2500, 9000) * swell * .12
    return finish(verb(whine + hum * .6 + ticks + static, .16), rms_db=-15)


def release():
    d = .44
    t = tt(d)
    snap = high(noise(int(SR * .03)), 1800) * expdec(tt(.03), .006) * 1.4
    crack = sweep(tt(.2), 2600, 320) * expdec(tt(.2), .045) * .8
    whoosh = sweep_noise(t, 3200, 700, .5) * attack(t, .01) * expdec(t, .12) * .9
    buzz = np.sign(np.sin(2 * np.pi * 140 * t * (1 - .5 * t / d))) * expdec(t, .12) * .25
    trail = crackles(d, 55, 2200, 10000, .55, curve=1.3)
    return finish(verb(place(d, [(0, snap, 1), (0, crack, 1), (.005, whoosh, 1), (0, low(buzz, 1400), 1), (0, trail, 1)]), .2), rms_db=-12)


def impact():
    d = .78
    t = tt(d)
    transient = high(noise(int(SR * .05)), 1200) * expdec(tt(.05), .01) * 1.5
    thunder = band(noise(int(SR * .5)), 70, 700) * attack(tt(.5), .004) * expdec(tt(.5), .13) * 1.1
    thump = sweep(tt(.22), 150, 48) * expdec(tt(.22), .06) * 1.0
    zaps = crackles(d, 42, 2800, 12000, .8, curve=1.7)
    arcs = [(0.02 + k * .045, sweep(tt(.16), rng.uniform(1800, 3600), rng.uniform(400, 900)) * expdec(tt(.16), .035) * .35, 1) for k in range(5)]
    ring = (np.sin(2 * np.pi * 880 * tt(.6)) * .18 + np.sin(2 * np.pi * 2210 * tt(.6)) * .1) * expdec(tt(.6), .18)
    return finish(verb(place(d, [(0, transient, 1), (0, thunder, 1), (0, thump, 1), (0, zaps, 1), (.01, ring, 1)] + arcs), .24), rms_db=-12, fade_out=.12)


def block():
    d = .4
    t = tt(d)
    zap = band(noise(int(SR * .15)), 400, 2600) * expdec(tt(.15), .035) * .9
    thud = sweep(tt(.14), 220, 90) * expdec(tt(.14), .04) * .7
    clank = (np.sin(2 * np.pi * 1180 * tt(.3)) * .3 + np.sin(2 * np.pi * 2650 * tt(.3)) * .16) * expdec(tt(.3), .06)
    return finish(verb(place(d, [(0, zap, 1), (0, thud, 1), (.005, clank, 1)]), .18), rms_db=-17, fade_out=.08)


def recovery():
    d = .42
    t = tt(d)
    fade = expdec(t, .11)
    hum = low(np.sin(2 * np.pi * 90 * t) * .5 + np.sin(2 * np.pi * 180 * t) * .25, 700) * fade * attack(t, .02)
    drain = sweep(t, 1600, 160) * fade * .22
    static = band(noise(len(t)), 2400, 8500) * expdec(t, .07) * .12
    last = crackles(d, 9, 2000, 8000, .5, spread=.7, curve=1.0) * fade
    return finish(verb(hum + drain + static + last, .2), rms_db=-17, fade_out=.14)


if __name__ == "__main__":
    for name, fn in (("electric-lightning-dash-charge", charge), ("electric-lightning-dash-release", release),
                     ("electric-lightning-dash-impact", impact), ("electric-lightning-dash-block", block),
                     ("electric-lightning-dash-recovery", recovery)):
        x = fn()
        d = write(name, x)
        print("%-34s %.2fs peak %.1f dBFS rms %.1f dBFS" % (name, d, 20 * np.log10(np.abs(x).max()), 20 * np.log10(np.sqrt((x ** 2).mean()))))
