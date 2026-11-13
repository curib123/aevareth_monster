"""Crisp anime / grass-grove-focus: Soft gathering leaves, three blessing gestures and a warm, clean activation.

Frame references are read from the saved prefab; SkillScore applies the real impact hold.
"""
from anime_sfx.crisp import score as crisp_score

SKILL_ID = 'grass-grove-focus'

MARKERS = {'charge': [('seed 1', 'preparation', True),
            ('seed 2', ('Seed canopy gathering', 1), True),
            ('seed 3', ('Seed canopy gathering', 2), True),
            ('seed 4', ('Seed canopy gathering', 3), True)],
 'release': [('blessing 1', 'release', True),
             ('blessing 2', ('Descending leaf blessing', 1), True),
             ('blessing 3', ('Descending leaf blessing', 2), True)],
 'impact': [('petal activation', 'contact', True)],
 'block': [('blessing fizzles', 'contact', True)],
 'recovery': [('pollen settles', 'recovery', False)],
 'status-hit': [('crown pulse', ('seconds', 0.0), True)],
 'status-exit': [('crown fades', ('seconds', 0.0), True)]}


def score():
    return crisp_score(SKILL_ID, 'focus', 65000, MARKERS)


if __name__ == '__main__':
    import os, runpy, sys
    sys.argv[1:1] = [os.path.basename(__file__)[:-3]]
    runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'render-skill-sfx.py'), run_name='__main__')
