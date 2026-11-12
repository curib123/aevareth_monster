"""Skyfang Blitz (Air, Direct): wind gathers underfoot, the monster leaps and vanishes inside a
spinning tornado, bursts out of the funnel and dive-kicks the enemy with a sonic boom.

Beats from Prefabs/Skills/air-skyfang-blitz.prefab:
  charge   four wind frames (0.02-0.18); crouch (lift -14 at 0.14) and leap (to lift 300 by 0.30);
           the tornado forms (0.30) and the monster vanishes inside it (opacity 0 by 0.37); the funnel
           spins (0.38-0.56)
  release  the funnel bursts open at 0.56, the monster reappears (0.585) and dives (lift 340 -> 0)
  impact   the kick and sonic boom at 0.70 (shake 16, recoil 34); the boom's rings expand on its
           later frames
  block    the kick is cushioned by a ward
  recovery wind wisps disperse. The monster holds its contact pose until the cast ends, so there
           is no return whoosh.
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'air-skyfang-blitz'
N = el.norm


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.65, 16101, low_rt=0.5, high_rt=0.45, brightness=9000,
                    early=((0.021, 0.3), (0.043, 0.22), (0.067, 0.15)))       # Open sky: sparse, late reflections.

    # --- charge ---------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    crouch, leap, forms, vanish, spin = c.at(0.14), c.at(0.30), c.at(0.30), c.at(0.37), c.at(0.38)
    c.add(el.gust(n, 0.0, crouch, leap, 16110, f_lo=300, f_hi=1800), gain=0.3)
    c.add(el.gust(n, crouch, leap - 0.05, forms + 0.12, 16111, f_lo=500, f_hi=4200, q=1.2), gain=0.35)
    c.add(el.tornado(n, forms, c.length + 0.15, 16112, f_lo=380, f_hi=2600, spin=5.5), gain=0.55)
    c.add(el.suck(n, vanish, vanish - c.at(0.32), 16113, space, lo=1500, hi=9000), gain=0.25)
    for k in range(4):
        m = dsp.samples(0.25)
        puff = el.gust(m, 0.0, 0.025, 0.14, 16120 + k, f_lo=700, f_hi=3600, q=1.4)
        tick = dsp.hp(foley.crumple(m, dsp.swell(m, 0, 0.002, 0.02) * 9000, 16125 + k, lo=2500), 1500) + \
            0.8 * dsp.hp(foley.knock(m, 0.0, 16129 + k, f=3200, decay=0.003), 2000)
        c.hit('wind frame %d' % (k + 1), c.frame('Wind gathers', k), N(tick) * 0.6, N(puff) * 0.5, np.zeros(1),
              space=space, send=0.15, gain=0.45 + 0.08 * k, duck=False)
    m = dsp.samples(0.4)
    push = foley.knock(m, 0.0, 16130, f=600, decay=0.02) + 0.6 * foley.gravel(m, dsp.swell(m, 0, 0.004, 0.08) * 1600, 16131)
    c.hit('push-off', crouch, N(dsp.hp(push, 300)) * 0.7, N(el.gust(m, 0.0, 0.05, 0.3, 16132, f_lo=300, f_hi=2400)) * 0.5,
          np.zeros(1), space=space, send=0.15, gain=0.7)
    m = dsp.samples(0.4)
    fwomp = el.pressure_burst(m, 0.0, 16133, f0=85, size=0.6)
    c.hit('tornado forms', forms, N(dsp.hp(fwomp, 400)) * 0.6,
          N(el.gust(m, 0.0, 0.04, 0.3, 16134, f_lo=400, f_hi=3000)) * 0.6, np.zeros(1), space=space, send=0.2, gain=0.75)
    c.beat('vanish into the funnel', vanish, 0.37, verify=False)
    c.beat('funnel spins', spin, 0.38, verify=False)
    c.notes = 'gusts and puffs on the wind frames, push-off, leap, tornado forming, a reverse swish as the monster vanishes'

    # --- release: burst and dive -------------------------------------------------
    r = s.cue('release')
    n = r.n
    m = dsp.samples(0.3)
    burst = el.pressure_burst(m, 0.0, 16140, f0=95, size=0.7)
    r.hit('funnel bursts', 0.0, N(burst), N(el.gust(m, 0.0, 0.02, 0.2, 16141, f_lo=600, f_hi=5000)) * 0.6,
          np.zeros(1), space=space, send=0.15, duck=False)
    reappear = r.at(0.585)
    r.add(N(foley.whoosh(n, reappear - 0.01, reappear + 0.015, reappear + 0.08, 16142, f_lo=2500, f_hi=7000, q=2)),
          gain=0.3)
    dive = dsp.svf(dsp.noise(n, 16143), dsp.ramp(n, [(0, 5200), (r.length, 1300)], 'exp'), 6.0, 'bp_norm')
    dive += 0.25 * dsp.sine(dsp.ramp(n, [(0, 3100), (r.length, 900)], 'exp'), n)
    rush = el.gust(n, 0.03, r.length, r.length + 0.03, 16144, f_lo=300, f_hi=3200, q=0.8)
    r.add(N(dive) * dsp.swell(n, 0.02, r.length, r.length + 0.01, 1.4), gain=0.5)
    r.add(rush, gain=0.45)
    r.notes = 'the funnel bursts with a pressure pop, a shk as the monster reappears, a falling dive whistle'

    # --- impact: kick and sonic boom ----------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(0.75)
    kick = el.mix(foley.knock(m, 0.0, 16150, f=1100, decay=0.012),
                  0.7 * dsp.hp(dsp.noise(dsp.samples(0.006), 16151), 2000) * np.linspace(1, 0, dsp.samples(0.006)))
    boom = el.pressure_burst(m, 0.0, 16152, f0=62, size=1.4)
    blast = el.gust(m, 0.0, 0.015, 0.4, 16153, f_lo=500, f_hi=5200, q=0.7)
    blades = sum(el.blade(m, 0.03 + 0.05 * k, 16154 + k, 7600 - 700 * k, 2600, 0.14) for k in range(3))
    shards = dsp.shimmer_space(N(blades), space, dsp.ramp(m, [(0, 60), (0.7, 220)]), wet_hp=1500)
    i.hit('kick and sonic boom', 0.0, N(kick), 0.9 * N(boom) + 0.55 * N(blast),
          0.3 * N(blades) + 0.25 * N(shards) * dsp.ad(m, 0.01, 0.15), space=space, send=0.18)
    for k in (1, 2):
        when = i.frame('Sonic boom', k)
        mm = dsp.samples(0.3)
        ripple = el.pressure_burst(mm, 0.0, 16160 + k, f0=58 - 4 * k, size=0.8)
        i.hit('boom ring %d' % (k + 1), when, N(dsp.hp(ripple, 600)) * 0.5, N(ripple) * 0.5,
              np.zeros(1), space=space, send=0.2, gain=0.45 / k)
    i.trim = 1.0            # The heaviest air strike (shake 16).
    i.notes = 'a kick crack, an N-wave sonic boom and a wind blast, wind-blade shards; pressure rings on the boom frames'

    # --- block --------------------------------------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.6)
    muffled = foley.thump(m, 0.0, 110, 16170, drop=1.5, decay=0.05, harmonics=0.4, click=0.5)
    ward = foley.glass(m, 0.0, 1180, 16171, decay=0.16)
    deflect = el.gust(m, 0.0, 0.02, 0.3, 16172, f_lo=1200, f_hi=4800, q=1.4)
    b.hit('kick cushioned by the ward', 0.0, N(foley.knock(m, 0.0, 16173, f=900, decay=0.01)),
          0.6 * N(muffled) + 0.45 * N(ward) + 0.35 * N(deflect), np.zeros(1), space=space, send=0.2)
    b.notes = 'a muffled kick, a ringing ward and the wind glancing away'

    # --- recovery -----------------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    for k in range(3):
        v.add(el.blade(n, 0.02 + 0.07 * k, 16180 + k, 5200 - 600 * k, 2200, 0.16), gain=0.18 / (1 + 0.4 * k))
    v.add(el.gust(n, 0.0, 0.06, v.length - 0.02, 16183, f_lo=400, f_hi=1800, q=0.8), gain=0.35)
    v.beat('wisps disperse', 0.0, s.tl.recovery, verify=False)
    v.tail_fade = 0.05
    v.notes = 'the last wind wisps whistle away'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
