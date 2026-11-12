"""Leaf Dart (Land, Ranged): leaves gather and sharpen into a dart that climbs, crests and dives
into the enemy along a curved path, bursting into a botanical star of leaf chips.

Beats from Prefabs/Skills/grass-leaf-dart.prefab:
  charge   three gathering frames (0.015-0.373) flick into place; the leaf is sharpened at 0.373
  release  flick launch at 0.462; climb, crest (0.535) and dive (0.627) of the curved flight, the
           dart accelerating with the authored progress curve until contact at 0.712
  impact   a small, crisp leaf thwack (camera shake 3.5) and scattering chips
  block    the leaf glances off a ward
  recovery four falling-chip frames (0.831-1.0) settle
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'grass-leaf-dart'
N = el.norm


def flick(seed, bright=1.0):
    """A leaf snapping into place: a paper crack, a seed-light tick and a tiny swish."""
    m = dsp.samples(0.25)
    crack = foley.crumple(m, dsp.swell(m, 0.0, 0.002, 0.03) * 9000, seed, lo=1800 * bright, hi=10000)
    tick = foley.seed_tap(m, 0.0, 1650 * bright, seed + 1)
    swish = foley.whoosh(m, 0.0, 0.03, 0.12, seed + 2, f_lo=1500, f_hi=5200 * bright, q=1.2)
    return N(crack) * 0.8 + N(tick) * 0.5, N(swish) * 0.5


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.38, 8101, low_rt=0.4, high_rt=0.25, brightness=8000)

    # --- charge -------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    sharpen = c.at(0.373)
    rustle = foley.leaves(n, dsp.ramp(n, [(0, 120), (sharpen, 1500), (c.length, 700)]), 8110)
    swirl = el.riser(n, 0.0, sharpen, 8111, 900, 4200, q=1.6, power=1.2)
    c.add(N(rustle), gain=0.35)
    c.add(swirl, gain=0.22)
    # The sharpened leaf hums with tension until it is thrown.
    m = dsp.samples(c.length - sharpen)
    hum = dsp.sine(dsp.ramp(m, [(0, 2350), (m / dsp.SR, 2520)]), m) * dsp.swell(m, 0.0, 0.12, m / dsp.SR, power=1.0)
    hum = dsp.ring_mod(hum, 31.0, 0.25)
    c.add(N(hum), at=sharpen, gain=0.09)
    for k in range(3):
        attack, body = flick(8120 + k, bright=1.0 + 0.12 * k)
        c.hit('leaf %d gathers' % (k + 1), c.frame('leaves gathering', k), attack, body, np.zeros(1), space=space,
              send=0.2, gain=0.6 + 0.12 * k, duck=k > 0)
    m = dsp.samples(0.45)
    shing = foley.glass(m, 0.0, 2380, 8130, decay=0.16) + 0.6 * foley.glass(m, 0.002, 3570, 8131, decay=0.1)
    edge = el.claw(m, 0.0, 8132, f_from=7800, f_to=3800, length=0.06, grit=0.3)
    gleam = el.shimmer(m, 0.01, 8133, base=3200, count=4, decay=0.1, ir=space, shift=90.0)
    c.hit('leaf sharpened', sharpen, N(edge) * 0.7, N(shing) * 0.7, N(gleam) * 0.3, space=space, send=0.15, gain=0.85)
    c.notes = 'rustling swirl, three leaf flicks on the gathering frames, a glassy shing as the leaf is sharpened'

    # --- release ------------------------------------------------------------
    r = s.cue('release')
    n = r.n
    crest, dive = r.at(0.535), r.at(0.627)
    flight = np.clip(np.arange(n) / n, 0, 1)
    progress = np.array([s.tl.projectile(f) for f in flight])
    speed = np.gradient(progress) * n
    speed = speed / speed.max()
    # Spinning leaf: a fluttering band whose pitch follows height and speed (climb, crest, dive).
    centre = dsp.ramp(n, [(0, 1800), (crest, 3600), (dive, 3100), (r.length, 5200)], 'exp')
    flutter = dsp.svf(dsp.noise(n, 8140), centre, 3.0, 'bp_norm')
    flutter *= 1 - 0.55 * (0.5 + 0.5 * np.sin(dsp.TAU * dsp.phase_of(26 + 20 * speed, n)))
    whistle = dsp.sine(centre * 0.98, n) * 0.18
    body = N(flutter + whistle) * (0.35 + 0.65 * speed ** 0.8)
    r.add(body * dsp.fade(np.ones(n), 0.004, 0.03), gain=0.6)
    attack, swish = flick(8141, bright=1.25)
    puff = foley.whoosh(dsp.samples(0.3), 0.0, 0.02, 0.18, 8142, f_lo=500, f_hi=3000, q=0.8)
    r.hit('dart thrown', 0.0, attack, el.mix(swish, 0.4 * N(puff)), np.zeros(1), space=space, send=0.1, duck=False)
    turn = foley.crumple(dsp.samples(0.12), dsp.swell(dsp.samples(0.12), 0, 0.002, 0.02) * 6000, 8143, lo=2600)
    r.hit('dart tips into its dive', dive, N(turn) * 0.5 + 0.3 * N(foley.seed_tap(len(turn), 0.0, 2600, 8144)),
          np.zeros(1), np.zeros(1), gain=0.6)
    r.beat('crest', crest, 0.535, verify=False)
    r.notes = 'flick launch; a fluttering whistle that climbs, crests and accelerates down into the target'

    # --- impact -------------------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(0.7)
    snap = foley.wood_snap(m, 0.0, 8150, f0=880, size=0.6)
    crack = foley.crumple(m, dsp.swell(m, 0, 0.002, 0.05) * 14000, 8151, lo=1500, hi=11000)
    burst = foley.leaves(m, dsp.swell(m, 0.0, 0.01, 0.35) * 3200, 8152)
    knock = foley.knock(m, 0.0, 8153, f=620, decay=0.022)
    weight = foley.thump(m, 0.0, 150, 8154, drop=1.8, decay=0.045, harmonics=0.6)
    star = el.shimmer(m, 0.012, 8155, base=2600, count=5, decay=0.09, ir=space, shift=dsp.ramp(m, [(0, 40), (0.7, 160)]))
    chips = foley.leaves(m, dsp.swell(m, 0.05, 0.12, 0.62) * 900, 8156)
    i.hit('leaf thwack', 0.0, 0.7 * N(snap) + 0.5 * N(crack), 0.55 * N(knock) + 0.5 * N(weight) + 0.45 * N(burst),
          0.35 * N(chips) + 0.25 * N(star), space=space, send=0.16)
    for k in (1, 2, 3):
        i.add(foley.glass(n, i.frame('botanical star', k), 3000 + 420 * k, 8160 + k, decay=0.05), gain=0.06 / k)
    i.trim = -1.5           # A basic 125% dart with a small shake: a crisp hit, not a blast.
    i.notes = 'paper-and-twig snap, padded knock and leaf burst, chips and glints on the star frames'

    # --- block --------------------------------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.5)
    tick = foley.seed_tap(m, 0.0, 1400, 8170) + 0.5 * foley.crumple(m, dsp.swell(m, 0, 0.002, 0.02) * 6000, 8171)
    ward = foley.glass(m, 0.0, 1620, 8172, decay=0.14)
    glance = foley.whoosh(m, 0.005, 0.03, 0.2, 8173, f_lo=2400, f_hi=5200, q=1.4)
    b.hit('leaf glances off the ward', 0.0, N(tick) * 0.8, 0.6 * N(ward) + 0.3 * N(glance),
          0.2 * N(foley.leaves(m, dsp.swell(m, 0.04, 0.08, 0.4) * 500, 8174)), space=space, send=0.2)
    b.notes = 'a dry tick and a ward ring, the leaf skittering away'

    # --- recovery -----------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    for k in range(4):
        when = v.frame('Falling leaf chips', k)
        m = dsp.samples(0.2)
        fall = foley.leaves(m, dsp.swell(m, 0.0, 0.03, 0.18) * 1100, 8180 + k)
        tap = foley.seed_tap(m, 0.0, 1900 - 160 * k, 8185 + k)
        v.hit('chip %d' % (k + 1), when, N(tap) * 0.4, N(fall) * 0.6, np.zeros(1), space=space, send=0.25,
              gain=0.7 - 0.12 * k, duck=False, verify=k == 0)
    v.tail_fade = 0.05
    v.notes = 'four leaf chips flutter down on the falling-chip frames'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
