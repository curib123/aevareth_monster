"""Procedural Foley: physically modelled stand-ins for recorded ASMR sources.

No recordings ship with the project and none were licensed for this work, so
each everyday source is approximated with a published physical model and
then treated like a recording (pitch, stretch, filter, layer):

* crumple / leaves / gravel  - Poisson micro-fracture grains with a power-law size
  distribution (paper, leaves, soil and stone debris).
* bubble / bubbles / splash  - Minnaert bubbles with the rising-chirp model of
  van den Doel (2005); a splash adds a broadband slap and droplets.
* glass / metal / wood       - modal synthesis with measured-style inharmonic
  ratios and per-mode damping, struck by a short noise excitation.
* creak / stretch            - stick-slip friction pulses through body resonances
  (bark, vine and rubber tension).
* whip / whoosh / flap       - air movement: noise whose band follows the
  object's speed (Doppler-like), with cloth or feather flutter.
* crackle / fizz             - clustered electrical discharge and acidic fizz.
* thump                      - a pitch-dropping membrane for physical weight.

All functions return a mono float array of `n` samples with the event placed
`at` seconds into it.
"""
import math

import numpy as np
from scipy.signal import fftconvolve, lfilter

from . import dsp
from .dsp import SR, TAU


def _events(n, rate, seed, at=0.0, until=None, jitter=None):
    """Event times (s) of a Poisson process whose rate (events/s) may be an array over the signal."""
    g = dsp.rng(seed)
    r = np.broadcast_to(np.asarray(rate, dtype=float), (n,))
    end = n if until is None else min(n, dsp.samples(until))
    start = dsp.samples(at) if at > 0 else 0
    # Thinning: expected count per sample.
    p = np.clip(r[start:end] / SR, 0, 1)
    hits = np.nonzero(g.uniform(size=len(p)) < p)[0] + start
    return hits / SR


def _grain_bus(n, times, amps, kernel):
    impulses = np.zeros(n)
    idx = np.clip((np.asarray(times) * SR).astype(int), 0, n - 1)
    np.add.at(impulses, idx, amps)
    return fftconvolve(impulses, kernel)[:n]


def crumple(n, rate, seed, lo=900.0, hi=9000.0, bands=6, grain=0.0025, alpha=1.6, at=0.0, until=None):
    """Paper/leaf crumpling: micro-fractures spread over log-spaced bands.

    `rate` (events/s) may be an envelope array; `alpha` is the Pareto exponent of
    fracture energies (lower = more occasional loud crackles).
    """
    g = dsp.rng(seed + 1)
    out = np.zeros(n)
    edges = np.geomspace(lo, hi, bands + 1)
    for b in range(bands):
        times = _events(n, np.asarray(rate) / bands, seed + 17 * b, at, until)
        if len(times) == 0:
            continue
        amps = (g.pareto(alpha, len(times)) + 1) ** -0.5 * g.choice([-1, 1], len(times))
        k = dsp.samples(grain * (1.6 - b / bands))
        kernel = g.standard_normal(k) * np.exp(-np.arange(k) / (k / 4))
        bus = _grain_bus(n, times, amps, kernel)
        centre = math.sqrt(edges[b] * edges[b + 1])
        out += dsp.biquad(bus, 'bp', centre, 1.4) * (centre / 2000) ** 0.15
    return out / (np.max(np.abs(out)) + 1e-12)


def leaves(n, rate, seed, at=0.0, until=None, bright=1.0):
    """Leaf rustle: a crumple with softer, longer grains and a breathy swish under it."""
    body = crumple(n, rate, seed, lo=1300 * bright, hi=10000 * min(1.2, bright), bands=5, grain=0.004, alpha=2.2,
                   at=at, until=until)
    swish = dsp.bp(dsp.noise(n, seed + 5), 3200 * bright, 0.7)
    density = np.broadcast_to(np.asarray(rate, dtype=float), (n,))
    swish *= np.clip(density / (np.max(density) + 1e-9), 0, 1) ** 0.7
    return 0.8 * body + 0.18 * swish / (np.max(np.abs(swish)) + 1e-12)


def gravel(n, rate, seed, at=0.0, until=None):
    """Soil and small stones: low-band fractures with a short knock in each grain."""
    return crumple(n, rate, seed, lo=180.0, hi=2600.0, bands=5, grain=0.006, alpha=1.3, at=at, until=until)


def bubble(n, at, radius_mm, gain=1.0, rise=0.1, out=None):
    """A single Minnaert bubble (van den Doel): a damped sine whose pitch rises as it reaches the surface.

    Adds into `out` when given (fast for dense fields), otherwise returns a new signal.
    """
    f0 = 3260.0 / max(radius_mm, 0.15)
    damping = 0.043 * f0 + 0.0014 * f0 ** 1.5
    life = min(5.0 / damping, 0.25)
    m = dsp.samples(life)
    t = np.arange(m) / SR
    freq = f0 * (1 + rise * damping * t)
    x = np.sin(TAU * np.cumsum(freq) / SR) * np.exp(-damping * t)
    x *= np.clip(t / 0.0004, 0, 1)
    if out is None:
        out = np.zeros(n)
    return dsp.place(out, x * gain, at)


def bubbles(n, rate, seed, r_min=0.6, r_max=4.0, at=0.0, until=None, rise=0.1):
    """A bubbling field (boiling, gurgling, pouring) with log-uniform bubble radii."""
    g = dsp.rng(seed)
    out = np.zeros(n)
    for when in _events(n, rate, seed + 3, at, until):
        r = math.exp(g.uniform(math.log(r_min), math.log(r_max)))
        bubble(n, when, r, gain=(r / r_max) ** 0.35 * g.uniform(0.4, 1.0), rise=rise, out=out)
    return out


def splash(n, at, seed, size=1.0, droplets=10, spread=0.35):
    """Water hitting a body: broadband slap, a cluster of large bubbles and scattered droplets."""
    g = dsp.rng(seed)
    out = np.zeros(n)
    slap_len = dsp.samples(0.09 * size + 0.04)
    slap = dsp.noise(slap_len, seed + 1)
    slap = dsp.lp(dsp.hp(slap, 250), 6500 / max(size, 0.6))
    slap *= dsp.ad(slap_len, 0.0012, 0.022 * size + 0.01)
    dsp.place(out, slap, at)
    for k in range(int(6 * size) + 3):
        when = at + abs(g.normal(0.012, 0.02 * size))
        bubble(n, when, g.uniform(2.0, 6.0) * size, gain=g.uniform(0.25, 0.6), out=out)
    for k in range(droplets):
        when = at + 0.04 + g.exponential(spread * 0.5)
        bubble(n, when, g.uniform(0.5, 1.6), gain=g.uniform(0.08, 0.3), rise=0.25, out=out)
    return out


def drip(n, at, radius_mm=1.0, gain=1.0, out=None):
    return bubble(n, at, radius_mm, gain, rise=0.35, out=out)


GLASS = ((1.0, 1.0, 1.0), (2.32, 0.5, 0.55), (4.25, 0.3, 0.32), (6.63, 0.18, 0.2), (9.38, 0.09, 0.12))
METAL = ((1.0, 1.0, 1.0), (1.58, 0.6, 0.8), (2.41, 0.42, 0.62), (3.12, 0.3, 0.5), (4.65, 0.2, 0.36), (5.33, 0.14, 0.3))
WOOD = ((1.0, 1.0, 1.0), (2.76, 0.42, 0.38), (5.40, 0.2, 0.18), (8.93, 0.1, 0.1))
SEED = ((1.0, 1.0, 1.0), (2.01, 0.25, 0.55), (3.9, 0.3, 0.25), (6.1, 0.12, 0.12))


def modal(n, at, f0, table, decay, seed, strike=0.6, gain=1.0, brightness=1.0):
    """Strike a modal object. `decay` is the fundamental's time constant; upper modes follow `table`."""
    freqs = [f0 * r for r, _, _ in table]
    gains = [g * brightness ** i for i, (_, g, _) in enumerate(table)]
    decays = [decay * d for _, _, d in table]
    ring = dsp.partials(freqs, gains, decays, n, at=at, seed=seed)
    click_len = dsp.samples(0.0025)
    click = dsp.noise(click_len, seed + 9) * np.exp(-np.arange(click_len) / (click_len / 5))
    click = dsp.hp(click, min(f0 * 1.5, 9000))
    out = ring
    dsp.place(out, click * strike, at)
    return out * gain


def glass(n, at, f0, seed, decay=0.35, gain=1.0):
    return modal(n, at, f0, GLASS, decay, seed, strike=0.35, gain=gain)


def metal(n, at, f0, seed, decay=0.4, gain=1.0):
    return modal(n, at, f0, METAL, decay, seed, strike=0.5, gain=gain)


def wood(n, at, f0, seed, decay=0.05, gain=1.0, strike=0.9):
    return modal(n, at, f0, WOOD, decay, seed, strike=strike, gain=gain)


def seed_tap(n, at, f0, seed, gain=1.0):
    return modal(n, at, f0, SEED, 0.03, seed, strike=0.7, gain=gain)


def wood_snap(n, at, seed, f0=520.0, size=1.0):
    """A twig/branch snap: sharp fibre crack, a wooden knock and a few splinter ticks."""
    g = dsp.rng(seed)
    out = wood(n, at, f0, seed, decay=0.03 * size, gain=0.7)
    crack_len = dsp.samples(0.012 * size)
    crack = dsp.hp(dsp.noise(crack_len, seed + 2), 1800) * np.exp(-np.arange(crack_len) / (crack_len / 6))
    dsp.place(out, crack * 1.3, at)
    splinters = crumple(n, dsp.swell(n, at, at + 0.004, at + 0.06 * size + 0.02) * 900, seed + 4,
                        lo=1500, hi=8000, bands=4, grain=0.0015)
    return out + 0.35 * splinters


def stone_crack(n, at, seed, size=1.0):
    """Rock cracking: a hard click, a low thud and falling gravel."""
    out = thump(n, at, 95 / max(size, 0.5) ** 0.3, seed, drop=1.8, decay=0.06 * size, gain=0.8)
    click_len = dsp.samples(0.004)
    click = dsp.hp(dsp.noise(click_len, seed + 1), 2500) * np.exp(-np.arange(click_len) / (click_len / 4))
    dsp.place(out, click, at)
    debris = gravel(n, dsp.swell(n, at + 0.005, at + 0.03, at + 0.25 * size + 0.05) * 700, seed + 2)
    return out + 0.5 * debris


def creak(n, rate, seed, formants=(380, 920, 2100), q=7.0, roughness=0.25, gain_env=None):
    """Stick-slip friction: a jittered pulse train at `rate` Hz (array) exciting body resonances."""
    g = dsp.rng(seed)
    r = np.broadcast_to(np.asarray(rate, dtype=float), (n,))
    phase = np.cumsum(r * (1 + roughness * dsp.one_pole_lp(g.standard_normal(n), 30) * 3)) / SR
    pulses = np.diff(np.floor(phase), prepend=0.0)
    pulses *= g.uniform(0.5, 1.0, n)
    body = np.zeros(n)
    for k, f in enumerate(formants):
        body += dsp.biquad(pulses, 'bp', f, q) * (0.8 ** k)
    if gain_env is not None:
        body *= gain_env
    return body / (np.max(np.abs(body)) + 1e-12)


def whoosh(n, start, peak, end, seed, f_lo=300.0, f_hi=2400.0, q=1.1, flutter=0.0, flutter_rate=32.0, color='pink'):
    """Air moving past: noise whose pass band and level follow the object's speed (peaking at `peak`)."""
    speed = dsp.swell(n, start, peak, end, power=2.2)
    centre = f_lo * (f_hi / f_lo) ** speed
    src = dsp.noise(n, seed, color)
    out = dsp.svf(src, centre, q, 'bp_norm') * speed
    if flutter:
        lfo = 0.5 + 0.5 * np.sin(TAU * dsp.phase_of(flutter_rate * (0.7 + 0.6 * speed), n))
        out *= 1 - flutter * lfo
    return out / (np.max(np.abs(out)) + 1e-12)


def flap(n, at, seed, size=1.0):
    """One wing beat: a down-stroke push of air and the rustle of feathers."""
    push = whoosh(n, at, at + 0.035 * size, at + 0.11 * size, seed, f_lo=220, f_hi=1500, q=0.8)
    rustle = crumple(n, dsp.swell(n, at + 0.01, at + 0.05 * size, at + 0.13 * size) * 2600, seed + 1,
                     lo=2200, hi=9500, bands=4, grain=0.0018, alpha=2.4)
    return 0.75 * push + 0.3 * rustle


def crackle(n, rate, seed, lo=1800.0, hi=9000.0, cluster=4.0, ring_q=12.0):
    """Electrical discharge: clustered spikes, each ringing a small random resonance."""
    g = dsp.rng(seed)
    base = _events(n, np.asarray(rate) / max(cluster, 1), seed + 1)
    times = []
    for b in base:
        for k in range(1 + g.poisson(cluster - 1)):
            times.append(b + g.exponential(0.0025) * k)
    out = np.zeros(n)
    if not times:
        return out
    amps = g.uniform(0.3, 1.0, len(times)) * g.choice([-1, 1], len(times))
    spikes = np.zeros(n)
    idx = np.clip((np.array(times) * SR).astype(int), 0, n - 1)
    np.add.at(spikes, idx, amps)
    for k, centre in enumerate(np.geomspace(lo, hi, 4)):
        out += dsp.biquad(spikes, 'bp', centre, ring_q) * (1 + 0.3 * k)
    out += 0.45 * dsp.hp(spikes, 3000)
    return out / (np.max(np.abs(out)) + 1e-12)


def fizz(n, rate, seed, lo=3000.0, hi=12000.0):
    """Very fine, dense crackle (acidic fizz, embers, static)."""
    return crumple(n, rate, seed, lo=lo, hi=hi, bands=4, grain=0.0008, alpha=2.8)


def thump(n, at, f0, seed, drop=2.2, decay=0.12, gain=1.0, harmonics=0.35, click=0.25):
    """A pitch-dropping membrane (body weight). Harmonics let it read on small speakers."""
    m = dsp.samples(min(decay * 7, 1.2))
    t = np.arange(m) / SR
    freq = f0 * (1 + (drop - 1) * np.exp(-t / 0.018))
    ph = np.cumsum(freq) / SR
    env = np.exp(-t / decay) * np.clip(t / 0.0008, 0, 1)
    body = np.sin(TAU * ph) + harmonics * np.sin(TAU * 2 * ph + 0.4) + harmonics * 0.5 * np.sin(TAU * 3 * ph + 1.1)
    x = body * env
    c_len = dsp.samples(0.003)
    c = dsp.noise(c_len, seed) * np.exp(-np.arange(c_len) / (c_len / 4))
    x[:c_len] += click * dsp.lp(c, 4000)
    out = np.zeros(n)
    return dsp.place(out, x * gain, at)


def knock(n, at, seed, f=900.0, decay=0.02, gain=1.0):
    """A dull mid knock (a fist, a hoof, a padded strike)."""
    m = dsp.samples(decay * 8)
    x = dsp.bp(dsp.noise(m, seed), f, 1.6) * np.exp(-np.arange(m) / (decay * SR))
    out = np.zeros(n)
    return dsp.place(out, x / (np.max(np.abs(x)) + 1e-12) * gain, at)
