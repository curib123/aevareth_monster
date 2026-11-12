"""Pressure Needle (Water, Ranged, piercing): the monster rises on gathering water, condenses it
into a pressurised needle, fires it as a jet and the needle bursts into a precision splash.

Beats from Prefabs/Skills/water-pressure-needle.prefab:
  charge   2.4 s: the monster lifts (lift 125 by 0.10) on rising water; condensing water swirls
           with the looping 4-frame sprite (one turn every 0.444 s) while bubbles grow denser and
           smaller (higher); the needle forms at 0.40 and the pressure whistle climbs to release
  release  a pressurised jet at 0.60, the needle whistling to contact
  impact   a precision splash at 0.725 (shake 3.5): water slap, needle puncture, bubbles; droplets
           follow the eight splash frames
  block    the needle bursts into spray on a ward
  recovery drips while the monster descends (lift 100 -> 0) and settles
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'water-pressure-needle'
N = el.norm


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.5, 14101, low_rt=0.5, high_rt=0.32, brightness=7000)
    tl = s.tl

    # --- charge -------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    lift = c.at(0.10)
    forms = c.at(0.40)
    c.add(foley.whoosh(n, 0.0, lift * 0.8, lift + 0.3, 14110, f_lo=260, f_hi=1500, q=0.8), gain=0.3)
    c.add(el.flow(n, 0.05, c.length + 0.3, 14111, f_lo=420, f_hi=2000, rate=2.0), gain=0.3)
    # The condensing sprite loops every four frames: the swirl surges in time with it.
    loop = 4 / (tl.sprite('Condensing water')['fps'])
    swirl = 0.6 + 0.4 * np.sin(dsp.TAU * dsp.times(n) / loop - np.pi / 2)
    c.x *= np.where(dsp.times(n) > 0.08, 0.75 + 0.25 * swirl, 1.0)
    rate = dsp.ramp(n, [(0, 8), (lift, 30), (forms, 90), (c.length, 150)])
    small = foley.bubbles(n, rate, 14112, r_min=0.5, r_max=2.6, rise=0.18)
    deep = foley.bubbles(n, rate * 0.25, 14113, r_min=2.5, r_max=5.0)
    c.add(N(small), gain=0.32)
    c.add(N(deep), gain=0.22)
    hiss = dsp.hp(dsp.noise(n, 14114, 'pink'), 2500) * dsp.swell(n, forms - 0.3, c.length, c.length + 0.02, 2.0)
    c.add(N(hiss), gain=0.12)
    pressure = dsp.svf(dsp.noise(n, 14115), dsp.ramp(n, [(forms, 1900), (c.length, 4200)], 'exp'), 22.0, 'bp_norm')
    pressure = N(pressure) * dsp.swell(n, forms, c.length, c.length + 0.01, 1.8)
    hum = dsp.sine(dsp.ramp(n, [(0, 82), (c.length, 123)], 'exp'), n) * dsp.swell(n, 0.0, c.length, c.length + 0.1, 1.0)
    c.add(pressure, gain=0.22)
    c.add(N(dsp.saturate(hum, 2.0)), gain=0.12)
    m = dsp.samples(0.4)
    squeeze = foley.bubble(m, 0.0, 0.7, rise=0.9) + 0.6 * foley.bubble(m, 0.006, 1.1, rise=0.7)
    shlick = el.jet(m, 0.0, 0.12, 14116, f_from=2600, f_to=5400)
    c.hit('needle forms', forms, N(squeeze) * 0.8, N(shlick) * 0.45, np.zeros(1), space=space, send=0.2, gain=0.75)
    c.notes = ('lift whoosh, swirling flow surging with the 4-frame loop, bubbles growing denser and higher, '
               'the needle forming with a squeeze, a climbing pressure whistle')

    # --- release ------------------------------------------------------------
    r = s.cue('release')
    n = r.n
    m = dsp.samples(0.5)
    burst = el.jet(m, 0.0, 0.22, 14120, f_from=3200, f_to=6800)
    pop = foley.bubble(m, 0.0, 0.5, rise=1.2) + dsp.hp(foley.knock(m, 0.0, 14121, f=2800, decay=0.004), 1500)
    r.hit('jet fires', 0.0, N(pop), N(burst) * 0.8, np.zeros(1), space=space, send=0.1, duck=False)
    centre = dsp.ramp(n, [(0, 4200), (r.length, 7400)], 'exp')
    whistle = dsp.svf(dsp.noise(n, 14122), centre, 20.0, 'bp_norm') * dsp.swell(n, 0.02, r.length, r.length + 0.01, 1.5)
    r.add(N(whistle), gain=0.4)
    r.add(N(foley.bubbles(n, dsp.ramp(n, [(0, 120), (r.length, 30)]), 14123, r_min=0.4, r_max=1.2)), gain=0.15)
    r.notes = 'a pressurised jet with a pop, then the needle whistling to the target'

    # --- impact -------------------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(1.0)
    slap = foley.splash(m, 0.0, 14130, size=1.1, droplets=0)
    puncture = dsp.hp(foley.knock(m, 0.0, 14131, f=3200, decay=0.003), 1800)
    weight = foley.thump(m, 0.0, 105, 14132, drop=1.9, decay=0.06, harmonics=0.6)
    wet = dsp.shimmer_space(N(slap), space, 70.0, wet_hp=500) * dsp.ad(m, 0.01, 0.2)
    body_bubbles = foley.bubbles(m, dsp.swell(m, 0.0, 0.01, 0.3) * 260, 14133, r_min=1.5, r_max=5.0)
    i.hit('precision splash', 0.0, 0.45 * N(puncture) + 0.4 * N(slap),
          0.85 * N(weight) + 0.6 * N(dsp.lp(slap, 2500)) + 0.45 * N(body_bubbles), 0.35 * N(wet), space=space, send=0.2)
    g = dsp.rng(14140)
    for k in range(1, 8):
        when = i.frame('Precision splash', k)
        if when > i.length - 0.12:
            break
        for d in range(2):
            foley.drip(n, when + g.uniform(0, 0.03), g.uniform(0.7, 1.6), gain=0.5 / (1 + 0.35 * k), out=i.x)
    i.trim = -1.0
    i.notes = 'water slap, needle puncture and weight; reverb shifted up for glassy water; droplets on the splash frames'

    # --- block --------------------------------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.6)
    spray = foley.splash(m, 0.0, 14150, size=0.6, droplets=6, spread=0.2)
    fizz = foley.fizz(m, dsp.swell(m, 0.0, 0.01, 0.25) * 6000, 14151, lo=3500)
    ward = foley.glass(m, 0.0, 1520, 14152, decay=0.14)
    b.hit('needle bursts on the ward', 0.0, 0.6 * N(dsp.hp(spray, 1500)) + 0.5 * N(ward), 0.5 * N(spray) + 0.3 * N(fizz),
          np.zeros(1), space=space, send=0.2)
    b.notes = 'the needle bursts into spray against a ringing ward'

    # --- recovery -----------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    v.add(foley.whoosh(n, 0.0, v.length * 0.5, v.length - 0.02, 14160, f_lo=220, f_hi=900, q=0.7), gain=0.2)
    g = dsp.rng(14161)
    for k in range(9):
        foley.drip(n, 0.03 + k * 0.075 + g.uniform(0, 0.03), g.uniform(0.8, 2.0), gain=0.55 / (1 + 0.15 * k), out=v.x)
    land = v.length - 0.14
    m = dsp.samples(0.12)
    settle = foley.splash(m, 0.0, 14162, size=0.35, droplets=2, spread=0.05)
    v.hit('settles', land, N(settle) * 0.4, np.zeros(1), np.zeros(1), gain=0.45, duck=False, verify=False)
    v.notes = 'drips while the monster descends; a soft splash as it settles'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
