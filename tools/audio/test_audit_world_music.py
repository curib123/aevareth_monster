"""Known-signal checks for the offline audio measurement tool; production audio is never edited."""

import importlib.util
from pathlib import Path
import tempfile
import unittest
import wave

import numpy as np


spec = importlib.util.spec_from_file_location("world_music_audit", Path(__file__).with_name("audit-world-music.py"))
audit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(audit)


class AudioMeasurementTests(unittest.TestCase):
    def test_quiet_edges_gain_and_opposite_stereo_channels(self):
        mono = np.array([0, 0, .5, -.5, .5, -.5, 0, 0], dtype=np.float32)
        result = audit.analyze_samples(np.column_stack((mono, -mono)), 4, gain=.5)
        self.assertEqual(result["duration_seconds"], 2)
        self.assertEqual(result["leading_silence_seconds"], .5)
        self.assertEqual(result["trailing_silence_seconds"], .5)
        self.assertEqual(result["sample_peak"], .5)
        self.assertAlmostEqual(result["rms"], np.sqrt(.125))
        self.assertAlmostEqual(result["gain_adjusted_rms"], np.sqrt(.125) / 2)
        self.assertEqual(result["stereo_correlation"], -1)
        self.assertEqual(result["boundary_jump_max"], 0)

    def test_ramp_exposes_a_large_wrap_discontinuity(self):
        ramp = np.linspace(-.5, .5, 1001, dtype=np.float64).reshape(-1, 1)
        result = audit.analyze_samples(ramp, 1000)
        self.assertAlmostEqual(result["boundary_jump_max"], 1)
        self.assertAlmostEqual(result["interior_absolute_delta_p999"], .001)
        self.assertAlmostEqual(result["boundary_jump_to_interior_p999"], 1000)
        self.assertIsNone(result["stereo_correlation"])

    def test_silence_has_no_infinite_levels_or_defined_correlation(self):
        result = audit.analyze_samples(np.zeros((20, 2), dtype=np.float32), 10, gain=4)
        self.assertEqual(result["effective_catalog_gain"], 1)
        self.assertEqual(result["leading_silence_seconds"], 2)
        self.assertEqual(result["trailing_silence_seconds"], 2)
        self.assertIsNone(result["rms_dbfs"])
        self.assertIsNone(result["sample_peak_dbfs"])
        self.assertIsNone(result["boundary_jump_to_interior_p999"])
        self.assertIsNone(result["stereo_correlation"])

    def test_real_decoder_preserves_a_known_mono_tone_rate_duration_and_energy(self):
        rate = 48000
        tone = .125 * np.sin(2 * np.pi * 440 * np.arange(rate * 4) / rate)
        with tempfile.TemporaryDirectory(prefix="aevareth-audio-audit-") as directory:
            path = Path(directory) / "known-tone.wav"
            with wave.open(str(path), "wb") as wav:
                wav.setnchannels(1)
                wav.setsampwidth(2)
                wav.setframerate(rate)
                wav.writeframes((tone * 32767).astype("<i2").tobytes())
            sample_rate, samples, loudness = audit.decode_audio(path)
            result = audit.analyze_samples(samples, sample_rate)
        self.assertEqual(sample_rate, rate)
        self.assertEqual(result["channels"], 1)
        self.assertEqual(result["duration_seconds"], 4)
        self.assertAlmostEqual(result["rms"], .125 / np.sqrt(2), delta=.0001)
        self.assertIsNotNone(loudness["integrated_lufs"])
        self.assertGreater(loudness["true_peak_dbfs"], -18.5)
        self.assertLess(loudness["true_peak_dbfs"], -17.7)


if __name__ == "__main__":
    unittest.main()
