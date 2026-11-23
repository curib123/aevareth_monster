"""Original synthesized cues for the elemental Prism sequences and the sleep and recovery states.

Mono, 16-bit, 48 kHz, no external samples. Run from the repository root:  python tools/audio/prism-summon-sleep.py

Capture timeline (BattleScreen.AnimateCapture, seconds from the throw):
  0.00 sfx_prism_throw      0.55 sfx_prism_open (+ the element flavour)   0.83 sfx_prism_absorb
  1.53 sfx_prism_close      1.62 sfx_prism_land (the ground contact)       1.78 / 3.1 / 4.4 sfx_prism_shake_1..3 (rising tension)
  5.78 reveal: sfx_capture_failure (a failed capture) or, once the result is committed, sfx_capture_success
Battle introduction (BattlePrismDeployment): throw, open (+ the element flavour), materialize, complete.
Sleep (MonsterRestCard): sfx_sleep_start, sfx_sleep_pulse (an HP restore beat), sfx_sleep_recovered, sfx_wake.
"""
import argparse
import hashlib
import json
import os
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 48000
OUT = os.path.join("Assets", "_Aevareth_Monster_Realm", "Resources", "Aevareth", "Audio", "Sfx")
CATALOG = os.path.join("Assets", "_Aevareth_Monster_Realm", "Resources", "Aevareth", "Audio", "NonSkillSfxCatalog.json")
rng = np.random.default_rng(20261111)
TARGET_RMS_DB, PEAK_DB = -16.0, -2.5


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


def sweep(t, f0, f1, vib=0.0, vib_hz=6.0):
    f = f0 * (f1 / f0) ** (t / max(t[-1], 1e-6))
    f = f * (1 + vib * np.sin(2 * np.pi * vib_hz * t))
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


def bell(f, d, tau, partials=((1, 1.0), (2.76, .42), (5.4, .2), (8.9, .08)), a=.003):
    t = tt(d)
    x = sum(g * np.sin(2 * np.pi * f * m * t) * expdec(t, tau / (1 + .35 * i)) for i, (m, g) in enumerate(partials))
    return x * attack(t, a)


def soft(f, d, a=.06, tau=.35, h2=.2):
    t = tt(d)
    return (np.sin(2 * np.pi * f * t) + h2 * np.sin(2 * np.pi * 2 * f * t)) * attack(t, a) * expdec(t, tau)


def add(*xs):
    n = max(len(x) for x in xs)
    out = np.zeros(n)
    for x in xs:
        out[:len(x)] += x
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


def verb(x, wet=.22):
    """A few soft early reflections for depth; the tail stays short for the Android voice budget."""
    out = x.copy()
    for delay, gain, cut in ((.011, .5, 5200), (.019, .38, 3800), (.031, .27, 2800), (.047, .18, 2000), (.071, .1, 1500)):
        i = int(SR * delay)
        out[i:] += wet * gain * low(x, cut)[:len(x) - i] * 2
    return out


def finish(x, fade_out=.05, fade_in=.002):
    x = x - x.mean()
    n = len(x)
    x[:int(SR * fade_in)] *= np.linspace(0, 1, int(SR * fade_in))
    x[-int(SR * fade_out):] *= np.linspace(1, 0, int(SR * fade_out)) ** 1.5
    active = x[np.abs(x) > np.abs(x).max() * .05]
    rms = np.sqrt((active ** 2).mean())
    x = x * (10 ** (TARGET_RMS_DB / 20) / max(rms, 1e-9))
    ceiling = 10 ** (PEAK_DB / 20)
    x = np.tanh(x / ceiling) * ceiling
    x[-1] = 0
    return x


def write(name, x, directory=OUT):
    os.makedirs(directory, exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(directory, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    return len(x) / SR


# ------------------------------------------------------------------------------------------------ capture and summon
def prism_throw():
    d = .55
    t = tt(d)
    swoosh = sweep_noise(t, 650, 3200, .5) * np.sin(np.pi * np.clip(t / d, 0, 1)) ** 1.4
    spin = high(np.sin(2 * np.pi * 2300 * t), 1500) * (.5 + .5 * np.sin(2 * np.pi * (14 + 26 * t / d) * t)) * np.sin(np.pi * t / d) * .22
    thump = sweep(tt(.14), 190, 62) * expdec(tt(.14), .04) * .7
    ring = bell(1760, .4, .16, a=.02) * .12
    return finish(verb(place(d, [(0, swoosh * .9, 1), (0, spin, 1), (0, thump, 1), (.05, ring, 1)])))


def prism_open():
    d = .65
    split = add(bell(2400, .35, .08, a=.001) * .8, bell(3520, .3, .06, a=.001) * .5)
    click = high(noise(int(SR * .02)), 3000) * expdec(tt(.02), .004) * 1.2
    burst = band(noise(int(SR * .5)), 1400, 9500) * attack(tt(.5), .03) * expdec(tt(.5), .13)
    shimmer = [(0.03 + i * .022, bell(f, .5, .22, a=.004) * (.34 - i * .04), 1) for i, f in enumerate((2093, 2637, 3136, 4186))]
    body = sweep(tt(.12), 240, 120) * expdec(tt(.12), .035) * .5
    return finish(verb(place(d, [(0, split, 1), (0, click, 1), (.01, burst * .7, 1), (0, body, 1)] + shimmer), .26))


def prism_absorb():
    d = 1.05
    t = tt(d)
    swell = np.sin(np.pi * np.clip(t / .8, 0, 1) * .5) ** 2 * np.where(t < .8, 1, np.exp(-(t - .8) * 14))
    vortex = sweep_noise(t, 280, 3600, .42) * swell
    spiral = (.55 + .45 * np.sin(2 * np.pi * (7 + 20 * (t / d)) * t)) * vortex
    suck = low(noise(len(t)), 420) * swell * .55
    glide = sweep(t, 520, 2500, .012, 9) * swell * .22
    gulp = sweep(tt(.28), 150, 52) * expdec(tt(.28), .07) * .9
    return finish(verb(place(d, [(0, spiral, 1), (0, suck, 1), (0, glide, 1), (.74, gulp, 1)]), .2))


def prism_close():
    d = .45
    seal = band(noise(int(SR * .03)), 2200, 7000) * expdec(tt(.03), .006) * 1.1
    thock = sweep(tt(.1), 230, 110) * expdec(tt(.1), .03) * .9
    chime = add(bell(1568, .4, .13, a=.002) * .42, bell(2349, .35, .1, a=.002) * .25)
    return finish(verb(place(d, [(0, seal, 1), (0, thock, 1), (.015, chime, 1)]), .2), .08)


def prism_land():
    d = .85
    parts = []
    for when, amp in ((0, 1.0), (.23, .52), (.41, .26)):
        thump = sweep(tt(.18), 130, 52) * expdec(tt(.18), .05)
        grit = low(noise(int(SR * .08)), 900) * expdec(tt(.08), .02) * .6
        ring = add(bell(1244, .5, .12, a=.002) * .24, bell(1873, .4, .09, a=.002) * .16)
        parts += [(when, thump * amp, 1), (when, grit * amp, 1), (when + .004, ring * amp, 1)]
    roll = band(noise(int(SR * .35)), 300, 1400) * attack(tt(.35), .05) * expdec(tt(.35), .12) * .1
    parts.append((.5, roll, 1))
    return finish(verb(place(d, parts), .2), .1)


def prism_shake(step):
    d = .6
    n = step
    t = tt(d)
    parts = []
    for i, when in enumerate((.02, .11, .2, .28)[:step + 1]):
        click = band(noise(int(SR * .05)), 900 + 500 * n, 3600) * expdec(tt(.05), .012)
        rattle = bell(780 + 130 * n + 60 * i, .18, .05, partials=((1, 1.0), (2.3, .5), (4.1, .25)), a=.001)
        parts += [(when, click * (.8 + .1 * i), 1), (when + .003, rattle * .55, 1)]
    drone = np.sin(2 * np.pi * (170 + 22 * n) * t) * np.sin(np.pi * t / d) ** 1.5 * (.16 + .06 * n)
    tension = sweep(t, 300 * (1 + .1 * n), 520 * (1 + .18 * n), .01, 8) * attack(t, .2) * expdec(t, .5) * (.07 + .04 * n)
    sparkle = bell(2637 * (1 + .12 * (n - 1)), .35, .12) * (.08 + .07 * n) if n > 1 else np.zeros(1)
    parts += [(0, drone, 1), (0, tension, 1), (.2, sparkle, 1)]
    return finish(verb(place(d, parts)), .1)


def capture_success():
    d = 1.95
    notes = [(i * .085, bell(f, 1.6, .75 - i * .04, a=.004) * (.5 - i * .05)) for i, f in enumerate((1046.5, 1318.5, 1568.0, 2093.0, 2637.0))]
    pad = sum(soft(f, 1.7, .15, .8, .1) for f in (261.6, 392.0, 523.3)) * .3
    bloom = sweep(tt(.45), 160, 62) * expdec(tt(.45), .12) * .85
    sparkles = np.zeros(int(SR * 1.6))
    for k in range(34):
        s = rng.uniform(.1, 1.3)
        i = int(SR * s)
        ping = np.sin(2 * np.pi * rng.uniform(3000, 7200) * tt(.07)) * expdec(tt(.07), .02) * rng.uniform(.05, .13)
        sparkles[i:i + len(ping)] += ping[:len(sparkles) - i]
    air = band(noise(int(SR * .7)), 2500, 11000) * attack(tt(.7), .12) * expdec(tt(.7), .3) * .1
    return finish(verb(place(d, [(t0, x, 1) for t0, x in notes] + [(.0, pad, 1), (0, bloom, 1), (.08, sparkles, 1), (.1, air, 1)]), .26), .35)


def capture_failure():
    d = 1.25
    t = tt(d)
    burst = band(noise(int(SR * .45)), 700, 8000) * attack(tt(.45), .008) * expdec(tt(.45), .11)
    thump = sweep(tt(.25), 130, 58) * expdec(tt(.25), .07) * .8
    outward = sweep_noise(tt(.6), 500, 5200, .5) * attack(tt(.6), .03) * expdec(tt(.6), .2) * .6
    sigh = sweep(tt(.85), 760, 170, .02, 5) * np.sin(np.pi * np.clip(tt(.85) / .85, 0, 1)) ** .8 * .32
    dull = bell(330, .5, .16, a=.002) * .3
    return finish(verb(place(d, [(0, burst, 1), (0, thump, 1), (.03, outward, 1), (.12, sigh, 1), (.02, dull, 1)]), .25), .25)


ELEMENT = {}


def element_cue(name):
    d = .6
    t = tt(d)
    if name == "Grass":
        parts = [(rng.uniform(0, .35), band(noise(int(SR * .08)), 3000, 9000) * expdec(tt(.08), .025) * rng.uniform(.3, .6), 1) for _ in range(9)]
        parts += [(.0, bell(420, .3, .08, partials=((1, 1.0), (2.0, .4)), a=.002) * .6, 1), (.05, bell(630, .35, .1, a=.003) * .35, 1)]
        return place(d, parts)
    if name == "Water":
        parts = []
        for k in range(6):
            w = rng.uniform(0, .38)
            f0 = rng.uniform(380, 700)
            parts.append((w, sweep(tt(.07), f0, f0 * 2.6) * expdec(tt(.07), .025) * .5, 1))
        parts.append((.02, bell(1400, .5, .18, a=.002) * .4, 1))
        return place(d, parts)
    if name == "Fire":
        crackle = np.zeros(len(t))
        for k in range(42):
            i = int(SR * rng.uniform(0, .5))
            c = high(noise(int(SR * .012)), 2500) * expdec(tt(.012), .004) * rng.uniform(.2, 1)
            crackle[i:i + len(c)] += c[:len(crackle) - i]
        whoomp = sweep(tt(.5), 60, 95) * attack(tt(.5), .06) * expdec(tt(.5), .2) * .9
        return crackle * .7 + np.pad(whoomp, (0, len(t) - len(whoomp)))[:len(t)] + low(noise(len(t)), 700) * attack(t, .04) * expdec(t, .2) * .4
    if name == "Air":
        whistle = sweep_noise(t, 1500, 2700, .09) * np.sin(np.pi * t / d) * 1.4
        return whistle + sweep_noise(t, 300, 1200, .6) * attack(t, .1) * expdec(t, .22) * .5
    if name == "Electric":
        buzz = np.sign(np.sin(2 * np.pi * 95 * t)) * attack(t, .004) * expdec(t, .05) * .35
        zap = np.zeros(len(t))
        for k in range(14):
            i = int(SR * rng.uniform(0, .3))
            c = band(noise(int(SR * .02)), 2500, 11000) * expdec(tt(.02), .005) * rng.uniform(.4, 1)
            zap[i:i + len(c)] += c[:len(zap) - i]
        return high(buzz, 120) + zap
    if name == "Ice":
        parts = [(rng.uniform(0, .25), bell(f, .45, .15, partials=((1, 1.0), (1.51, .3)), a=.001) * rng.uniform(.25, .5), 1) for f in (3136, 3951, 4699, 5588, 3520)]
        return place(d, parts) + high(noise(len(t)), 5000) * attack(t, .02) * expdec(t, .08) * .15
    if name == "Light":
        pings = [(i * .035, bell(f, .55, .3, a=.01) * .42, 1) for i, f in enumerate((2637, 3322, 3951, 5274))]
        return place(d, pings) + band(noise(len(t)), 4000, 12000) * attack(t, .15) * expdec(t, .25) * .1
    if name == "Dark":
        sub = np.sin(2 * np.pi * 55 * t) * np.sin(np.pi * np.clip(t / d, 0, 1)) ** 1.2 * .9
        whisper = band(noise(len(t)), 400, 1300) * np.sin(np.pi * np.clip(t / d, 0, 1)) ** 2 * .45
        return sub + whisper + sweep(t, 140, 70) * expdec(t, .25) * .4
    if name == "Poison":
        hiss = band(noise(len(t)), 3500, 9500) * attack(t, .05) * expdec(t, .2) * .35
        parts = [(rng.uniform(.02, .4), sweep(tt(.09), rng.uniform(220, 360), rng.uniform(480, 700)) * expdec(tt(.09), .04) * .5, 1) for _ in range(5)]
        return hiss + place(d, parts)
    if name == "Land":
        grit = low(noise(len(t)), 1500) * attack(t, .009) * expdec(t, .13) * .45
        strata = place(d, [(i * .045, bell(f, .4, .09, partials=((1, 1), (1.43, .3)), a=.003) * .4, 1)
                           for i, f in enumerate((180, 255, 340))])
        return grit + strata
    if name == "Dragonic":
        scales = place(d, [(i * .055, bell(f, .38, .085, partials=((1, 1), (2.37, .25)), a=.002) * .35, 1)
                           for i, f in enumerate((310, 465, 620))])
        return scales + band(noise(len(t)), 750, 3800) * attack(t, .018) * expdec(t, .12) * .22
    if name == "Mythic":
        threads = place(d, [(i * .07, bell(f, .4, .16, partials=((1, 1), (1.5, .3)), a=.012) * .3, 1)
                            for i, f in enumerate((560, 840, 1120))])
        return threads + band(noise(len(t)), 1200, 3900) * np.sin(np.pi * t / d) * .08
    if name == "Metal":
        # Struck plate: inharmonic partials give the anvil ring; a short low knock carries the weight.
        clang = bell(392, .5, .14, partials=((1, 1), (2.76, .45), (5.4, .2)), a=.001) * .45
        knock = low(noise(len(t)), 900) * attack(t, .002) * expdec(t, .03) * .35
        return add(clang, knock, place(d, [(.09, bell(588, .35, .1, partials=((1, 1), (2.76, .3)), a=.001) * .22, 1)]))
    if name == "Crystal":
        chimes = place(d, [(i * .05, bell(f, .4, .12, partials=((1, 1), (3.0, .2)), a=.002) * .28, 1)
                           for i, f in enumerate((1318, 1760, 2349))])
        return chimes + band(noise(len(t)), 3000, 8000) * attack(t, .004) * expdec(t, .05) * .1
    if name == "Wood":
        # Hollow log knock plus a short marimba-like (4x overtone) bar.
        knock = band(noise(len(t)), 250, 1400) * attack(t, .002) * expdec(t, .04) * .4
        bars = place(d, [(i * .06, bell(f, .3, .07, partials=((1, 1), (3.93, .25)), a=.002) * .4, 1) for i, f in enumerate((262, 330))])
        return knock + bars
    if name == "Glass":
        # Rubbed-glass ring: slow attack, near-pure partials with a gentle beat.
        ring = bell(880, .55, .3, partials=((1, 1), (2.0, .15)), a=.03) * .3
        return add(ring, bell(884, .55, .3, a=.03) * .22, band(noise(len(t)), 2500, 6000) * attack(t, .01) * expdec(t, .03) * .05)
    if name == "Hybrid":
        # Two contrasting tones (warm low, cool high) that converge onto one shared pitch.
        warm = np.sin(2 * np.pi * (330 + 110 * np.clip(t / .3, 0, 1)) * t) * attack(t, .01) * expdec(t, .25) * .3
        cool = np.sin(2 * np.pi * (660 - 220 * np.clip(t / .3, 0, 1)) * t) * attack(t, .01) * expdec(t, .25) * .25
        return add(warm, cool, place(d, [(.3, bell(440, .3, .14, a=.004) * .3, 1)]))
    if name == "Tech":
        # Clean square-ish blips over a soft sub thump; no noise burst, nothing like an electric zap.
        blips = place(d, [(i * .055, np.sign(np.sin(2 * np.pi * f * tt(.05))) * attack(tt(.05), .002) * expdec(tt(.05), .02) * .14, 1)
                          for i, f in enumerate((880, 1320, 1760))])
        return blips + low(np.sin(2 * np.pi * 70 * t), 200) * attack(t, .005) * expdec(t, .08) * .35
    fm = np.sin(2 * np.pi * 660 * t + 2.4 * np.sin(2 * np.pi * 5.2 * t)) * attack(t, .05) * expdec(t, .22) * .55  # Psychic
    return add(fm, np.sin(2 * np.pi * 666 * t + 1.1) * attack(t, .05) * expdec(t, .22) * .35, bell(1320, .5, .2, a=.01) * .22)


def summon_materialize():
    d = .75
    t = tt(d)
    sparkles = np.zeros(len(t))
    for k in range(120):
        u = rng.random() ** .45
        i = int(SR * u * .55)
        ping = np.sin(2 * np.pi * rng.uniform(1500, 5200) * tt(.05)) * expdec(tt(.05), .014) * rng.uniform(.06, .16)
        sparkles[i:i + len(ping)] += ping[:len(sparkles) - i]
    body = soft(196, .5, .22, .2, .35) * np.sin(np.pi * np.clip(tt(.5) / .5, 0, 1)) * .55
    pull = sweep_noise(t, 400, 2800, .5) * attack(t, .25) * np.where(t < .5, 1, expdec(t - .5, .06)) * .35
    thump = sweep(tt(.2), 120, 55) * expdec(tt(.2), .055) * .55
    return finish(verb(place(d, [(0, sparkles, 1), (.12, body, 1), (0, pull, 1), (.52, thump, 1)]), .24), .12)


def summon_complete():
    d = .9
    chimes = [(i * .05, bell(f, .8, .4, a=.01) * g, 1) for i, (f, g) in enumerate(((784, .45), (1175, .35), (1568, .28), (2349, .16)))]
    air = band(noise(int(SR * .5)), 3000, 10000) * attack(tt(.5), .1) * expdec(tt(.5), .2) * .08
    return finish(verb(place(d, chimes + [(0, air, 1)]), .28), .3)


# ------------------------------------------------------------------------------------------------ sleep and recovery
def sleep_start():
    d = 1.35
    n1 = soft(523.3, .7, .09, .3, .12) * .7
    n2 = soft(392.0, .9, .1, .4, .12) * .65
    vib = lambda x: x * (1 + .03 * np.sin(2 * np.pi * 4.6 * tt(len(x) / SR)))
    breath = band(noise(int(SR * .8)), 300, 1700) * np.sin(np.pi * np.clip(tt(.8) / .8, 0, 1)) ** 1.6 * .22
    pad = soft(196, 1.1, .3, .6, .1) * .3
    return finish(verb(place(d, [(0, vib(n1), 1), (.32, vib(n2), 1), (.1, breath, 1), (.2, pad, 1)]), .3), .45)


def sleep_pulse():
    d = .95
    ch = [(i * .09, bell(f, .8, .38, a=.04) * g, 1) for i, (f, g) in enumerate(((880, .5), (1109, .4), (1319, .32)))]
    pad = soft(220, .9, .25, .5, .1) * .22
    return finish(verb(place(d, ch + [(0, pad, 1)]), .3), .35)


def sleep_recovered():
    d = 1.4
    base = [(0, bell(523.3, 1.3, .65, a=.01) * .6, 1), (.07, bell(659.3, 1.2, .6, a=.01) * .5, 1),
            (.14, bell(784.0, 1.2, .6, a=.01) * .45, 1), (.22, bell(1046.5, 1.1, .55, a=.01) * .35, 1)]
    bloom = soft(130.8, 1.2, .2, .5, .1) * .4
    air = band(noise(int(SR * .6)), 2500, 9000) * attack(tt(.6), .2) * expdec(tt(.6), .25) * .08
    return finish(verb(place(d, base + [(0, bloom, 1), (.1, air, 1)]), .3), .45)


def wake():
    d = .95
    n1 = bell(392.0, .5, .2, a=.015) * .6
    n2 = bell(523.3, .7, .3, a=.015) * .65
    stretch = sweep_noise(tt(.5), 350, 2200, .55) * attack(tt(.5), .12) * expdec(tt(.5), .18) * .22
    spark = bell(2093, .4, .14, a=.003) * .3
    return finish(verb(place(d, [(0, n1, 1), (.16, n2, 1), (0, stretch, 1), (.3, spark, 1)]), .26), .3)


def selected_elements(names):
    """New-only release/evolution preparation; old recordings are never opened for writing."""
    global rng
    six = ("Metal", "Crystal", "Wood", "Glass", "Hybrid", "Tech")
    keys = {"Land": "terra", "Dragonic": "dragonic", "Mythic": "mythic", **{n: n.lower() for n in six}}
    batch = "metal-crystal-wood-glass-hybrid-tech" if names[0] in six else "land-dragonic-mythic"
    assert all((n in six) == (names[0] in six) for n in names), "Prepare one element batch at a time."
    summary = []
    with open(CATALOG, encoding="utf-8") as handle:
        catalog = json.load(handle)
    for name in names:
        rng = np.random.default_rng(20261122 + list(keys).index(name))
        key = keys[name]
        release = finish(verb(element_cue(name), .16), .10)
        cue = "sfx_prism_element_" + key
        write(cue, release)
        # A separate, slower material bloom for evolution; no native skill is admitted here.
        material = element_cue(name)
        evolution = finish(verb(place(1.0, [(0, material * .65, 1), (.24, material * .38, 1)]), .2), .15, .015)
        directory = os.path.join("Assets", "_Aevareth_Monster_Realm", "Audio", "Skills")
        write(key + "-release", evolution, directory)
        if not any(c["id"] == cue for c in catalog["cues"]):
            catalog["cues"].append({"id": cue, "resource": "Aevareth/Audio/Sfx/" + cue,
                                    "ui": False, "priority": 1, "gain": .55})
        for path, signal in [(os.path.join(OUT, cue + ".wav"), release), (os.path.join(directory, key + "-release.wav"), evolution)]:
            with open(path, "rb") as handle:
                digest = hashlib.sha256(handle.read()).hexdigest()
            summary.append({"path": path.replace("\\", "/"), "sha256": digest, "sampleRate": SR,
                            "channels": 1, "bits": 16, "duration": len(signal) / SR,
                            "peakDbfs": float(20 * np.log10(np.abs(signal).max())),
                            "rmsDbfs": float(20 * np.log10(np.sqrt(np.mean(signal ** 2)))),
                            "source": "tools/audio/prism-summon-sleep.py --elements " + name,
                            "originalSamples": "Synthesized here; no external recordings", "audition": "Not subjectively auditioned"})
    with open(CATALOG, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(catalog, handle, indent=2); handle.write("\n")
    os.makedirs("tools/artwork/" + batch, exist_ok=True)
    with open("tools/artwork/" + batch + "/audio-provenance.json", "w", encoding="utf-8") as handle:
        json.dump(summary, handle, indent=2); handle.write("\n")
    print("Prepared only selected new-element prism and evolution cues: " + ", ".join(names))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--elements", nargs="+", choices=("Land", "Dragonic", "Mythic", "Metal", "Crystal", "Wood", "Glass", "Hybrid", "Tech"), help="Write only these new-element release/evolution cues.")
    args = parser.parse_args()
    if args.elements:
        selected_elements(args.elements)
        return
    cues = {}
    cues["sfx_prism_throw"] = (prism_throw(), 1)
    cues["sfx_prism_open"] = (prism_open(), 1)
    cues["sfx_prism_absorb"] = (prism_absorb(), 1)
    cues["sfx_prism_close"] = (prism_close(), 1)
    cues["sfx_prism_land"] = (prism_land(), 1)
    for step in (1, 2, 3):
        cues[f"sfx_prism_shake_{step}"] = (prism_shake(step), 1)
    cues["sfx_capture_success"] = (capture_success(), 2)
    cues["sfx_capture_failure"] = (capture_failure(), 2)
    for element in ("Grass", "Water", "Fire", "Air", "Electric", "Ice", "Light", "Dark", "Poison", "Psychic"):
        cues[f"sfx_prism_element_{element.lower()}"] = (finish(verb(np.pad(element_cue(element), (0, max(0, int(SR * .6) - len(element_cue(element)))))[:int(SR * .6)], .22), .12), 1)
    cues["sfx_summon_materialize"] = (summon_materialize(), 1)
    cues["sfx_summon_complete"] = (summon_complete(), 1)
    cues["sfx_sleep_start"] = (sleep_start(), 1)
    cues["sfx_sleep_pulse"] = (sleep_pulse(), 0)
    cues["sfx_sleep_recovered"] = (sleep_recovered(), 1)
    cues["sfx_wake"] = (wake(), 1)
    summary = []
    for name, (x, priority) in cues.items():
        seconds = write(name, x)
        rms = 20 * np.log10(np.sqrt((x ** 2).mean()))
        summary.append((name, priority, seconds, 20 * np.log10(np.abs(x).max()), rms))
    for row in summary:
        print("%-28s p%d %.2fs peak %.1f dBFS rms %.1f dBFS" % row)
    # Register in the catalog, preserving every existing cue and its order.
    with open(CATALOG, encoding="utf-8") as handle:
        catalog = json.load(handle)
    known = {c["id"] for c in catalog["cues"]}
    gains = {"sfx_sleep_start": .55, "sfx_sleep_pulse": .4, "sfx_sleep_recovered": .55, "sfx_wake": .5}
    for name, priority, seconds, _, _ in summary:
        if name in known:
            continue
        catalog["cues"].append({"id": name, "resource": "Aevareth/Audio/Sfx/" + name, "ui": False, "priority": priority,
                                "gain": gains.get(name, .8 if "element" not in name else .55)})
    with open(CATALOG, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(catalog, handle, indent=2)
        handle.write("\n")


if __name__ == "__main__":
    main()
