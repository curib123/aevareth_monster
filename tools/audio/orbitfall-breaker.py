"""Orbitfall Breaker (Psychic, Direct, Shatter): gravity rings gather while the monster turns
ghostly, it rushes along a curved orbit, lands a spiral strike, a crescent sweep and a gravity smash
that breaks shields, then the rings collapse and it returns along a lower arc and reforms.

Beats from Prefabs/Skills/psychic-orbitfall-breaker.prefab (caster animates after contact):
  charge   four ring frames (0.03-0.218) pulse; the monster ghosts to 0.38 opacity
  release  the orbital rush (0.28-0.56) rising to the top of the arc (lift 110 at 0.40) and
           diving into contact
  impact   spiral strike at 0.56 (shake 8); the crescent sweep starts at 0.62 and connects at the
           recoil key 0.635; the monster rises (0.66-0.70) and the gravity smash lands at 0.72
           (shake 16, recoil 38)
  block    the same three beats deflected
  recovery the rings collapse (0.82, 0.87); the monster returns along a lower arc (0.84-0.95)
           and reforms (0.84-0.94)
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'psychic-orbitfall-breaker'
N = el.norm


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.6, 17101, low_rt=0.6, high_rt=0.4, brightness=8000)

    # --- charge ---------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    f = dsp.ramp(n, [(0, 110), (c.length, 147)], 'exp')
    drone = dsp.sine(f, n) + 0.8 * dsp.sine(f * 1.5 * 1.004, n)
    drone = dsp.ring_mod(drone, dsp.ramp(n, [(0, 3.0), (c.length, 9.0)]), 0.55)            # Orbiting wobble.
    drone = dsp.freq_shift(drone, dsp.ramp(n, [(0, 0), (c.length, 55)]))                   # Rising, otherworldly.
    c.add(N(drone) * dsp.swell(n, 0.0, c.length, c.length + 0.05, 1.2), gain=0.35)
    c.add(el.hollow(n, c.at(0.04), c.length, 17110, f0=73.4, notch_from=600, notch_to=2600), gain=0.2)
    for k in range(4):
        m = dsp.samples(0.3)
        ping = el.psi_pulse(m, 0.0, 17120 + k, f0=520 * 1.12 ** k, ring=150 + 30 * k, length=0.14, shift=-200)
        click = dsp.hp(foley.glass(m, 0.0, 2600 * 1.08 ** k, 17125 + k, decay=0.03), 1500)
        c.hit('ring %d gathers' % (k + 1), c.frame('Gravity rings', k), N(click) * 0.6, N(ping) * 0.6, np.zeros(1),
              space=space, send=0.3, gain=0.55 + 0.1 * k, duck=k > 0)
    c.notes = 'a ring-modulated, upward-shifting gravity drone; a psychic ping on each ring frame'

    # --- release: the orbital rush ----------------------------------------------
    r = s.cue('release')
    n = r.n
    top = r.at(0.40)
    r.add(el.warp(n, 0.0, r.length, 17130, f_from=180, f_to=720, ring=70, shift_to=-120), gain=0.3)
    whoosh = foley.whoosh(n, 0.0, top, r.length + 0.02, 17131, f_lo=280, f_hi=2600, q=1.0)
    whoosh = dsp.freq_shift(whoosh, dsp.ramp(n, [(0, 0), (top, 90), (r.length, -60)]))       # Doppler-like bend.
    r.add(whoosh, gain=0.5)
    m = dsp.samples(0.3)
    push = el.psi_pulse(m, 0.0, 17132, f0=330, ring=90, length=0.12, shift=200)
    r.hit('orbital launch', 0.0, N(dsp.hp(foley.knock(m, 0.0, 17133, f=1800, decay=0.006), 1000)) * 0.6, N(push) * 0.6,
          np.zeros(1), space=space, send=0.2, duck=False)
    r.beat('top of the arc', top, 0.40, verify=False)
    r.notes = 'a ring-modulated warp and a whoosh bending up to the top of the arc and down into contact'

    # --- impact: three strikes -----------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(0.5)
    snap = dsp.ring_mod(dsp.hp(dsp.noise(dsp.samples(0.012), 17140), 1500) * dsp.ad(dsp.samples(0.012), 0.0003, 0.003),
                        2900, 0.8)
    spiral = dsp.freq_shift(dsp.sine(dsp.ramp(m, [(0, 900), (0.2, 1600)], 'exp'), m) * dsp.ad(m, 0.002, 0.06),
                            dsp.ramp(m, [(0, 0), (0.2, 260)]))
    knock = foley.knock(m, 0.0, 17141, f=760, decay=0.02) + 0.6 * foley.thump(m, 0.0, 115, 17142, drop=1.8, decay=0.05)
    i.hit('spiral strike', 0.0, N(snap), 0.55 * N(knock) + 0.4 * N(spiral), np.zeros(1), space=space, send=0.15,
          gain=0.8)
    sweep_from, sweep_hit = i.at(0.62), i.at(0.635)
    i.add(foley.whoosh(n, sweep_from - 0.02, sweep_hit, sweep_hit + 0.08, 17150, f_lo=900, f_hi=4800, q=1.6), gain=0.35)
    m = dsp.samples(0.4)
    slash = dsp.freq_shift(foley.glass(m, 0.0, 1240, 17151, decay=0.08), dsp.ramp(m, [(0, 0), (0.15, -140)]))
    i.hit('crescent sweep', sweep_hit, N(dsp.hp(foley.knock(m, 0.0, 17152, f=2400, decay=0.005), 1200)) * 0.6,
          0.5 * N(slash) + 0.4 * N(foley.knock(m, 0.0, 17153, f=820, decay=0.02)), np.zeros(1), space=space, send=0.2,
          gain=0.75)
    rise_from, smash = i.at(0.66), i.at(0.72)
    i.add(el.suck(n, smash, smash - rise_from + 0.02, 17154, space, lo=200, hi=4000), gain=0.45)
    m = dsp.samples(0.75)
    crack = foley.stone_crack(m, 0.0, 17160, size=1.3)
    gravity = foley.thump(m, 0.0, 52, 17161, drop=3.0, decay=0.15, harmonics=0.7, click=0.5)
    boom = dsp.ring_mod(dsp.lp(dsp.noise(m, 17162, 'brown'), 500), 41.0, 0.7) * dsp.ad(m, 0.002, 0.12)
    shards = sum(foley.glass(m, 0.006 + 0.012 * k, 900 * 1.29 ** k, 17163 + k, decay=0.1, gain=0.7 / (k + 1)) for k in range(5))
    bend = dsp.shimmer_space(N(gravity) + N(shards), space, dsp.ramp(m, [(0, 0), (0.75, -160)]), wet_hp=150,
                             wet_lp=6000) * dsp.ad(m, 0.02, 0.22)
    i.hit('gravity smash', smash, 0.8 * N(dsp.hp(crack, 500)), 0.95 * N(gravity) + 0.45 * N(boom) + 0.4 * N(shards),
          0.5 * N(bend), space=space, send=0.2, gain=1.0)
    i.trim = 1.0            # The smash is the largest psychic blow (shake 16).
    i.notes = ('spiral strike (ring-mod snap, rising spiral chirp), crescent sweep (whoosh into a down-shifted ring), '
               'an inhale as the monster rises, gravity smash with a falling, space-bending tail')

    # --- block -----------------------------------------------------------------------
    b = s.cue('block')
    for k, (when, f) in enumerate(((0.56, 1500), (0.635, 1700), (0.72, 1300))):
        m = dsp.samples(0.4)
        ward = foley.glass(m, 0.0, f, 17170 + k, decay=0.14)
        pulse = el.psi_pulse(m, 0.0, 17175 + k, f0=f / 3, ring=120, length=0.1, shift=-120)
        b.hit('deflected strike %d' % (k + 1), b.at(when), N(dsp.hp(foley.knock(m, 0.0, 17180 + k, f=1600, decay=0.006), 900)) * 0.6,
              0.5 * N(ward) + 0.35 * N(pulse) + 0.3 * N(foley.thump(m, 0.0, 120, 17185 + k, drop=1.3, decay=0.04)),
              np.zeros(1), space=space, send=0.2, gain=0.6 + (0.2 if k == 2 else 0))
    b.notes = 'the three strikes ring off a ward'

    # --- recovery ---------------------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    for k in range(2):
        m = dsp.samples(0.25)
        fall = el.psi_pulse(m, 0.0, 17190 + k, f0=660 / 1.2 ** k, ring=110, length=0.12, shift=-300)
        v.hit('rings collapse %d' % (k + 1), v.frame('Rings collapse', k),
              N(dsp.hp(foley.glass(m, 0.0, 2200 / 1.15 ** k, 17192 + k, decay=0.03), 1500)) * 0.5, N(fall) * 0.6,
              np.zeros(1), space=space, send=0.3, gain=0.6 - 0.15 * k, duck=False)
    back_from, back_to, crest = v.at(0.84), v.at(0.95), v.at(0.89)
    v.add(dsp.freq_shift(foley.whoosh(n, back_from, crest, back_to, 17195, f_lo=300, f_hi=1900, q=1.0),
                         dsp.ramp(n, [(back_from, 40), (back_to, -80)])), gain=0.4)
    v.add(el.riser(n, back_from, v.at(0.94), 17196, 600, 3600, q=2.0), gain=0.2)
    v.add(dsp.partials([293.7, 440, 587.3], [1, 0.6, 0.4], [0.05, 0.04, 0.03], n, at=v.at(0.94), seed=17197), gain=0.18)
    v.notes = 'falling pings as the rings collapse, a curved return whoosh, a soft reform swell and chime'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
