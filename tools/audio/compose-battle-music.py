"""Original melodic battle music for the six battle cues.

Cues: wild, trainer, ancient guardian, legendary, Concord Tower and the final unanswered-star fight.
They keep every cue id, resource path and catalog slot, so routing in MusicContextResolver is untouched.

The direction is "nice but still driving": a singable lead (flute, violin, horn or oboe) over a light,
rhythmic bed (pizzicato, marimba or low-string ostinato, acoustic bass, a soft General MIDI kit with timpani
and taiko accents), a chord-tone harmony voice and strings that join for the lift, a stripped break with
tremolo strings and a returning theme with passing tones. Tempo stays between 100 and 144 quarter notes, tones
are softened, the room is tight, and every loop masters to -23 LUFS like the rest of the game's music. No
vocals, harsh brass stabs, sirens or cymbal washes.

Every melody is authored below as scale degrees; nothing is sampled from an existing song. It shares its engine
with compose-elemental-world-music.py (roles, calibration by measured level, circular room), and exports JSON
and Standard MIDI sessions that a DAW can edit.

    python tools/audio/compose-battle-music.py --check
    python tools/audio/compose-battle-music.py --work-dir <folder>
    python tools/audio/compose-battle-music.py --work-dir <folder> --install

Needs numpy, soundfile, mido, tinysoundfont, FFmpeg on PATH and the pinned GeneralUser GS bank (see
docs/battle-music.md). Unity is never invoked.
"""
import importlib.util
from pathlib import Path

_spec = importlib.util.spec_from_file_location('compose_elemental_world_music',
                                               Path(__file__).with_name('compose-elemental-world-music.py'))
elemental = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(elemental)

SESSIONS = elemental.ROOT / 'tools/audio/battle-music-sessions'

# General MIDI drum keys used below: 36 kick, 37 side stick, 38 snare, 41/43/45/47 toms, 42 closed hat,
# 51 ride, 54 tambourine, 82 shaker.
FORM = [('A', 'A', 'theme'), ('B', 'B', 'lift'), ('A2', 'A', 'theme ornament echo'),
        ('C', 'C', 'break'), ('A3', 'A', 'lift ornament echo')]


def shaker(count, soft=12, accent=4, every=2):
    return [(i, 82, soft + (accent if i % every == 0 else 0)) for i in range(count)]


def tambourine(offsets, velocity=18):
    return [(i, 54, velocity) for i in offsets]


def hats(count, soft=14, accent=4, every=2):
    return [(i, 42, soft + (accent if i % every == 0 else 0)) for i in range(count)]


def room(t60, wet, seed, damp=7000):
    return dict(t60=t60, t60_high=round(t60 * .6, 2), damp=damp, wet=wet, predelay=.012, seed=seed)


PIECES = [
    # ---- Wild: a bright, friendly chase -------------------------------------------------------------------
    dict(id='bgm_battle_wild', label='Wild battle: the bright chase', battle='wild encounters',
         tonic=50, mode='dorian', bpm=132, meter='4/4', form=FORM,
         chords={'A': [0, 3, 0, 6, 2, 3, 6, 4], 'B': [3, 0, 6, 2, 3, 0, 6, 4], 'C': [0, 3, 0, 3, 2, 6, 3, 4]},
         melody={'A': ['7:1 9:1 11:2 14:4', '12:2 10:2 12:2 14:2', '11:2 9:2 7:2 9:2', '10:4 8:2 6:2',
                       '9:1 11:1 13:2 16:4', '14:2 12:2 10:2 12:2', '13:4 10:2 8:2', '11:2 13:2 15:4'],
                 'B': ['14:2 17:2 14:2 12:2', '14:2 16:2 14:2 11:2', '13:4 15:2 13:2', '16:2 13:2 11:2 9:2',
                       '12:2 14:2 17:4', '16:2 14:2 11:2 14:2', '15:2 13:2 10:2 8:2', '11:4 13:2 15:2'],
                 'C': ['9:8', '12:4 10:4', '11:8', '12:4 14:4',
                       '13:4 16:4', '13:2 15:2 13:2 10:2', '14:4 12:2 10:2', '11:2 13:2 15:2 13:2']},
         parts=[
             dict(name='Flute', role='melody', program=73, pan=-.12, rel=0, tone=3600, vel=64),
             dict(name='Violin harmony', role='melody', program=40, pan=.16, rel=-5, tone=3000, vel=44, harm=1,
                  only=['lift']),
             dict(name='Harp echo', role='echo', program=46, pan=.3, rel=-9, vel=44, at=4, len=4, shift=7),
             dict(name='Pizzicato drive', role='arp', program=45, pan=-.3, rel=-7, tone=4500, vel=(50, 40),
                  ladder=(50, 74), base=50, len=1, strong=(0, 4), skip=['break'],
                  patterns=[[(0, 0), (1, 2), (2, 1), (3, 2), (4, 0), (5, 2), (6, 1), (7, 2)],
                            [(0, 0), (1, 1), (2, 2), (3, 1), (4, 0), (5, 1), (6, 2), (7, 3)]]),
             dict(name='Marimba pulse', role='arp', program=12, pan=.28, rel=-9, tone=4000, vel=(40, 34),
                  ladder=(62, 86), base=62, len=1, only=['lift'], patterns=[[(1, 3), (3, 2), (5, 3), (7, 4)]]),
             dict(name='Strings', role='pad', program=49, pan=0, rel=-12, vel=26, voicing='open', window=(50, 62),
                  only=['lift']),
             dict(name='Tremolo strings', role='pad', program=44, pan=0, rel=-10, vel=24, voicing='sus',
                  window=(50, 62), only=['break']),
             dict(name='Bass', role='bass', program=32, pan=0, rel=-8, window=(38, 50), skip=['break'],
                  hits=[(0, 'root', 2, 56), (3, 'fifth', 1, 46), (4, 'root', 2, 52), (6, 'fifth', 2, 46)]),
             dict(name='Bass hold', role='bass', program=32, pan=0, rel=-10, window=(38, 50), only=['break'],
                  hits=[(0, 'root', 8, 50)]),
             dict(name='Kit', role='kit', drums=True, program=0, pan=0, rel=-10, tone=4200, send=.6, skip=['break'],
                  patterns=[[(0, 36, 62), (2, 37, 38), (4, 36, 52), (6, 37, 38)] + shaker(8) + tambourine((1, 3, 5, 7))] * 3
                  + [[(0, 36, 62), (2, 37, 38), (4, 36, 52), (6, 47, 52), (7, 45, 50)] + shaker(8)]),
             dict(name='Kit break', role='kit', drums=True, program=0, pan=0, rel=-12, tone=4200, send=.6, only=['break'],
                  patterns=[[(0, 36, 52), (4, 36, 40)] + shaker(8, 10, 0)[1::2]]),
             dict(name='Taiko', role='bass', program=116, pan=0, rel=-12, window=(38, 50), skip=['break'], bars=[0, 4],
                  hits=[(0, 'root', 2, 54)]),
             dict(name='Sparkle', role='glint', program=46, pan=.32, rel=-11, vel=34, ladder=(74, 96), len=2,
                  events=[(1, 4, 3), (3, 0, 4), (5, 4, 2), (7, 0, 5)]),
         ],
         space=room(1.5, .2, 31)),

    # ---- Trainer: a confident, friendly rivalry -----------------------------------------------------------
    dict(id='bgm_battle_trainer', label='Trainer battle: the rival\'s challenge', battle='trainer battles',
         tonic=52, mode='aeolian', bpm=138, meter='4/4', form=FORM,
         chords={'A': [0, 5, 6, 0, 3, 5, 6, 4], 'B': [5, 6, 0, 2, 3, 5, 6, 4], 'C': [3, 4, 5, 6, 3, 4, 6, 4]},
         melody={'A': ['11:3 9:1 7:2 9:2', '12:3 9:1 7:2 9:2', '13:3 10:1 8:2 10:2', '9:4 11:2 14:2',
                       '14:3 12:1 10:2 12:2', '12:2 14:2 16:4', '15:3 13:1 10:2 8:2', '11:2 13:2 15:2 13:2'],
                 'B': ['16:3 14:1 12:2 14:2', '15:3 13:1 15:4', '14:2 16:2 18:4', '16:3 13:1 11:2 13:2',
                       '14:3 12:1 10:2 12:2', '16:2 14:2 12:2 9:2', '13:2 15:2 17:2 15:2', '11:4 13:4'],
                 'C': ['10:2 r:2 10:2 12:2', '11:2 r:2 11:2 13:2', '12:2 r:2 12:2 14:2', '13:2 r:2 13:2 15:2',
                       '14:4 12:4', '13:4 11:4', '15:4 13:2 10:2', '11:2 13:2 15:4']},
         parts=[
             dict(name='Violin', role='melody', program=40, pan=-.1, rel=0, tone=3200, vel=66),
             dict(name='Horn harmony', role='melody', program=60, pan=.18, rel=-6, tone=2600, vel=44, octave=-1, harm=1,
                  only=['lift']),
             dict(name='Harp echo', role='echo', program=46, pan=.3, rel=-9, vel=44, at=4, len=4, shift=7),
             dict(name='Spiccato strings', role='arp', program=48, pan=-.25, rel=-8, tone=3500, vel=(48, 38),
                  ladder=(52, 76), base=52, len=1, strong=(0, 3, 6), skip=['break'],
                  patterns=[[(0, 0), (1, 1), (2, 2), (3, 0), (4, 1), (5, 2), (6, 0), (7, 1)]]),
             dict(name='Strings', role='pad', program=49, pan=0, rel=-12, vel=24, voicing='open', window=(52, 64),
                  only=['lift']),
             dict(name='Tremolo strings', role='pad', program=44, pan=0, rel=-10, vel=24, voicing='sus',
                  window=(52, 64), only=['break']),
             dict(name='Bass', role='bass', program=32, pan=0, rel=-8, window=(40, 52), skip=['break'],
                  hits=[(0, 'root', 2, 58), (2, 'root', 1, 44), (3, 'fifth', 1, 46), (4, 'root', 2, 54),
                        (6, 'fifth', 2, 46)]),
             dict(name='Bass hold', role='bass', program=32, pan=0, rel=-10, window=(40, 52), only=['break'],
                  hits=[(0, 'root', 8, 50)]),
             dict(name='Kit', role='kit', drums=True, program=0, pan=0, rel=-10, tone=4200, send=.6, skip=['break'],
                  patterns=[[(0, 36, 66), (2, 38, 44), (4, 36, 56), (6, 38, 46)] + hats(8)] * 3
                  + [[(0, 36, 66), (2, 38, 44), (4, 36, 56), (5, 47, 44), (6, 45, 50), (7, 43, 54)] + hats(4)]),
             dict(name='Kit break', role='kit', drums=True, program=0, pan=0, rel=-12, tone=4200, send=.6, only=['break'],
                  patterns=[[(0, 36, 56), (4, 36, 44), (6, 37, 36)]]),
             dict(name='Timpani', role='bass', program=47, pan=0, rel=-11, window=(40, 52), only=['lift'], bars=[0, 4],
                  hits=[(0, 'root', 2, 52)]),
             dict(name='Sparkle', role='glint', program=46, pan=.32, rel=-11, vel=34, ladder=(74, 96), len=2,
                  events=[(1, 4, 3), (3, 0, 4), (5, 4, 2), (7, 0, 5)]),
         ],
         space=room(1.7, .22, 32)),

    # ---- Ancient guardian: heavy but lyrical --------------------------------------------------------------
    dict(id='bgm_battle_guardian', label='Guardian battle: the ancient warden', battle='ancient guardian fights',
         tonic=43, mode='aeolian', bpm=120, meter='4/4', form=FORM,
         chords={'A': [0, 5, 3, 6, 0, 5, 6, 4], 'B': [5, 6, 0, 2, 5, 3, 6, 4], 'C': [0, 3, 0, 4, 5, 3, 6, 4]},
         melody={'A': ['7:4 9:2 11:2', '12:4 9:2 7:2', '10:4 12:2 14:2', '13:4 10:2 8:2',
                       '14:3 11:1 9:2 7:2', '12:3 14:1 16:4', '15:4 13:2 10:2', '11:4 13:2 15:2'],
                 'B': ['14:4 16:2 14:2', '15:4 13:2 15:2', '16:3 14:1 11:2 14:2', '16:4 13:2 11:2',
                       '14:2 16:2 19:4', '17:4 14:2 12:2', '15:2 13:2 10:2 8:2', '11:8'],
                 'C': ['9:8', '10:4 12:4', '11:4 14:4', '13:4 11:4',
                       '12:4 14:4', '14:4 12:4', '13:4 15:4', '11:2 13:2 15:4']},
         parts=[
             dict(name='Horn', role='melody', program=60, pan=-.1, rel=0, tone=4500, vel=66),
             dict(name='Violins', role='melody', program=40, pan=.2, rel=-9, tone=3200, vel=38, octave=1, only=['lift']),
             dict(name='Cello harmony', role='melody', program=42, pan=.16, rel=-5, tone=2800, vel=46, harm=1,
                  only=['lift']),
             dict(name='Choir', role='pad', program=52, pan=0, rel=-11, vel=24, voicing='open', window=(55, 67),
                  only=['lift', 'break']),
             dict(name='Cello ostinato', role='arp', program=42, pan=-.2, rel=-7, tone=2500, vel=(52, 40),
                  ladder=(43, 67), base=43, len=1, skip=['break'],
                  patterns=[[(0, 0), (1, 0), (2, 1), (3, 0), (4, 0), (5, 0), (6, 2), (7, 1)]]),
             dict(name='Strings', role='pad', program=49, pan=0, rel=-12, vel=26, voicing='open', window=(43, 55),
                  skip=['break']),
             dict(name='Tremolo strings', role='pad', program=44, pan=0, rel=-9, vel=26, voicing='sus', window=(55, 67),
                  only=['break']),
             dict(name='Harp arps', role='arp', program=46, pan=-.3, rel=-10, tone=4500, vel=(36, 30), ladder=(55, 79),
                  base=55, len=2, only=['theme'], patterns=[[(0, 0), (2, 2), (4, 1), (6, 3)]]),
             dict(name='Contrabass', role='bass', program=43, pan=0, rel=-8, window=(40, 52), skip=['break'],
                  hits=[(0, 'root', 4, 56), (4, 'root', 2, 48), (6, 'fifth', 2, 44)]),
             dict(name='Bass hold', role='bass', program=43, pan=0, rel=-10, window=(40, 52), only=['break'],
                  hits=[(0, 'root', 8, 48)]),
             dict(name='Timpani', role='bass', program=47, pan=0, rel=-9, window=(36, 50), skip=['break'],
                  hits=[(0, 'root', 2, 64), (4, 'root', 2, 52)]),
             dict(name='Timpani break', role='bass', program=47, pan=0, rel=-11, window=(36, 50), only=['break'],
                  bars=[0, 4], hits=[(0, 'root', 4, 50)]),
             dict(name='Taiko', role='bass', program=116, pan=0, rel=-10, window=(38, 50), only=['lift'], bars=[0, 2, 4, 6],
                  hits=[(0, 'root', 2, 60)]),
             dict(name='Kit', role='kit', drums=True, program=0, pan=0, rel=-11, tone=4200, send=.6, skip=['break'],
                  patterns=[[(0, 36, 70), (4, 36, 60), (6, 45, 44)], [(0, 36, 70), (4, 36, 60)],
                            [(0, 36, 70), (4, 36, 60), (6, 45, 44)],
                            [(0, 36, 70), (2, 47, 36), (4, 36, 60), (5, 45, 46), (6, 43, 52), (7, 41, 56)]]),
             dict(name='Celesta', role='glint', program=8, pan=.32, rel=-12, vel=28, ladder=(79, 100), len=4,
                  events=[(2, 4, 3), (5, 0, 4), (7, 4, 2)]),
         ],
         space=room(2.2, .3, 33, 6000)),

    # ---- Legendary: awe, in a rolling 6/8 ------------------------------------------------------------------
    dict(id='bgm_battle_legendary', label='Legendary battle: the radiant legend', battle='legendary encounters',
         tonic=50, mode='lydian', bpm=100, meter='6/8', form=FORM,
         chords={'A': [0, 1, 4, 5, 0, 2, 1, 4], 'B': [5, 1, 0, 4, 5, 2, 1, 4], 'C': [0, 4, 5, 2, 1, 5, 1, 4]},
         melody={'A': ['7:2 9:1 14:3', '12:3 10:2 8:1', '11:2 13:1 15:3', '14:3 12:2 9:1',
                       '9:2 11:1 16:3', '13:3 11:2 9:1', '12:2 15:1 17:3', '15:3 13:2 11:1'],
                 'B': ['14:3 16:2 14:1', '15:3 12:2 15:1', '16:2 14:1 11:3', '13:3 15:2 13:1',
                       '12:2 14:1 16:3', '16:3 13:2 11:1', '15:2 12:1 10:3', '11:3 13:3'],
                 'C': ['14:6', '13:3 11:3', '12:3 14:3', '13:3 16:3',
                       '15:3 12:3', '14:2 12:1 9:3', '10:3 12:2 15:1', '11:2 13:1 15:3']},
         parts=[
             dict(name='Violin', role='melody', program=40, pan=-.1, rel=0, tone=3200, vel=64),
             dict(name='Horn harmony', role='melody', program=60, pan=.18, rel=-6, tone=2600, vel=42, octave=-1, harm=1,
                  only=['lift']),
             dict(name='Harp echo', role='echo', program=46, pan=.3, rel=-9, vel=44, at=3, len=3, shift=7),
             dict(name='Choir', role='pad', program=53, pan=0, rel=-11, vel=22, voicing='open', window=(50, 62),
                  only=['lift', 'break']),
             dict(name='Rolling harp', role='arp', program=46, pan=-.25, rel=-7, tone=4500, vel=(44, 36),
                  ladder=(50, 76), base=50, len=1, strong=(0, 3), skip=['break'],
                  patterns=[[(0, 0), (1, 1), (2, 2), (3, 3), (4, 2), (5, 1)],
                            [(0, 0), (1, 2), (2, 3), (3, 4), (4, 3), (5, 2)]]),
             dict(name='Tremolo strings', role='pad', program=44, pan=0, rel=-11, vel=24, voicing='open',
                  window=(50, 62)),
             dict(name='Celesta shimmer', role='glint', program=8, pan=.32, rel=-11, vel=30, ladder=(74, 98), len=3,
                  events=[(1, 3, 3), (3, 0, 4), (5, 3, 2), (7, 0, 5)]),
             dict(name='Bass', role='bass', program=43, pan=0, rel=-9, window=(38, 50),
                  hits=[(0, 'root', 3, 54), (3, 'fifth', 3, 44)]),
             dict(name='Timpani', role='bass', program=47, pan=0, rel=-12, window=(38, 50), skip=['break'],
                  bars=[0, 2, 4, 6], hits=[(0, 'root', 2, 50)]),
             dict(name='Taiko', role='bass', program=116, pan=0, rel=-11, window=(38, 50), only=['lift'],
                  hits=[(0, 'root', 2, 58), (3, 'root', 1, 44)]),
             dict(name='Kit', role='kit', drums=True, program=0, pan=0, rel=-11, tone=4200, send=.6, skip=['break'],
                  patterns=[[(0, 36, 60), (3, 45, 40)] + shaker(6, 12, 4, 3)] * 3
                  + [[(0, 36, 60), (3, 45, 40), (4, 47, 44), (5, 43, 50)] + shaker(6, 12, 4, 3)]),
             dict(name='Kit break', role='kit', drums=True, program=0, pan=0, rel=-13, tone=4200, send=.6, only=['break'],
                  patterns=[[(0, 36, 50)]]),
         ],
         space=room(2.4, .3, 34, 8000)),

    # ---- Concord Tower: a steady climb ----------------------------------------------------------------------
    dict(id='bgm_battle_concord_tower', label='Concord Tower: the steady climb', battle='Concord Tower and elite fights',
         tonic=48, mode='dorian', bpm=144, meter='4/4', form=FORM,
         chords={'A': [0, 6, 2, 3, 0, 6, 3, 4], 'B': [2, 3, 0, 6, 2, 3, 6, 4], 'C': [3, 4, 3, 4, 2, 3, 6, 4]},
         melody={'A': ['7:3 9:3 11:2', '13:3 10:3 8:2', '9:3 11:3 13:2', '12:3 10:3 12:2',
                       '11:3 14:3 11:2', '13:3 15:3 13:2', '14:3 12:3 10:2', '11:3 13:3 15:2'],
                 'B': ['16:3 13:3 11:2', '14:3 17:3 14:2', '16:3 14:3 11:2', '15:3 13:3 10:2',
                       '13:3 16:3 18:2', '17:3 14:3 12:2', '15:3 13:3 15:2', '13:3 11:3 8:2'],
                 'C': ['10:2 r:2 10:2 12:2', '11:2 r:2 11:2 13:2', '12:2 r:2 12:2 14:2', '13:2 r:2 13:2 15:2',
                       '16:4 13:4', '17:4 14:4', '15:4 13:2 10:2', '11:2 13:2 15:4']},
         parts=[
             dict(name='Oboe', role='melody', program=68, pan=-.1, rel=0, tone=3400, vel=64),
             dict(name='Violin harmony', role='melody', program=40, pan=.16, rel=-6, tone=3000, vel=44, harm=1,
                  only=['lift']),
             dict(name='Harp echo', role='echo', program=46, pan=.3, rel=-9, vel=44, at=4, len=4, shift=7),
             dict(name='Marimba climb', role='arp', program=12, pan=.28, rel=-7, tone=4000, vel=(46, 38),
                  ladder=(48, 80), base=55, len=1, strong=(0, 4), skip=['break'],
                  patterns=[[(0, 0), (1, 1), (3, 2), (4, 0), (6, 1), (7, 2)], [(0, 1), (1, 2), (3, 3), (4, 1), (6, 2), (7, 3)]]),
             dict(name='Staccato strings', role='arp', program=48, pan=-.25, rel=-9, tone=3500, vel=(50, 40),
                  ladder=(48, 72), base=48, len=2, strong=(0, 3, 6), skip=['break'],
                  patterns=[[(0, 0), (3, 1), (6, 2)]]),
             dict(name='Strings', role='pad', program=49, pan=0, rel=-12, vel=24, voicing='open', window=(48, 60),
                  only=['lift']),
             dict(name='Tremolo strings', role='pad', program=44, pan=0, rel=-10, vel=24, voicing='sus',
                  window=(48, 60), only=['break']),
             dict(name='Bass', role='bass', program=32, pan=0, rel=-8, window=(36, 48), skip=['break'],
                  hits=[(0, 'root', 2, 58), (3, 'root', 2, 50), (6, 'fifth', 2, 46)]),
             dict(name='Bass hold', role='bass', program=32, pan=0, rel=-10, window=(36, 48), only=['break'],
                  hits=[(0, 'root', 8, 50)]),
             dict(name='Kit', role='kit', drums=True, program=0, pan=0, rel=-10, tone=4200, send=.6, skip=['break'],
                  patterns=[[(0, 36, 66), (3, 36, 52), (6, 36, 56)] + hats(8, 13, 0) + tambourine((2, 5, 7), 18)] * 3
                  + [[(0, 36, 66), (3, 36, 52), (6, 47, 50), (7, 45, 54)] + hats(6, 13, 0)]),
             dict(name='Kit break', role='kit', drums=True, program=0, pan=0, rel=-12, tone=4200, send=.6, only=['break'],
                  patterns=[[(0, 36, 54), (2, 37, 30), (4, 36, 42), (6, 37, 30)]]),
             dict(name='Timpani', role='bass', program=47, pan=0, rel=-11, window=(38, 50), only=['lift'], bars=[0, 4],
                  hits=[(0, 'root', 2, 52)]),
             dict(name='Sparkle', role='glint', program=46, pan=.32, rel=-11, vel=34, ladder=(74, 96), len=2,
                  events=[(1, 4, 3), (3, 0, 4), (5, 4, 2), (7, 0, 5)]),
         ],
         space=room(1.6, .22, 35)),

    # ---- Unanswered Star: the longest, grandest fight ------------------------------------------------------
    dict(id='bgm_battle_unanswered_star', label='Final battle: the unanswered star', battle='the final Superboss fight',
         tonic=50, mode='aeolian', bpm=126, meter='4/4',
         form=[('A', 'A', 'theme'), ('B', 'B', 'lift'), ('A2', 'A', 'theme ornament echo'), ('C', 'C', 'star'),
               ('D', 'D', 'lift climax'), ('A3', 'A', 'lift climax ornament echo')],
         chords={'A': [0, 5, 6, 0, 3, 5, 6, 4], 'B': [5, 6, 0, 2, 3, 5, 6, 4], 'C': [2, 6, 5, 3, 2, 6, 3, 4],
                 'D': [3, 5, 6, 2, 3, 5, 6, 4]},
         melody={'A': ['7:3 11:1 9:2 11:2', '12:3 9:1 7:2 9:2', '13:3 10:1 8:2 10:2', '14:4 11:2 9:2',
                       '10:3 12:1 14:2 12:2', '16:3 14:1 12:2 14:2', '15:3 13:1 10:2 13:2', '11:2 13:2 15:2 13:2'],
                 'B': ['14:3 16:1 14:4', '15:3 13:1 15:4', '16:3 14:1 11:2 14:2', '16:4 13:2 11:2',
                       '17:3 14:1 12:2 14:2', '16:2 14:2 12:2 9:2', '15:2 13:2 10:2 13:2', '15:4 13:4'],
                 'C': ['9:8', '10:4 8:4', '12:4 14:4', '14:4 12:4',
                       '13:4 11:4', '13:8', '12:4 10:4', '11:4 13:2 15:2'],
                 'D': ['14:3 17:1 14:4', '16:3 14:1 16:4', '15:3 13:1 17:4', '16:4 18:4',
                       '17:3 14:1 12:2 14:2', '16:2 14:2 16:2 19:2', '17:3 15:1 13:2 15:2', '15:2 13:2 11:2 13:2']},
         parts=[
             dict(name='Violin', role='melody', program=40, pan=-.1, rel=0, tone=3200, vel=66),
             dict(name='Horn harmony', role='melody', program=60, pan=.18, rel=-6, tone=2600, vel=46, octave=-1, harm=1,
                  only=['lift']),
             dict(name='Harp echo', role='echo', program=46, pan=.3, rel=-9, vel=44, at=4, len=4, shift=7),
             dict(name='Choir', role='pad', program=52, pan=0, rel=-10, vel=24, voicing='open', window=(50, 62),
                  only=['star', 'climax']),
             dict(name='Strings', role='pad', program=49, pan=0, rel=-11, vel=26, voicing='open', window=(50, 62),
                  only=['lift']),
             dict(name='Tremolo strings', role='pad', program=44, pan=0, rel=-10, vel=24, voicing='sus',
                  window=(50, 62), only=['star', 'climax']),
             dict(name='Harp drive', role='arp', program=46, pan=-.3, rel=-8, tone=4500, vel=(42, 34), ladder=(50, 78),
                  base=50, len=1, strong=(0, 4), skip=['star'],
                  patterns=[[(0, 0), (1, 2), (2, 3), (3, 2), (4, 0), (5, 2), (6, 3), (7, 4)]]),
             dict(name='Pizzicato drive', role='arp', program=45, pan=-.2, rel=-8, tone=4500, vel=(48, 38),
                  ladder=(50, 74), base=50, len=1, strong=(0, 4), only=['lift'],
                  patterns=[[(0, 0), (1, 2), (2, 1), (3, 2), (4, 0), (5, 2), (6, 1), (7, 2)]]),
             dict(name='Star celesta', role='glint', program=8, pan=.34, rel=-11, vel=28, ladder=(79, 103), len=3,
                  events=[(1, 3, 3), (2, 6, 4), (4, 1, 5), (6, 4, 2), (7, 0, 6)]),
             dict(name='Bass', role='bass', program=43, pan=0, rel=-8, window=(38, 50), skip=['star'],
                  hits=[(0, 'root', 3, 58), (3, 'root', 1, 46), (4, 'root', 2, 54), (6, 'fifth', 2, 46)]),
             dict(name='Bass hold', role='bass', program=43, pan=0, rel=-10, window=(38, 50), only=['star'],
                  hits=[(0, 'root', 8, 48)]),
             dict(name='Timpani', role='bass', program=47, pan=0, rel=-9, window=(36, 50), skip=['star'],
                  hits=[(0, 'root', 2, 66), (4, 'root', 2, 54)]),
             dict(name='Timpani star', role='bass', program=47, pan=0, rel=-11, window=(36, 50), only=['star'],
                  bars=[0, 4], hits=[(0, 'root', 4, 50)]),
             dict(name='Taiko', role='bass', program=116, pan=0, rel=-9, window=(38, 50), only=['climax'],
                  hits=[(0, 'root', 2, 64), (2, 'root', 1, 50), (4, 'root', 2, 58)]),
             dict(name='Kit', role='kit', drums=True, program=0, pan=0, rel=-11, tone=4200, send=.6, skip=['star'],
                  patterns=[[(0, 36, 68), (4, 36, 58), (2, 47, 34), (6, 45, 40)] + tambourine((1, 3, 5, 7), 18)] * 3
                  + [[(0, 36, 68), (4, 36, 58), (5, 47, 44), (6, 45, 50), (7, 43, 56)] + tambourine((1, 3), 18)]),
         ],
         space=room(2.6, .3, 36, 6500)),
]


for _piece in PIECES:
    _piece['transition'] = .65       # the battle handoff the catalog already authors


if __name__ == '__main__':
    elemental.main(PIECES, SESSIONS, 'AudioProduction/BattleMusic', __doc__)
