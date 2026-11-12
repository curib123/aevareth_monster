"""Nightraven Volley (Dark, Ranged): an eclipse sigil winds up at the monster, a flock of ravens
breaks out of it, flies an arching path and strikes the enemy in three starbursts, then the smoke
drifts away.

Beats from Prefabs/Skills/dark-nightraven-volley.prefab:
  charge   four sigil frames (0.02-0.215) tick over an eclipse drone; the monster crouches (lift -6
           at 0.12); the ravens start breaking out at 0.28, just before the release marker
  release  the breakout frames (0.313, 0.347) and the flock in flight (0.38-0.58)
  impact   starbursts on frames 1-3 (0.58, 0.62, 0.66; shake 7) and a last flare (0.70); smoke
           drifts from 0.72
  block    the ravens break against a ward on the same frames
  recovery the smoke and eclipse wisps disperse
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'dark-nightraven-volley'
N = el.norm


def wings(n, start, end, seed, rate=11.0, size=0.8):
    """A flock: overlapping wing beats with jittered timing."""
    g = dsp.rng(seed)
    out = np.zeros(n)
    t = start
    k = 0
    while t < end:
        out += foley.flap(n, t, seed + k, size=size * g.uniform(0.8, 1.15)) * g.uniform(0.5, 1.0)
        t += 1 / rate * g.uniform(0.6, 1.3)
        k += 1
    return N(out)


def starburst(seed, k):
    m = dsp.samples(0.6)
    peck = dsp.hp(foley.knock(m, 0.0, seed, f=2400 + 300 * k, decay=0.006), 1200)
    whip = foley.whoosh(m, 0.0, 0.006, 0.05, seed + 1, f_lo=2500, f_hi=7000, q=2)
    burst = sum(foley.glass(m, 0.003 + 0.009 * j, 700 * 1.33 ** j * (1 + 0.05 * k), seed + 2 + j, decay=0.07,
                            gain=0.8 / (j + 1)) for j in range(4))
    burst = dsp.freq_shift(burst, -130.0)          # Dark starlight: inharmonic, pulled down.
    feathers = foley.crumple(m, dsp.swell(m, 0.0, 0.01, 0.2) * 3600, seed + 7, lo=1800, hi=9000)
    thud = foley.thump(m, 0.0, 105 - 6 * k, seed + 8, drop=1.7, decay=0.05, harmonics=0.6)
    return N(peck) * 0.8 + N(whip) * 0.3, 0.5 * N(thud) + 0.45 * N(burst) + 0.3 * N(feathers)


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.6, 18101, low_rt=0.75, high_rt=0.3, brightness=5500)

    # --- charge ---------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    breakout = c.at(0.28)
    c.add(el.hollow(n, 0.0, c.length, 18110, f0=49.0, notch_from=380, notch_to=2100), gain=0.4)
    c.add(el.suck(n, breakout, breakout - 0.05, 18111, space, lo=400, hi=6000), gain=0.3)
    c.add(N(dsp.bp(dsp.noise(n, 18112, 'pink'), dsp.ramp(n, [(0, 600), (c.length, 1400)], 'exp'), 3.0)) *
          dsp.tremolo(np.ones(n), 9.0, 0.6) * dsp.swell(n, 0.0, c.length * 0.8, c.length, 1.0), gain=0.12)   # Whispers.
    for k in range(4):
        m = dsp.samples(0.3)
        tick = dsp.freq_shift(foley.glass(m, 0.0, 1180 * 1.06 ** k, 18120 + k, decay=0.06), -150.0)
        knock = foley.knock(m, 0.0, 18125 + k, f=380, decay=0.02)
        c.hit('sigil frame %d' % (k + 1), c.frame('Eclipse sigil', k),
              N(dsp.hp(foley.knock(m, 0.0, 18130 + k, f=2100, decay=0.004), 1000)) * 0.6, 0.5 * N(tick) + 0.4 * N(knock),
              np.zeros(1), space=space, send=0.3, gain=0.5 + 0.1 * k, duck=k > 0)
    m = dsp.samples(0.2)
    snap = foley.crumple(m, dsp.swell(m, 0.0, 0.0015, 0.025) * 12000, 18137, lo=2000, hi=9500)   # Feathers snap open.
    c.hit('ravens break out', breakout, N(snap) * 0.6 + N(dsp.hp(foley.knock(m, 0.0, 18136, f=1400, decay=0.008), 600)) * 0.4,
          N(foley.flap(m, 0.0, 18135, size=0.9)) * 0.8, np.zeros(1), gain=0.8)
    c.notes = 'eclipse drone with a sweeping notch, whispered air, dark glassy ticks on the sigil frames, first wing burst'

    # --- release: the flock ------------------------------------------------------
    r = s.cue('release')
    n = r.n
    flight = r.at(0.38)
    r.add(wings(n, 0.0, r.length - 0.03, 18140, rate=13, size=0.85) * dsp.ramp(n, [(0, 1.0), (flight, 0.7),
                                                                                    (r.length, 1.0)]), gain=0.55)
    r.add(foley.whoosh(n, flight, r.length * 0.85, r.length + 0.02, 18141, f_lo=300, f_hi=2200, q=0.8), gain=0.35)
    for k, when in enumerate((r.frame('Ravens break out', 1), r.frame('Ravens break out', 2))):
        # Soft wing pushes (no hard transient), so these frames are documented, not onset-checked.
        r.add(N(foley.flap(n, when, 18150 + k, size=1.0)), gain=0.5)
        r.beat('breakout frame %d' % (k + 2), when, s.tl.frame_time(s.tl.sprite('Ravens break out'), k + 1), verify=False)
    r.add(el.caw(n, 0.02, 18155, f0=640, length=0.16), gain=0.3)
    r.add(el.caw(n, flight + 0.05, 18156, f0=560, length=0.13, f_end=380), gain=0.22)
    r.notes = 'a burst of wings and a caw as the flock breaks out, wing beats swelling along the arc, a second caw'

    # --- impact: starbursts --------------------------------------------------------
    i = s.cue('impact')
    n = i.n
    for k in range(3):
        attack, body = starburst(18160 + 10 * k, k)
        tail = dsp.shimmer_space(body, space, -60.0, wet_hp=400) * dsp.ad(len(body), 0.005, 0.12)
        i.hit('starburst %d' % (k + 1), i.frame('Raven starbursts', k), attack, body, 0.35 * N(tail), space=space,
              send=0.18, gain=0.8 + 0.08 * k)
    m = dsp.samples(0.3)
    flare = dsp.freq_shift(sum(foley.glass(m, 0.002 * j, 1400 * 1.25 ** j, 18190 + j, decay=0.06) for j in range(3)), -90.0)
    i.add(N(flare), at=i.frame('Raven starbursts', 3), gain=0.18)
    smoke = i.at(0.72)
    i.add(dsp.freq_shift(foley.whoosh(n, smoke, smoke + 0.15, i.length - 0.04, 18195, f_lo=400, f_hi=2600, q=0.7),
                         dsp.ramp(n, [(smoke, 0), (i.length, -180)])), gain=0.22)
    i.notes = 'three starbursts: a beak peck, dark down-shifted starlight, feathers and a thud; a last flare; smoke'

    # --- block -----------------------------------------------------------------------
    b = s.cue('block')
    for k in range(3):
        m = dsp.samples(0.4)
        ward = foley.glass(m, 0.0, 1350 + 120 * k, 18200 + k, decay=0.12)
        b.hit('raven deflected %d' % (k + 1), b.frame('Raven starbursts', k),
              N(dsp.hp(foley.knock(m, 0.0, 18205 + k, f=1900, decay=0.005), 1000)) * 0.6,
              0.5 * N(ward) + 0.4 * N(foley.flap(m, 0.0, 18210 + k, size=0.7)), np.zeros(1), space=space, send=0.2,
              gain=0.65)
    b.notes = 'each raven breaks against a ringing ward in a flurry of wings'

    # --- recovery ---------------------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    v.add(dsp.freq_shift(foley.whoosh(n, 0.0, 0.08, v.length - 0.03, 18220, f_lo=300, f_hi=1500, q=0.7), -80.0), gain=0.4)
    v.add(N(foley.flap(n, 0.06, 18221, size=0.6)), gain=0.2)
    v.add(N(foley.crumple(n, dsp.swell(n, 0.0, 0.05, 0.3) * 900, 18222, lo=1500, hi=7000)), gain=0.15)
    v.beat('smoke disperses', 0.0, s.tl.recovery, verify=False)
    v.tail_fade = 0.06
    v.notes = 'smoke and eclipse wisps disperse with a last wing beat'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
