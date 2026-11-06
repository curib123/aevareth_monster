"""Offline finishing for the eight original authored skill sound scores.

Keep the source Foley character, then reinforce brief launch/contact cues in the
midrange that a phone speaker can reproduce. Each score owns its own resonators;
charge and persistent-status cues pass through unchanged. Stdlib only.

Impact finishing uses a forward transient, a short material body and quiet
early reflections. The direct hit stays centred in stereo and survives mono
fold-down. All of this is rendered offline into the existing cue assets.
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
    if phase in ('impact', 'block'):
        return _finish_contact(samples, rate, skill, phase, channel)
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


# Body frequency/decay, noise strength and reflection gain. The lower modes
# have audible harmonics rather than relying on sub-bass on a phone speaker.
CONTACTS = {
    'leaf-dart': (530, 38, .68, .065),
    'vine-lash': (180, 23, .87, .10),
    'grove-focus': (523.25, 10, .04, .12),
    'root-aegis': (154, 17, .31, .09),
    'thornbind': (285, 29, .75, .075),
    'verdant-surge': (124, 12, .61, .13),
    'seed-lance': (430, 32, .79, .08),
    'pressure-needle': (235, 25, .72, .095),
}


def _finish_contact(samples, rate, skill, phase, channel):
    """One contact, with material detail and a distinctly lighter guard response."""
    peak = max(abs(value) for value in samples)
    if peak <= 0 or not all(math.isfinite(value) for value in samples):
        raise ValueError('The original score must be finite and audible.')
    frequency, decay, texture, reflection = CONTACTS[skill]
    blocked = phase == 'block'
    support = skill in ('grove-focus', 'root-aegis')
    if blocked:
        frequency *= 1.78
        decay *= 1.45
        texture *= .52
        reflection *= .6
    rng = random.Random(PROFILES[skill][-1] + channel * 17 + (401 if blocked else 701))
    low = bright = previous = highpass = 0.0
    dc_filter = math.exp(-math.tau * 30 / rate)
    count = len(samples)
    result = []
    contacts = []
    for index, original in enumerate(samples):
        t = index / rate
        white = rng.uniform(-1, 1)
        low += .045 * (white - low)
        bright += .38 * (white - bright)
        grain = bright - low
        # Integrated, fast pitch relaxation gives a firm impact without a long
        # descending game-tone sweep. Its upper modes carry the body on mobile.
        cycles = frequency * (t + .13 * (1 - math.exp(-t * 70)) / 70)
        body = (.55 * math.sin(math.tau * cycles) +
                .27 * math.sin(math.tau * cycles * 2.03) +
                .13 * math.sin(math.tau * cycles * 3.87)) * math.exp(-t * decay)
        crack = (grain * .85 + (white - bright) * .15) * texture * math.exp(-t * 105)
        detail = 0.0
        if skill == 'grove-focus':
            # Warm confirmation, with a gentle opening chord rather than damage.
            chord = ((659.25, .4), (987.77, .2)) if blocked else ((523.25, .43), (659.25, .24), (784, .18))
            body = sum(gain * math.sin(math.tau * hz * t) * math.exp(-t * (17 if blocked else 9))
                       for hz, gain in chord)
            crack = grain * .05 * math.exp(-t * 24)
        elif skill == 'root-aegis':
            # A single planted wooden lock followed by a quiet sap resonance.
            detail = .11 * math.sin(math.tau * frequency * 4.31 * t) * math.exp(-t * 56)
        elif skill in ('thornbind', 'seed-lance', 'verdant-surge'):
            # Tiny irregular debris ticks remain part of one hit, not repeated hits.
            starts = (.018, .043, .078) if skill != 'verdant-surge' else (.026, .061, .104)
            for number, start in enumerate(starts):
                age = t - start
                if age >= 0:
                    detail += (.12 / (number + 1) *
                               math.sin(math.tau * frequency * (4.7 + number * 1.31) * age) *
                               math.exp(-age * 94) * min(1, age / .001))
        elif skill == 'pressure-needle':
            # Broad water slap, followed by small rising drops instead of wood.
            body = .55 * math.sin(math.tau * cycles) * math.exp(-t * decay)
            body += grain * .62 * math.exp(-t * 28)
            for start, hz in ((.027, 1090), (.063, 1570), (.106, 2130)):
                age = t - start
                if age >= 0:
                    detail += .075 * math.sin(math.tau * (hz * age + 1800 * age * age)) * math.exp(-age * 65) * min(1, age / .002)
        elif skill == 'leaf-dart':
            detail = grain * .15 * math.exp(-t * 36) * (1 + .35 * math.sin(math.tau * 43 * t))
        elif skill == 'vine-lash':
            detail = grain * .28 * math.exp(-abs(t - .013) * 180)
        attack = min(1, t / (.005 if support else .0009))
        contact = (body + crack + detail) * attack
        contacts.append(contact)
        # Short, low-level room response adds size without washing out contact.
        for delay, gain in ((.019, reflection), (.037, reflection * .55)):
            offset = index - round(delay * rate)
            if offset >= 0:
                contact += contacts[offset] * gain
        # Keep the original material but focus its tail behind the new contact.
        tail_start = .035 if blocked else (.18 if support else .11)
        tail = math.exp(-max(0, t - tail_start) * (12 if blocked else 3))
        value = original * .58 * tail + contact * peak * (.72 if support else 1.05)
        # Mild parallel saturation adds harmonics, not a louder peak ceiling.
        value = .82 * value + .18 * peak * math.tanh(value / peak * 1.8)
        highpass = dc_filter * (highpass + value - previous)
        previous = value
        terminal = max(0, min(1, index / (rate * .0008), (count - 1 - index) / (rate * .025)))
        result.append(highpass * terminal)
    weights = [max(0, min(1, i / (rate * .008), (count - 1 - i) / (rate * .025)))
               for i in range(count)]
    bias = sum(result) / sum(weights)
    return [value - bias * weight for value, weight in zip(result, weights)]
