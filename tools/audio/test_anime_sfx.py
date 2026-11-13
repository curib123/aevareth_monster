"""Checks for the skill score toolkit (tools/audio/anime_sfx) and the rendered cues.

Run from the repository root:  python -m unittest discover -s tools/audio -p test_anime_sfx.py
These are signal, timing and determinism checks, not a listening or phone-speaker assessment.
"""
import hashlib
import importlib.util
import os
import re
import sys
import tempfile
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from anime_sfx import dsp, score  # noqa: E402
from anime_sfx.unity_yaml import REPO, ROOT  # noqa: E402

spec = importlib.util.spec_from_file_location('render_skill_sfx', os.path.join(HERE, 'render-skill-sfx.py'))
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)


class Dsp(unittest.TestCase):
    def test_k_weighted_loudness_is_calibrated(self):
        # BS.1770: a full-scale 997 Hz sine in one channel reads -3.01 LUFS.
        self.assertAlmostEqual(dsp.momentary_lufs(dsp.sine(997, dsp.samples(1.0))), -3.01, delta=0.05)

    def test_frequency_shifter_moves_every_partial_and_never_folds_through_zero(self):
        n = dsp.samples(1.0)
        up = dsp.freq_shift(dsp.sine(1000, n), 150)
        spectrum = np.abs(np.fft.rfft(up * np.hanning(n)))
        self.assertAlmostEqual(np.argmax(spectrum) * dsp.SR / n, 1150, delta=2)
        down = dsp.freq_shift(dsp.sine(60, n) + dsp.sine(900, n), -100)
        spectrum = np.abs(np.fft.rfft(down * np.hanning(n)))
        low = spectrum[:int(150 * n / dsp.SR)].max()
        self.assertLess(low, spectrum.max() * 0.05, 'The 60 Hz partial must be removed, not folded to 40 Hz.')
        self.assertAlmostEqual(np.argmax(spectrum) * dsp.SR / n, 800, delta=2)

    def test_swept_filter_stays_finite_and_bounded(self):
        n = dsp.samples(1.0)
        y = dsp.svf(dsp.noise(n, 1), dsp.ramp(n, [(0, 40), (1, 20000)], 'exp'), 12.0, 'bp_norm')
        self.assertTrue(np.all(np.isfinite(y)))
        self.assertLess(np.max(np.abs(y)), 20)

    def test_limiter_holds_the_ceiling_and_leaves_quiet_material_alone(self):
        n = dsp.samples(0.5)
        loud = dsp.noise(n, 2) * 2
        self.assertLessEqual(np.max(np.abs(dsp.limit(loud, 0.69))), 0.69 + 1e-9)
        quiet = dsp.sine(440, n) * 0.3
        self.assertTrue(np.allclose(dsp.limit(quiet, 0.69), quiet))


class Onsets(unittest.TestCase):
    def test_a_transient_is_found_on_its_frame_and_a_silent_beat_is_rejected(self):
        x = dsp.noise(dsp.samples(0.5), 3) * 0.002
        x[dsp.samples(0.2):dsp.samples(0.2) + 200] += dsp.noise(200, 4) * 0.5
        rise, error = score.verify_onset(x, 0.2)
        self.assertGreater(rise, 20)
        self.assertLessEqual(abs(error), 0.002)
        rise, _ = score.verify_onset(x, 0.35)
        self.assertLess(rise, 4)


class Timeline(unittest.TestCase):
    def test_prefab_timing_and_hold_aware_offsets(self):
        s = score.SkillScore('dark-moonclaw-rend')
        self.assertEqual(s.tl.duration, 2.6)
        self.assertAlmostEqual(s.tl.contact, 0.53)
        self.assertTrue(s.attacking)
        # The second rend (recoil key 0.565) is heard 0.065 s hold + 0.091 s after the contact cue starts.
        self.assertAlmostEqual(s.offset('impact', 0.565), score.IMPACT_HOLD + 0.035 * 2.6, places=6)
        self.assertAlmostEqual(s.normalized('impact', s.offset('impact', 0.645)), 0.645, places=6)
        self.assertAlmostEqual(s.window('recovery'), 0.2 * 2.6, places=6)

    def test_support_skills_have_no_hold(self):
        self.assertEqual(score.SkillScore('grass-grove-focus').hold, 0.0)


class Catalog(unittest.TestCase):
    def test_the_runner_scores_exactly_the_production_catalog(self):
        source = open(os.path.join(ROOT, 'Runtime', 'Adventure', 'Combat', 'BattleSkill.cs'), encoding='utf8').read()
        active = source[source.index('var active = new[]'):source.index('All=Array.AsReadOnly(active)')]
        ids = re.findall(r'new BattleSkill\("([a-z-]+)"', active)
        self.assertEqual(sorted(ids), sorted(runner.SKILLS))
        for skill_id in runner.SKILLS:
            self.assertTrue(os.path.exists(os.path.join(HERE, runner.module_name(skill_id) + '.py')), skill_id)


class Render(unittest.TestCase):
    def test_crisp_charges_avoid_sustained_pitched_whines(self):
        # A narrow carrier dominating several frames reads as a whistle/beep instead of gathering energy.
        for skill_id in runner.SKILLS:
            with self.subTest(skill=skill_id):
                designed = runner.load(skill_id).score()
                x = designed.cues['charge'].master()
                size = 4096
                prominence = []
                for start in range(0, len(x) - size, size // 2):
                    power = np.abs(np.fft.rfft(x[start:start + size] * np.hanning(size))) ** 2
                    band = power[int(650 * size / dsp.SR):int(6500 * size / dsp.SR)]
                    prominence.append(np.convolve(band, np.ones(3), 'same').max() / (band.sum() + 1e-12))
                self.assertLess(float(np.median(prominence)), .12, skill_id + ' has a sustained narrow pitched carrier')

    def test_crisp_impacts_decay_after_the_last_authored_strike(self):
        for skill_id in runner.SKILLS:
            with self.subTest(skill=skill_id):
                designed = runner.load(skill_id).score()
                cue = designed.cues['impact']
                x = cue.master()
                last = max(b['seconds'] for b in cue.beats if b['verify'])
                after = x[dsp.samples(last + .36):]
                self.assertLess(float(np.sum(after ** 2) / (np.sum(x ** 2) + 1e-12)), .03,
                                skill_id + ' leaves too much impact wash behind the animation')

    def test_crisp_attacks_keep_audible_body_under_the_transient(self):
        for skill_id in runner.SKILLS:
            designed = runner.load(skill_id).score()
            if not designed.attacking:
                continue
            with self.subTest(skill=skill_id):
                self.assertGreater(dsp.momentary_lufs(designed.cues['impact'].master(), .15), -19.5,
                                   skill_id + ' is a thin click instead of a satisfying hit')

    def test_rendering_is_deterministic_and_matches_the_shipped_clips(self):
        with tempfile.TemporaryDirectory() as folder:
            report = runner.render('grass-thornbind', folder)
            self.assertEqual(runner.check(report), [])
            for phase, cue in report['cues'].items():
                rendered = os.path.join(folder, 'grass-thornbind', os.path.basename(cue['path']))
                shipped = os.path.join(REPO, cue['path'])
                digest = lambda p: hashlib.sha256(open(p, 'rb').read()).hexdigest()
                self.assertEqual(digest(rendered), digest(shipped), phase + ' differs from the shipped clip')


if __name__ == '__main__':
    unittest.main()
