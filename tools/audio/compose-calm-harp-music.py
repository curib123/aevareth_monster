"""Original calm harp-led 6/8 loops for the screens that share the Character Creation sound.

Cues: Title/Onboarding, Starter Selection, Atlas, Home and all ten elemental world fields.
The palette, mix and mastering follow bgm_character_oath: orchestral-harp lead,
plucked harp, high harp sparkle, soft strings, acoustic bass and a sparse woodwind
echo, 6/8 at about 100 BPM, mastered to -23 LUFS with catalog gain 1.

Every melody below is authored here as scale degrees; nothing is sampled from an
existing song. Sessions export as JSON and Standard MIDI so a DAW can edit them.

    python tools/audio/compose-calm-harp-music.py                 # render to --work-dir
    python tools/audio/compose-calm-harp-music.py --only bgm_home_lanternrest
    python tools/audio/compose-calm-harp-music.py --install       # copy OGGs + patch catalog

Needs numpy, soundfile, mido, tinysoundfont, FFmpeg on PATH and the pinned
GeneralUser GS bank (see docs/calm-harp-music.md). Unity is never invoked.
"""
from __future__ import annotations
import argparse, hashlib, json, math, re, shutil, subprocess
from pathlib import Path
import numpy as np
import soundfile as sf
import mido
import tinysoundfont

ROOT = Path(__file__).resolve().parents[2]
SESSIONS = ROOT / 'tools/audio/calm-harp-sessions'
MUSIC = ROOT / 'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio/Music'
CATALOG = ROOT / 'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio/MusicCatalog.json'
REFERENCE = MUSIC / 'bgm_character_oath.ogg'
RATE = 48000
BEATS_PER_BAR = 3.0          # 6/8 measured in quarter notes, as the catalog and MIDI tempo do
TRANSITION_SECONDS = 1.35    # same menu/world handoff as the other music beds
MODES = {'major': [0, 2, 4, 5, 7, 9, 11], 'dorian': [0, 2, 3, 5, 7, 9, 10],
         'mixolydian': [0, 2, 4, 5, 7, 9, 10], 'lydian': [0, 2, 4, 6, 7, 9, 11],
         'minor': [0, 2, 3, 5, 7, 8, 10]}

# name, GM program, stereo pan, mix gain: the Character Creation arrangement's own balance.
VOICES = [('Lead harp', 46, -.08, .72), ('Plucked harp', 46, -.25, .47), ('Harp sparkle', 46, .25, .38),
          ('Soft strings', 49, .08, .28), ('Bass', 32, 0, .45), ('Woodwind echo', 79, -.28, .32),
          ('Duet harp', 46, .22, .30)]

# Each piece: key, scale, tempo, form, then 8-bar chord roots (scale degrees, triads stacked
# diatonically) and 8-bar melodies. Melody bars are 'degree:eighths' tokens that fill six
# eighth notes; 'r' is a rest. Degree 0 is the tonic at `tonic`, 7 is its octave.
PIECES = [
    dict(id='bgm_title_lanterns_at_dawn', label='Title and Onboarding: lanterns at dawn',
         tonic=62, mode='major', bpm=100, echo=73,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('B2', 'B', 'ornament echo dense')],
         chords={'A': [0, 4, 5, 3, 0, 2, 3, 4], 'B': [5, 3, 0, 4, 5, 2, 3, 4]},
         melody={'A': ['2:3 4:2 5:1', '4:2 6:1 8:3', '7:2 5:1 7:2 9:1', '7:3 5:2 4:1',
                       '2:2 4:1 7:3', '6:2 4:1 2:2 4:1', '5:2 7:1 9:3', '8:2 7:1 6:2 4:1'],
                 'B': ['9:3 7:2 5:1', '5:2 7:1 10:3', '11:3 9:2 7:1', '8:3 6:2 4:1',
                       '5:2 7:1 9:2 7:1', '6:2 9:1 11:3', '10:2 9:1 7:2 5:1', '4:3 6:2 8:1']}),
    dict(id='bgm_starter_first_bond', label='Starter Selection: the first bond',
         tonic=57, mode='major', bpm=104, echo=79,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('B2', 'B', 'echo duet dense')],
         chords={'A': [0, 5, 3, 4, 0, 3, 1, 4], 'B': [3, 0, 4, 5, 3, 1, 4, 4]},
         melody={'A': ['4:3 2:2 4:1', '5:3 7:2 5:1', '7:2 5:1 3:3', '4:2 6:1 8:3',
                       '9:3 7:2 4:1', '5:2 7:1 10:3', '8:3 7:2 5:1', '6:2 4:1 6:3'],
                 'B': ['10:3 7:2 5:1', '9:3 11:2 9:1', '11:3 8:2 6:1', '9:2 7:1 5:3',
                       '7:2 10:1 12:3', '8:2 10:1 12:2 10:1', '13:2 11:1 8:3', '6:3 4:3']}),
    dict(id='bgm_atlas_ten_seals', label='Atlas: the ten seals',
         tonic=48, mode='mixolydian', bpm=108, echo=73,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'dense'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 6, 3, 0, 5, 6, 3, 0], 'B': [3, 5, 6, 0, 3, 1, 6, 4],
                 'C': [5, 3, 0, 6, 5, 1, 6, 4]},
         melody={'A': ['7:2 9:1 11:3', '13:3 11:2 10:1', '12:2 14:1 12:3', '11:3 14:2 11:1',
                       '16:3 14:2 12:1', '15:2 13:1 10:3', '12:2 14:1 17:3', '14:3 11:3'],
                 'B': ['14:3 12:2 14:1', '16:3 14:2 12:1', '13:2 15:1 17:3', '16:3 14:2 11:1',
                       '17:3 14:2 12:1', '15:2 12:1 10:3', '13:3 15:2 13:1', '15:3 13:2 11:1'],
                 'C': ['12:3 14:2 16:1', '17:3 14:2 12:1', '14:2 11:1 9:3', '13:3 10:2 13:1',
                       '12:2 14:1 16:3', '15:3 12:2 10:1', '13:2 15:1 13:3', '11:3 13:2 15:1']}),
    dict(id='bgm_home_lanternrest', label='Home: lantern rest',
         tonic=53, mode='major', bpm=92, echo=79,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'duet'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 2, 3, 0, 5, 1, 4, 0], 'B': [3, 5, 1, 4, 3, 0, 1, 4],
                 'C': [5, 2, 3, 4, 5, 3, 1, 4]},
         melody={'A': ['9:3 11:2 9:1', '9:2 11:1 13:3', '12:3 10:2 9:1', '11:2 9:1 7:3',
                       '9:3 7:2 5:1', '8:2 10:1 12:3', '11:3 8:2 6:1', '9:3 7:3'],
                 'B': ['10:3 12:2 10:1', '12:3 9:2 7:1', '12:2 10:1 8:3', '11:3 13:2 11:1',
                       '10:2 12:1 14:3', '14:3 11:2 9:1', '8:2 12:1 10:3', '11:3 8:3'],
                 'C': ['12:3 9:2 12:1', '13:3 11:2 9:1', '10:3 12:2 14:1', '13:3 11:2 8:1',
                       '9:3 12:2 9:1', '10:2 9:1 7:3', '8:3 10:2 12:1', '13:2 11:1 8:3']}),
    dict(id='bgm_world_verdant_reach', label='Verdant Reach field: living roots',
         tonic=52, mode='dorian', bpm=104, echo=75,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'dense'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 3, 0, 6, 2, 6, 3, 6], 'B': [3, 6, 2, 0, 3, 6, 1, 4],
                 'C': [2, 6, 3, 0, 2, 6, 3, 6]},
         melody={'A': ['7:2 9:1 11:2 9:1', '10:3 12:2 10:1', '11:2 9:1 7:3', '8:2 10:1 13:3',
                       '13:3 11:2 9:1', '10:2 13:1 15:3', '14:3 12:2 10:1', '13:2 10:1 8:3'],
                 'B': ['10:2 12:1 14:3', '15:3 13:2 10:1', '11:2 13:1 16:3', '14:3 11:2 9:1',
                       '12:2 14:1 10:3', '13:3 15:2 13:1', '12:2 10:1 8:3', '11:3 13:2 15:1'],
                 'C': ['9:3 11:2 13:1', '15:3 13:2 10:1', '12:2 14:1 12:3', '11:3 9:2 7:1',
                       '13:2 11:1 9:3', '10:2 13:1 15:3', '14:3 12:2 14:1', '13:3 10:3']}),
    # The other nine elemental fields: each keeps its brief's mode and featured voice (as the echo) in the same harp sound.
    dict(id='bgm_world_tideglass_coast', label='Tideglass Coast: safe harbor',
         tonic=55, mode='mixolydian', bpm=88, echo=74,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('B2', 'B', 'ornament echo dense')],
         chords={'A': [0, 5, 3, 0, 1, 6, 3, 4], 'B': [3, 0, 5, 1, 3, 6, 0, 4]},
         melody={'A': ['7:3 9:2 11:1', '12:3 9:2 7:1', '10:2 12:1 14:3', '11:3 9:2 7:1',
                       '8:2 10:1 12:3', '13:3 10:2 8:1', '14:2 12:1 10:3', '11:3 8:2 6:1'],
                 'B': ['7:2 10:1 12:3', '11:3 14:2 11:1', '12:3 9:2 12:1', '10:2 8:1 12:3',
                       '14:3 12:2 10:1', '13:2 10:1 8:3', '9:3 11:2 9:1', '13:2 11:1 8:3']}),
    dict(id='bgm_world_emberfall_peaks', label='Emberfall Peaks: the living coal',
         tonic=57, mode='minor', bpm=100, echo=70, echo_shift=-7,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'dense'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 5, 2, 6, 0, 3, 5, 4], 'B': [3, 5, 6, 0, 3, 2, 6, 4],
                 'C': [5, 2, 6, 0, 5, 3, 6, 4]},
         melody={'A': ['7:3 9:2 11:1', '9:3 7:2 5:1', '11:2 9:1 6:3', '10:3 8:2 6:1',
                       '7:2 9:1 11:3', '12:3 10:2 7:1', '9:2 7:1 5:3', '11:3 8:2 6:1'],
                 'B': ['10:2 12:1 14:3', '12:3 9:2 7:1', '13:2 10:1 8:3', '11:3 9:2 7:1',
                       '7:2 10:1 12:3', '13:3 11:2 9:1', '10:2 8:1 6:3', '8:2 11:1 13:3'],
                 'C': ['9:3 12:2 9:1', '11:3 9:2 6:1', '10:3 8:2 10:1', '9:2 7:1 4:3',
                       '5:2 7:1 9:3', '10:2 12:1 10:3', '13:3 10:2 8:1', '11:3 8:3']}),
    dict(id='bgm_world_zephyr_heights', label='Zephyr Heights: answered bells',
         tonic=48, mode='lydian', bpm=100, echo=73,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'dense'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 1, 4, 5, 0, 2, 1, 4], 'B': [2, 5, 1, 4, 2, 0, 1, 4],
                 'C': [0, 4, 5, 2, 1, 5, 1, 4]},
         melody={'A': ['9:2 11:1 14:3', '15:3 12:2 10:1', '11:2 13:1 15:3', '16:3 14:2 12:1',
                       '14:2 16:1 18:3', '16:3 13:2 11:1', '10:2 12:1 15:3', '18:2 15:1 13:3'],
                 'B': ['13:3 16:2 13:1', '14:2 16:1 19:3', '17:3 15:2 12:1', '15:2 13:1 11:3',
                       '9:2 11:1 13:3', '14:3 16:2 14:1', '12:2 15:1 17:3', '18:3 15:2 13:1'],
                 'C': ['11:3 14:2 11:1', '13:2 15:1 18:3', '16:3 14:2 12:1', '13:3 16:2 18:1',
                       '15:2 12:1 10:3', '12:2 14:1 16:3', '17:3 15:2 12:1', '13:2 15:1 11:3']}),
    dict(id='bgm_world_stormforge_reach', label='Stormforge Reach: shared repair',
         tonic=50, mode='dorian', bpm=112, echo=71, echo_shift=-7,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'dense'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 6, 3, 0, 2, 6, 3, 4], 'B': [3, 6, 2, 0, 3, 1, 6, 4],
                 'C': [2, 6, 3, 0, 2, 3, 6, 4]},
         melody={'A': ['7:2 9:1 11:3', '13:3 10:2 8:1', '10:2 12:1 14:3', '11:3 9:2 7:1',
                       '9:2 11:1 13:3', '13:3 15:2 13:1', '14:2 12:1 10:3', '15:3 13:2 11:1'],
                 'B': ['12:3 14:2 12:1', '13:2 15:1 17:3', '16:3 13:2 11:1', '14:2 11:1 9:3',
                       '10:2 12:1 14:3', '15:3 12:2 10:1', '13:3 10:2 13:1', '11:2 13:1 15:3'],
                 'C': ['16:3 13:2 16:1', '15:3 13:2 10:1', '14:2 12:1 10:3', '11:3 14:2 11:1',
                       '9:2 13:1 11:3', '12:2 14:1 17:3', '15:2 13:1 10:3', '11:3 13:2 15:1']}),
    dict(id='bgm_world_frostveil_expanse', label='Frostveil Expanse: the sheltered door',
         tonic=54, mode='minor', bpm=80, echo=79, sparse=True,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('B2', 'B', 'ornament echo')],
         chords={'A': [0, 2, 5, 6, 0, 3, 6, 4], 'B': [5, 6, 0, 2, 5, 3, 6, 4]},
         melody={'A': ['9:3 11:3', '13:3 11:3', '12:3 9:3', '10:3 8:3',
                       '7:2 9:1 11:3', '12:3 10:2 7:1', '8:2 10:1 13:3', '11:3 8:3'],
                 'B': ['12:3 9:2 7:1', '13:3 10:2 8:1', '9:2 11:1 14:3', '13:3 11:2 9:1',
                       '7:3 9:2 12:1', '10:3 12:2 14:1', '13:2 10:1 8:3', '8:3 11:3']}),
    dict(id='bgm_world_dawnspire_sanctuary', label='Dawnspire Sanctuary: shared water',
         tonic=46, mode='lydian', bpm=88, echo=73,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'duet dense'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 4, 5, 1, 0, 2, 5, 4], 'B': [5, 2, 1, 4, 5, 0, 1, 4],
                 'C': [0, 5, 2, 4, 1, 5, 1, 4]},
         melody={'A': ['11:2 14:1 16:3', '15:3 13:2 11:1', '12:2 14:1 16:3', '17:3 15:2 12:1',
                       '16:3 14:2 11:1', '13:2 16:1 18:3', '19:3 16:2 14:1', '15:3 13:2 11:1'],
                 'B': ['12:3 14:2 16:1', '13:3 16:2 13:1', '15:2 17:1 19:3', '18:3 15:2 13:1',
                       '16:2 14:1 12:3', '14:3 16:2 14:1', '12:2 15:1 17:3', '13:3 15:2 18:1'],
                 'C': ['16:3 14:2 16:1', '19:3 16:2 14:1', '13:2 16:1 18:3', '15:3 13:2 11:1',
                       '17:2 15:1 12:3', '14:2 16:1 19:3', '17:3 15:2 12:1', '18:2 15:1 13:3']}),
    dict(id='bgm_world_umbral_hollow', label='Umbral Hollow: names restored',
         tonic=47, mode='minor', bpm=76, echo=69, echo_shift=-7, sparse=True,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('B2', 'B', 'ornament echo')],
         chords={'A': [0, 5, 3, 4, 0, 2, 6, 4], 'B': [3, 6, 2, 5, 3, 0, 6, 4]},
         melody={'A': ['9:3 11:3', '14:3 12:3', '10:3 12:2 14:1', '15:3 13:2 11:1',
                       '14:3 11:2 9:1', '9:2 11:1 13:3', '17:3 15:2 13:1', '11:3 13:2 15:1'],
                 'B': ['14:3 12:2 10:1', '13:2 15:1 17:3', '16:3 13:2 11:1', '12:2 14:1 16:3',
                       '10:3 14:2 12:1', '11:3 14:2 16:1', '17:3 15:2 13:1', '15:3 13:3']}),
    dict(id='bgm_world_venomfen_marsh', label='Venomfen Marsh: measured preparation',
         tonic=55, mode='dorian', bpm=96, echo=68, echo_shift=0,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('C', 'C', 'dense'),
               ('A3', 'A', 'ornament echo')],
         chords={'A': [0, 2, 6, 3, 0, 6, 1, 4], 'B': [3, 0, 2, 6, 3, 2, 6, 4],
                 'C': [6, 2, 3, 0, 6, 1, 3, 4]},
         melody={'A': ['7:2 9:1 11:3', '13:3 11:2 9:1', '10:2 8:1 6:3', '7:2 10:1 12:3',
                       '11:3 9:2 7:1', '6:2 8:1 10:3', '12:3 10:2 8:1', '8:2 11:1 13:3'],
                 'B': ['12:3 10:2 7:1', '11:3 9:2 11:1', '13:2 11:1 9:3', '10:3 13:2 10:1',
                       '7:2 10:1 12:3', '9:2 11:1 13:3', '13:3 10:2 8:1', '11:3 8:2 6:1'],
                 'C': ['8:2 10:1 13:3', '11:3 9:2 6:1', '7:2 10:1 14:3', '11:3 14:2 11:1',
                       '10:3 8:2 10:1', '12:2 10:1 8:3', '7:3 10:2 12:1', '13:2 11:1 8:3']}),
    dict(id='bgm_world_astral_reverie', label='Astral Reverie: answering voices',
         tonic=51, mode='lydian', bpm=76, echo=8,
         form=[('A', 'A', ''), ('B', 'B', ''), ('A2', 'A', 'ornament echo'), ('B2', 'B', 'ornament echo duet dense')],
         chords={'A': [0, 5, 2, 1, 0, 2, 1, 4], 'B': [5, 1, 4, 0, 5, 2, 1, 4]},
         melody={'A': ['9:3 11:2 14:1', '12:3 14:2 12:1', '13:3 11:2 9:1', '15:2 12:1 10:3',
                       '14:3 11:2 9:1', '9:2 11:1 13:3', '12:3 15:2 12:1', '15:3 13:2 11:1'],
                 'B': ['14:3 12:2 9:1', '15:3 12:2 10:1', '13:2 15:1 11:3', '14:2 11:1 9:3',
                       '9:2 12:1 14:3', '16:3 13:2 11:1', '10:2 12:1 15:3', '13:3 11:3']}),
]


def write_text(path, text):
    """Always LF, so regenerated sessions and the catalog never churn line endings on Windows."""
    with open(path, 'w', encoding='utf-8', newline='\n') as handle:
        handle.write(text)


def parse_bar(text):
    notes = []
    for token in text.split():
        degree, eighths = token.split(':')
        notes.append((None if degree == 'r' else int(degree), int(eighths)))
    if sum(e for _, e in notes) != 6:
        raise ValueError(f'bar "{text}" does not fill six eighth notes')
    return notes


def ornament(notes):
    """Developed returns: a stepwise passing tone where a long note falls to a lower one."""
    result = []
    for index, (degree, eighths) in enumerate(notes):
        following = notes[index + 1][0] if index + 1 < len(notes) else None
        if degree is not None and eighths == 3 and following is not None and following <= degree - 2:
            result.extend([(degree, 2), (degree - 1, 1)])
        else:
            result.append((degree, eighths))
    return result


class Score:
    def __init__(self, spec):
        self.spec = spec
        self.tonic = spec['tonic']
        self.scale = MODES[spec['mode']]

    def pitch(self, degree):
        return self.tonic + self.scale[degree % 7] + 12 * (degree // 7)

    def chord(self, root):
        return [self.pitch(root), self.pitch(root + 2), self.pitch(root + 4)]

    @staticmethod
    def fit(pitch, low, high):
        """The pitch of the same class inside [low, high], nearest the window's centre."""
        candidates = [p for p in range(low, high + 1) if (p - pitch) % 12 == 0]
        centre = (low + high) / 2
        return min(candidates, key=lambda p: abs(p - centre))

    @staticmethod
    def nudge(index, track):
        # Fixed deterministic microtiming and touch, never random.
        return math.sin(index * 1.73 + track) * .012, round(3 * math.sin(index * 1.13 + track))

    def build(self):
        spec = self.spec
        tracks = [{'name': n, 'program': p, 'pan': pan, 'gain': g, 'drums': False, 'notes': []}
                  for n, p, pan, g in VOICES]
        tracks[5]['program'] = spec['echo']
        counters = [0] * len(tracks)

        def add(track, beat, length, pitch, velocity):
            drift, touch = self.nudge(counters[track], track)
            counters[track] += 1
            start = max(0.0, beat + (0 if beat % BEATS_PER_BAR == 0 and track == 0 else drift))
            tracks[track]['notes'].append([round(start, 5), round(length, 5), int(pitch),
                                           int(max(1, min(112, velocity + touch)))])

        bar = 0
        for name, source, tags in spec['form']:
            roots = spec['chords'][source]
            dense = 'dense' in tags
            level = 1.04 if source == 'B' else .96 if source == 'C' else 1.0
            for local in range(8):
                root = roots[local]
                chord = self.chord(root)
                chord_degrees = {(root + k) % 7 for k in (0, 2, 4)}
                start = bar * BEATS_PER_BAR
                # Lead harp. Every bar opens on a chord tone, so the harmony never fights the tune.
                notes = parse_bar(spec['melody'][source][local])
                if 'ornament' in tags:
                    notes = ornament(notes)
                if notes[0][0] is None or notes[0][0] % 7 not in chord_degrees:
                    raise ValueError(f"{spec['id']} {name}{local}: bar must open on a chord tone")
                cursor, first_degree = 0, None
                for degree, eighths in notes:
                    if degree is not None:
                        if first_degree is None:
                            first_degree = degree
                        add(0, start + cursor * .5, eighths * .5 * .92, self.pitch(degree),
                            round((66 if cursor == 0 else 60) * level))
                        if 'duet' in tags and eighths >= 2:
                            add(6, start + cursor * .5 + .02, eighths * .5 * .88, self.pitch(degree - 2),
                                round(40 * level))
                    cursor += eighths
                # Plucked harp: low root, then chord tones in the middle register.
                pluck = [(0, self.fit(chord[0], 44, 55)), (1.0, self.fit(chord[1], 59, 70)),
                         (1.5, self.fit(chord[2], 65, 76)), (2.5, self.fit(chord[1], 59, 70))]
                sparse = spec.get('sparse', False)   # glacial and dark worlds leave more air
                for beat, pitch in pluck:
                    if sparse and beat in (1.0, 2.5):
                        continue
                    add(1, start + beat + .0125, .32, pitch, round((44 if beat == 0 else 46) * level))
                # Harp sparkle: soft eighth-note broken chord in the high register.
                tones = sorted(self.fit(c, 60, 90) + 12 * k for c in chord for k in (-1, 0, 1)
                               if 60 <= self.fit(c, 60, 90) + 12 * k <= 90)
                base = next(i for i, p in enumerate(tones) if p >= 64)
                pattern = ([0, 1, 2, 3, 2, 1], [0, 2, 3, 4, 3, 2], [0, 1, 3, 2, 4, 2])[(bar // 2) % 3]
                count = 4 if local == 7 and not dense else 6
                for step in range(count):
                    if sparse and step % 3:
                        continue
                    pitch = tones[min(len(tones) - 1, base + pattern[step])]
                    add(2, start + step * .5 + .05625, .4, pitch, round((41 if step % 3 == 0 else 37) * level))
                # Soft strings hold the chord for the whole bar; dense returns add a fourth voice.
                low = self.fit(chord[0], 50, 61)
                third = low + (chord[1] - low) % 12
                fifth = third + (chord[2] - third) % 12
                voices = [low, third, fifth] + ([low + 12] if dense else [])
                for pitch in voices:
                    add(3, start, BEATS_PER_BAR - .05, pitch, round((32 + (4 if dense else 0)) * level))
                # Acoustic bass: root, then root or fifth on the second pulse.
                bass_root = self.fit(chord[0], 43, 54)
                add(4, start, 1.4, bass_root, 54)
                add(4, start + 1.5, 1.25, bass_root if local % 2 == 0 else self.fit(chord[2], 43, 57), 46)
                # Woodwind echo: the bar's opening pitch, shifted by `echo_shift` scale degrees (an octave up
                # by default, down for low reeds), answering after the lead's first pulse.
                if 'echo' in tags and local % 2 == 0 and first_degree is not None:
                    echo_pitch = self.pitch(first_degree + spec.get('echo_shift', 7))
                    if 52 <= echo_pitch <= 88:
                        add(5, start + 1.5, 1.35, echo_pitch, 38)
                bar += 1
        seconds = bar * BEATS_PER_BAR * 60 / spec['bpm']
        seconds = round(seconds * RATE) / RATE
        return {'id': spec['id'], 'label': spec['label'], 'kind': 'original-calm-harp', 'bpm': spec['bpm'],
                'beatsPerBar': 6, 'beatUnit': 8, 'bars': bar, 'loop': True, 'durationSeconds': seconds,
                'key': f"tonic MIDI {spec['tonic']} {spec['mode']}", 'transitionSeconds': TRANSITION_SECONDS,
                'form': ' '.join(n for n, _, _ in spec['form']),
                'tracks': [t for t in tracks if t['notes']]}


def export_session(session):
    SESSIONS.mkdir(parents=True, exist_ok=True)
    write_text(SESSIONS / f"{session['id']}.json", json.dumps(session, indent=2) + '\n')
    midi = mido.MidiFile(type=1, ticks_per_beat=960)
    tempo = mido.MidiTrack()
    midi.tracks.append(tempo)
    tempo.append(mido.MetaMessage('set_tempo', tempo=mido.bpm2tempo(session['bpm'])))
    tempo.append(mido.MetaMessage('time_signature', numerator=6, denominator=8))
    for channel, part in enumerate(session['tracks']):
        track = mido.MidiTrack()
        midi.tracks.append(track)
        track.append(mido.MetaMessage('track_name', name=part['name']))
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
    midi.save(str(SESSIONS / f"{session['id']}.mid"))


def render_part(session, part, soundfont):
    frames = round(session['durationSeconds'] * RATE)
    tail = RATE * 5
    data = np.zeros((frames + tail, 2), np.float32)
    synth = tinysoundfont.Synth(gain=-8, samplerate=RATE)
    bank = synth.sfload(str(soundfont))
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
    data[:tail] += data[frames:frames + tail]      # the last notes ring into the first bar
    data = data[:frames]
    wet = np.zeros_like(data)                      # circular chamber reflections keep the join seamless
    for k in range(1, 12):
        shift = round(RATE * (.043 * k + .007 * (k % 3)))
        wet += np.roll(data[:, ::-1] if k % 2 else data, shift, axis=0) * (.065 * math.exp(-k / 4))
    return (data + wet) * part['gain']


def ffmpeg(*arguments):
    return subprocess.run([shutil.which('ffmpeg'), '-hide_banner', '-nostdin', *map(str, arguments)],
                          capture_output=True, text=True, check=True)


def loudness(path):
    result = ffmpeg('-i', path, '-af', 'loudnorm=I=-23:TP=-3:LRA=9:print_format=json', '-f', 'null', '-')
    return json.loads(re.search(r'\{\s*"input_i".*?\}', result.stderr, re.S).group(0))


def describe(samples):
    """Spectral and seam figures, so a new loop can be compared with Character Creation."""
    mono = samples.mean(axis=1)
    spectrum = np.abs(np.fft.rfft(mono * np.hanning(len(mono))))
    freqs = np.fft.rfftfreq(len(mono), 1 / RATE)
    cumulative = np.cumsum(spectrum ** 2)
    delta = np.abs(np.diff(samples, axis=0))
    return {'spectralCentroidHz': float((spectrum * freqs).sum() / spectrum.sum()),
            'rolloff95Hz': float(freqs[np.searchsorted(cumulative, .95 * cumulative[-1])]),
            'seamJumpOverP999': float(np.max(np.abs(samples[0] - samples[-1])) / np.percentile(delta, 99.9)),
            'samplePeak': float(np.max(np.abs(samples)))}


def render(session, soundfont, work):
    cue = session['id']
    work.mkdir(parents=True, exist_ok=True)
    frames = round(session['durationSeconds'] * RATE)
    mix = np.zeros((frames, 2), np.float32)
    for part in session['tracks']:
        mix += render_part(session, part, soundfont)
    premaster = work / f'{cue}.premaster.wav'
    sf.write(premaster, mix, RATE, subtype='FLOAT')
    stats = loudness(premaster)
    gain_db = min(-23 - float(stats['input_i']), -4 - float(stats['input_tp']))
    mastered = mix * 10 ** (gain_db / 20)
    master = work / f'{cue}.wav'
    sf.write(master, mastered, RATE, subtype='PCM_24')
    ogg = work / f'{cue}.ogg'
    ffmpeg('-y', '-i', master, '-c:a', 'libvorbis', '-q:a', '5', '-ar', RATE, '-fflags', '+bitexact', ogg)
    decoded, rate = sf.read(ogg, dtype='float32', always_2d=True)
    final = loudness(ogg)
    premaster.unlink()
    report = {'id': cue, 'durationSeconds': frames / RATE, 'decodedSeconds': len(decoded) / rate, 'sampleRate': rate,
              'bpm': session['bpm'], 'bars': session['bars'], 'masterGainDb': gain_db,
              'lufsI': float(final['input_i']), 'truePeakDbtp': float(final['input_tp']),
              'oggBytes': ogg.stat().st_size, 'oggSha256': hashlib.sha256(ogg.read_bytes()).hexdigest(),
              'noteCount': sum(len(t['notes']) for t in session['tracks']), **describe(decoded)}
    print(json.dumps({k: report[k] for k in ('id', 'durationSeconds', 'lufsI', 'truePeakDbtp', 'oggBytes')}), flush=True)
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
                    'beatsPerBar': 6, 'beatUnit': 8, 'transitionSeconds': TRANSITION_SECONDS})
    write_text(CATALOG, json.dumps(document, indent=2) + '\n')
    print(f'Installed {len(sessions)} OGG files and updated their catalog entries; no .meta file was touched.')


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--only', nargs='*', help='cue ids to render (default: every cue)')
    parser.add_argument('--source-only', action='store_true', help='export sessions without rendering')
    parser.add_argument('--install', action='store_true', help='copy rendered OGGs into Resources and patch the catalog')
    parser.add_argument('--work-dir', type=Path, default=ROOT / 'AudioProduction/CalmHarp',
                        help='ignored folder for masters and OGGs (default: AudioProduction/CalmHarp)')
    parser.add_argument('--soundfont', type=Path, default=ROOT / 'AudioProduction/GeneralUser-GS/GeneralUser-GS.sf2')
    args = parser.parse_args()
    sessions = [Score(spec).build() for spec in PIECES if not args.only or spec['id'] in args.only]
    for session in sessions:
        export_session(session)
    if args.source_only:
        return
    if args.install:
        install(sessions, args.work_dir)
        return
    reports = {r['id']: r for r in json.loads((SESSIONS / 'measurements.json').read_text(encoding='utf-8'))} \
        if (SESSIONS / 'measurements.json').exists() else {}
    for session in sessions:                      # rendering a subset keeps the other cues' measurements
        reports[session['id']] = render(session, args.soundfont, args.work_dir)
    reference, _ = sf.read(REFERENCE, dtype='float32', always_2d=True)
    reports['reference:bgm_character_oath'] = {'id': 'reference:bgm_character_oath', **describe(reference)}
    ordered = [reports[piece['id']] for piece in PIECES if piece['id'] in reports]
    write_text(SESSIONS / 'measurements.json',
               json.dumps(ordered + [reports['reference:bgm_character_oath']], indent=2) + '\n')


if __name__ == '__main__':
    main()
