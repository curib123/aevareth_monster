"""Offline finishing for the eight original authored skill sound scores.

Keep the source Foley character, then reinforce brief launch/contact cues in the
midrange that a phone speaker can reproduce. Each score owns its own resonators;
charge and persistent-status cues pass through unchanged. Stdlib only.
"""
import math
import random


# Body modes, brittle upper mode, release chirp, accent strength, deterministic seed.
PROFILES = {
    'leaf-dart': ((480, 930), 2920, (1850, 710), .14, 8101),
    'vine-lash': ((145, 263), 1220, (620, 230), .24, 8102),
    'grove-focus': ((392, 523.25), 1046.5, (784, 523.25), .12, 8103),
    'root-aegis': ((126, 251), 690, (190, 126), .22, 8104),
    'thornbind': ((223, 477), 1620, (540, 270), .19, 8105),
    'verdant-surge': ((98, 196), 780, (370, 140), .27, 8106),
    'seed-lance': ((207, 413), 2230, (2440, 970), .22, 8107),
    'pressure-needle': ((182, 363), 1810, (2380, 440), .22, 8108),
}


def polish(samples, rate, skill, phase):
    """Return a finished cue without changing length, channels or peak policy."""
    if phase not in ('release', 'impact', 'block', 'recovery'):
        return samples
    if not samples:
        raise ValueError('A cue must contain samples.')
    if isinstance(samples[0], tuple):
        channels = list(zip(*samples))
        finished = [_finish(channel, rate, skill, phase, i)
                    for i, channel in enumerate(channels)]
        return list(zip(*finished))
    return _finish(samples, rate, skill, phase, 0)


def _finish(samples, rate, skill, phase, channel):
    modes, upper, sweep, strength, seed = PROFILES[skill]
    count = len(samples)
    duration = count / rate
    original_peak = max(abs(value) for value in samples)
    if original_peak <= 0 or not all(math.isfinite(value) for value in samples):
        raise ValueError('The original score must be finite and audible.')
    rng = random.Random(seed + channel * 17 + ('release', 'impact', 'block', 'recovery').index(phase) * 101)
    smooth = air = angle = previous = highpass = 0.0
    # Remove subsonic bias while leaving wooden resonance and water body intact.
    dc_filter = math.exp(-math.tau * 24 / rate)
    result = []
    for index, original in enumerate(samples):
        t = index / rate
        white = rng.uniform(-1, 1)
        smooth += .045 * (white - smooth)
        air += .34 * (white - air)
        grain = air - smooth
        attack = min(1, t / .0025)
        body = 0.0

        if phase == 'release':
            # Keep the source's longer flight sound; add one definite launch.
            frequency = sweep[1] + (sweep[0] - sweep[1]) * math.exp(-t * 26)
            angle += math.tau * frequency / rate
            body = (.38 * math.sin(angle) + .9 * grain) * math.exp(-t * 24)
            if skill in ('vine-lash', 'seed-lance'):
                body += .55 * grain * math.exp(-abs(t - .022) * 150)
            elif skill == 'pressure-needle':
                body += .22 * math.sin(math.tau * (1250 * t + 4600 * t * t)) * math.exp(-t * 34)
            elif skill == 'grove-focus':
                body = sum(.22 * math.sin(math.tau * f * t) * math.exp(-t * 10)
                           for f in (523.25, 659.25, 784))

        elif phase in ('impact', 'block'):
            # The block's higher, faster resonance distinguishes defence from damage.
            pitch = 1.65 if phase == 'block' else 1.0
            decay = 26 if phase == 'block' else (13 if skill == 'verdant-surge' else 22)
            body = sum(weight * math.sin(math.tau * f * pitch * t) * math.exp(-t * decay)
                       for f, weight in zip(modes, (.52, .28)))
            body += .25 * math.sin(math.tau * upper * pitch * t) * math.exp(-t * 72)
            body += grain * (.8 if phase == 'impact' else .45) * math.exp(-t * 85)
            if skill == 'grove-focus':
                # Support confirmation has a soft chord instead of a damage crack.
                body = sum(.28 * math.sin(math.tau * f * t) * math.exp(-t * 11)
                           for f in (261.63, 523.25, 784))
            elif skill == 'thornbind':
                for start in (.027, .061):
                    age = t - start
                    if age >= 0:
                        body += .2 * math.sin(math.tau * upper * age) * math.exp(-age * 95)
            elif skill == 'pressure-needle':
                # A compact pressure pop and rising droplets; no woody overtone stack.
                body = .52 * math.sin(math.tau * (205 * t - 90 * t * t)) * math.exp(-t * decay)
                body += grain * .9 * math.exp(-t * 37)
                body += .16 * math.sin(math.tau * (1100 * t + 2400 * t * t)) * math.exp(-t * 48)

        if phase == 'recovery':
            # Leave the falling leaves/chimes/drop texture, clearing space for the next cue.
            value = original * (.92 - .28 * min(1, t / duration))
        else:
            value = original + body * original_peak * strength * attack
        highpass = dc_filter * (highpass + value - previous)
        previous = value
        terminal = min(1, index / (rate * .002), (count - 1 - index) / (rate * .025))
        result.append(highpass * max(0, terminal))

    # Weighted DC correction keeps exact zero endpoints, unlike subtracting a constant.
    weights = [max(0, min(1, i / (rate * .008), (count - 1 - i) / (rate * .025)))
               for i in range(count)]
    bias = sum(result) / sum(weights)
    result = [value - bias * weight for value, weight in zip(result, weights)]
    assert result[0] == result[-1] == 0
    assert all(math.isfinite(value) for value in result)
    return result
