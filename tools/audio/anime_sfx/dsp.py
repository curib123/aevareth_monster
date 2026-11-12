"""Signal-processing building blocks for the skill score (48 kHz, float64, mono).

Everything is deterministic: random sources take an explicit seed. Signals are
plain numpy arrays; time-varying parameters may be scalars or arrays of the
signal's length (use `ramp` to draw automation).
"""
import math

import numpy as np
from scipy.signal import fftconvolve, hilbert, lfilter, resample_poly

SR = 48000
TAU = 2 * math.pi


# ---------------------------------------------------------------------------
# Time, automation and placement
# ---------------------------------------------------------------------------

def samples(seconds):
    return max(1, int(round(seconds * SR)))


def times(n):
    return np.arange(n) / SR


def ramp(n, points, curve=None):
    """Automation from [(seconds, value), ...]. `curve` 'exp' interpolates geometrically.

    Values before the first and after the last point are held.
    """
    t = times(n)
    xs = np.array([p[0] for p in points], dtype=float)
    ys = np.array([p[1] for p in points], dtype=float)
    if curve == 'exp':
        if np.any(ys <= 0):
            raise ValueError('Exponential automation needs positive values.')
        return np.exp(np.interp(t, xs, np.log(ys)))
    if curve == 'smooth':
        # Monotone piecewise smoothstep between points.
        out = np.interp(t, xs, ys)
        idx = np.clip(np.searchsorted(xs, t, side='right') - 1, 0, len(xs) - 2)
        span = np.maximum(xs[idx + 1] - xs[idx], 1e-9)
        s = np.clip((t - xs[idx]) / span, 0, 1)
        s = s * s * (3 - 2 * s)
        out = ys[idx] + (ys[idx + 1] - ys[idx]) * s
        out[t < xs[0]] = ys[0]
        out[t >= xs[-1]] = ys[-1]
        return out
    return np.interp(t, xs, ys)


def expdecay(n, tau, delay=0.0):
    """exp(-(t-delay)/tau) after `delay`, 1 before (an envelope's decay segment)."""
    t = times(n) - delay
    return np.where(t < 0, 1.0, np.exp(-np.maximum(t, 0) / max(tau, 1e-6)))


def ad(n, attack, decay, curve=2.0, at=0.0):
    """Attack-decay envelope: rise over `attack` s from `at`, then exponential decay with time constant `decay`."""
    t = times(n) - at
    rise = np.clip(t / max(attack, 1e-6), 0, 1) ** curve
    fall = np.exp(-np.maximum(t - attack, 0) / max(decay, 1e-6))
    out = rise * np.where(t > attack, fall, 1.0)
    out[t < 0] = 0
    return out


def swell(n, start, peak, end, power=2.0):
    """Rise from 0 at `start` to 1 at `peak` (power curve), then fall to 0 at `end` (smooth)."""
    t = times(n)
    up = np.clip((t - start) / max(peak - start, 1e-6), 0, 1) ** power
    down = np.clip((end - t) / max(end - peak, 1e-6), 0, 1)
    down = down * down * (3 - 2 * down)
    out = np.where(t < peak, up, down)
    out[(t < start) | (t > end)] = 0
    return out


def place(dest, src, at, gain=1.0):
    """Add `src` into `dest` starting `at` seconds (clipped to `dest`)."""
    start = int(round(at * SR))
    if start >= len(dest) or start + len(src) <= 0:
        return dest
    s0 = max(0, -start)
    d0 = max(0, start)
    count = min(len(src) - s0, len(dest) - d0)
    dest[d0:d0 + count] += gain * src[s0:s0 + count]
    return dest


def fit(x, n):
    out = np.zeros(n)
    count = min(n, len(x))
    out[:count] = x[:count]
    return out


def fade(x, fade_in=0.0015, fade_out=0.02):
    x = x.copy()
    a = min(len(x), samples(fade_in)) if fade_in > 0 else 0
    b = min(len(x), samples(fade_out)) if fade_out > 0 else 0
    if a:
        x[:a] *= np.sin(np.linspace(0, math.pi / 2, a)) ** 2
    if b:
        x[-b:] *= np.cos(np.linspace(0, math.pi / 2, b)) ** 2
    return x


# ---------------------------------------------------------------------------
# Sources
# ---------------------------------------------------------------------------

def rng(seed):
    return np.random.default_rng(seed)


def noise(n, seed, color='white'):
    g = rng(seed)
    white = g.standard_normal(n)
    if color == 'white':
        return white
    if color == 'pink':
        # Paul Kellet's economy pink filter: -3 dB/octave.
        b = [0.049922035, -0.095993537, 0.050612699, -0.004408786]
        a = [1, -2.494956002, 2.017265875, -0.522189400]
        return lfilter(b, a, white) * 4.0
    if color == 'brown':
        out = lfilter([1.0], [1, -0.995], white)
        return out / (np.std(out) + 1e-12)
    raise ValueError(color)


def phase_of(freq, n, phase=0.0):
    """Integrated phase (cycles) of a scalar or per-sample frequency."""
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    return phase + np.cumsum(f) / SR


def sine(freq, n, phase=0.0):
    return np.sin(TAU * phase_of(freq, n, phase))


def triangle(freq, n, phase=0.0):
    p = phase_of(freq, n, phase) % 1.0
    return 4 * np.abs(p - 0.5) - 1


def _blep(p, dt):
    out = np.zeros_like(p)
    m = p < dt
    x = p[m] / dt[m]
    out[m] = x + x - x * x - 1
    m2 = p > 1 - dt
    x = (p[m2] - 1) / dt[m2]
    out[m2] = x * x + x + x + 1
    return out


def saw(freq, n, phase=0.0):
    """Band-limited (polyBLEP) sawtooth."""
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    dt = np.clip(np.abs(f) / SR, 1e-9, 0.5)
    p = phase_of(f, n, phase) % 1.0
    return 2 * p - 1 - _blep(p, dt)


def square(freq, n, phase=0.0, width=0.5):
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    dt = np.clip(np.abs(f) / SR, 1e-9, 0.5)
    p = phase_of(f, n, phase) % 1.0
    out = np.where(p < width, 1.0, -1.0)
    out += _blep(p, dt)
    out -= _blep((p - width) % 1.0, dt)
    return out


def fm(carrier, ratio, index, n, feedback=0.0, phase=0.0):
    """Two-operator FM. `index` (radians) may be an envelope array; `ratio` may vary too."""
    cf = np.broadcast_to(np.asarray(carrier, dtype=float), (n,))
    mf = cf * np.broadcast_to(np.asarray(ratio, dtype=float), (n,))
    mod = np.sin(TAU * phase_of(mf, n))
    if feedback:
        mod = np.sin(TAU * phase_of(mf, n) + feedback * mod)
    return np.sin(TAU * phase_of(cf, n, phase) + np.broadcast_to(np.asarray(index, dtype=float), (n,)) * mod)


def partials(freqs, gains, decays, n, at=0.0, detune=None, seed=0):
    """A modal resonator bank struck at `at`: sum of exponentially decaying sines."""
    t = times(n) - at
    out = np.zeros(n)
    g = rng(seed)
    for k, (f, gain, tau) in enumerate(zip(freqs, gains, decays)):
        if f >= SR / 2 * 0.95:
            continue
        phase = g.uniform(0, 1)
        shift = 0.0 if detune is None else detune[k]
        out += gain * np.sin(TAU * ((f + shift) * t + phase)) * np.exp(-np.maximum(t, 0) / tau)
    out[t < 0] = 0
    return out


# ---------------------------------------------------------------------------
# Filters
# ---------------------------------------------------------------------------

def _rbj(kind, f, q, gain_db=0.0):
    f = min(max(f, 5.0), SR / 2 * 0.98)
    w = TAU * f / SR
    cw, sw = math.cos(w), math.sin(w)
    alpha = sw / (2 * q)
    A = 10 ** (gain_db / 40)
    if kind == 'lp':
        b = [(1 - cw) / 2, 1 - cw, (1 - cw) / 2]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'hp':
        b = [(1 + cw) / 2, -(1 + cw), (1 + cw) / 2]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'bp':
        b = [alpha, 0, -alpha]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'notch':
        b = [1, -2 * cw, 1]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'peak':
        b = [1 + alpha * A, -2 * cw, 1 - alpha * A]; a = [1 + alpha / A, -2 * cw, 1 - alpha / A]
    elif kind in ('lowshelf', 'highshelf'):
        s = 2 * math.sqrt(A) * alpha
        if kind == 'lowshelf':
            b = [A * ((A + 1) - (A - 1) * cw + s), 2 * A * ((A - 1) - (A + 1) * cw), A * ((A + 1) - (A - 1) * cw - s)]
            a = [(A + 1) + (A - 1) * cw + s, -2 * ((A - 1) + (A + 1) * cw), (A + 1) + (A - 1) * cw - s]
        else:
            b = [A * ((A + 1) + (A - 1) * cw + s), -2 * A * ((A - 1) + (A + 1) * cw), A * ((A + 1) + (A - 1) * cw - s)]
            a = [(A + 1) - (A - 1) * cw + s, 2 * ((A - 1) - (A + 1) * cw), (A + 1) - (A - 1) * cw - s]
    else:
        raise ValueError(kind)
    return np.array(b) / a[0], np.array(a) / a[0]


def biquad(x, kind, f, q=0.707, gain_db=0.0):
    if np.ndim(f) > 0:
        # Automated cutoff: use the time-varying state-variable filter instead.
        modes = {'lp': 'lp', 'hp': 'hp', 'bp': 'bp_norm', 'notch': 'notch'}
        if kind not in modes:
            raise ValueError('Automated ' + kind + ' filters are not supported')
        return svf(x, f, q, modes[kind])
    b, a = _rbj(kind, f, q, gain_db)
    return lfilter(b, a, x)


def lp(x, f, q=0.707):
    return biquad(x, 'lp', f, q)


def hp(x, f, q=0.707):
    return biquad(x, 'hp', f, q)


def bp(x, f, q=1.0):
    return biquad(x, 'bp', f, q)


def peak(x, f, gain_db, q=1.0):
    return biquad(x, 'peak', f, q, gain_db)


def shelf(x, f, gain_db, high=True):
    return biquad(x, 'highshelf' if high else 'lowshelf', f, 0.707, gain_db)


def svf(x, cutoff, q=0.707, mode='lp'):
    """Zero-delay-feedback state-variable filter with per-sample cutoff/Q (Simper/Cytomic form).

    `mode`: lp, bp, hp, notch, peak (lp - hp) or 'bp_norm' (unity-gain band pass).
    """
    n = len(x)
    fc = np.broadcast_to(np.asarray(cutoff, dtype=float), (n,))
    qs = np.broadcast_to(np.asarray(q, dtype=float), (n,))
    g = np.tan(math.pi * np.clip(fc, 10.0, SR * 0.49) / SR)
    k = 1.0 / np.maximum(qs, 0.05)
    a1 = 1.0 / (1.0 + g * (g + k))
    a2 = g * a1
    a3 = g * a2
    out = np.empty(n)
    ic1 = ic2 = 0.0
    lo_mode = {'lp': 0, 'bp': 1, 'hp': 2, 'notch': 3, 'peak': 4, 'bp_norm': 5}[mode]
    xs = x.tolist(); A1 = a1.tolist(); A2 = a2.tolist(); A3 = a3.tolist(); K = k.tolist()
    res = [0.0] * n
    for i in range(n):
        v0 = xs[i]
        v3 = v0 - ic2
        v1 = A1[i] * ic1 + A2[i] * v3
        v2 = ic2 + A2[i] * ic1 + A3[i] * v3
        ic1 = 2 * v1 - ic1
        ic2 = 2 * v2 - ic2
        if lo_mode == 0:
            res[i] = v2
        elif lo_mode == 1:
            res[i] = v1
        elif lo_mode == 2:
            res[i] = v0 - K[i] * v1 - v2
        elif lo_mode == 3:
            res[i] = v0 - K[i] * v1
        elif lo_mode == 4:
            res[i] = 2 * v2 - v0 + K[i] * v1
        else:
            res[i] = K[i] * v1
    out[:] = res
    return out


def sweep_band(x, f_from, f_to, q, n=None, curve='exp'):
    n = len(x)
    return svf(x, ramp(n, [(0, f_from), (n / SR, f_to)], curve), q, 'bp_norm')


def dc_block(x, f=18.0):
    return biquad(x, 'hp', f, 0.6)


def one_pole_lp(x, f):
    a = math.exp(-TAU * f / SR)
    return lfilter([1 - a], [1, -a], x)


# ---------------------------------------------------------------------------
# Modulation and spectral movement
# ---------------------------------------------------------------------------

def freq_shift(x, shift_hz):
    """Single-sideband frequency shifter (Bode): every partial moves by `shift_hz` (scalar or array).

    Before a downward shift, content that would cross 0 Hz is removed (it would fold back and beat).
    """
    n = len(x)
    down = -float(np.min(shift_hz))
    if down > 0:
        # 4th-order Butterworth high-pass (two biquads): content that would fold is >30 dB down.
        x = biquad(biquad(x, 'hp', 1.4 * down, 0.5412), 'hp', 1.4 * down, 1.3066)
    pad = 1 << int(math.ceil(math.log2(n + 2048)))
    analytic = hilbert(np.concatenate([x, np.zeros(pad - n)]))[:n]
    shift = np.broadcast_to(np.asarray(shift_hz, dtype=float), (n,))
    rot = np.exp(1j * TAU * np.cumsum(shift) / SR)
    return np.real(analytic * rot)


def ring_mod(x, freq, depth=1.0, n=None):
    """Ring modulation blended with the dry signal; `depth` 1 is full ring modulation."""
    carrier = sine(freq, len(x))
    d = np.broadcast_to(np.asarray(depth, dtype=float), (len(x),))
    return x * ((1 - d) + d * carrier)


def tremolo(x, rate, depth, shape='sine', phase=0.0):
    p = phase_of(rate, len(x), phase)
    lfo = 0.5 + 0.5 * np.sin(TAU * p) if shape == 'sine' else (p % 1.0)
    d = np.broadcast_to(np.asarray(depth, dtype=float), (len(x),))
    return x * (1 - d * lfo)


def pitch(x, factor):
    """Resample to raise (factor > 1) or lower the pitch; length changes by 1/factor."""
    if abs(factor - 1) < 1e-6:
        return x.copy()
    frac = _ratio(factor)
    return resample_poly(x, frac[1], frac[0])


def _ratio(value, limit=480):
    from fractions import Fraction
    f = Fraction(value).limit_denominator(limit)
    return f.numerator, f.denominator


def reverse(x):
    return x[::-1].copy()


# ---------------------------------------------------------------------------
# Space
# ---------------------------------------------------------------------------

def reverb_ir(seconds, rt60, seed, low_rt=None, high_rt=None, predelay=0.006,
              early=((0.011, 0.5), (0.017, 0.38), (0.026, 0.3), (0.039, 0.2)), density_ms=1.5,
              brightness=7000.0):
    """A synthetic room: sparse early reflections then a frequency-dependent exponential tail.

    `rt60` sets the mid band; `low_rt`/`high_rt` let lows and highs decay at their own rate.
    """
    n = samples(seconds)
    g = rng(seed)
    t = times(n)
    tail = g.standard_normal(n)
    # Sparse-to-dense onset: an exponential density ramp avoids a smeared attack.
    density = np.clip(t / max(density_ms / 1000 * 30, 1e-4), 0.08, 1.0)
    tail *= density
    bands = [(None, 400, low_rt or rt60 * 1.1), (400, 3500, rt60), (3500, None, high_rt or rt60 * 0.55)]
    out = np.zeros(n)
    for lo, hi, rt in bands:
        b = tail
        if lo:
            b = biquad(b, 'hp', lo, 0.6)
        if hi:
            b = biquad(b, 'lp', hi, 0.6)
        out += b * np.exp(-6.9078 * t / max(rt, 0.02))
    out = biquad(out, 'lp', brightness, 0.6)
    pre = samples(predelay)
    ir = np.zeros(n + pre)
    ir[pre:] = out * 0.35
    for delay, gain in early:
        idx = pre + samples(delay)
        if idx < len(ir):
            ir[idx] += gain * (1 if g.uniform() > 0.5 else -1)
    return ir / (np.sqrt(np.sum(ir ** 2)) + 1e-12)


def convolve(x, ir):
    return fftconvolve(x, ir)[:len(x)]


def echoes(x, delay, feedback, count, lp_hz=5000.0, hp_hz=200.0):
    """Finite feedback delay: each repeat is filtered again (darker and thinner) and scaled."""
    out = x.copy()
    tap = x
    for k in range(1, count + 1):
        tap = biquad(biquad(tap, 'lp', lp_hz, 0.6), 'hp', hp_hz, 0.6)
        shifted = np.zeros_like(x)
        d = samples(delay * k)
        if d >= len(x):
            break
        shifted[d:] = tap[:len(x) - d]
        out += shifted * (feedback ** k)
    return out


def shimmer_space(x, ir, shift_hz, wet_hp=600.0, wet_lp=9000.0):
    """Source -> reverb -> frequency shifter -> filter: moving crystalline reflections (wet only).

    Content below twice the largest downward shift is removed before shifting, so nothing folds
    through 0 Hz (which would beat and pulse against itself).
    """
    wet = convolve(x, ir)
    down = max(0.0, -float(np.min(shift_hz)))
    wet = biquad(wet, 'hp', max(wet_hp, 2.0 * down), 0.7)
    wet = freq_shift(wet, shift_hz)
    return biquad(biquad(wet, 'hp', wet_hp, 0.6), 'lp', wet_lp, 0.6)


# ---------------------------------------------------------------------------
# Dynamics and colour
# ---------------------------------------------------------------------------

def saturate(x, drive=1.0, asym=0.0, oversample=4):
    """Oversampled tanh saturation; `asym` adds even harmonics."""
    up = resample_poly(x, oversample, 1)
    y = np.tanh(drive * (up + asym)) - math.tanh(drive * asym)
    y /= max(math.tanh(drive), 1e-9)
    return resample_poly(y, 1, oversample)[:len(x)]


def envelope(x, attack, release):
    """Peak envelope follower (seconds)."""
    a = math.exp(-1 / (attack * SR)) if attack > 0 else 0.0
    r = math.exp(-1 / (release * SR))
    level = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(np.abs(x).tolist()):
        coef = a if v > level else r
        level = coef * level + (1 - coef) * v
        out[i] = level
    return np.array(out)


def transient_shape(x, attack_db=4.0, sustain_db=0.0, fast=0.0008, slow=0.02):
    """Emphasise (or soften) the onset relative to the body, like an SPL-style designer."""
    e_fast = lfilter([1 - math.exp(-1 / (fast * SR))], [1, -math.exp(-1 / (fast * SR))], np.abs(x))
    e_slow = lfilter([1 - math.exp(-1 / (slow * SR))], [1, -math.exp(-1 / (slow * SR))], np.abs(x))
    ratio = np.clip(e_fast / (e_slow + 1e-6), 0.5, 4.0)
    gain_db = attack_db * np.clip(ratio - 1, 0, 2) / 2 + sustain_db * np.clip(1 - (ratio - 1), 0, 1)
    return x * 10 ** (gain_db / 20)


def compress(x, threshold_db=-18.0, ratio=3.0, attack=0.003, release=0.08, knee_db=6.0, makeup_db=0.0):
    env = envelope(x, attack, release)
    level = 20 * np.log10(env + 1e-9)
    over = level - threshold_db
    gain = np.where(over <= -knee_db / 2, 0.0,
                    np.where(over >= knee_db / 2, over * (1 / ratio - 1),
                             (1 / ratio - 1) * (over + knee_db / 2) ** 2 / (2 * knee_db)))
    return x * 10 ** ((gain + makeup_db) / 20)


def limit(x, ceiling, lookahead=0.002, release=0.06):
    """Transparent lookahead peak limiter.

    The required gain is min-filtered over the lookahead and then averaged, so the gain
    ramps down *before* a peak (no clicks) and is guaranteed below the need at the peak;
    it recovers exponentially. A final clip only guards rounding.
    """
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    la = max(1, samples(lookahead))
    need = np.minimum(1.0, ceiling / (np.abs(x) + 1e-12))
    gain = uniform_filter1d(minimum_filter1d(need, size=2 * la + 1), size=la)
    r = math.exp(-1 / (release * SR))
    smooth = [0.0] * len(x)
    g = 1.0
    for i, v in enumerate(gain.tolist()):
        g = v if v < g else r * g + (1 - r) * v
        smooth[i] = g
    return np.clip(x * np.array(smooth), -ceiling, ceiling)


# ---------------------------------------------------------------------------
# Measurement
# ---------------------------------------------------------------------------

def k_weight(x):
    """ITU-R BS.1770 K-weighting at 48 kHz (pre-filter shelf + RLB high-pass)."""
    b1 = [1.53512485958697, -2.69169618940638, 1.19839281085285]
    a1 = [1.0, -1.69065929318241, 0.73248077421585]
    b2 = [1.0, -2.0, 1.0]
    a2 = [1.0, -1.99004745483398, 0.99007225036621]
    return lfilter(b2, a2, lfilter(b1, a1, x))


def momentary_lufs(x, window=0.4):
    """Maximum momentary (400 ms) loudness in LUFS for a mono signal."""
    y = k_weight(x) ** 2
    w = samples(window)
    if len(y) < w:
        y = np.concatenate([y, np.zeros(w - len(y))])
    c = np.cumsum(np.concatenate([[0], y]))
    power = (c[w:] - c[:-w]) / w
    return -0.691 + 10 * math.log10(max(power.max(), 1e-12))


def peak_db(x):
    return 20 * math.log10(max(np.max(np.abs(x)), 1e-12))


def rms_db(x):
    return 20 * math.log10(max(math.sqrt(np.mean(x ** 2)), 1e-12))
