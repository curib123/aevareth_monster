"""Original synthesized cues for the Dark skill Moonclaw Rend (mono, 16-bit, 44.1 kHz).

charge   a low growl swells under the monster as the shadow wolf gathers (0.00 - 0.29 of the cast)
release  the pounce: a pitch-dropped thump, a dark rush and a short howl (starts when the dash begins, 0.29 of the cast)
impact   the combo (starts at the contact marker, 0.53 of the cast): three claw rends 0.00, 0.09 and 0.21 s in, then the
         finishing slam with a sub boom, shard burst and a short snarl tail 0.30 s in
block    a guarded hit: a dull thud and a muffled scrape
recovery the shadow settles and dissolves: a falling exhale and a fading low howl

Timing contract with Editor/Skills/MoonclawRendAuthoring.cs: the cast lasts 2.6 s; the claw frames change every 0.124 s,
so the second and third rends and the slam follow the contact marker by 0.09 s, 0.21 s and 0.30 s.

Run from the repository root:  python tools/audio/moonclaw-rend.py
"""
import os
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
OUT = os.path.join("Assets", "_Aevareth_Monster_Realm", "Audio", "Skills", "V2")
rng = np.random.default_rng(20261110)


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
    """Noise whose pass band slides from f0 to f1."""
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
    e *= np.minimum(1, (d - t) / .04)          # never click at the end
    return e


def norm(x, peak):
    return x / np.max(np.abs(x)) * peak


def growl(t, f0, f1, vowel0, vowel1, rough=30, depth=.7):
    """A glottal pulse train through two sliding formants, roughened by a fast amplitude modulation."""
    f = f0 + (f1 - f0) * (t / t[-1])
    phase = np.cumsum(f) / SR
    pulses = (phase % 1.0 < .18).astype(float) - .18          # a rough glottal pulse
    out = np.zeros(len(t))
    steps = 20
    edges = np.linspace(0, len(t), steps + 1, dtype=int)
    for i in range(steps):
        k = (i + .5) / steps
        f1c = vowel0[0] + (vowel1[0] - vowel0[0]) * k
        f2c = vowel0[1] + (vowel1[1] - vowel0[1]) * k
        seg = band(pulses, f1c * .8, f1c * 1.25) * 1.0 + band(pulses, f2c * .85, f2c * 1.2) * .55
        out[edges[i]:edges[i + 1]] = seg[edges[i]:edges[i + 1]]
    return out * (1 - depth + depth * (.5 + .5 * np.sin(2 * np.pi * rough * t)))


def howl(t, f0, f1, vibrato=5.5, harmonics=((1, 1), (2, .45), (3, .22), (4, .1))):
    f = f0 + (f1 - f0) * np.sin(.5 * np.pi * t / t[-1]) ** 1.5
    f = f * (1 + .012 * np.sin(2 * np.pi * vibrato * t))
    phase = np.cumsum(f) / SR
    return sum(a * np.sin(2 * np.pi * h * phase) for h, a in harmonics)


def shard_pings(t, count, lo=2200, hi=6400, decay=(55, 120), gain=.3):
    out = np.zeros(len(t))
    for _ in range(count):
        at = rng.uniform(0, t[-1] * .55)
        f = rng.uniform(lo, hi)
        d = rng.uniform(*decay)
        m = t >= at
        out[m] += np.sin(2 * np.pi * f * (t[m] - at)) * np.exp(-(t[m] - at) * d) * gain * rng.uniform(.4, 1)
    return out


def claw(t, at, power=1.0, pitch=1.0):
    """One claw rend: a bright tearing burst, a sliding scrape and a short metallic ring."""
    local = np.clip(t - at, 0, None)
    gate = (t >= at).astype(float)
    tear = band(noise(len(t)), 1800 * pitch, 7500 * pitch) * np.exp(-local * 38) * np.minimum(1, local / .003) * gate
    scrape = sweep_noise(t, 4200 * pitch, 900 * pitch, q=.5) * np.exp(-local * 14) * gate * .45
    ring = sum(np.sin(2 * np.pi * f * pitch * local) * np.exp(-local * d) * a
               for f, d, a in ((2310, 26, .3), (3170, 34, .2), (4410, 46, .14))) * gate
    thump = np.sin(2 * np.pi * np.cumsum(150 * np.exp(-local * 30) + 62) / SR) * np.exp(-local * 24) * .35 * gate
    return (tear * 1.2 + scrape + ring + thump) * power


def save(name, x):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "dark-moonclaw-rend-%s.wav" % name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print("wrote", path, "%.2fs" % (len(x) / SR), "peak %.2f" % np.abs(x).max(), "rms %.3f" % np.sqrt((x ** 2).mean()))


def charge():
    t = tt(1.05)
    k = t / t[-1]
    drone = np.sin(2 * np.pi * np.cumsum(52 + 36 * k ** 1.5) / SR) * (.55 + .45 * k) + \
        .35 * np.sin(2 * np.pi * np.cumsum(104 + 70 * k ** 1.5) / SR)
    voice = growl(t, 64, 96, (520, 980), (380, 1250), rough=26) * (k ** .8)
    shimmer = sweep_noise(t, 300, 2400, q=.6) * k ** 2.2 * .45
    # Phone speakers barely reproduce the lowest octave, so the growl's harmonics carry the cue.
    x = (drone * .42 + voice * 1.25 + shimmer) * env(t, .12, .55, .22)
    return norm(high(low(x, 7000), 55), .70)


def release():
    t = tt(.9)
    thump = np.sin(2 * np.pi * np.cumsum(190 * np.exp(-t * 9) + 52) / SR) * np.exp(-t * 7) * 1.1
    rush = sweep_noise(t, 180, 1700, q=.55) * np.exp(-((t - .27) / .2) ** 2) * 1.25
    rush += sweep_noise(t, 1700, 520, q=.6) * np.exp(-((t - .5) / .16) ** 2) * .5
    cry = howl(t, 300, 470) * np.exp(-((t - .27) / .2) ** 2) * .38
    tear = high(noise(len(t)), 3000) * np.exp(-t * 60) * .5
    x = thump + rush + cry + tear
    x *= np.minimum(1, t / .002) * np.minimum(1, (t[-1] - t) / .08)
    return norm(np.tanh(x * .6), .78)


def impact():
    t = tt(1.2)
    rends = claw(t, .0, .85, 1.0) + claw(t, .09, .95, 1.08) + claw(t, .21, 1.1, .94)
    s = np.clip(t - .30, 0, None)
    gate = (t >= .30).astype(float)
    boom = np.sin(2 * np.pi * np.cumsum(66 * np.exp(-s * 6) + 30) / SR) * np.exp(-s * 5.2) * 1.3 * gate
    body = np.sin(2 * np.pi * np.cumsum(170 * np.exp(-s * 10) + 82) / SR) * np.exp(-s * 9) * 1.0 * gate     # audible on a phone speaker
    crack = np.diff(noise(len(t)) * np.exp(-s * 85) * gate, prepend=0) * 1.8
    slam = band(noise(len(t)), 90, 900) * np.exp(-s * 12) * 1.4 * gate
    ts = tt(.90)
    shards = np.concatenate([np.zeros(len(t) - len(ts)), shard_pings(ts, 11)])
    flare = band(noise(len(t)), 1800, 6800) * np.exp(-s * 18) * .65 * gate
    snarl = growl(t, 74, 52, (480, 900), (340, 720), rough=22) * np.exp(-s * 5.5) * .7 * gate
    x = rends * .9 + boom + body + crack * .5 + slam + shards + flare + snarl
    x *= np.minimum(1, t / .0015) * np.minimum(1, (t[-1] - t) / .08)
    return norm(np.tanh(x * .55), .85)


def block():
    t = tt(.6)
    thud = np.sin(2 * np.pi * np.cumsum(110 * np.exp(-t * 15) + 58) / SR) * np.exp(-t * 13) * .9
    scrape = low(sweep_noise(t, 2200, 600, q=.5), 2600) * np.exp(-t * 11) * .6
    ring = sum(np.sin(2 * np.pi * f * t) * np.exp(-t * d) * a for f, d, a in ((520, 18, .35), (790, 24, .22), (1240, 30, .12)))
    x = (thud + scrape + ring) * np.minimum(1, t / .002) * np.minimum(1, (t[-1] - t) / .05)
    return norm(x, .5)


def recovery():
    t = tt(.9)
    k = t / t[-1]
    exhale = sweep_noise(t, 1300, 220) * np.exp(-k * 2.2) * .8
    sigh = np.sin(2 * np.pi * np.cumsum(78 - 16 * k) / SR) * np.exp(-k * 3) * .6
    fade = howl(t, 250, 195, vibrato=4.5) * np.exp(-((t - .28) / .26) ** 2) * .22
    x = (exhale + sigh + fade) * env(t, .06, .12, .42)
    return norm(low(x, 5200), .55)


if __name__ == "__main__":
    for name, fn in (("charge", charge), ("release", release), ("impact", impact),
                     ("block", block), ("recovery", recovery)):
        save(name, fn())
