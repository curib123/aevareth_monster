"""Validate shipped contacts and reproduce them without touching Unity assets.

Run: python -m unittest discover -s tools/audio -p test_skill_impact_audio.py
These are signal/integrity checks, not a listening or device-speaker assessment.
"""
import contextlib
import hashlib
import importlib.util
import io
import math
from pathlib import Path
import struct
import tempfile
import unittest
import wave


ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / 'Assets/_Aevareth_Monster_Realm/Audio/Skills'
# generator, asset folder, first seed, impact seconds/ceiling, block seconds/ceiling
SCORES = (
    ('leaf-dart', 'LeafDart', 1001, (.31, .58), (.34, .43)),
    ('vine-lash', 'VineLash', 200, (.4, .62), (.4, .5)),
    ('grove-focus', 'GroveFocus', 300, (.45, .4), (.4, .3)),
    ('root-aegis', 'RootAegis', 400, (.35, .4), (.35, .45)),
    ('thornbind', 'Thornbind', 500, (.4, .52), (.4, .4)),
    ('verdant-surge', 'VerdantSurge', 6006, (.68, .52), (.43, .36)),
    ('seed-lance', 'SeedLance', 7007, (.37, .63), (.37, .48)),
    ('pressure-needle', 'PressureNeedle', 1900, (.7, .62), (.6, .5)),
)


def read_audio(path):
    with wave.open(str(path), 'rb') as cue:
        channels, width, rate, frames = cue.getparams()[:4]
        values = struct.unpack('<' + 'h' * frames * channels, cue.readframes(frames))
    return channels, width, rate, frames, values


class SkillImpactAudioTests(unittest.TestCase):
    def test_delivered_contacts_keep_format_headroom_and_quiet_boundaries(self):
        hashes = set()
        for script, folder, _, impact, block in SCORES:
            for phase, (seconds, ceiling) in (('impact', impact), ('block', block)):
                with self.subTest(skill=script, phase=phase):
                    path = AUDIO / folder / (phase + '.wav')
                    channels, width, rate, frames, values = read_audio(path)
                    self.assertEqual((channels, width, rate), (2 if script == 'verdant-surge' else 1, 2, 44100))
                    self.assertEqual(frames, round(seconds * rate))
                    self.assertAlmostEqual(max(abs(v) for v in values) / 32767, ceiling, delta=1 / 32767)
                    for channel in range(channels):
                        samples = values[channel::channels]
                        self.assertEqual(samples[0], 0)
                        self.assertEqual(samples[-1], 0)
                        self.assertLess(abs(sum(samples) / frames / 32768), .00001)
                        self.assertGreater(math.sqrt(sum(v * v for v in samples) / frames) / 32768, .015)
                    digest = hashlib.sha256(path.read_bytes()).hexdigest()
                    self.assertNotIn(digest, hashes, 'Each material and guard response must be distinct.')
                    hashes.add(digest)
        self.assertEqual(len(hashes), 16)

    def test_contacts_start_promptly_and_survive_mono_fold_down(self):
        for script, folder, _, _, _ in SCORES:
            for phase in ('impact', 'block'):
                with self.subTest(skill=script, phase=phase):
                    channels, _, rate, frames, values = read_audio(AUDIO / folder / (phase + '.wav'))
                    mono = [sum(values[i:i + channels]) / channels for i in range(0, len(values), channels)]
                    power = sum(v * v for v in mono)
                    original_power = sum(v * v for v in values) / channels
                    self.assertGreater(power / original_power, .85, 'Stereo cancellation weakens mono contact.')
                    onset = next(i for i, v in enumerate(mono) if abs(v) > 327.68)
                    self.assertLess(onset / rate, .008, 'Contact must not arrive late after its presentation cue.')
                    attack_energy = sum(v * v for v in mono[:round(rate * .08)])
                    self.assertGreater(attack_energy / power, .5, 'One forward contact should lead the tail.')

    def test_sources_reproduce_all_sixteen_delivered_contacts(self):
        for script, folder, seed, impact, block in SCORES:
            with self.subTest(skill=script), tempfile.TemporaryDirectory(prefix='aevareth-audio-') as scratch:
                spec = importlib.util.spec_from_file_location(script.replace('-', '_'), ROOT / 'tools/audio' / (script + '.py'))
                module = importlib.util.module_from_spec(spec)
                spec.loader.exec_module(module)
                module.ROOT = Path(scratch)
                for number, (phase, (seconds, ceiling)) in enumerate((('impact', impact), ('block', block)), 2):
                    args = (phase, seconds, ceiling, seed + number) if script in ('leaf-dart', 'verdant-surge', 'seed-lance') else (phase, seconds, seed + number)
                    with contextlib.redirect_stdout(io.StringIO()):
                        module.render(*args)
                    self.assertEqual((module.ROOT / (phase + '.wav')).read_bytes(),
                                     (AUDIO / folder / (phase + '.wav')).read_bytes(),
                                     f'Delivered {script}/{phase} has drifted from its source.')


if __name__ == '__main__':
    unittest.main()
