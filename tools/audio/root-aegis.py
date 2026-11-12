"""Root Aegis (Land, Shield): roots take hold and eight bark plates interlock around the monster,
sealed with amber sap; the shield knocks when it absorbs a hit and splinters when it ends.

Beats from Prefabs/Skills/grass-root-aegis.prefab (support skill: no impact hold):
  charge   bark plates 1-5 (0.152-0.438) clack into place over a low root-growth grind
  release  plates 6-8 (0.509-0.652) lock tighter while the wood creaks with rising tension
  impact   the amber seal at 0.72: a planted wooden lock with a warm amber resonance
  block    never heard in play (a shield is never blocked); a dull wooden knock
  recovery the bark settles with a last creak and the sap glow fades
  status   a solid knock as the shield absorbs a hit; cracking bark when it ends
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'grass-root-aegis'
N = el.norm


def plate(seed, k, at_scale=1.0):
    m = dsp.samples(0.35)
    f0 = 260 * 1.06 ** k
    clack = el.wood_lock(m, 0.0, f0, seed, size=0.8 + 0.06 * k)
    tick = dsp.hp(foley.wood(m, 0.0, f0 * 3.1, seed + 1, decay=0.01), 900)
    grit = foley.gravel(m, dsp.swell(m, 0.0, 0.004, 0.06) * 900, seed + 2)
    return N(tick) * 0.6 + N(grit) * 0.2, N(clack) * at_scale


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.42, 11101, low_rt=0.55, high_rt=0.25, brightness=6000)
    plates = s.tl.sprite('bark plates')

    # --- charge ---------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    start = c.at(0.152)
    rumble = dsp.lp(dsp.noise(n, 11110, 'brown'), 240) * dsp.swell(n, start - 0.1, c.length, c.length + 0.4, 1.2)
    grind = foley.gravel(n, dsp.ramp(n, [(0, 0), (start, 300), (c.length, 1300)]), 11111)
    creak = foley.creak(n, dsp.ramp(n, [(0, 18), (c.length, 46)]), 11112, formants=(240, 610, 1450), q=6,
                        gain_env=dsp.swell(n, start, c.length, c.length + 0.2, 1.4))
    c.add(N(dsp.saturate(N(rumble), 1.5)), gain=0.35)
    c.add(N(grind), gain=0.22)
    c.add(creak, gain=0.25)
    for k in range(8):
        when = c.at(s.tl.frame_time(plates, k))
        if when > c.length - 0.01:
            break
        attack, body = plate(11120 + k, k)
        c.hit('bark plate %d' % (k + 1), when, attack, body, np.zeros(1), space=space, send=0.2,
              gain=0.55 + 0.06 * k, duck=k > 0)
    c.notes = 'root grind and a rising creak; a wooden clack on every bark-plate frame'

    # --- release ----------------------------------------------------------------
    r = s.cue('release')
    n = r.n
    r.add(foley.creak(n, dsp.ramp(n, [(0, 40), (r.length, 95)], 'exp'), 11130, formants=(300, 760, 1800), q=7,
                      gain_env=dsp.swell(n, 0.0, r.length * 0.9, r.length + 0.02, 1.0)), gain=0.3)
    r.add(N(dsp.lp(dsp.noise(n, 11131, 'brown'), 260)) * dsp.swell(n, 0.0, r.length, r.length + 0.05, 1.0), gain=0.25)
    glow = dsp.sine(dsp.ramp(n, [(0, 98), (r.length, 196)], 'exp'), n) + 0.4 * dsp.sine(dsp.ramp(
        n, [(0, 196), (r.length, 392)], 'exp'), n)
    r.add(N(glow) * dsp.swell(n, 0.0, r.length, r.length + 0.01, 2.0), gain=0.18)
    for k in range(8):
        when = r.at(s.tl.frame_time(plates, k))
        if when < 0:
            continue
        attack, body = plate(11140 + k, k, at_scale=1.1)
        r.hit('bark plate %d' % (k + 1), when, attack, body, np.zeros(1), space=space, send=0.2,
              gain=0.75 + 0.05 * k, duck=True)
    r.notes = 'the last three plates lock tighter over a rising creak and an amber tone'

    # --- impact: the seal --------------------------------------------------------
    i = s.cue('impact')
    m = dsp.samples(0.7)
    lock = el.wood_lock(m, 0.0, 196, 11150, size=1.6)
    crack = foley.stone_crack(m, 0.0, 11151, size=0.7)
    amber = dsp.partials([196, 392.4, 589.5, 786, 1179], [1, 0.5, 0.32, 0.2, 0.1], [0.24, 0.17, 0.12, 0.09, 0.06], m,
                         seed=11152)
    amber = dsp.svf(amber, dsp.ramp(m, [(0, 500), (0.6, 2200)], 'exp'), 1.4, 'notch') * 0.8 + amber * 0.2
    root = el.deep_resonance(m, 0.0, 98, 11153, decay=0.16)
    sap = el.shimmer(m, 0.04, 11154, base=1500, count=5, spread=1.5, decay=0.12, ir=space, shift=45.0)
    i.hit('amber seal', 0.0, 0.8 * N(lock) + 0.4 * N(dsp.hp(crack, 500)), 0.55 * N(amber) + 0.45 * N(root),
          0.3 * N(sap), space=space, send=0.25)
    i.trim = -1.0
    i.notes = 'a planted wooden lock, a warm amber bell with a moving notch, deep root resonance, sap glints'

    # --- block (never heard for a shield) ---------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.4)
    b.hit('bark knock', 0.0, N(foley.wood(m, 0.0, 330, 11160, decay=0.02)), N(el.deep_resonance(m, 0.0, 110, 11161, 0.12)) * 0.5,
          np.zeros(1), space=space, send=0.2)
    b.notes = 'kept for the five-phase contract; a shield is never blocked'

    # --- recovery ---------------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    v.add(foley.creak(n, dsp.ramp(n, [(0, 55), (v.length, 22)]), 11170, formants=(260, 650, 1500), q=6,
                      gain_env=dsp.swell(n, 0.0, 0.05, v.length - 0.03, 1.0)), gain=0.28)
    v.add(dsp.partials([196, 392], [1, 0.4], [0.12, 0.08], n, seed=11171), gain=0.18)
    v.add(N(foley.gravel(n, dsp.swell(n, 0.0, 0.03, 0.25) * 500, 11172)), gain=0.15)
    v.beat('bark settles', 0.0, s.tl.recovery, verify=False)
    v.tail_fade = 0.05
    v.notes = 'the bark settles with a relaxing creak; the amber glow fades'

    # --- persistent status ------------------------------------------------------
    h = s.cue('status-hit')
    m = dsp.samples(0.4)
    h.hit('shield absorbs', 0.0, N(foley.wood(m, 0.0, 300, 11180, decay=0.03)) * 0.8,
          0.6 * N(el.wood_lock(m, 0.0, 180, 11181, size=1.1)) + 0.3 * N(dsp.partials([196, 392], [1, 0.4], [0.18, 0.1], m)),
          0.2 * N(foley.gravel(m, dsp.swell(m, 0.005, 0.02, 0.15) * 800, 11182)), space=space, send=0.25)
    h.notes = 'a solid wooden knock with an amber ring as the barrier absorbs a hit'
    e = s.cue('status-exit')
    m = e.n
    for k in range(3):
        snap = foley.wood_snap(m, 0.0, 11190 + k, f0=380 - 50 * k, size=0.8)
        e.hit('bark cracks %d' % (k + 1), 0.05 + 0.11 * k, N(dsp.hp(snap, 700)) * 0.7, N(snap) * 0.4, np.zeros(1),
              gain=0.75 - 0.15 * k, duck=False, verify=k == 0)
    e.add(N(foley.gravel(m, dsp.swell(m, 0.05, 0.12, 0.5) * 900, 11195)), gain=0.25)
    e.tail_fade = 0.08
    e.notes = 'the barrier splinters in three cracks and crumbles'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
