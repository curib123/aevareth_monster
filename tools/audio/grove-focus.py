"""Grove Focus (Land, Buff: Empower): a seed canopy gathers above the monster, a leaf blessing
descends and a warm petal activation empowers it; the persistent crown pulses when its hits are
spent and fades when it expires.

Beats from Prefabs/Skills/grass-grove-focus.prefab (support skill: no impact hold):
  charge   four seed-canopy frames (0.148-0.522) tap like seed pods, over a breathy rising pad
  release  three descending-blessing frames (0.522-0.748) fall as harp-like plucks
  impact   the activation at 0.748: a seed pop and a rising chord bloom (empowering energy)
  block    never heard in play (a buff is never blocked); a muted, fizzled bloom
  recovery blessing pollen settles
  status   crown pulse when an empowered hit is spent; crown fades when the buff ends
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'grass-grove-focus'
N = el.norm
A3, CS4, E4, FS4, A4, B4, CS5, E5, FS5, A5, B5, CS6, E6 = (220.0, 277.18, 329.63, 369.99, 440.0, 493.88, 554.37,
                                                          659.25, 739.99, 880.0, 987.77, 1108.73, 1318.51)


def score():
    s = SkillScore(SKILL_ID)
    space = s.space(0.6, 10101, low_rt=0.55, high_rt=0.45, brightness=8500)

    # --- charge -------------------------------------------------------------
    c = s.cue('charge')
    n = c.n
    c.add(el.pad(n, 0.25, c.length + 0.1, (A3, E4, A4), 10110, attack=0.8, breath=0.35, cutoff=1800), gain=0.4)
    c.add(N(foley.leaves(n, dsp.ramp(n, [(0, 100), (c.length, 900)]), 10111, bright=1.1)), gain=0.2)
    for k, f in enumerate((A4, CS5, E5, A5)):
        m = dsp.samples(0.5)
        pod = foley.seed_tap(m, 0.0, f * 2, 10120 + k)
        tone = el.pluck(m, 0.0, f, 10125 + k, decay=0.3, bright=0.45)
        c.hit('seed %d' % (k + 1), c.frame('Seed canopy', k), N(pod) * 0.7, N(tone) * 0.6, np.zeros(1), space=space,
              send=0.35, gain=0.55 + 0.08 * k, duck=False)
    c.notes = 'breathy A-major pad and rustle; a seed-pod tap rising A-C#-E-A on each canopy frame'

    # --- release ------------------------------------------------------------
    r = s.cue('release')
    n = r.n
    r.add(el.pad(n, 0.0, r.length + 0.05, (A3, CS4, E4, B4), 10130, attack=r.length * 0.9, breath=0.3, cutoff=2600),
          gain=0.3)
    r.add(el.riser(n, 0.0, r.length, 10131, 1200, 5200, q=1.8), gain=0.18)
    for k, f in enumerate((E6, CS6, A5)):
        m = dsp.samples(0.45)
        harp = el.pluck(m, 0.0, f, 10140 + k, decay=0.4, bright=0.55)
        leaf = foley.leaves(m, dsp.swell(m, 0.0, 0.02, 0.2) * 1600, 10145 + k)
        glow = dsp.shimmer_space(N(harp), space, 60.0)       # Reverb, then a gentle upward shift: a glint.
        r.hit('blessing %d' % (k + 1), r.frame('Descending leaf blessing', k), N(harp) * 0.7, N(leaf) * 0.25,
              N(glow) * 0.25, space=space, send=0.3, gain=0.65, duck=k > 0)
    r.notes = 'three harp plucks falling E-C#-A on the blessing frames, the pad swelling into activation'

    # --- impact: activation -------------------------------------------------
    i = s.cue('impact')
    n = i.n
    m = dsp.samples(0.58)
    seed_pop = foley.seed_tap(m, 0.0, 1760, 10150) + 0.6 * foley.bubble(m, 0.0, 0.9, rise=0.6)
    bloom = el.pad(m, 0.0, 0.56, (A4, CS5, E5, B5), 10151, attack=0.05, breath=0.2, cutoff=4200)
    bloom = dsp.freq_shift(bloom, dsp.ramp(m, [(0, 0), (0.5, 28)]))       # Rising, empowering shimmer.
    sparkle = el.shimmer(m, 0.02, 10152, base=2600, count=8, rise=0.6, decay=0.14, ir=space,
                         shift=dsp.ramp(m, [(0, 30), (0.58, 140)]))
    lift = el.riser(m, 0.0, 0.18, 10153, 900, 4000, q=1.5)
    i.hit('petal activation', 0.0, N(seed_pop) * 0.8, 0.6 * N(bloom) + 0.25 * N(lift), 0.4 * N(sparkle),
          space=space, send=0.3)
    i.trim = -1.0
    i.notes = 'seed pop, a rising A-add9 bloom (frequency-shifted upward) and pollen sparkle'

    # --- block (never heard for a buff) -------------------------------------
    b = s.cue('block')
    m = dsp.samples(0.5)
    fizzle = el.pad(m, 0.0, 0.35, (A4, E5), 10160, attack=0.02, breath=0.4, cutoff=1500)
    fizzle = dsp.freq_shift(fizzle, dsp.ramp(m, [(0, 0), (0.35, -45)]))
    b.hit('blessing fizzles', 0.0, N(foley.seed_tap(m, 0.0, 1100, 10161)) * 0.6, N(fizzle) * 0.5,
          N(foley.leaves(m, dsp.swell(m, 0.02, 0.06, 0.3) * 700, 10162)) * 0.2, space=space, send=0.25)
    b.notes = 'kept for the five-phase contract; a buff is never blocked'

    # --- recovery -----------------------------------------------------------
    v = s.cue('recovery')
    n = v.n
    v.add(el.shimmer(n, 0.0, 10170, base=1900, count=6, spread=1.6, decay=0.1, rise=-0.3), gain=0.3)
    v.add(N(foley.leaves(n, dsp.swell(n, 0.0, 0.05, v.length - 0.02) * 700, 10171)), gain=0.25)
    v.add(el.pad(n, 0.0, v.length - 0.02, (E4, A4), 10172, attack=0.02, breath=0.5, cutoff=1400), gain=0.2)
    v.beat('pollen settles', 0.0, s.tl.recovery, verify=False)
    v.tail_fade = 0.06
    v.notes = 'falling pollen glints and a last breath of the pad'

    # --- persistent status ----------------------------------------------------
    h = s.cue('status-hit')
    m = dsp.samples(0.4)
    pulse = el.pluck(m, 0.0, A5, 10180, decay=0.18, bright=0.6) + 0.7 * el.pluck(m, 0.012, E6, 10181, decay=0.14)
    h.hit('crown pulse', 0.0, N(foley.seed_tap(m, 0.0, 2100, 10182)) * 0.6, N(pulse) * 0.7,
          N(el.shimmer(m, 0.01, 10183, base=3000, count=3, decay=0.08)) * 0.25, space=space, send=0.3)
    h.notes = 'an empowered hit spends a leaf of the crown: a bright pluck A-E'
    e = s.cue('status-exit')
    m = e.n
    e.add(el.pad(m, 0.0, 0.55, (A4, CS5, E5), 10190, attack=0.01, breath=0.3, cutoff=2400) *
          np.linspace(1, 0.4, m), gain=0.4)
    e.add(dsp.freq_shift(el.shimmer(m, 0.0, 10191, base=2200, count=6, decay=0.12, rise=-0.4), -60.0), gain=0.3)
    e.add(N(foley.leaves(m, dsp.swell(m, 0.0, 0.08, 0.5) * 900, 10192)), gain=0.25)
    e.hit('crown fades', 0.0, N(foley.seed_tap(m, 0.0, 1320, 10193)) * 0.5, np.zeros(1), np.zeros(1), gain=0.6,
          duck=False)
    e.tail_fade = 0.08
    e.notes = 'the crown dissolves: a falling chord and drifting leaves'
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
