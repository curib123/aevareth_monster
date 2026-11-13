"""Venomglass Dart: liquid tension, a glass flick, wet puncture and brittle dispersal.

Original deterministic arrangement; SkillScore derives every window from the saved
prefab. Only the material synthesis and mastering helpers are shared.
"""
import numpy as np
from anime_sfx import dsp, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'poison-venomglass-dart'


def norm(signal):
    return signal / (np.max(np.abs(signal)) + 1e-12)


def score():
    s = SkillScore(SKILL_ID)
    for index, phase in enumerate(('charge', 'release', 'impact', 'block', 'recovery', 'status-hit', 'status-exit')):
        cue = s.cue(phase)
        n, seed = cue.n, 88100 + index * 97
        if phase == 'charge':
            cue.notes = 'Viscous droplets gather; short glass facets lock to the four charging frames.'
            cue.add(norm(foley.bubbles(n, 18, seed, r_min=2, r_max=5)) * dsp.swell(n, 0, .35, cue.length), gain=.025, layer='liquid tension')
            texture = foley.crumple(n, 500, seed + 30, lo=400, hi=3600, bands=4, grain=.002)
            cue.add(norm(texture) * dsp.swell(n, 0, .35, cue.length), gain=.32, layer='viscous gathering')
            for frame in range(4):
                at = cue.frame('Venom bead crystallizes', frame)
                cue.beat('glass facet ' + str(frame + 1), at, verify=frame == 0)
                cue.add(norm(foley.glass(n, 0, 670 + frame * 140, seed + frame, decay=.008)), at, .055, 'crystallizing facets')
        elif phase == 'release':
            cue.notes = 'A dry glass flick leads a narrow, liquid-edged rush.'
            cue.beat('thorn release', 0)
            cue.add(norm(foley.glass(n, 0, 1180, seed, decay=.018)), gain=.52, layer='glass flick')
            cue.add(norm(foley.whoosh(n, 0, .035, cue.length * .85, seed + 1, f_lo=850, f_hi=3600, q=.65)), gain=.38, layer='helical wake')
            cue.add(norm(foley.bubbles(n, 24, seed + 2, r_min=1, r_max=2.8)) * dsp.expdecay(n, .14), gain=.1, layer='venom beads')
        elif phase == 'impact':
            cue.notes = 'One puncture at contact, followed by restrained wet glass fragments; no additional gameplay hits.'
            cue.beat('venomglass puncture', 0)
            cue.add(norm(foley.thump(n, 0, 160, seed, decay=.045, harmonics=.25, click=.12)), gain=.45, layer='puncture body')
            cue.add(norm(foley.glass(n, 0, 1740, seed + 1, decay=.045)), gain=.28, layer='brittle fracture')
            cue.add(norm(foley.splash(n, 0, seed + 2, size=.5, droplets=5, spread=.12)) * dsp.expdecay(n, .11), gain=.5, layer='venom splash')
            at = cue.frame('Glass puncture and liquid spray', 1)
            cue.beat('liquid spray', at, verify=False)
            cue.add(norm(foley.bubbles(n, 38, seed + 3, r_min=.7, r_max=3)) * dsp.expdecay(n, .065), at, .12, 'scattered drops')
        elif phase == 'block':
            cue.notes = 'Muffled glass skitters across the shield; no successful poison accent.'
            cue.beat('guarded ricochet', 0)
            cue.add(norm(foley.knock(n, 0, seed, f=560, decay=.02)), gain=.5, layer='shield knock')
            cue.add(norm(dsp.lp(foley.glass(n, 0, 1350, seed + 1, decay=.04), 3400)), gain=.25, layer='deflected glass')
        else:
            cue.notes = 'A soft venom drop reacts to a qualifying hit.' if phase == 'status-hit' else 'Glass flecks settle into a short liquid exhale.'
            cue.beat('poison pulse' if phase == 'status-hit' else 'venom dispersal', 0)
            cue.add(norm(foley.drip(n, 0, radius_mm=2.1 if phase == 'status-hit' else 3.7)), gain=.4, layer='liquid drop')
            cue.add(norm(foley.glass(n, 0, 930 if phase == 'status-hit' else 610, seed, decay=.028)), gain=.19, layer='settling glass')
            cue.add(norm(dsp.lp(foley.fizz(n, 250, seed + 1, lo=1700, hi=4600), 4200)) * dsp.expdecay(n, .045), gain=.14, layer='venom exhale')
    return s


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
