"""Lightning Dash (Electric, Direct): the monster crouches and charges, dashes across the arena as
a streak of lightning and strikes with a thunderburst that leaves residual sparks.

Beats from Prefabs/Skills/electric-lightning-dash.prefab:
  charge   four charge frames (0.04-0.15) spark; the monster crouches (lift -8 at 0.20) and pulls
           back (advance -0.07 at 0.34) while the capacitor whine climbs
  release  the dash (advance 0 -> 1 over 0.34-0.52) launched by a thunder crack
  impact   thunderburst at 0.52 (shake 4.5, recoil 38) with discharge on the burst frames, then the
           residual-spark frames (0.74-0.98)
  block    the strike crackles against a ward
  recovery static fizzles out. The monster holds its contact pose until the cast ends, so there
           is no return whoosh (no visible return to sound).
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'electric-lightning-dash'
N = el.norm


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.32, 9101, low_rt=0.3, high_rt=0.22, brightness=9000,
                    early=((0.007, 0.55), (0.013, 0.45), (0.019, 0.35), (0.031, 0.25)))  # A small metallic room.

    # --- charge ---------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    crouch = c.at(0.20)
    carrier = dsp.ramp(n, [(0, 190), (crouch, 420), (c.length, 1250)], 'exp')
    whine = dsp.fm(carrier, 2.01, dsp.ramp(n, [(0, 0.6), (c.length, 2.4)]), n) * dsp.swell(n, 0.0, c.length, c.length + 0.01, 1.6)
    hum = el.hum(n, dsp.ramp(n, [(0, 98), (c.length, 196)], 'exp'), 9110) * dsp.swell(n, 0.0, 0.25, c.length + 0.05, 1.0)
    sparks = foley.crackle(n, dsp.ramp(n, [(0, 60), (crouch, 500), (c.length, 2400)], 'exp'), 9111)
    c.add(N(whine), gain=0.32)
    c.add(N(hum), gain=0.3)
    c.add(sparks, gain=0.3)
    for k in range(4):
        m = dsp.samples(0.2)
        spark = el.zap(m, 0.0, 9120 + k, f_from=6800 - 500 * k, f_to=2200, length=0.04)
        crack = foley.crackle(m, dsp.swell(m, 0, 0.002, 0.05) * 3500, 9125 + k)
        c.hit('charge frame %d' % (k + 1), c.frame('Lightning charge', k), N(spark) * 0.6, N(crack) * 0.5,
              np.zeros(1), space=space, send=0.15, gain=0.55 + 0.1 * k, duck=k > 0)
    m = dsp.samples(0.25)
    tension = foley.creak(m, dsp.ramp(m, [(0, 90), (0.25, 160)]), 9130, formants=(900, 2100, 4200), q=8) * \
        dsp.ad(m, 0.004, 0.06)
    c.hit('crouch', crouch, N(dsp.hp(foley.knock(m, 0, 9131, f=1500, decay=0.006), 800)) * 0.5, N(tension) * 0.4,
          np.zeros(1), gain=0.5)
    c.notes = 'FM capacitor whine and hum rising, crackle density building, a spark on each charge frame'

    # --- release: the dash -----------------------------------------------------
    r = s.cue('release')
    n = r.n
    m = dsp.samples(0.35)
    launch = el.snap(m, 0.0, 9140, size=0.9)
    streak = foley.whoosh(n, 0.0, r.length * 0.75, r.length + 0.02, 9141, f_lo=900, f_hi=6500, q=1.4)
    buzz = dsp.ring_mod(dsp.bp(dsp.saw(dsp.ramp(n, [(0, 160), (r.length, 260)]), n), 1400, 0.8), 87.0, 0.6)
    trail = foley.crackle(n, dsp.ramp(n, [(0, 2200), (r.length, 1200)]), 9142)
    r.add(N(streak) * 0.7 + N(buzz) * 0.25 * dsp.swell(n, 0, 0.08, r.length + 0.02, 1.0), gain=0.75)
    r.add(trail * dsp.swell(n, 0, 0.02, r.length, 1.0), gain=0.25)
    r.hit('thunder-crack launch', 0.0, N(launch), N(el.zap(m, 0.0, 9143, 4800, 600, 0.08)) * 0.5, np.zeros(1),
          space=space, send=0.12, duck=False)
    r.notes = 'thunder-crack launch, then a ring-modulated zap that rushes with the dash'

    # --- impact ---------------------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(1.0)
    snap = el.snap(m, 0.0, 9150, size=1.2)
    punch = foley.thump(m, 0.0, 92, 9151, drop=2.4, decay=0.085, harmonics=0.7, click=0.5)
    knock = foley.knock(m, 0.0, 9152, f=850, decay=0.025)
    burst = el.discharge(m, 0.0, 0.22, 9153, density=4200)
    zap = el.zap(m, 0.003, 9154, 5200, 380, 0.12, index=4.0)
    plate = dsp.shimmer_space(N(burst) + 0.6 * N(punch), space, dsp.ramp(m, [(0, -30), (1.0, -110)]), wet_hp=400) * \
        dsp.ad(m, 0.01, 0.16)
    i.hit('thunderburst', 0.0, N(snap), 0.8 * N(punch) + 0.45 * N(knock) + 0.5 * N(burst) + 0.35 * N(zap),
          0.4 * N(plate), space=space, send=0.15)
    for k in (1, 2, 3):
        when = i.frame('Contact thunderburst', k)
        i.add(el.discharge(n, when, 0.07, 9160 + k, density=2600), gain=0.2 / k)
    for k in range(4):
        when = i.frame('Residual sparks', k)
        i.add(foley.crackle(n, dsp.swell(n, when, when + 0.002, when + 0.05) * 1500, 9170 + k), gain=0.1 * (1 - 0.2 * k))
    i.notes = 'electric crack, punchy thump and knock, dense discharge; crackles on the burst and residual-spark frames'

    # --- block ----------------------------------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.6)
    deflect = el.snap(m, 0.0, 9180, size=0.6)
    ward = foley.glass(m, 0.0, 1480, 9181, decay=0.16) + 0.5 * foley.glass(m, 0.0, 2270, 9182, decay=0.1)
    fizz = el.discharge(m, 0.004, 0.12, 9183, density=1800)
    b.hit('dash meets the ward', 0.0, N(deflect) * 0.8, 0.6 * N(ward) + 0.3 * N(fizz) +
          0.3 * N(foley.thump(m, 0.0, 130, 9184, drop=1.4, decay=0.04)), np.zeros(1), space=space, send=0.2)
    b.notes = 'a deflected crack, a ringing ward and a short fizz'

    # --- recovery ---------------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    v.add(el.discharge(n, 0.0, v.length * 0.8, 9190, density=900), gain=0.35)
    v.add(N(el.zap(n, v.length * 0.45, 9191, 3200, 260, 0.14, index=1.6)), gain=0.25)
    hum = el.hum(n, dsp.ramp(n, [(0, 196), (v.length, 120)], 'exp'), 9192) * dsp.swell(n, 0, 0.01, v.length * 0.85, 1.0)
    v.add(N(hum), gain=0.2)
    v.beat('static fades', 0.0, s.tl.recovery, verify=False)
    v.tail_fade = 0.05
    v.notes = 'static fizzles out and the hum winds down'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
