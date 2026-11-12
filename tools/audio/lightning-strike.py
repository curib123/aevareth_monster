"""Lightning Strike (Electric, Ranged): a storm gathers over the enemy, a golden bolt descends and
strikes with a thunderclap, leaving residual static.

Beats from Prefabs/Skills/electric-lightning-strike.prefab:
  charge   six storm frames over the enemy (0.02-0.26) pulse with charge while the rumble and hum rise
  release  the bolt forms and descends on six frames (0.49-0.60); the camera shake ramps from 0.69,
           so the sound inhales into the strike
  impact   the largest ranged hit (shake 14): crack, thunder body, discharge; the impact frames
           crackle after it
  block    the bolt cracks against a ward and buzzes away
  recovery residual static fizzes out
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'electric-lightning-strike'
N = el.norm


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.55, 15101, low_rt=0.75, high_rt=0.3, brightness=8000)   # Open sky over the arena.

    # --- charge -------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    rumble = dsp.lp(dsp.noise(n, 15110, 'brown'), 300) * dsp.swell(n, 0.0, c.length, c.length + 0.2, 1.4)
    c.add(N(dsp.saturate(N(rumble), 1.8)), gain=0.4)
    hum = el.hum(n, dsp.ramp(n, [(0, 82), (c.length, 164)], 'exp'), 15111) * dsp.swell(n, 0.1, c.length, c.length + 0.1, 1.2)
    c.add(N(hum), gain=0.22)
    c.add(foley.crackle(n, dsp.ramp(n, [(0, 30), (c.length, 1400)], 'exp'), 15112), gain=0.2)
    for k in range(6):
        m = dsp.samples(0.3)
        spark = el.zap(m, 0.0, 15120 + k, 5600 - 300 * k, 1500, 0.03, index=2.5)
        flick = el.discharge(m, 0.0, 0.06, 15120 + k, density=3000)
        thrum = foley.thump(m, 0.0, 70 + 6 * k, 15126 + k, drop=1.4, decay=0.06, harmonics=0.5, click=0.2)
        c.hit('storm frame %d' % (k + 1), c.frame('Electric buildup', k), N(spark) * 0.6,
              N(thrum) * 0.5 + N(flick) * 0.4, np.zeros(1), space=space, send=0.25, gain=0.5 + 0.06 * k, duck=k > 0)
    c.notes = 'rolling rumble, hum and static rising; a flicker of discharge on each storm frame'

    # --- release ------------------------------------------------------------
    r = s.cue('release')
    n = r.n
    shake = r.at(0.69)
    sizzle = foley.crackle(n, dsp.ramp(n, [(0, 1500), (r.length, 4200)], 'exp'), 15130)
    zz = dsp.ring_mod(dsp.bp(dsp.noise(n, 15131), dsp.ramp(n, [(0, 1800), (r.length, 3600)], 'exp'), 1.4), 120.0, 0.7)
    r.add(sizzle * dsp.swell(n, 0.0, r.length * 0.6, r.length + 0.01, 1.0), gain=0.3)
    r.add(N(zz) * dsp.swell(n, 0.0, r.length, r.length + 0.01, 1.3), gain=0.25)
    for k in range(6):
        when = r.frame('Golden bolt', k)
        r.add(el.zap(n, when, 15140 + k, 6400 - 600 * k, 1600, 0.04, index=2.0), gain=0.18 + 0.03 * k)
    r.hit('bolt forms', 0.0, N(el.snap(dsp.samples(0.2), 0.0, 15146, size=0.5)) * 0.7, np.zeros(1), np.zeros(1),
          gain=0.6, duck=False)
    # The strike inhales: a reversed thunder tail that peaks exactly at contact, with the shake ramp.
    r.add(el.suck(n, r.length, r.length - shake + 0.03, 15147, space, lo=200, hi=5000), gain=0.45)
    r.add(N(dsp.lp(dsp.noise(n, 15148, 'brown'), 260)) * dsp.swell(n, shake - 0.05, r.length, r.length + 0.005, 2.0),
          gain=0.35)
    r.notes = 'sizzling bolt with a zap per descent frame, then a reversed-thunder inhale into the strike'

    # --- impact -------------------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(0.7)
    crack = el.snap(m, 0.0, 15150, size=1.6)
    thunder = el.thunder(m, 0.0, 15151, size=1.15, ir=space)
    boom = foley.thump(m, 0.0, 74, 15152, drop=2.8, decay=0.11, harmonics=0.7, click=0.6)
    burst = el.discharge(m, 0.0, 0.3, 15153, density=5200)
    zap = el.zap(m, 0.0, 15154, 7000, 300, 0.16, index=5.0)
    roll = dsp.shimmer_space(N(thunder), space, dsp.ramp(m, [(0, -20), (0.7, -90)]), wet_hp=120, wet_lp=4000) * \
        dsp.ad(m, 0.02, 0.15)
    i.hit('lightning strike', 0.0, 0.6 * N(crack), 0.95 * N(boom) + 0.8 * N(thunder) + 0.5 * N(burst) + 0.3 * N(zap),
          0.5 * N(roll), space=space, send=0.15)
    for k in (1, 2, 3):
        when = i.frame('Lightning impact', k)
        i.add(el.discharge(n, when, 0.06, 15160 + k, density=2400), gain=0.16 / k)
    i.trim = 1.0            # The heaviest ranged strike (shake 14).
    i.notes = 'thunderclap: crack, pitch-dropping boom, thunder roll (reverb then a downward shift) and discharge'

    # --- block --------------------------------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.6)
    crack = el.snap(m, 0.0, 15170, size=1.0)
    ward = foley.glass(m, 0.0, 1260, 15171, decay=0.18) + 0.5 * foley.glass(m, 0.0, 1910, 15172, decay=0.12)
    buzz = dsp.ring_mod(dsp.bp(dsp.saw(dsp.ramp(m, [(0, 240), (0.4, 120)], 'exp'), m), 1200, 0.8), 60.0, 0.5) * \
        dsp.ad(m, 0.004, 0.09)
    b.hit('bolt meets the ward', 0.0, N(crack) * 0.8, 0.55 * N(ward) + 0.4 * N(buzz) +
          0.35 * N(foley.thump(m, 0.0, 95, 15173, drop=1.6, decay=0.05)), np.zeros(1), space=space, send=0.2)
    b.notes = 'a cracking bolt deflected by a ringing ward, buzzing away'

    # --- recovery -----------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    v.add(el.discharge(n, 0.0, v.length * 0.75, 15180, density=1100), gain=0.35)
    v.add(N(dsp.lp(dsp.noise(n, 15181, 'brown'), 220)) * dsp.swell(n, 0.0, 0.01, v.length * 0.8, 1.0), gain=0.25)
    v.add(N(el.zap(n, v.length * 0.4, 15182, 2800, 220, 0.12, index=1.4)), gain=0.2)
    v.beat('static fades', 0.0, s.tl.recovery, verify=False)
    v.tail_fade = 0.05
    v.notes = 'residual static and the last of the thunder fade'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
