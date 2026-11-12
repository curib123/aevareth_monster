"""Thornbind (Land, Debuff: Weaken): briars creep up around the enemy, whip into a thorn clasp and
cinch into a prickly knot that saps its strength; the knot squeezes when the weakened enemy attacks
and withers when it ends.

Beats from Prefabs/Skills/grass-thornbind.prefab (damaging debuff: 0.065 s impact hold):
  charge   four creeping-briar frames (0.15-0.396) scrape in at the enemy's feet
  release  four clasp frames (0.479-0.645): vines lash up and wrap, tension rising
  impact   the knot cinches at 0.70 (small shake 1.5) and tightens again on its second frame (0.745)
           with a falling, destabilising resonance (the debuff)
  block    the thorns grate against a ward
  recovery the grip creaks and settles
  status   a thorny squeeze when a weakened attack is spent; the briars wither when it ends
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'grass-thornbind'
N = el.norm


def scrape(seed, length=0.18, f=2600.0):
    m = dsp.samples(length + 0.1)
    thorn = foley.creak(m, dsp.ramp(m, [(0, 140), (length, 60)]), seed, formants=(f, f * 1.7, f * 2.6), q=10,
                        roughness=0.6, gain_env=dsp.ad(m, 0.003, length / 3))
    soil = foley.gravel(m, dsp.swell(m, 0.0, 0.01, length) * 900, seed + 1)
    return N(thorn), N(soil)


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.36, 12101, low_rt=0.45, high_rt=0.2, brightness=6500)

    # --- charge ----------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    start = c.at(0.15)
    dread = dsp.sine(dsp.ramp(n, [(0, 116.5), (c.length, 103.8)], 'exp'), n) + \
        0.7 * dsp.sine(dsp.ramp(n, [(0, 123.5), (c.length, 98.0)], 'exp'), n)     # Slowly sinking minor second.
    c.add(N(dsp.bp(dread, 240, 0.5) + 0.3 * dread) * dsp.swell(n, start - 0.2, c.length, c.length + 0.3, 1.3), gain=0.2)
    c.add(N(foley.gravel(n, dsp.ramp(n, [(0, 0), (start, 200), (c.length, 900)]), 12110)), gain=0.2)
    c.add(N(foley.leaves(n, dsp.ramp(n, [(0, 0), (start, 150), (c.length, 650)]), 12111, bright=0.7)), gain=0.15)
    for k in range(4):
        thorn, soil = scrape(12120 + 3 * k, f=2300 + 250 * k)
        tick = dsp.hp(foley.wood(len(thorn), 0.0, 1500 + 120 * k, 12130 + k, decay=0.008), 1000)
        c.hit('briars creep %d' % (k + 1), c.frame('Creeping ground briars', k), N(tick) * 0.6,
              0.55 * thorn + 0.35 * soil, np.zeros(1), space=space, send=0.15, gain=0.55 + 0.1 * k, duck=k > 0)
    c.notes = 'a sinking minor-second dread; soil and leaf litter stir; a thorny scrape on each briar frame'

    # --- release ----------------------------------------------------------------
    r = s.cue('release')
    n = r.n
    r.add(foley.creak(n, dsp.ramp(n, [(0, 50), (r.length, 140)], 'exp'), 12140, formants=(420, 1050, 2400), q=8,
                      gain_env=dsp.swell(n, 0.0, r.length * 0.95, r.length + 0.03, 1.2)), gain=0.3)
    for k in range(4):
        when = r.frame('thorn clasp', k)
        m = dsp.samples(0.3)
        lash = el.vine_whip(m, 0.0, 0.05, 0.16, 12150 + k, f_lo=500 + 60 * k, f_hi=3200 + 300 * k)
        crack = dsp.hp(foley.wood_snap(m, 0.0, 12155 + k, f0=700 + 80 * k, size=0.4), 1200)
        r.hit('clasp %d' % (k + 1), when, N(crack) * 0.6, N(lash) * 0.7, np.zeros(1), space=space, send=0.12,
              gain=0.55 + 0.1 * k, duck=k > 0)
    r.notes = 'four vine lashes wrap on the clasp frames over a tightening creak'

    # --- impact: the knot cinches -------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(0.8)
    snap = foley.wood_snap(m, 0.0, 12160, f0=620, size=0.9)
    prick = dsp.hp(foley.knock(m, 0.0, 12161, f=3400, decay=0.004), 2000)
    squeeze = foley.creak(m, dsp.ramp(m, [(0, 160), (0.4, 45)], 'exp'), 12162, formants=(380, 900, 2200), q=7,
                          gain_env=dsp.ad(m, 0.004, 0.16))
    weaken = dsp.sine(dsp.ramp(m, [(0, 330), (0.7, 196)], 'exp'), m) + 0.8 * dsp.sine(dsp.ramp(m, [(0, 349), (0.7, 185)], 'exp'), m)
    weaken = dsp.svf(weaken, dsp.ramp(m, [(0, 1800), (0.7, 420)], 'exp'), 1.5, 'notch') * dsp.ad(m, 0.01, 0.22)
    thud = foley.thump(m, 0.0, 130, 12163, drop=1.6, decay=0.05, harmonics=0.6)
    i.hit('thorn knot cinches', 0.0, 0.7 * N(snap) + 0.5 * N(prick), 0.55 * N(squeeze) + 0.45 * N(thud),
          0.4 * N(weaken), space=space, send=0.15)
    second = i.frame('Prickly knot impact', 1)
    m = dsp.samples(0.4)
    i.hit('knot tightens', second, N(dsp.hp(foley.wood_snap(m, 0.0, 12170, f0=820, size=0.4), 1200)) * 0.6,
          N(foley.creak(m, dsp.ramp(m, [(0, 120), (0.3, 50)]), 12171, formants=(450, 1100, 2600), q=8,
                        gain_env=dsp.ad(m, 0.003, 0.08))) * 0.5, np.zeros(1), space=space, send=0.15, gain=0.6)
    i.add(N(foley.leaves(n, dsp.swell(n, 0.02, 0.06, 0.5) * 800, 12172, bright=0.8)), gain=0.12)
    i.trim = -1.5           # A light 75% hit whose point is the weakening, not the blow.
    i.notes = 'a tight snap and prick, a squeezing creak and a falling, notch-swept dyad (weakening)'

    # --- block -------------------------------------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.5)
    thorn, soil = scrape(12180, length=0.12, f=2800)
    b.hit('thorns grate on the ward', 0.0, N(dsp.hp(foley.knock(m, 0.0, 12181, f=2500, decay=0.005), 1200)) * 0.6,
          el.mix(0.5 * thorn, 0.5 * N(foley.glass(m, 0.0, 1380, 12182, decay=0.12))), np.zeros(1), space=space,
          send=0.2)
    b.add(N(foley.wood(b.n, b.frame('Prickly knot impact', 1), 700, 12183, decay=0.01)), gain=0.15)
    b.notes = 'thorns scrape a ward, which rings; the second knot frame only taps'

    # --- recovery ----------------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    v.add(foley.creak(n, dsp.ramp(n, [(0, 45), (v.length, 18)]), 12190, formants=(330, 820, 1900), q=6,
                      gain_env=dsp.swell(n, 0.0, 0.04, v.length - 0.03, 1.0)), gain=0.3)
    v.add(N(foley.gravel(n, dsp.swell(n, 0.0, 0.05, v.length * 0.8) * 500, 12191)), gain=0.2)
    v.beat('grip settles', 0.0, s.tl.recovery, verify=False)
    v.tail_fade = 0.05
    v.notes = 'the knot creaks as it settles; soil trickles'

    # --- persistent status ---------------------------------------------------------
    h = s.cue('status-hit')
    m = dsp.samples(0.4)
    thorn, _ = scrape(12200, length=0.1, f=3000)
    h.hit('thorns squeeze', 0.0, N(dsp.hp(foley.knock(m, 0.0, 12201, f=3200, decay=0.004), 1800)) * 0.35,
          el.mix(0.6 * thorn, 0.7 * N(foley.creak(m, dsp.ramp(m, [(0, 130), (0.25, 60)]), 12202, q=7,
                                                   gain_env=dsp.ad(m, 0.003, 0.11)))), np.zeros(1),
          space=space, send=0.15)
    h.notes = 'the knot squeezes as a weakened attack is spent'
    e = s.cue('status-exit')
    m = e.n
    e.add(N(foley.crumple(m, dsp.swell(m, 0.0, 0.1, 0.5) * 1800, 12210, lo=700, hi=6000)), gain=0.4)
    e.hit('briars wither', 0.02, N(dsp.hp(foley.wood_snap(m, 0.0, 12211, f0=540, size=0.5), 900)) * 0.5,
          np.zeros(1), np.zeros(1), gain=0.6, duck=False)
    e.tail_fade = 0.08
    e.notes = 'the briars dry and crumble'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
