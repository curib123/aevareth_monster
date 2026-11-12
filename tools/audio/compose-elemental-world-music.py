"""Original calm exploration loops for the nine elemental worlds after Verdant Reach.

Cues: Tideglass Coast (water), Emberfall Peaks (fire), Zephyr Heights (air), Stormforge Reach
(electric), Frostveil Expanse (ice), Dawnspire Sanctuary (light), Umbral Hollow (dark), Venomfen
Marsh (poison) and Astral Reverie (psychic).

Unlike the five screens that share Character Creation's harp sound (compose-calm-harp-music.py), each
world here follows its own brief in tools/audio/world-music-briefs.json: its mode, meter and pulse, its
featured instruments and an accompaniment gesture that belongs to its element (rocking waves, a hearth
sarabande, floating bells, separated circuits that join, glacial stillness, a garden spring, a patient
watch, measured drops, dream fragments). Every piece stays calm: slow tempo, soft dynamics, long rests,
a quiet ambience bed and the same -23 LUFS level as Character Creation.

Every melody is authored below as scale degrees; nothing is sampled from an existing song. Sessions
export as JSON and Standard MIDI so a DAW can edit them.

    python tools/audio/compose-elemental-world-music.py --check               # chord tones, ranges
    python tools/audio/compose-elemental-world-music.py --work-dir <folder>   # render
    python tools/audio/compose-elemental-world-music.py --only bgm_world_tideglass_coast
    python tools/audio/compose-elemental-world-music.py --work-dir <folder> --install

Needs numpy, soundfile, mido, tinysoundfont, FFmpeg on PATH and the pinned GeneralUser GS bank (see
docs/elemental-world-music.md). Unity is never invoked.
"""
from __future__ import annotations
import argparse, hashlib, importlib.util, json, math, shutil
from pathlib import Path
from types import SimpleNamespace
import numpy as np
import soundfile as sf
import mido
import tinysoundfont

_spec = importlib.util.spec_from_file_location('compose_calm_harp_music',
                                               Path(__file__).with_name('compose-calm-harp-music.py'))
calm = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(calm)

ROOT = calm.ROOT
SESSIONS = ROOT / 'tools/audio/elemental-world-sessions'
MUSIC, CATALOG, REFERENCE, RATE = calm.MUSIC, calm.CATALOG, calm.REFERENCE, calm.RATE
write_text = calm.write_text
MODES = {**calm.MODES, 'aeolian': [0, 2, 3, 5, 7, 8, 10]}

# Eighth notes per bar, then the catalog's beatsPerBar/beatUnit.
METERS = {'6/8': dict(eighths=6, beats=6, unit=8), '3/4': dict(eighths=6, beats=3, unit=4),
          '5/4': dict(eighths=10, beats=5, unit=4), '4/4': dict(eighths=8, beats=4, unit=4),
          '7/8': dict(eighths=7, beats=7, unit=8), '3/2': dict(eighths=12, beats=3, unit=2)}

# General MIDI programs used below: 8 celesta, 9 glockenspiel, 10 music box, 11 vibraphone, 12 marimba,
# 14 tubular bells, 15 dulcimer, 19 church organ, 24 nylon guitar, 32 acoustic bass, 40 violin, 41 viola,
# 42 cello, 43 contrabass, 45 pizzicato strings, 46 harp, 47 timpani, 49 slow strings, 53 voice oohs,
# 60 horn, 68 oboe, 69 English horn, 70 bassoon, 71 clarinet, 73 flute, 74 recorder, 75 pan flute.


PIECES = [
    # ---- Water -------------------------------------------------------------------------------------------
    dict(id='bgm_world_tideglass_coast', label='Tideglass Coast: the harbor remembers',
         world='tideglass-coast', element='Water', keeper='Mira, Tide Keeper',
         sync='Pearl tide-pools and a safe harbor: the harp rocks like the tide in 6/8; vibraphone glints are '
              'pearlwater; the wreck-memory section hands the theme to a bowed voice and cello; surf swells under it.',
         tonic=55, mode='mixolydian', bpm=66, meter='6/8',
         form=[('A', 'A', 'tide'), ('B', 'B', 'tide'), ('A2', 'A', 'tide ornament echo'),
               ('C', 'C', 'memory'), ('A3', 'A', 'tide ornament echo')],
         chords={'A': [0, 6, 3, 0, 5, 6, 3, 4], 'B': [3, 0, 6, 5, 3, 1, 6, 4], 'C': [5, 3, 1, 4, 5, 6, 3, 0]},
         melody={'A': ['9:2 11:1 14:3', '13:3 10:2 8:1', '12:2 10:1 14:3', '11:3 9:2 7:1',
                       '9:2 12:1 14:3', '15:3 13:2 10:1', '14:2 12:1 10:3', '11:3 13:2 11:1'],
                 'B': ['14:3 12:2 10:1', '9:2 11:1 16:3', '15:3 13:2 15:1', '14:3 12:2 9:1',
                       '10:2 12:1 14:3', '15:3 12:2 10:1', '13:2 10:1 8:3', '11:3 8:3'],
                 'C': ['9:3 7:3', '10:3 12:3', '12:3 10:3', '11:3 8:3',
                       '9:2 12:1 9:3', '10:3 8:2 10:1', '12:2 10:1 7:3', '9:3 11:2 9:1']},
         parts=[
             dict(name='Lead harp', role='melody', program=46, pan=-.08, rel=0, vel=64, half={'memory': 'first'}),
             dict(name='Bowed voice', role='melody', program=40, pan=.12, rel=-5, tone=3000, vel=40, only=['memory'], half='second'),
             dict(name='Tide harp', role='arp', program=46, pan=-.25, rel=-7, vel=(42, 36), ladder=(45, 70), base=50,
                  patterns=[[(0, 0), (2, 1), (3, 2), (5, 1)], [(0, 0), (2, 2), (3, 3), (5, 2)]], len=4, strong=(0, 3),
                  skip=['memory']),
             dict(name='Pearl vibes', role='glint', program=11, pan=.28, rel=-10, vel=30, ladder=(72, 91), len=6,
                  events=[(1, 3, 3), (3, 0, 4), (5, 3, 2), (7, 0, 5)]),
             dict(name='Cello', role='pad', program=42, pan=.04, rel=-12, vel=30, voicing='open', window=(36, 48)),
             dict(name='Bass', role='bass', program=43, pan=0, rel=-11, window=(36, 50), hits=[(0, 'root', 5, 40)]),
             dict(name='Low recorder', role='echo', program=74, pan=-.28, rel=-9, vel=36, at=3, len=4, shift=0),
         ],
         space=dict(t60=2.4, t60_high=1.4, damp=7000, wet=.34, predelay=.02, seed=11),
         bed=dict(kind='surf', lo=90, hi=1300, tilt=.6, db=-29, cycles=10, depth=.85)),

    # ---- Fire --------------------------------------------------------------------------------------------
    dict(id='bgm_world_emberfall_peaks', label='Emberfall Peaks: a hearth for every refuge',
         world='emberfall-peaks', element='Fire', keeper='Kael, Hearth Keeper',
         sync='Basalt chimneys and a living coal: a 3/4 sarabande for cello and bassoon in dialogue, a horn that '
              'warms the middle, sparse pizzicato embers and a soft timpani; no climax, only shared warmth.',
         tonic=45, mode='aeolian', bpm=76, meter='3/4',
         form=[('A', 'A', 'dialogue'), ('B', 'B', 'warm'), ('A2', 'A', 'dialogue ornament'),
               ('C', 'C', 'solo'), ('A3', 'A', 'dialogue ornament warm')],
         chords={'A': [0, 5, 3, 6, 0, 2, 6, 4], 'B': [5, 3, 0, 6, 5, 2, 6, 0], 'C': [3, 0, 5, 4, 3, 6, 2, 4]},
         melody={'A': ['7:4 9:2', '9:2 12:4', '10:2 12:2 10:2', '8:4 6:2',
                       '7:2 9:2 11:2', '11:4 9:2', '13:2 10:2 8:2', '11:4 8:2'],
                 'B': ['12:4 14:2', '14:2 12:2 10:2', '11:4 9:2', '13:4 10:2',
                       '14:2 12:2 9:2', '11:2 13:2 11:2', '10:4 8:2', '7:6'],
                 'C': ['r:2 10:2 12:2', '14:4 11:2', '12:2 9:2 r:2', '11:4 8:2',
                       'r:2 10:2 14:2', '13:4 10:2', '11:2 9:2 6:2', '8:4 r:2']},
         parts=[
             dict(name='Cello', role='melody', program=42, pan=-.1, rel=0, tone=2600, vel=66, bars_in={'dialogue': [0, 1, 4, 5]}),
             dict(name='Bassoon answer', role='melody', program=70, pan=.1, rel=-1, vel=60, only=['dialogue'],
                  bars=[2, 3, 6, 7]),
             dict(name='Bassoon double', role='melody', program=70, pan=.14, rel=-9, vel=44, octave=-1,
                  skip=['dialogue', 'solo']),
             dict(name='Hearth strings', role='pad', program=49, pan=0, rel=-13, vel=24, voicing='open', window=(45, 56),
                  skip=['solo']),
             dict(name='Natural horn', role='pad', program=60, pan=.16, rel=-10, vel=34, voicing='fifths', window=(45, 58),
                  every=2, only=['warm']),
             dict(name='Bass', role='bass', program=43, pan=0, rel=-10, window=(33, 45),
                  hits=[(0, 'root', 4, 48), (4, 'fifth', 2, 38)]),
             dict(name='Frame drum', role='bass', program=47, pan=-.05, rel=-12, window=(33, 45), only=['warm'],
                  bars=[0, 4], hits=[(0, 'root', 4, 26)]),
             dict(name='Dulcimer', role='arp', program=15, pan=-.3, rel=-8, tone=2800, vel=(40, 34), ladder=(57, 81), base=60,
                  patterns=[[(2, 1), (4, 3)], [(0, 2), (4, 1)]], len=3, bars=[0, 2, 4, 6]),
             dict(name='Embers', role='glint', program=45, pan=.3, rel=-9, tone=4000, vel=30, ladder=(69, 90), len=2,
                  events=[(1, 4, 3), (3, 0, 5), (5, 2, 4), (6, 4, 6), (7, 0, 2)]),
         ],
         space=dict(t60=1.7, t60_high=1.0, damp=5000, wet=.24, predelay=.015, seed=12),
         bed=dict(kind='hearth air', lo=120, hi=700, tilt=.8, db=-31, cycles=6, depth=.6)),

    # ---- Air ---------------------------------------------------------------------------------------------
    dict(id='bgm_world_zephyr_heights', label='Zephyr Heights: the wind organ\'s promise',
         world='zephyr-heights', element='Air', keeper='Sora, Bell Keeper',
         sync='Cloudstone aeries and answered bells: an alto flute and a high viola pass a rising theme across the '
              'stereo field, a light harp keeps the steps, a pan-flute organ holds the air and two bells answer.',
         tonic=48, mode='lydian', bpm=84, meter='3/4',
         form=[('A', 'A', 'cross'), ('B', 'B', 'join'), ('A2', 'A', 'cross ornament'),
               ('C', 'C', 'apart'), ('A3', 'A', 'join ornament')],
         chords={'A': [0, 1, 4, 5, 0, 2, 1, 4], 'B': [2, 5, 1, 4, 2, 0, 1, 4], 'C': [0, 4, 5, 2, 1, 5, 1, 4]},
         melody={'A': ['7:2 9:2 11:2', '12:4 10:2', '11:2 13:2 15:2', '14:4 12:2',
                       '9:2 11:2 14:2', '13:4 11:2', '12:2 15:2 12:2', '11:4 r:2'],
                 'B': ['13:2 16:2 13:2', '14:4 16:2', '15:2 12:2 10:2', '13:4 11:2',
                       '11:2 13:2 16:2', '14:2 11:2 9:2', '12:4 10:2', '11:6'],
                 'C': ['14:4 r:2', 'r:2 13:2 11:2', '12:4 r:2', 'r:2 11:2 13:2',
                       '15:4 12:2', '14:2 12:2 9:2', '10:4 12:2', '11:6']},
         parts=[
             dict(name='Alto flute', role='melody', program=73, pan=-.18, rel=0, vel=60,
                  bars_in={'cross': [0, 1, 4, 5], 'apart': [0, 2, 4, 6]}),
             dict(name='Viola harmonics', role='melody', program=41, pan=.24, rel=-3, tone=3000, vel=38, octave=1,
                  bars_in={'cross': [2, 3, 6, 7], 'apart': [1, 3, 5, 7]}),
             dict(name='Light harp', role='arp', program=46, pan=-.3, rel=-8, vel=(40, 34), ladder=(55, 79), base=55,
                  patterns=[[(0, 0), (2, 2), (4, 3)], [(0, 1), (2, 3), (4, 4)]], len=3, bars=[0, 2, 4, 6]),
             dict(name='Wind organ', role='pad', program=75, pan=0, rel=-12, tone=3500, vel=24, voicing='fifths', window=(60, 72),
                  every=2, skip=['apart']),
             dict(name='Soft chimes', role='glint', program=9, pan=.34, rel=-10, tone=5000, vel=26, ladder=(74, 96), len=5,
                  events=[(3, 2, 3), (5, 0, 2), (7, 4, 4)]),
         ],
         space=dict(t60=2.8, t60_high=2.0, damp=10000, wet=.36, predelay=.025, seed=13),
         bed=dict(kind='wind', lo=300, hi=3200, tilt=.3, db=-30, cycles=7, depth=.8)),

    # ---- Electric ----------------------------------------------------------------------------------------
    dict(id='bgm_world_stormforge_reach', label='Stormforge Reach: the current we share',
         world='stormforge-reach', element='Electric', keeper='Iona, Circuit Keeper',
         sync='Conductive gantries and a repaired circuit: cello and clarinet play separated gestures in 5/4 (3+2), '
              'join into one theme with a horn and muted dulcimer, then thin out; vibraphone sparks, distant rain.',
         tonic=40, mode='dorian', bpm=75, meter='5/4',
         form=[('A', 'A', 'sep'), ('B', 'B', 'unite'), ('C', 'C', 'dismantle')],
         chords={'A': [0, 3, 0, 6, 2, 3, 6, 4], 'B': [3, 0, 6, 2, 3, 0, 6, 4], 'C': [0, 2, 3, 0, 6, 3, 6, 4]},
         melody={'A': ['7:4 9:2 11:4', 'r:2 10:4 12:4', '11:6 9:4', '13:4 10:2 8:4',
                       '9:4 11:2 13:4', 'r:2 12:4 14:4', '13:6 10:4', '11:6 8:4'],
                 'B': ['14:4 12:2 10:4', '11:4 14:2 16:4', '15:6 13:4', '13:4 11:2 9:4',
                       '12:4 14:2 17:4', '16:6 14:4', '13:4 10:2 8:4', '11:10'],
                 'C': ['9:6 7:4', '9:4 11:6', '10:6 12:4', '11:6 7:4',
                       '8:4 10:6', '12:6 10:4', '8:6 r:4', '8:10']},
         parts=[
             dict(name='Rounded cello', role='melody', program=42, pan=-.14, rel=0, tone=2800, vel=64, bars_in={'sep': [0, 2, 4, 6]}),
             dict(name='Bass clarinet', role='melody', program=71, pan=.16, rel=-1, vel=56, bars=[1, 3, 5, 7], only=['sep']),
             dict(name='Clarinet unite', role='melody', program=71, pan=.16, rel=-5, vel=46, octave=1, only=['unite']),
             dict(name='Muted dulcimer', role='arp', program=15, pan=-.3, rel=-8, tone=2600, vel=(38, 32), ladder=(52, 76), base=52,
                  patterns=[[(0, 0), (6, 2)]], len=3, bars=[0, 2, 4, 6]),
             dict(name='Plucked strings', role='glint', program=45, pan=.3, rel=-10, vel=36, ladder=(52, 76), len=2,
                  events=[(2, 3, 2), (5, 6, 3)]),
             dict(name='Spark vibes', role='glint', program=11, pan=.34, rel=-11, vel=28, ladder=(72, 91), len=4,
                  events=[(1, 6, 3), (4, 0, 4), (6, 3, 2)]),
             dict(name='Restrained horn', role='pad', program=60, pan=.1, rel=-10, vel=30, voicing='fifths',
                  window=(40, 52), every=2, only=['unite']),
             dict(name='Warm strings', role='pad', program=49, pan=0, rel=-13, vel=22, voicing='open', window=(40, 55),
                  only=['unite']),
             dict(name='Bass', role='bass', program=43, pan=0, rel=-9, window=(40, 52), skip=['dismantle'],
                  hits=[(0, 'root', 6, 46), (6, 'fifth', 4, 38)]),
             dict(name='Low root', role='bass', program=43, pan=0, rel=-12, window=(40, 52), only=['dismantle'],
                  hits=[(0, 'root', 10, 36)], bars=[0, 2, 4, 6]),
         ],
         space=dict(t60=2.0, t60_high=1.1, damp=6000, wet=.26, predelay=.02, seed=14),
         bed=dict(kind='distant rain', lo=1800, hi=9000, tilt=0.0, db=-34, cycles=3, depth=.25)),

    # ---- Ice ---------------------------------------------------------------------------------------------
    dict(id='bgm_world_frostveil_expanse', label='Frostveil Expanse: the last door stays open',
         world='frostveil-expanse', element='Ice', keeper='Eira, Aurora Keeper',
         sync='Glacier shelves and the long aurora: near-motionless alto-flute phrases in 4/4 at quarter = 60, a '
              'low viola for shelter, slow strings that bloom like an aurora and rare harp harmonics and music-box '
              'notes in a cold, wide hall with snow-soft wind.',
         tonic=54, mode='aeolian', bpm=60, meter='4/4',
         form=[('A', 'A', 'still'), ('B', 'B', 'aurora'), ('A2', 'A', 'still ornament')],
         chords={'A': [0, 5, 3, 0, 5, 6, 3, 4], 'B': [5, 6, 0, 2, 3, 5, 6, 4]},
         melody={'A': ['7:8', '9:8', '10:4 12:4', '11:8', '9:4 12:4', '13:4 10:4', '12:4 10:4', '11:8'],
                 'B': ['9:2 12:2 14:4', '13:4 10:2 8:2', '11:2 14:2 16:4', '13:4 11:2 9:2',
                       '12:2 14:2 17:4', '16:4 14:2 12:2', '13:2 10:2 8:4', '11:4 8:4']},
         parts=[
             dict(name='Alto flute', role='melody', program=73, pan=-.1, rel=0, vel=54),
             dict(name='Low viola', role='pad', program=41, pan=.06, rel=-11, tone=2400, vel=28, voicing='sus', window=(42, 54), every=2),
             dict(name='Aurora strings', role='pad', program=49, pan=0, rel=-11, tone=3000, vel=30, voicing='open', window=(54, 66),
                  every=2, only=['aurora']),
             dict(name='Harp harmonics', role='glint', program=46, pan=.3, rel=-10, vel=32, ladder=(76, 96), len=8,
                  events=[(0, 0, 2), (3, 4, 4), (6, 0, 3)]),
             dict(name='Music box', role='glint', program=10, pan=-.34, rel=-12, tone=4500, vel=24, ladder=(79, 96), len=6,
                  events=[(5, 2, 3)], cycle=16),
         ],
         space=dict(t60=4.2, t60_high=3.0, damp=11000, wet=.42, predelay=.035, seed=15),
         bed=dict(kind='snow wind', lo=130, hi=900, tilt=.8, db=-31, cycles=5, depth=.9)),

    # ---- Light -------------------------------------------------------------------------------------------
    dict(id='bgm_world_dawnspire_sanctuary', label='Dawnspire Sanctuary: the garden without walls',
         world='dawnspire-sanctuary', element='Light', keeper='Avel, Garden Keeper',
         sync='Sunstone terraces and an open gate: a warm harp states the theme alone, lyrical violins and a low '
              'horn widen it, a celesta spring runs through the quiet middle and voices open the return.',
         tonic=53, mode='lydian', bpm=66, meter='4/4',
         form=[('A', 'A', 'simple'), ('B', 'B', 'widen'), ('C', 'C', 'spring'), ('A2', 'A', 'open ornament')],
         chords={'A': [0, 4, 5, 1, 0, 2, 5, 4], 'B': [5, 1, 0, 4, 5, 2, 1, 4], 'C': [0, 2, 5, 1, 0, 4, 1, 4]},
         melody={'A': ['9:2 11:2 14:4', '15:2 13:2 11:4', '12:2 14:2 16:4', '15:4 12:2 10:2',
                       '14:2 11:2 9:4', '13:2 11:2 9:4', '12:4 14:2 12:2', '11:6 13:2'],
                 'B': ['16:2 14:2 12:4', '15:2 12:2 10:4', '14:4 11:2 9:2', '13:4 11:4',
                       '12:2 14:2 16:2 14:2', '13:4 16:2 13:2', '15:2 12:2 10:2 12:2', '11:4 13:4'],
                 'C': ['9:4 r:4', 'r:4 11:2 13:2', '12:4 14:4', '15:6 r:2',
                       '14:2 11:2 9:4', '13:4 11:2 8:2', '10:4 12:4', '11:8']},
         parts=[
             dict(name='Warm harp', role='melody', program=46, pan=-.1, rel=0, vel=62),
             dict(name='Lyrical violins', role='melody', program=40, pan=.14, rel=-4, tone=3000, vel=42, only=['widen', 'open']),
             dict(name='Lute', role='arp', program=24, pan=-.28, rel=-8, vel=(40, 34), ladder=(48, 72), base=50,
                  patterns=[[(0, 0), (2, 2), (4, 1), (6, 2)], [(0, 0), (2, 1), (4, 3), (6, 1)]], len=3, skip=['spring']),
             dict(name='Spring harp', role='arp', program=46, pan=-.2, rel=-8, vel=(32, 28), ladder=(65, 89), base=65,
                  patterns=[[(0, 0), (1, 1), (2, 2), (3, 3), (4, 2), (5, 1), (6, 2), (7, 3)]], len=2, only=['spring']),
             dict(name='Low horn', role='pad', program=60, pan=.16, rel=-12, vel=32, voicing='fifths', window=(41, 53),
                  every=2, only=['widen', 'open']),
             dict(name='Celesta', role='glint', program=8, pan=.3, rel=-11, vel=26, ladder=(72, 96), len=4,
                  events=[(1, 4, 2), (3, 0, 4), (5, 4, 3), (7, 0, 5)]),
             dict(name='Voices', role='pad', program=53, pan=0, rel=-13, vel=22, voicing='open', window=(53, 65), every=2,
                  only=['open', 'spring']),
             dict(name='Bass', role='bass', program=32, pan=0, rel=-10, window=(36, 48),
                  hits=[(0, 'root', 6, 44), (4, 'fifth', 3, 36)]),
         ],
         space=dict(t60=2.5, t60_high=1.6, damp=9000, wet=.32, predelay=.025, seed=16),
         bed=dict(kind='fountain air', lo=2200, hi=8500, tilt=.2, db=-37, cycles=4, depth=.3)),

    # ---- Dark --------------------------------------------------------------------------------------------
    dict(id='bgm_world_umbral_hollow', label='Umbral Hollow: names for the patient watch',
         world='umbral-hollow', element='Dark', keeper='Nyra, Vigil Keeper',
         sync='Moonroot balconies and restored names: a stately 3/2 where the English horn speaks a short name '
              'and a bass viol answers, a quiet organ admits warmth, a low bell keeps the watch; welcoming, not eerie.',
         tonic=47, mode='aeolian', bpm=90, meter='3/2',
         form=[('A', 'A', 'name'), ('B', 'B', 'warm'), ('A2', 'A', 'name ornament')],
         chords={'A': [0, 3, 0, 4, 5, 6, 3, 4], 'B': [2, 5, 0, 6, 2, 3, 6, 4]},
         melody={'A': ['7:2 9:4 11:4 9:2', '10:2 12:4 10:4 7:2', '9:2 11:4 14:4 11:2', '11:2 13:4 11:4 8:2',
                       '9:2 12:4 9:4 7:2', '10:2 13:4 10:4 8:2', '12:2 10:4 7:4 10:2', '11:2 8:4 6:6'],
                 'B': ['9:4 11:4 13:4', '12:6 9:6', '11:4 14:4 11:4', '13:6 10:6',
                       '11:4 13:4 16:4', '14:6 12:6', '15:4 13:4 10:4', '11:6 8:6']},
         parts=[
             dict(name='English horn', role='melody', program=69, pan=-.12, rel=0, vel=60, half={'name': 'first'}),
             dict(name='Bass viol', role='melody', program=42, pan=.12, rel=-2, vel=46, octave=-1, only=['name'], half='second'),
             dict(name='Bass viol warm', role='melody', program=42, pan=.12, rel=-6, vel=38, octave=-1, only=['warm']),
             dict(name='Wooden flute', role='melody', program=73, pan=.2, rel=-9, vel=34, octave=1, only=['warm']),
             dict(name='Low organ', role='pad', program=19, pan=0, rel=-13, vel=24, voicing='sus', window=(40, 52), every=2),
             dict(name='Soft voices', role='pad', program=53, pan=.04, rel=-15, vel=20, voicing='open', window=(47, 59),
                  every=2, only=['warm']),
             dict(name='Candle harp', role='glint', program=46, pan=.3, rel=-10, vel=36, ladder=(59, 83), len=6,
                  events=[(0, 0, 2), (2, 6, 4), (4, 0, 3), (6, 6, 5)]),
             dict(name='Watch bell', role='glint', program=14, pan=-.2, rel=-12, vel=24, ladder=(47, 59), len=10,
                  events=[(0, 0, 0)], only=['name']),
             dict(name='Bass', role='bass', program=43, pan=0, rel=-12, window=(40, 52), bars=[0, 2, 4, 6],
                  hits=[(0, 'root', 10, 38)]),
         ],
         space=dict(t60=4.5, t60_high=2.2, damp=3400, wet=.46, predelay=.04, seed=17),
         bed=dict(kind='cathedral air', lo=60, hi=450, tilt=.8, db=-31, cycles=4, depth=.6)),

    # ---- Poison ------------------------------------------------------------------------------------------
    dict(id='bgm_world_venomfen_marsh', label='Venomfen Marsh: medicine in the living fen',
         world='venomfen-marsh', element='Poison', keeper='Tavi, Fen Apothecary',
         sync='Fungal causeways and careful medicine: a curious oboe over a plucked viol in an unhurried 7/8 '
              '(3+2+2), marimba drops measured out like doses, a low cello and wetland air; never a swamp joke.',
         tonic=55, mode='dorian', bpm=70, meter='7/8',
         form=[('A', 'A', 'study'), ('B', 'B', 'balance'), ('C', 'C', 'dose'), ('A2', 'A', 'study ornament recap')],
         chords={'A': [0, 2, 6, 3, 0, 6, 1, 4], 'B': [3, 0, 2, 6, 3, 1, 6, 4], 'C': [0, 6, 3, 0, 2, 6, 1, 4]},
         melody={'A': ['7:3 9:2 11:2', '9:2 11:2 13:3', '13:3 10:2 8:2', '10:2 12:2 14:3',
                       '11:3 9:2 7:2', '8:2 10:2 13:3', '12:3 10:2 8:2', '11:4 8:3'],
                 'B': ['14:3 12:2 10:2', '11:2 14:2 16:3', '13:3 11:2 9:2', '15:2 13:2 10:3',
                       '12:2 14:2 17:3', '15:3 12:2 10:2', '13:4 10:3', '11:3 13:2 11:2'],
                 'C': ['9:3 r:4', 'r:3 10:2 8:2', '12:3 r:4', 'r:3 11:2 9:2',
                       '11:3 9:2 r:2', '13:3 r:4', '10:2 12:2 r:3', '11:3 8:4']},
         parts=[
             dict(name='Warm oboe', role='melody', program=68, pan=-.1, rel=0, tone=3000, vel=60),
             dict(name='Plucked viol', role='arp', program=45, pan=-.26, rel=-7, vel=(46, 40), ladder=(43, 64), base=43,
                  patterns=[[(0, 0), (3, 2), (5, 1)]], len=3, strong=(0,), bars=[0, 2, 4, 6]),
             dict(name='Viol breath', role='arp', program=45, pan=-.26, rel=-9, vel=(40, 36), ladder=(43, 64), base=43,
                  patterns=[[(0, 0)]], len=3, bars=[1, 3, 5, 7]),
             dict(name='Low cello', role='pad', program=42, pan=.06, rel=-12, vel=28, voicing='sus', window=(36, 48), every=2),
             dict(name='Sparse dulcimer', role='glint', program=15, pan=.3, rel=-11, tone=3000, vel=36, ladder=(60, 84), len=3,
                  events=[(1, 3, 2), (3, 5, 3), (5, 0, 4), (6, 3, 2)], skip=['dose']),
             dict(name='Dose marimba', role='glint', program=12, pan=.26, rel=-9, tone=4000, vel=34, ladder=(62, 86), len=2,
                  events=[(0, 3, 3), (1, 5, 4), (2, 3, 5), (3, 5, 3), (4, 3, 4), (5, 5, 5), (6, 3, 3), (7, 5, 4)],
                  only=['dose']),
             dict(name='Drop marimba', role='glint', program=12, pan=.26, rel=-11, tone=4000, vel=30, ladder=(62, 86), len=2,
                  events=[(2, 5, 3), (6, 3, 4)], skip=['dose']),
             dict(name='Damped drum', role='bass', program=47, pan=-.05, rel=-13, window=(33, 45), only=['recap'],
                  bars=[0, 4], hits=[(0, 'root', 3, 24)]),
         ],
         space=dict(t60=1.5, t60_high=.8, damp=4800, wet=.22, predelay=.015, seed=18),
         bed=dict(kind='wetland air', lo=150, hi=900, tilt=.7, db=-33, cycles=8, depth=.5)),

    # ---- Psychic -----------------------------------------------------------------------------------------
    dict(id='bgm_world_astral_reverie', label='Astral Reverie: a place for another light',
         world='astral-reverie', element='Psychic', keeper='Selene, Dream Keeper',
         sync='Constellation paths and an empty seat: a viola and a harp hand one theme back and forth in '
              'fragments, a celesta answers, the voices briefly join and the loop ends on an open chord.',
         tonic=51, mode='lydian', bpm=60, meter='4/4',
         form=[('A', 'A', 'frag'), ('B', 'B', 'talk'), ('A2', 'A', 'unite ornament')],
         chords={'A': [0, 5, 2, 1, 0, 2, 1, 4], 'B': [5, 1, 4, 0, 5, 2, 1, 4]},
         melody={'A': ['9:3 11:1 14:4', '12:3 9:1 7:4', '9:2 11:2 13:2 11:2', '15:3 12:1 10:4',
                       '14:3 11:1 9:4', '11:2 13:2 16:4', '12:3 15:1 12:4', '11:4 8:4'],
                 'B': ['12:4 14:2 16:2', '15:4 12:2 10:2', '13:4 11:2 8:2', '14:4 11:2 9:2',
                       '16:4 14:2 12:2', '13:4 16:2 13:2', '15:2 12:2 10:4', '11:8']},
         parts=[
             dict(name='Warm viola', role='melody', program=41, pan=-.16, rel=0, tone=2300, vel=58,
                  half={'frag': 'first'}, bars_in={'talk': [0, 2, 4, 6]}),
             dict(name='Harp', role='melody', program=46, pan=.14, rel=-1, vel=58, half={'frag': 'second'},
                  bars_in={'talk': [1, 3, 5, 7]}),
             dict(name='Celesta echo', role='echo', program=8, pan=.3, rel=-9, vel=30, at=4, len=4, shift=7,
                  tag='talk'),
             dict(name='Celesta unite', role='echo', program=8, pan=.3, rel=-9, vel=30, at=4, len=4, shift=7,
                  tag='unite'),
             dict(name='Harp rise', role='arp', program=46, pan=-.24, rel=-9, vel=(32, 28), ladder=(51, 75), base=51,
                  patterns=[[(0, 0), (2, 1), (4, 2), (6, 3)]], len=3, only=['talk'], bars=[0, 4]),
             dict(name='Strings', role='pad', program=49, pan=0, rel=-13, vel=20, voicing='sus', window=(51, 63), every=2,
                  only=['unite']),
             dict(name='String harmonics', role='glint', program=40, pan=-.3, rel=-13, tone=4500, vel=20, ladder=(79, 96), len=8,
                  events=[(0, 0, 2), (4, 4, 3)]),
             dict(name='Starlight', role='glint', program=8, pan=.34, rel=-12, tone=5000, vel=22, ladder=(79, 103), len=4,
                  events=[(2, 4, 2), (5, 0, 4), (7, 4, 3)]),
             dict(name='Bass viol', role='bass', program=43, pan=0, rel=-12, window=(39, 51), bars=[0, 2, 4, 6],
                  hits=[(0, 'root', 8, 38)]),
         ],
         space=dict(t60=3.6, t60_high=2.6, damp=9000, wet=.40, predelay=.03, seed=19),
         bed=dict(kind='observatory air', lo=200, hi=1800, tilt=.5, db=-40, cycles=3, depth=.5)),
]


def parse_bar(text, eighths):
    notes = []
    for token in text.split():
        degree, length = token.split(':')
        notes.append((None if degree == 'r' else int(degree), int(length)))
    if sum(e for _, e in notes) != eighths:
        raise ValueError(f'bar "{text}" does not fill {eighths} eighth notes')
    return notes


def ornament(notes):
    """Developed returns: a stepwise passing tone where a long note falls to a lower one."""
    result = []
    for index, (degree, eighths) in enumerate(notes):
        following = notes[index + 1][0] if index + 1 < len(notes) else None
        if degree is not None and eighths >= 3 and following is not None and following <= degree - 2:
            result.extend([(degree, eighths - 1), (degree - 1, 1)])
        else:
            result.append((degree, eighths))
    return result


class Score(calm.Score):
    """One elemental world: a melody on chosen voices plus pad, bass, arpeggio, glint and echo roles."""

    def __init__(self, spec):
        self.spec = spec
        self.tonic = spec['tonic']
        self.scale = MODES[spec['mode']]
        self.meter = METERS[spec['meter']]
        self.eighths = self.meter['eighths']
        self.bar_q = self.eighths / 2          # quarter notes per bar; beats are measured in quarters

    # -- helpers --------------------------------------------------------------------------------------------
    def active(self, part, tags, local):
        if part.get('only') and not tags & set(part['only']):
            return False
        if part.get('skip') and tags & set(part['skip']):
            return False
        bars = part.get('bars')
        for tag, allowed in part.get('bars_in', {}).items():
            if tag in tags:
                bars = allowed
        return bars is None or local in bars

    def add(self, index, beat, length, pitch, velocity, rigid=False):
        drift, touch = self.nudge(self.counters[index], index)
        self.counters[index] += 1
        start = max(0.0, beat + (0 if rigid else drift))
        self.tracks[index]['notes'].append([round(start, 5), round(length, 5), int(pitch),
                                            int(max(1, min(112, velocity + touch)))])

    def ladder(self, ctx, low, high):
        return sorted(p for p in range(low, high + 1) if any((p - c) % 12 == 0 for c in ctx.chord))

    # -- roles ----------------------------------------------------------------------------------------------
    def role_melody(self, index, part, ctx):
        half = part.get('half')
        if isinstance(half, dict):
            half = next((h for t, h in half.items() if t in ctx.tags), None)
        cursor = 0
        for degree, eighths in ctx.notes:
            wanted = (half is None or (half == 'first' and cursor < self.eighths / 2)
                      or (half == 'second' and cursor >= self.eighths / 2))
            if degree is not None and wanted:
                for _ in range(part.get('harm', 0)):       # a chord tone below, so the line never clashes
                    degree -= 1
                    while degree % 7 not in ctx.chord_degrees:
                        degree -= 1
                shifted = degree + part.get('shift', 0) + 7 * part.get('octave', 0)
                add_vel = (part['vel'] + (3 if cursor == 0 else -2)) * ctx.level
                self.add(index, ctx.start + (cursor + part.get('delay', 0)) * .5,
                         eighths * .5 * part.get('legato', .92), self.pitch(shifted), round(add_vel), rigid=cursor == 0)
            cursor += eighths

    def role_echo(self, index, part, ctx):
        if part.get('tag', 'echo') in ctx.tags and ctx.local % 2 == 0 and ctx.first_degree is not None:
            pitch = self.pitch(ctx.first_degree + part.get('shift', 7))
            if part.get('range', (52, 100))[0] <= pitch <= part.get('range', (52, 100))[1]:
                self.add(index, ctx.start + part.get('at', 3) * .5, part.get('len', 4) * .5, pitch, part['vel'])

    def role_pad(self, index, part, ctx):
        every = part.get('every', 1)
        if ctx.local % every:
            return
        low, high = part['window']
        root = self.fit(ctx.chord[0], low, low + 11)
        third = root + (ctx.chord[1] - root) % 12
        fifth = third + (ctx.chord[2] - third) % 12
        pitches = {'triad': [root, third, fifth], 'open': [root, fifth, third + 12], 'fifths': [root, fifth],
                   'sus': [root, fifth, root + 12], 'root': [root]}[part.get('voicing', 'triad')]
        bars = min(every, len(ctx.roots) - ctx.local)
        for pitch in pitches:
            self.add(index, ctx.start, bars * self.bar_q - .05, pitch, round(part['vel'] * ctx.level), rigid=True)

    def role_bass(self, index, part, ctx):
        low, high = part['window']
        root = self.fit(ctx.chord[0], low, high)
        fifth = self.fit(ctx.chord[2], low, high + 5)
        for offset, which, length, velocity in part['hits']:
            pitch = root if which == 'root' else fifth if which == 'fifth' else (root if ctx.local % 2 == 0 else fifth)
            self.add(index, ctx.start + offset * .5, length * .5 * .95, pitch, round(velocity * ctx.level), rigid=offset == 0)

    def role_arp(self, index, part, ctx):
        low, high = part['ladder']
        tones = self.ladder(ctx, low, high)
        base = next(i for i, p in enumerate(tones) if p >= part.get('base', low))
        pattern = part['patterns'][(ctx.bar // part.get('every', 2)) % len(part['patterns'])]
        strong, weak = part['vel']
        for offset, step in pattern:
            pitch = tones[max(0, min(len(tones) - 1, base + step))]
            self.add(index, ctx.start + offset * .5 + part.get('lag', .0125), part.get('len', 2) * .5 * .9, pitch,
                     round((strong if offset in part.get('strong', (0,)) else weak) * ctx.level))

    def role_kit(self, index, part, ctx):
        """General MIDI percussion: one pattern per bar, cycling every len(patterns) bars."""
        for offset, key, velocity in part['patterns'][ctx.local % len(part['patterns'])]:
            self.add(index, ctx.start + offset * .5, .12, key, round(velocity * ctx.level), rigid=offset == 0)

    def role_glint(self, index, part, ctx):
        low, high = part['ladder']
        tones = self.ladder(ctx, low, high)
        for cycle_bar, offset, step in part['events']:
            if ctx.bar % part.get('cycle', 8) == cycle_bar:
                self.add(index, ctx.start + offset * .5 + .03, part.get('len', 4) * .5,
                         tones[min(len(tones) - 1, step)], round(part['vel'] * ctx.level))

    # -- build ----------------------------------------------------------------------------------------------
    def build(self):
        spec = self.spec
        self.tracks = [{'name': p['name'], 'role': p['role'], 'program': p['program'], 'pan': p['pan'],
                        'rel': p.get('rel', 0 if i == 0 else -9), 'send': p.get('send', 1.0), 'tone': p.get('tone'),
                        'notes': []}
                       for i, p in enumerate(spec['parts'])]
        for track, part in zip(self.tracks, spec['parts']):
            if part.get('drums'):
                track['drums'] = True
        self.counters = [0] * len(self.tracks)
        bar = 0
        for name, source, tags_text in spec['form']:
            tags = set(tags_text.split()) | {name, source}
            roots = spec['chords'][source]
            level = 1.04 if source == 'B' else .96 if source == 'C' else 1.0
            for local, root in enumerate(roots):
                notes = parse_bar(spec['melody'][source][local], self.eighths)
                chord_degrees = {(root + k) % 7 for k in (0, 2, 4)}
                first = next((d for d, _ in notes if d is not None), None)
                if first is None or first % 7 not in chord_degrees:
                    raise ValueError(f"{spec['id']} {name}{local}: the first sounding note must be a chord tone")
                if 'ornament' in tags:
                    notes = ornament(notes)
                ctx = SimpleNamespace(bar=bar, local=local, tags=tags, roots=roots, level=level, notes=notes,
                                      first_degree=first, start=bar * self.bar_q, chord=self.chord(root),
                                      chord_degrees=chord_degrees)
                for index, part in enumerate(spec['parts']):
                    if self.active(part, tags, local):
                        getattr(self, 'role_' + part['role'])(index, part, ctx)
                bar += 1
        seconds = round(bar * self.bar_q * 60 / spec['bpm'] * RATE) / RATE
        session = {'id': spec['id'], 'label': spec['label'], 'kind': spec.get('kind', 'original-elemental-world')}
        session.update({k: spec[k] for k in ('world', 'element', 'keeper', 'sync', 'battle', 'story') if k in spec})
        session.update({'bpm': spec['bpm'], 'meter': spec['meter'], 'beatsPerBar': self.meter['beats'],
                        'beatUnit': self.meter['unit'], 'bars': bar, 'loop': True, 'durationSeconds': seconds,
                        'key': f"tonic MIDI {spec['tonic']} {spec['mode']}", 'transitionSeconds': spec.get('transition', calm.TRANSITION_SECONDS),
                        'form': ' '.join(n for n, _, _ in spec['form']), 'space': spec['space'], 'bed': spec.get('bed'),
                        'tracks': [t for t in self.tracks if t['notes']]})
        return session


def check(spec):
    """Print each voice's pitch range and how many melody pulses are chord tones or large leaps."""
    score = Score(spec)
    session = score.build()
    print(f"\n{spec['id']}  {spec['meter']}  {session['bars']} bars  {session['durationSeconds']:.1f} s")
    for track in session['tracks']:
        pitches = [n[2] for n in track['notes']]
        print(f"  {track['name']:<18} program {track['program']:>3}  notes {len(pitches):>4}  "
              f"MIDI {min(pitches)}-{max(pitches)}")
    pulses = chord_pulses = leaps = sounding = chord_time = 0
    seen = set()
    for _, source, _ in spec['form']:
        if source in seen:
            continue
        seen.add(source)
        previous = None
        for local, root in enumerate(spec['chords'][source]):
            cursor = 0
            for degree, eighths in parse_bar(spec['melody'][source][local], score.eighths):
                if degree is not None:
                    sounding += eighths
                    chord_time += eighths if degree % 7 in {(root + k) % 7 for k in (0, 2, 4)} else 0
                    if cursor == 0:
                        pulses += 1
                        chord_pulses += degree % 7 in {(root + k) % 7 for k in (0, 2, 4)}
                    if previous is not None and abs(degree - previous) > 7:
                        leaps += 1
                    previous = degree
                cursor += eighths
    print(f"  bar-start notes that are chord tones: {chord_pulses}/{pulses}; written melody time on chord tones: "
          f"{100 * chord_time / sounding:.0f}%; leaps above an octave: {leaps}")


def export_session(session, folder=SESSIONS):
    folder.mkdir(parents=True, exist_ok=True)
    write_text(folder / f"{session['id']}.json", json.dumps(session, indent=2) + '\n')
    midi = mido.MidiFile(type=1, ticks_per_beat=960)
    tempo = mido.MidiTrack()
    midi.tracks.append(tempo)
    tempo.append(mido.MetaMessage('set_tempo', tempo=mido.bpm2tempo(session['bpm'])))
    tempo.append(mido.MetaMessage('time_signature', numerator=session['beatsPerBar'], denominator=session['beatUnit']))
    melodic = iter(c for c in range(16) if c != 9)
    for part in session['tracks']:
        channel = 9 if part.get('drums') else next(melodic)
        track = mido.MidiTrack()
        midi.tracks.append(track)
        track.append(mido.MetaMessage('track_name', name=part['name']))
        if not part.get('drums'):
            track.append(mido.Message('program_change', channel=channel, program=part['program']))
        track.append(mido.Message('control_change', channel=channel, control=10, value=round((part['pan'] + 1) * 63.5)))
        events = []
        for beat, length, key, velocity in part['notes']:
            events.extend([(round(beat * 960), 1, key, velocity), (round((beat + length) * 960), 0, key, 0)])
        last = 0
        for tick, on, key, velocity in sorted(events):
            track.append(mido.Message('note_on' if on else 'note_off', channel=channel, note=key,
                                      velocity=velocity, time=tick - last))
            last = tick
    midi.save(str(folder / f"{session['id']}.mid"))


def render_part(session, part, soundfont):
    """One voice's dry signal; the last notes ring into the first bar so the loop joins seamlessly."""
    frames = round(session['durationSeconds'] * RATE)
    tail = RATE * 6
    data = np.zeros((frames + tail, 2), np.float32)
    synth = tinysoundfont.Synth(gain=-8, samplerate=RATE)
    bank = synth.sfload(str(soundfont))
    if part.get('drums'):
        synth.program_select(0, bank, 128, 0)          # the General MIDI drum kit
    else:
        synth.program_select(0, bank, 0, part['program'])
    synth.control_change(0, 10, round((part['pan'] + 1) * 63.5))
    second = 60 / session['bpm']
    events = []
    for beat, length, key, velocity in part['notes']:
        a = round(beat * second * RATE)
        if a < frames:
            events.extend([(a, 1, key, velocity), (min(frames - 1, round((beat + length) * second * RATE)), 0, key, 0)])
    cursor = 0
    for position, on, key, velocity in sorted(events) + [(frames + tail, 2, 0, 0)]:
        if position > cursor:
            data[cursor:position] = np.frombuffer(synth.generate_simple(position - cursor), np.float32).reshape(-1, 2)
            cursor = position
        if on == 1:
            synth.noteon(0, key, velocity)
        elif on == 0:
            synth.noteoff(0, key)
    synth.sfunload(bank)
    data[:tail] += data[frames:frames + tail]
    return data[:frames]


def impulse(space):
    """A stereo room: low frequencies ring for t60, high frequencies for t60_high, then a soft damping."""
    rng = np.random.default_rng(space['seed'])
    length = int(space['t60'] * 1.15 * RATE)
    t = np.arange(length) / RATE
    noise = rng.standard_normal((length, 2))
    freqs = np.fft.rfftfreq(length, 1 / RATE)[:, None]
    low = np.fft.irfft(np.fft.rfft(noise, axis=0) / (1 + (freqs / 2500) ** 4) ** .5, n=length, axis=0)
    ir = low * np.exp(-6.9078 * t / space['t60'])[:, None] \
        + (noise - low) * np.exp(-6.9078 * t / space['t60_high'])[:, None]
    ir = np.fft.irfft(np.fft.rfft(ir, axis=0) / (1 + (freqs / space['damp']) ** 4) ** .5, n=length, axis=0)
    ir[:int(.006 * RATE)] *= np.linspace(0, 1, int(.006 * RATE))[:, None]
    ir = np.concatenate([np.zeros((int(space['predelay'] * RATE), 2)), ir])
    return (ir / np.sqrt((ir ** 2).sum(axis=0))).astype(np.float32)


def reverb(signal, space):
    """Circular reverb: the tail past the end wraps onto the start, so the loop has no audible join."""
    ir = impulse(space)
    size = 1 << (len(signal) + len(ir) - 1).bit_length()
    spectrum = np.fft.rfft(ir, n=size, axis=0)
    full = np.fft.irfft(np.fft.rfft(signal, n=size, axis=0) * spectrum, n=size, axis=0)
    wrapped = full[:len(signal)].copy()
    tail = full[len(signal):len(signal) + len(ir) - 1]
    wrapped[:len(tail)] += tail
    return wrapped.astype(np.float32)


def ambience(spec, frames, music_rms):
    """A quiet filtered-noise bed whose swells repeat a whole number of times, so it loops without a seam."""
    rng = np.random.default_rng(sum(map(ord, spec['kind'])))
    noise = rng.standard_normal((frames, 2))
    freqs = np.maximum(np.fft.rfftfreq(frames, 1 / RATE), 1.0)[:, None]
    shape = (1 / (1 + (spec['lo'] / freqs) ** 4) ** .5) * (1 / (1 + (freqs / spec['hi']) ** 4) ** .5) * freqs ** (-spec['tilt'] / 2)
    bed = np.fft.irfft(np.fft.rfft(noise, axis=0) * shape, n=frames, axis=0)
    t = np.arange(frames) / frames
    swell = np.stack([(1 - spec['depth']) + spec['depth'] * (.5 + .5 * np.sin(2 * np.pi * (spec['cycles'] * t + phase))) ** 1.5
                      for phase in (0, .27)], axis=1)
    bed *= swell
    return (bed * music_rms * 10 ** (spec['db'] / 20) / np.sqrt((bed ** 2).mean())).astype(np.float32)


def soften(stem, cutoff):
    """A gentle low-pass for voices that would otherwise sound brighter than the world; the loop stays circular."""
    freqs = np.fft.rfftfreq(len(stem), 1 / RATE)[:, None]
    return np.fft.irfft(np.fft.rfft(stem, axis=0) / (1 + (freqs / cutoff) ** 4) ** .5, n=len(stem), axis=0).astype(np.float32)


def centroid(stem):
    mono = stem.mean(axis=1)
    spectrum = np.abs(np.fft.rfft(mono))
    return float((spectrum * np.fft.rfftfreq(len(mono), 1 / RATE)).sum() / max(spectrum.sum(), 1e-12))


def stem_db(stem):
    """Level of a stem while it is playing (windows within 24 dB of its loudest), and its peak, in dBFS."""
    window = RATE // 10
    blocks = stem[:len(stem) // window * window].reshape(-1, window, 2)
    levels = np.sqrt((blocks ** 2).mean(axis=(1, 2)))
    active = levels[levels > levels.max() * 10 ** (-24 / 20)]
    peak = float(np.abs(stem).max())
    return (float(20 * np.log10(np.sqrt((active ** 2).mean()))) if len(active) else -120.0,
            float(20 * np.log10(peak)) if peak > 0 else -120.0)


def render(session, soundfont, work):
    cue = session['id']
    work.mkdir(parents=True, exist_ok=True)
    frames = round(session['durationSeconds'] * RATE)
    dry = np.zeros((frames, 2), np.float32)
    send = np.zeros((frames, 2), np.float32)
    stems = [(part, soften(stem, part['tone']) if part.get('tone') else stem)
             for part, stem in ((part, render_part(session, part, soundfont)) for part in session['tracks'])]
    measured = [stem_db(stem) for _, stem in stems]
    lead_level, lead_peak = measured[0]
    report_stems = {}
    for (part, stem), (level, peak) in zip(stems, measured):
        # Balance by measurement: a voice sits `rel` dB under the lead's level while playing; sparse
        # glints and echoes are placed by their peak instead, since their level is mostly decay.
        by_peak = part['role'] in ('glint', 'echo')
        gain = 10 ** (((lead_peak if by_peak else lead_level) + part['rel'] - (peak if by_peak else level)) / 20)
        report_stems[part['name']] = {'rel': part['rel'], 'gainDb': round(20 * math.log10(gain), 1),
                                        'centroidHz': round(centroid(stem))}
        dry += stem * gain
        send += stem * gain * part['send']
    mix = dry + reverb(send, session['space']) * session['space']['wet']
    if session.get('bed'):
        mix += ambience(session['bed'], frames, float(np.sqrt((mix ** 2).mean())))
    premaster = work / f'{cue}.premaster.wav'
    sf.write(premaster, mix, RATE, subtype='FLOAT')
    stats = calm.loudness(premaster)
    gain_db = min(-23 - float(stats['input_i']), -4 - float(stats['input_tp']))
    master = work / f'{cue}.wav'
    sf.write(master, mix * 10 ** (gain_db / 20), RATE, subtype='PCM_24')
    ogg = work / f'{cue}.ogg'
    calm.ffmpeg('-y', '-i', master, '-c:a', 'libvorbis', '-q:a', '5', '-ar', RATE, '-fflags', '+bitexact', ogg)
    decoded, rate = sf.read(ogg, dtype='float32', always_2d=True)
    final = calm.loudness(ogg)
    premaster.unlink()
    notes = sum(len(t['notes']) for t in session['tracks'])
    report = {'id': cue, **{k: session[k] for k in ('world', 'element', 'battle') if k in session},
              'meter': session['meter'], 'bpm': session['bpm'], 'bars': session['bars'], 'durationSeconds': frames / RATE,
              'decodedSeconds': len(decoded) / rate, 'sampleRate': rate, 'masterGainDb': gain_db,
              'lufsI': float(final['input_i']), 'truePeakDbtp': float(final['input_tp']),
              'loudnessRangeLu': float(final['input_lra']), 'oggBytes': ogg.stat().st_size,
              'oggSha256': hashlib.sha256(ogg.read_bytes()).hexdigest(), 'noteCount': notes,
              'notesPerSecond': round(notes / (frames / RATE), 2), 'stems': report_stems, **calm.describe(decoded)}
    print(json.dumps({k: report[k] for k in ('id', 'durationSeconds', 'lufsI', 'truePeakDbtp', 'loudnessRangeLu',
                                              'oggBytes')}), flush=True)
    return report


def install(sessions, work):
    """Copy the rendered OGGs over the existing cue files and update only their catalog metadata."""
    document = json.loads(CATALOG.read_text(encoding='utf-8'))
    for session in sessions:
        source = work / f"{session['id']}.ogg"
        if not source.exists():
            raise SystemExit(f'Render {source.name} first.')
        cue = next(c for c in document['cues'] if c['id'] == session['id'])
        shutil.copyfile(source, MUSIC / source.name)
        cue.update({'gain': 1, 'durationSeconds': session['durationSeconds'], 'bpm': session['bpm'],
                    'beatsPerBar': session['beatsPerBar'], 'beatUnit': session['beatUnit'],
                    'transitionSeconds': session['transitionSeconds']})
    write_text(CATALOG, json.dumps(document, indent=2) + '\n')
    print(f'Installed {len(sessions)} OGG files and updated their catalog entries; no .meta file was touched.')


def main(pieces=None, sessions_dir=SESSIONS, work_dir='AudioProduction/ElementalWorlds', doc=__doc__):
    pieces = PIECES if pieces is None else pieces
    parser = argparse.ArgumentParser(description=doc, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--only', nargs='*', help='cue ids to render (default: every cue)')
    parser.add_argument('--check', action='store_true', help='print voice ranges and melody checks only')
    parser.add_argument('--source-only', action='store_true', help='export sessions without rendering')
    parser.add_argument('--install', action='store_true', help='copy rendered OGGs into Resources and patch the catalog')
    parser.add_argument('--work-dir', type=Path, default=ROOT / work_dir,
                        help=f'ignored folder for masters and OGGs (default: {work_dir})')
    parser.add_argument('--soundfont', type=Path, default=ROOT / 'AudioProduction/GeneralUser-GS/GeneralUser-GS.sf2')
    args = parser.parse_args()
    specs = [spec for spec in pieces if not args.only or spec['id'] in args.only]
    if args.check:
        for spec in specs:
            check(spec)
        return
    sessions = [Score(spec).build() for spec in specs]
    for session in sessions:
        export_session(session, sessions_dir)
    if args.source_only:
        return
    if args.install:
        install(sessions, args.work_dir)
        return
    measurements = sessions_dir / 'measurements.json'
    reports = {r['id']: r for r in json.loads(measurements.read_text(encoding='utf-8'))} if measurements.exists() else {}
    for session in sessions:                      # rendering a subset keeps the other cues' measurements
        reports[session['id']] = render(session, args.soundfont, args.work_dir)
    reference, _ = sf.read(REFERENCE, dtype='float32', always_2d=True)
    reports['reference:bgm_character_oath'] = {'id': 'reference:bgm_character_oath', **calm.describe(reference)}
    ordered = [reports[piece['id']] for piece in pieces if piece['id'] in reports]
    write_text(measurements, json.dumps(ordered + [reports['reference:bgm_character_oath']], indent=2) + '\n')


if __name__ == '__main__':
    main()
