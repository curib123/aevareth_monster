"""Elemental sound palettes shared by skills of one element.

Each palette turns the Foley models and synthesis into that element's vocabulary.
Skills call them with their own pitches, sizes and seeds, so two skills of an
element share a character without sharing a sound.
"""
import math

import numpy as np

from . import dsp, foley
from .dsp import SR, TAU


def norm(x):
    return x / (np.max(np.abs(x)) + 1e-12)


def mix(*parts):
    """Sum signals of different lengths (each starting at 0), padding to the longest."""
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


# ---------------------------------------------------------------------------
# Shared anime-magic layers
# ---------------------------------------------------------------------------

def shimmer(n, at, seed, base=1800.0, count=7, spread=1.9, decay=0.18, rise=0.0, shift=0.0, ir=None):
    """Glassy sparkle: a scatter of struck glass partials, optionally smeared by reverb then a frequency shifter."""
    g = dsp.rng(seed)
    out = np.zeros(n)
    for k in range(count):
        when = at + k * 0.012 + g.exponential(0.02)
        f = base * spread ** g.uniform(0, 1) * (1 + rise * k / max(count - 1, 1))
        out += foley.glass(n, when, f, seed + k, decay=decay * g.uniform(0.6, 1.2), gain=g.uniform(0.4, 1.0))
    if ir is not None:
        wet = dsp.shimmer_space(out, ir, shift if np.ndim(shift) else np.full(n, shift))
        out = out + 0.55 * wet
    return norm(out)


def riser(n, start, end, seed, f_from, f_to, q=2.5, color='pink', power=1.8):
    """A filtered-noise swell sweeping its band towards the event."""
    env = dsp.swell(n, start, end, end + 0.012, power=power)
    centre = dsp.ramp(n, [(start, f_from), (end, f_to)], 'exp')
    return norm(dsp.svf(dsp.noise(n, seed, color), centre, q, 'bp_norm') * env)


def suck(n, end, length, seed, ir, lo=300.0, hi=5000.0):
    """Reverse reverb: a burst's tail played backwards so it inhales into `end`."""
    m = dsp.samples(length)
    burst = dsp.noise(m, seed) * dsp.ad(m, 0.001, 0.03)
    burst = dsp.biquad(dsp.biquad(burst, 'hp', lo, 0.7), 'lp', hi, 0.7)
    wet = dsp.convolve(np.concatenate([burst, np.zeros(m)]), ir)[:m]
    rev = dsp.reverse(wet) * np.linspace(0, 1, m) ** 1.5
    out = np.zeros(n)
    return dsp.place(out, norm(rev), end - length)


def pluck(n, at, f, seed, decay=0.35, bright=0.6, partial_count=8, pick=0.35):
    """A plucked string or harp: harmonic partials whose upper modes die first, with the finger's pick noise."""
    freqs = [f * k * (1 + 0.0006 * k * k) for k in range(1, partial_count + 1)]
    gains = [bright ** (k - 1) / k ** 0.3 for k in range(1, partial_count + 1)]
    decays = [decay / (1 + 0.55 * (k - 1)) for k in range(1, partial_count + 1)]
    out = dsp.partials(freqs, gains, decays, n, at=at, seed=seed)
    if pick:
        m = dsp.samples(0.004)
        click = dsp.hp(dsp.noise(m, seed + 77), min(f * 3, 9000)) * np.exp(-np.arange(m) / (m / 4))
        dsp.place(out, click * pick * np.max(np.abs(out)), at)
    return out


def pad(n, start, end, freqs, seed, attack=0.3, breath=0.25, cutoff=2400.0):
    """A soft breathy chord swell (sine + triangle voices and a band of air)."""
    env = dsp.swell(n, start, start + max(attack, 1e-3), end, power=1.5)
    g = dsp.rng(seed)
    voices = np.zeros(n)
    for f in freqs:
        detune = 1 + g.uniform(-0.003, 0.003)
        voices += dsp.sine(f * detune, n) + 0.3 * dsp.triangle(f * 1.001 / detune, n)
    air = dsp.bp(dsp.noise(n, seed, 'pink'), cutoff, 0.7) * breath * len(freqs)
    return norm(dsp.lp(voices + air, cutoff * 1.6) * env)


def caw(n, at, seed, f0=620.0, length=0.16, f_end=430.0):
    """A stylised raven call: a harsh buzzy source, falling pitch, nasal formants."""
    m = dsp.samples(length)
    f = dsp.ramp(m, [(0, f0), (length * 0.3, f0 * 1.05), (length, f_end)])
    src = dsp.fm(f, 0.5, dsp.ramp(m, [(0, 2.5), (length, 1.2)]), m) + 0.6 * dsp.saw(f, m)
    voice = sum(dsp.bp(src, fc, q) * gain for fc, q, gain in ((1150, 5, 1.0), (2300, 6, 0.6), (3400, 8, 0.25)))
    env = dsp.ad(m, 0.008, length / 2.2) * (1 + 0.25 * np.sin(dsp.TAU * 38 * np.arange(m) / SR))
    out = np.zeros(n)
    return dsp.place(out, norm(voice * env), at)


# ---------------------------------------------------------------------------
# Land / Nature
# ---------------------------------------------------------------------------

def wood_lock(n, at, f0, seed, size=1.0):
    """Interlocking bark or a planted root: a wooden knock with a low body under it."""
    knock = foley.wood(n, at, f0, seed, decay=0.035 * size, gain=0.9)
    body = foley.thump(n, at, f0 * 0.42, seed + 1, drop=1.5, decay=0.06 * size, gain=0.55, harmonics=0.5)
    return knock + body


def vine_whip(n, start, peak, end, seed, f_lo=380.0, f_hi=2600.0):
    """A vine lashing through the air: a whoosh whose band follows speed, a fibrous flutter and a crack."""
    air = foley.whoosh(n, start, peak, end, seed, f_lo=f_lo, f_hi=f_hi, q=1.3, flutter=0.35, flutter_rate=45)
    fibre = foley.leaves(n, dsp.swell(n, start, peak, end) * 1800, seed + 3)
    return 0.8 * air + 0.25 * fibre


def deep_resonance(n, at, f0, seed, decay=0.35):
    """A hollow-log resonance: the natural low ring that gives Land weight."""
    ring = dsp.partials([f0, f0 * 2.03, f0 * 3.1, f0 * 4.6], [1, 0.45, 0.22, 0.1],
                        [decay, decay * 0.6, decay * 0.35, decay * 0.2], n, at=at, seed=seed)
    return ring


# ---------------------------------------------------------------------------
# Electric
# ---------------------------------------------------------------------------

def zap(n, at, seed, f_from=5200.0, f_to=700.0, length=0.05, index=3.0):
    """A downward FM chirp: the 'tsew' of an electric snap."""
    m = dsp.samples(length)
    f = dsp.ramp(m, [(0, f_from), (length, f_to)], 'exp')
    x = dsp.fm(f, 1.41, dsp.ramp(m, [(0, index), (length, index * 0.2)]), m) * dsp.ad(m, 0.0006, length / 4)
    out = np.zeros(n)
    return dsp.place(out, x, at)


def snap(n, at, seed, size=1.0):
    """The electric contact crack: a broadband spike, a ring-modulated burst and a zap."""
    m = dsp.samples(0.03 * size + 0.01)
    burst = dsp.noise(m, seed) * dsp.ad(m, 0.0003, 0.006 * size)
    burst = dsp.ring_mod(dsp.hp(burst, 900), 2300, 0.7)
    out = np.zeros(n)
    dsp.place(out, norm(burst), at)
    out += 0.6 * zap(n, at, seed + 1, 6200, 900, 0.045 * size)
    out += 0.5 * foley.crackle(n, dsp.swell(n, at, at + 0.004, at + 0.08 * size) * 2200, seed + 2)
    return out


def hum(n, f0, seed, jitter=0.012, buzz=0.5):
    """A capacitor hum: a band-limited saw with slight pitch jitter, band-passed to read on phones."""
    g = dsp.rng(seed)
    wobble = 1 + jitter * dsp.one_pole_lp(g.standard_normal(n), 6) * 6
    f = np.broadcast_to(np.asarray(f0, dtype=float), (n,)) * wobble
    x = dsp.saw(f, n) * buzz + dsp.sine(f * 2, n) * (1 - buzz)
    return dsp.bp(x, 900, 0.6)


def discharge(n, at, length, seed, density=2600.0, lo=1600.0, hi=9500.0):
    """Branching discharge: a dense crackle that thins out over `length`."""
    env = dsp.swell(n, at, at + 0.006, at + length, power=1.0) ** 1.6
    return foley.crackle(n, env * density, seed, lo=lo, hi=hi)


def thunder(n, at, seed, size=1.0, ir=None):
    """A thunder body: a crack followed by a rolling low rumble with a few aftershocks."""
    g = dsp.rng(seed)
    rumble = dsp.lp(dsp.noise(n, seed, 'brown'), 420)
    env = np.zeros(n)
    for k in range(4):
        start = at + (0 if k == 0 else 0.05 * k + g.uniform(0, 0.05))
        env = np.maximum(env, dsp.ad(n, 0.004 if k == 0 else 0.02, 0.07 * size * (1 - 0.15 * k), at=start) * (1 - 0.25 * k))
    body = rumble * env
    body = dsp.saturate(norm(body), 1.6)
    if ir is not None:
        body += 0.35 * dsp.convolve(body, ir)
    return norm(body)


# ---------------------------------------------------------------------------
# Air
# ---------------------------------------------------------------------------

def gust(n, start, peak, end, seed, f_lo=250.0, f_hi=3800.0, q=0.9):
    return foley.whoosh(n, start, peak, end, seed, f_lo=f_lo, f_hi=f_hi, q=q, color='pink')


def blade(n, at, seed, f_from=7000.0, f_to=2400.0, length=0.12):
    """A wind blade: a narrow whistling cut sweeping down quickly, with a tonal edge."""
    m = dsp.samples(length)
    env = dsp.ad(m, 0.004, length / 3.5)
    centre = dsp.ramp(m, [(0, f_from), (length, f_to)], 'exp')
    edge = dsp.svf(dsp.noise(m, seed), centre, 9.0, 'bp_norm')
    tone = dsp.sine(centre * 0.995, m) * 0.25
    out = np.zeros(n)
    return dsp.place(out, norm((edge + tone) * env), at)


def tornado(n, start, end, seed, f_lo=350.0, f_hi=1700.0, spin=6.0):
    """A spinning funnel: two counter-moving noise bands with a cyclic roar."""
    t = dsp.times(n)
    span = max(end - start, 1e-3)
    prog = np.clip((t - start) / span, 0, 1)
    env = dsp.swell(n, start, start + span * 0.25, end, power=1.2)
    lfo = np.sin(TAU * dsp.phase_of(spin * (0.8 + 0.6 * prog), n))
    c1 = f_lo * (f_hi / f_lo) ** (0.35 + 0.35 * prog + 0.18 * lfo)
    c2 = f_lo * 1.7 * (f_hi / f_lo) ** (0.25 + 0.3 * prog - 0.15 * lfo)
    a = dsp.svf(dsp.noise(n, seed, 'pink'), c1, 1.6, 'bp_norm')
    b = dsp.svf(dsp.noise(n, seed + 1, 'pink'), c2, 2.2, 'bp_norm')
    roar = dsp.lp(dsp.noise(n, seed + 2, 'brown'), 260) * 0.6
    return norm((a + 0.7 * b + roar) * env)


def pressure_burst(n, at, seed, f0=70.0, size=1.0):
    """A sonic pressure wave: an N-wave thump, an air crack and a bright edge."""
    m = dsp.samples(0.06 * size + 0.02)
    t = np.arange(m) / SR
    period = 0.012 * size + 0.006
    nwave = np.where(t < period, 1 - 2 * t / period, 0.0) * np.exp(-t / (period * 2.5))
    nwave = dsp.lp(nwave, 1400)
    out = np.zeros(n)
    dsp.place(out, norm(nwave), at)
    out += 0.7 * foley.thump(n, at, f0, seed, drop=2.6, decay=0.08 * size, harmonics=0.55)
    crack = dsp.hp(dsp.noise(dsp.samples(0.02), seed + 1), 1500) * dsp.ad(dsp.samples(0.02), 0.0003, 0.004)
    dsp.place(out, crack * 0.9, at)
    return out


# ---------------------------------------------------------------------------
# Water
# ---------------------------------------------------------------------------

def flow(n, start, end, seed, f_lo=500.0, f_hi=2400.0, rate=3.0):
    """Moving water: noise through slowly wandering resonant bands (a stream, a swirl)."""
    g = dsp.rng(seed)
    out = np.zeros(n)
    env = dsp.swell(n, start, start + (end - start) * 0.4, end, power=1.2)
    for k in range(3):
        wander = dsp.one_pole_lp(g.standard_normal(n), rate * (1 + 0.4 * k)) * 40
        centre = np.clip(f_lo * (f_hi / f_lo) ** (0.5 + 0.5 * np.tanh(wander)), 120, 9000)
        out += dsp.svf(dsp.noise(n, seed + k), centre, 4.5, 'bp_norm') / (k + 1)
    return norm(out * env)


def jet(n, at, length, seed, f_from=3800.0, f_to=6800.0):
    """A pressurised jet: a hiss burst with a narrow rising whistle."""
    m = dsp.samples(length)
    env = dsp.ad(m, 0.002, length / 3)
    hiss = dsp.hp(dsp.noise(m, seed), 2200) * env
    centre = dsp.ramp(m, [(0, f_from), (length, f_to)], 'exp')
    whistle = dsp.svf(dsp.noise(m, seed + 1), centre, 18.0, 'bp_norm') * env
    out = np.zeros(n)
    return dsp.place(out, norm(0.65 * norm(hiss) + norm(whistle)), at)


# ---------------------------------------------------------------------------
# Dark
# ---------------------------------------------------------------------------

def growl(n, start, end, seed, f0=62.0, formants=(420, 880, 1700), roughness=0.08):
    """A beast's growl: a jittery low saw through vocal-tract formants."""
    g = dsp.rng(seed)
    jitter = 1 + roughness * dsp.one_pole_lp(g.standard_normal(n), 18) * 8
    pulse = dsp.saw(f0 * jitter, n)
    flutter = 1 + 0.35 * np.sin(TAU * dsp.phase_of(23 * jitter, n))
    out = np.zeros(n)
    for k, f in enumerate(formants):
        out += dsp.bp(pulse * flutter, f, 5.0) * (0.75 ** k)
    env = dsp.swell(n, start, start + (end - start) * 0.6, end, power=1.4)
    return norm(out * env)


def hollow(n, start, end, seed, f0=110.0, notch_from=500.0, notch_to=2400.0):
    """Hollow, ominous energy: a low drone through a moving notch, slowly beating against itself."""
    drone = dsp.sine(f0, n) + 0.6 * dsp.sine(f0 * 1.498, n) + 0.35 * dsp.triangle(f0 * 0.5, n)
    air = dsp.lp(dsp.noise(n, seed, 'pink'), 1800) * 0.5
    x = drone * 0.6 + air
    x = dsp.svf(x, dsp.ramp(n, [(start, notch_from), (end, notch_to)], 'exp'), 1.2, 'notch')
    x = dsp.tremolo(x, dsp.ramp(n, [(start, 3.0), (end, 7.0)]), 0.35)
    return norm(x * dsp.swell(n, start, start + (end - start) * 0.7, end, power=1.3))


def claw(n, at, seed, f_from=3600.0, f_to=900.0, length=0.11, grit=0.6):
    """A claw rend: a fast tearing scrape (metal-like friction) with a cloth-rip edge."""
    m = dsp.samples(length)
    centre = dsp.ramp(m, [(0, f_from), (length, f_to)], 'exp')
    rip = dsp.svf(dsp.noise(m, seed), centre, 3.0, 'bp_norm') * dsp.ad(m, 0.002, length / 3)
    scrape = foley.creak(m, dsp.ramp(m, [(0, 900), (length, 300)]), seed + 1, formants=(1300, 2900, 5200), q=9,
                         roughness=0.5) * dsp.ad(m, 0.001, length / 4)
    out = np.zeros(n)
    return dsp.place(out, norm(rip + grit * scrape), at)


# ---------------------------------------------------------------------------
# Psychic
# ---------------------------------------------------------------------------

def psi_pulse(n, at, seed, f0=420.0, ring=170.0, length=0.16, shift=-260.0):
    """A telekinetic pulse: a ring-modulated tone whose spectrum glides by frequency shifting."""
    m = dsp.samples(length)
    tone = dsp.sine(f0, m) + 0.5 * dsp.sine(f0 * 1.5, m)
    tone = dsp.ring_mod(tone, ring, 0.85) * dsp.ad(m, 0.002, length / 3.2)
    tone = dsp.freq_shift(tone, dsp.ramp(m, [(0, 0), (length, shift)]))
    out = np.zeros(n)
    return dsp.place(out, norm(tone), at)


def warp(n, start, end, seed, f_from=220.0, f_to=1400.0, ring=90.0, shift_to=180.0):
    """A surreal tonal sweep through a ring modulator and an evolving frequency shift."""
    f = dsp.ramp(n, [(start, f_from), (end, f_to)], 'exp')
    x = dsp.triangle(f, n) * 0.7 + dsp.sine(f * 2.01, n) * 0.3
    x = dsp.ring_mod(x, ring, 0.6)
    x = dsp.freq_shift(x, dsp.ramp(n, [(start, 0.0), (end, shift_to)]))
    return norm(x * dsp.swell(n, start, start + (end - start) * 0.75, end, power=1.6))
