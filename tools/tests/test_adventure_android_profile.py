import copy
import tempfile
import unittest
from argparse import Namespace
from pathlib import Path
from subprocess import CompletedProcess
from unittest.mock import patch

from tools.unity.adventure_android_profile import PACKAGE, capture, compare, distribution, memory_sample, summarize


class ProfileTests(unittest.TestCase):
    def run_summary(self, first_visit=True, calibrated=True, warmup=1, round_trips=1):
        rows = ["meta\t1.0\t1080\t1920\t3\tVulkan\t0\t0\t30\t60.00"]
        for index in range(42):
            gc = 65536 if index == 2 and calibrated else 0
            rows.append(f"frame\t{index * 14000}\t31.1\t11\t-1\t{gc}\t12")
        def mark(stamp, kind, location, duration=-1, coins=-1, xp=-1, memory=-1):
            rows.append(f"mark\t{stamp}\t{kind}\tverdant-reach\t{location}\t{duration}\t{coins}\t{xp}\t{memory}")
        mark(500, "world-save", "", 5, 20, 5)
        mark(2000, "course-before-lira" if first_visit else "course", "arrival", coins=20, xp=5, memory=120)
        mark(12000, "scene-transition", "Assets/Scenes/Battle/Battle.unity", 200)
        mark(20000, "course", "meadow", coins=25, xp=55, memory=144)
        mark(22000, "course", "meadow", coins=25, xp=55, memory=144)
        for index in range(1, round_trips):
            mark(23000 + index * 1000, "scene-transition", "Battle", 100)
            mark(23400 + index * 1000, "course", "meadow", coins=25, xp=55, memory=144 + index)
        mark(36000, "world-save", "", 8, 27, 85)
        mark(46000, "world-save-error", "", 9, 300, 900)
        mark(48000, "restoration", "verdant-reach-star-2", 110)
        mark(100000, "passage", "side-exit", coins=30, xp=100)
        mark(482000, "passage", "world-passage", coins=140, xp=145)
        with tempfile.TemporaryDirectory() as temp:
            raw = Path(temp) / "profile.tsv"
            raw.write_text("\n".join(rows), encoding="utf-8")
            result = summarize(raw, warmup, [memory_sample("TOTAL PSS: 1,024 TOTAL RSS: 2,048", 5.2)])
        return dict(result, revision="abc", variant="baseline", scenario="first-passage", target_hz=30, tier="low",
                    serial="test", model="mock", system_build="same", warmup_seconds=warmup)

    def test_nearest_rank_and_unsupported_samples(self):
        self.assertEqual(distribution([10, 20, 30, 40, -1, float("nan")]), {"samples": 4, "p50": 20, "p95": 40, "p99": 40})
        self.assertIsNone(distribution([-1]))
        capture = self.run_summary()
        self.assertTrue(capture["gc_calibrated"])
        self.assertEqual(capture["frame_metrics"]["gc_bytes"], {"samples": 12, "p50": 0, "p95": 0, "p99": 0})
        self.assertIsNone(capture["frame_metrics"]["gpu_ms"])
        self.assertIsNone(self.run_summary(calibrated=False)["frame_metrics"]["gc_bytes"])
        with self.assertRaisesRegex(ValueError, "warm-up"):
            self.run_summary(warmup=600)

    def test_route_economy_and_save_frequency(self):
        capture = self.run_summary()
        self.assertEqual(capture["verdant_first_passage"], {"elapsed_minutes": 8, "coins_delta": 120, "roster_xp_delta": 140, "net_coins_per_minute": 15})
        self.assertIsNone(self.run_summary(first_visit=False)["verdant_first_passage"])
        self.assertEqual(capture["route_economy"]["coins_delta"], 120)
        self.assertEqual(capture["event_ms"]["restoration"]["p95"], 110)
        self.assertEqual(capture["measured_world_save_count"], 1)
        self.assertEqual(capture["measured_world_save_errors"], 1)
        self.assertEqual(capture["event_ms"]["world-save"]["p95"], 8)
        self.assertAlmostEqual(capture["world_saves_per_minute"], 60 / (40 * 14))

    def test_memory_samples_and_completed_round_trips(self):
        capture = self.run_summary()
        self.assertEqual(capture["battle_round_trips"], [{"seconds": 20, "world": "verdant-reach", "unity_allocated_bytes": 144}])
        returns = self.run_summary(round_trips=10)["battle_round_trips"]
        self.assertEqual([m["unity_allocated_bytes"] for m in returns], list(range(144, 154)))
        self.assertEqual(capture["peak_sampled_memory_kib"], {"rss_kib": 2048, "pss_kib": 1024})
        self.assertEqual(memory_sample("   TOTAL  1,024  52  44", 1)["pss_kib"], 1024)
        self.assertIsNone(memory_sample("missing", 10))

    def test_pairs_compare_only_like_devices_and_measured_metrics(self):
        before = self.run_summary()
        after = dict(copy.deepcopy(before), variant="candidate")
        key = "scene-transition/Battle"
        after["event_ms"][key]["p95"] = 218
        result = compare(before, after)
        self.assertTrue(result["transitions"][key]["within_10_percent"])
        self.assertIsNone(result["p95_within_budget"]["gpu_ms"])
        self.assertTrue(result["p95_within_budget"]["game_frame_ms"])
        after["event_ms"][key]["p95"] = 225
        self.assertFalse(compare(before, after)["transitions"][key]["within_10_percent"])
        del after["event_ms"][key]
        self.assertIsNone(compare(before, after)["transitions"][key]["within_10_percent"])
        with self.assertRaisesRegex(ValueError, "baseline first"):
            compare(after, before)
        with self.assertRaisesRegex(ValueError, "must match"):
            compare(before, dict(after, serial="different"))
        after["configuration"]["lost_frames"] = "1"
        with self.assertRaisesRegex(ValueError, "buffer"):
            compare(before, after)

    def test_capture_targets_only_the_installed_isolated_package(self):
        commands = []
        def device(args, **kwargs):
            cmd = args[3:]
            commands.append(cmd)
            output = ""
            if cmd == ["get-state"]:
                output = "device"
            elif cmd[:4] == ["shell", "cmd", "package", "resolve-activity"]:
                output = PACKAGE + "/.TestActivity"
            elif cmd[:3] == ["shell", "pm", "path"]:
                output = "package:/data/app/test/base.apk"
            elif cmd[:2] == ["shell", "sha256sum"]:
                output = "a" * 64 + " /data/app/test/base.apk"
            elif cmd[:2] == ["shell", "ls"]:
                output = cmd[-1]
            elif cmd[0] == "pull":
                Path(cmd[-1]).write_text("meta\t1\t720\t1280\t3\tVulkan\t0\t0\t30\t60\nframe\t25\t25\t-1\t-1\t-1\t-1\n")
            return CompletedProcess(args, 0, output, "")
        with tempfile.TemporaryDirectory() as temp:
            args = Namespace(adb="adb", serial="test", tier="low", variant="candidate", revision="abc", scenario="return",
                             target_hz=30, seconds=0, warmup_seconds=0, out=Path(temp) / "capture")
            with patch("subprocess.run", side_effect=device), patch("builtins.input", return_value=""), patch("builtins.print"):
                capture(args)
            self.assertTrue((args.out / "summary.json").is_file())
            self.assertIn("a" * 64, (args.out / "summary.json").read_text())
            launch = next(cmd for cmd in commands if cmd[:3] == ["shell", "am", "start"])
            self.assertEqual(launch[launch.index("-n") + 1], PACKAGE + "/.TestActivity")
            self.assertIn(["shell", "input", "keyevent", "KEYCODE_HOME"], commands)
            self.assertFalse(any(x in ("clear", "uninstall", "install", "rm") for cmd in commands for x in cmd))
            args.out = Path(temp) / "incorrect"
            other_package = CompletedProcess([], 0, "com.example.production/.Main", "")
            with patch("subprocess.run", side_effect=[CompletedProcess([], 0, "device", ""), other_package]):
                with self.assertRaisesRegex(ValueError, "separately identified"):
                    capture(args)
            self.assertFalse(args.out.exists())


if __name__ == "__main__":
    unittest.main()
