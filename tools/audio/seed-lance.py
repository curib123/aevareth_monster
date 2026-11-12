"""Seed Lance (Land, Ranged, piercing): seeds align tip to tail while the monster rises and draws
like a bow, a heartwood launch fires a needle seed that pierces the enemy, and husks fall away.

Beats from Prefabs/Skills/grass-seed-lance.prefab:
  charge   four alignment frames (0.02-0.366) click into place; the monster rises (lift 38 at 0.129)
           and the draw creaks with rising tension
  release  bowstring twang on the two launch frames (0.481, 0.507); a thin whistle accelerates down
           the slipstream (0.532-0.70)
  impact   a hard puncture at 0.70 (shake 3.5) with a ring that passes through (it ignores half
           the defence), echoed on the puncture-ring frames
  block    the seed ricochets off a ward
  recovery three husk frames (0.819-0.939) patter down while the monster settles
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'grass-seed-lance'
N = el.norm


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.4, 13101, low_rt=0.45, high_rt=0.25, brightness=7500)

    # --- charge -------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    rise = c.at(0.129)
    c.add(foley.whoosh(n, 0.0, rise * 0.7, rise + 0.25, 13110, f_lo=300, f_hi=1600, q=0.8), gain=0.3)
    draw = foley.creak(n, dsp.ramp(n, [(0, 16), (c.length, 70)], 'exp'), 13111, formants=(230, 640, 1500), q=7,
                       gain_env=dsp.swell(n, 0.2, c.length, c.length + 0.05, 1.3))
    c.add(draw, gain=0.3)
    tension = dsp.sine(dsp.ramp(n, [(0, 196), (c.length, 392)], 'exp'), n)
    tension = dsp.ring_mod(tension, 6.0, 0.3) * dsp.swell(n, 0.5, c.length, c.length + 0.01, 2.2)
    c.add(N(tension), gain=0.1)
    c.add(N(foley.leaves(n, dsp.ramp(n, [(0, 80), (c.length, 260)]), 13112, bright=1.2)), gain=0.12)
    for k in range(4):
        m = dsp.samples(0.3)
        click = foley.seed_tap(m, 0.0, 1180 * 1.12 ** k, 13120 + k)
        lock = foley.wood(m, 0.004, 520 * 1.12 ** k, 13125 + k, decay=0.02)
        c.hit('seed %d aligns' % (k + 1), c.frame('Seeds align', k), N(click) * 0.7, N(lock) * 0.45, np.zeros(1),
              space=space, send=0.2, gain=0.55 + 0.1 * k, duck=k > 0)
    c.notes = 'a rising lift, four seed clicks locking in a rising line, a bow-draw creak and tension tone'

    # --- release ------------------------------------------------------------
    r = s.cue('release')
    n = r.n
    m = dsp.samples(0.5)
    string = el.pluck(m, 0.0, 110, 13130, decay=0.18, bright=0.75, partial_count=12)
    string = dsp.freq_shift(string, dsp.ramp(m, [(0, 18), (0.08, 0)]))       # The slack string's pitch drop.
    snap = foley.wood_snap(m, 0.0, 13131, f0=760, size=0.5)
    r.hit('heartwood launch', 0.0, 0.8 * N(snap), 0.7 * N(string), np.zeros(1), space=space, send=0.12, duck=False)
    m = dsp.samples(0.3)
    bow_tap = dsp.hp(foley.wood(m, 0.0, 1250, 13134, decay=0.008), 900)
    r.hit('string thrums', r.frame('heartwood launch', 1), N(bow_tap) * 0.7,
          N(el.pluck(m, 0.0, 220, 13132, decay=0.08, bright=0.6)) * 0.5, np.zeros(1), gain=0.5)
    start = r.at(0.532)
    centre = dsp.ramp(n, [(0, 2600), (start, 3400), (r.length, 6200)], 'exp')
    whistle = dsp.svf(dsp.noise(n, 13133), centre, 14.0, 'bp_norm') + 0.3 * dsp.sine(centre, n)
    flight = np.clip((dsp.times(n) - start) / max(r.length - start, 1e-3), 0, 1)
    whistle *= np.clip(dsp.times(n) / 0.04, 0, 1) * (0.35 + 0.65 * flight ** 1.6)
    r.add(N(whistle), gain=0.45)
    r.notes = 'bowstring twang and heartwood snap, a second thrum, a thin whistle accelerating to the target'

    # --- impact -------------------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(0.9)
    puncture = foley.seed_tap(m, 0.0, 2200, 13140) + 0.8 * dsp.hp(foley.knock(m, 0.0, 13141, f=3000, decay=0.003), 2000)
    thock = foley.wood(m, 0.0, 430, 13142, decay=0.035) + 0.6 * foley.thump(m, 0.0, 140, 13143, drop=1.6, decay=0.05)
    pierce = foley.glass(m, 0.002, 2150, 13144, decay=0.2)
    pierce = dsp.freq_shift(pierce, dsp.ramp(m, [(0, 0), (0.3, 180)]))        # The ring passes through, rising.
    splinters = foley.crumple(m, dsp.swell(m, 0.004, 0.02, 0.3) * 4000, 13145, lo=800, hi=7000)
    i.hit('puncture', 0.0, N(puncture), 0.65 * N(thock) + 0.4 * N(splinters), 0.4 * N(pierce), space=space,
          send=0.18)
    for k in (1, 2, 3):
        i.add(foley.glass(n, i.frame('Narrow puncture ring', k), 2150 * 1.2 ** k, 13150 + k, decay=0.06),
              gain=0.07 / k)
    i.trim = -1.0
    i.notes = 'hard seed puncture and wooden thock; a glass ring that rises as it pierces; splinters'

    # --- block --------------------------------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.5)
    ricochet = foley.seed_tap(m, 0.0, 1900, 13160)
    ping = dsp.freq_shift(foley.metal(m, 0.0, 1650, 13161, decay=0.09), dsp.ramp(m, [(0, 0), (0.2, 420)]))
    zing = foley.whoosh(m, 0.01, 0.05, 0.22, 13162, f_lo=2400, f_hi=6800, q=3)
    b.hit('ricochet', 0.0, N(ricochet), 0.5 * N(ping) + 0.4 * N(zing), np.zeros(1), space=space, send=0.2)
    b.notes = 'a ricochet: seed tick, a rising metallic ping and a zing away'

    # --- recovery -----------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    for k in range(3):
        m = dsp.samples(0.25)
        husk = foley.seed_tap(m, 0.0, 900 - 90 * k, 13170 + k) + 0.5 * foley.crumple(
            m, dsp.swell(m, 0, 0.003, 0.05) * 2500, 13175 + k, lo=1200)
        v.hit('husk %d' % (k + 1), v.frame('Falling husk', k), N(husk) * 0.6, np.zeros(1), np.zeros(1), space=space,
              send=0.25, gain=0.6 - 0.12 * k, duck=False, verify=True)
    v.add(foley.whoosh(n, 0.0, 0.2, v.length - 0.02, 13180, f_lo=260, f_hi=900, q=0.7), gain=0.12)
    v.notes = 'three husks patter down on the remnant frames as the monster settles'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
