"""Capture and compare explicitly instrumented, isolated Aevareth Android playtests."""
import argparse
import csv
import json
import math
import re
import subprocess
import threading
import time
from collections import defaultdict
from pathlib import Path
from uuid import uuid4

PACKAGE = "com.aevareth.monster.adventure.test"


def distribution(samples):
    values = sorted(value for value in samples if math.isfinite(value) and value >= 0)
    if not values:
        return None
    return {"samples": len(values), **{
        f"p{q}": values[math.ceil(len(values) * q / 100) - 1] for q in (50, 95, 99)
    }}


def memory_sample(output, seconds):
    pss = re.search(r"TOTAL PSS:\s*([0-9,]+)|^\s*TOTAL\s+([0-9,]+)\s", output, flags=re.M)
    rss = re.search(r"TOTAL RSS:\s*([0-9,]+)", output)
    if pss or rss:
        return {"seconds": round(seconds, 3),
                "pss_kib": int((pss[1] or pss[2]).replace(",", "")) if pss else None,
                "rss_kib": int(rss[1].replace(",", "")) if rss else None}


def summarize(path, warmup_seconds, memory):
    frames, marks = [], []
    config = None
    for row in csv.reader(path.read_text(encoding="utf-8-sig").splitlines(), delimiter="\t"):
        if row[0] == "meta":
            config = dict(zip(("version", "width", "height", "quality", "graphics_api", "lost_frames", "lost_marks",
                               "game_target_fps", "display_hz"), row[1:], strict=True))
        elif row[0] == "frame":
            frames.append([float(n) for n in row[1:]])
        elif row[0] == "mark":
            stamp, kind, world, location, duration, coins, xp, unity_bytes = row[1:]
            marks.append((float(stamp), kind, world, location, float(duration), int(coins), int(xp), int(unity_bytes)))
    if config is None or not frames:
        raise ValueError("The playtest did not produce a complete frame capture.")
    warmed = [f for f in frames if f[0] >= warmup_seconds * 1000]
    if not warmed:
        raise ValueError("No frames remained after warm-up.")
    samples = {name: distribution(row[i] for row in warmed)
               for i, name in enumerate(("elapsed_ms", "game_frame_ms", "cpu_ms", "gpu_ms", "gc_bytes", "draw_calls")) if i}
    # The sampler makes a known allocation at capture start. A silent counter cannot verify zero GC.
    gc_calibrated = any(f[4] >= 65536 for f in frames[:30])
    samples["gc_bytes"] = distribution(f[4] for f in frames[30:] if f[0] >= warmup_seconds * 1000) if gc_calibrated else None
    if not any(f[5] > 0 for f in warmed):
        samples["draw_calls"] = None
    groups = defaultdict(list)
    returns = []
    current_course = None
    battle_from = None
    for stamp, kind, world, location, duration, _, _, unity_bytes in marks:
        if kind == "scene-transition" and Path(location).stem == "Battle":
            battle_from = current_course
        if kind in ("course", "course-before-lira"):
            if world == battle_from and stamp >= warmup_seconds * 1000:
                returns.append({"seconds": stamp / 1000, "world": world, "unity_allocated_bytes": unity_bytes})
            current_course, battle_from = world, None
        if duration >= 0 and stamp - duration >= warmup_seconds * 1000:
            key = kind + ("/" + Path(location).stem if kind in ("scene-transition", "course-load") else "")
            groups[key].append(duration)
    courses = [(t, w, loc) for t, k, w, loc, *_ in marks if k in ("course", "course-before-lira")]
    start = next((m for m in marks if m[1] == "course-before-lira" and m[2] == "verdant-reach" and m[3] in ("", "arrival")), None)
    end = next((m for m in marks if start and m[0] > start[0] and m[1:4] == ("passage", "verdant-reach", "world-passage")), None)
    economy = [m for m in marks if m[5] >= 0 and m[1] != "world-save-error"]
    def deltas(first, last):
        minutes = (last[0] - first[0]) / 60000
        return {"elapsed_minutes": minutes, "coins_delta": last[5] - first[5], "roster_xp_delta": last[6] - first[6],
                "net_coins_per_minute": (last[5] - first[5]) / minutes if minutes > 0 else None}
    measured_minutes = (warmed[-1][0] - warmed[0][0]) / 60000
    world_saves = len(groups.get("world-save", []))
    return {"configuration": config, "frame_metrics": samples, "gc_calibrated": gc_calibrated,
            "event_ms": {k: distribution(v) for k,v in groups.items()},
            "measured_world_save_count": world_saves, "measured_world_save_errors": len(groups.get("world-save-error", [])),
            "world_saves_per_minute": world_saves / measured_minutes if measured_minutes > 0 else None,
            "course_entries": courses, "battle_round_trips": returns,
            "route_economy": deltas(economy[0], economy[-1]) if len(economy) > 1 else None,
            "verdant_first_passage": deltas(start, end) if end else None, "memory_samples": memory,
            "peak_sampled_memory_kib": {k: max((m[k] for m in memory if m[k] is not None), default=None)
                                       for k in ("rss_kib", "pss_kib")}}


def capture(args):
    def adb(*parts, check=True):
        proc = subprocess.run([args.adb, "-s", args.serial, *parts], capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=40)
        if check and proc.returncode:
            raise ValueError((proc.stderr or proc.stdout).strip() or "ADB command failed")
        return proc.stdout.strip()
    if adb("get-state") != "device":
        raise ValueError("Select a connected, authorized Android device.")
    resolution = adb("shell", "cmd", "package", "resolve-activity", "--brief", "-a", "android.intent.action.MAIN",
                     "-c", "android.intent.category.LAUNCHER", PACKAGE).splitlines()
    component = resolution[-1] if resolution else ""
    if not component.startswith(PACKAGE + "/"):
        raise ValueError("Install the separately identified, profiled adventure APK first.")
    args.out.mkdir(parents=True, exist_ok=False)
    tag = uuid4().hex
    (args.out / "thermal-start.txt").write_text(adb("shell", "dumpsys", "thermalservice", check=False), encoding="utf-8")
    model = adb("shell", "getprop", "ro.product.model")
    os_build = adb("shell", "getprop", "ro.build.fingerprint")
    fingerprint = adb("shell", "dumpsys", "package", PACKAGE)
    (args.out / "package.txt").write_text(fingerprint, encoding="utf-8")
    package_paths = adb("shell", "pm", "path", PACKAGE).splitlines()
    base_apk = next((p.removeprefix("package:") for p in package_paths if p.endswith("/base.apk")), None)
    digest = adb("shell", "sha256sum", base_apk, check=False).split() if base_apk else []
    apk_sha256 = digest[0] if digest and re.fullmatch(r"[0-9a-f]{64}", digest[0]) else None
    memory, stop, errors = [], threading.Event(), []
    def poll_pss():
        while not stop.wait(5):
            try:
                info = adb("shell", "dumpsys", "meminfo", PACKAGE)
                sample = memory_sample(info, time.monotonic() - started)
                if sample:
                    memory.append(sample)
            except (OSError, ValueError, subprocess.TimeoutExpired) as e:
                errors.append(str(e))
                return
    adb("shell", "am", "start", "-S", "-W", "-n", component, "--es", "aevarethProfile", tag)
    started = time.monotonic()
    thread = threading.Thread(target=poll_pss, daemon=True)
    thread.start()
    try:
        if args.seconds:
            time.sleep(args.seconds)
        else:
            input("Play the selected route. Press Enter here when it is complete. ")
    finally:
        stop.set()
        thread.join()
        adb("shell", "input", "keyevent", "KEYCODE_HOME")
    remote = f"/sdcard/Android/data/{PACKAGE}/files/adventure-profile-{tag}.tsv"
    for _ in range(60):
        if adb("shell", "ls", remote, check=False) == remote:
            break
        time.sleep(1)
    else:
        raise ValueError("No completed profile appeared. Check the build define, Android launch extra and Unity log.")
    raw = args.out / "profile.tsv"
    adb("pull", remote, str(raw))
    (args.out / "thermal-end.txt").write_text(adb("shell", "dumpsys", "thermalservice", check=False), encoding="utf-8")
    summary = summarize(raw, args.warmup_seconds, memory)
    summary.update(serial=args.serial, model=model, system_build=os_build, tier=args.tier, scenario=args.scenario,
                   target_hz=args.target_hz, variant=args.variant, revision=args.revision, warmup_seconds=args.warmup_seconds,
                   apk_sha256=apk_sha256, gpu_overdraw=None, memory_poll_errors=errors)
    (args.out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print(args.out / "summary.json")


def compare(before, after):
    if (before["variant"], after["variant"]) != ("baseline", "candidate"):
        raise ValueError("Compare the baseline first and candidate second.")
    keys = ("serial", "model", "system_build", "tier", "scenario", "target_hz", "warmup_seconds")
    if any(before[k] != after[k] for k in keys) or any(before["configuration"][k] != after["configuration"][k]
           for k in ("width", "height", "quality", "graphics_api", "game_target_fps", "display_hz")):
        raise ValueError("Paired device, resolution, quality, warm-up and route must match.")
    if any(int(c["configuration"][k]) for c in (before, after) for k in ("lost_frames","lost_marks")):
        raise ValueError("A sample buffer filled. Repeat with a shorter route.")
    budget = 16.7 if after["target_hz"] == 60 else 33.3
    frame = after["frame_metrics"]
    transitions = {}
    for key in sorted(set(before["event_ms"]) | set(after["event_ms"])):
        if not key.startswith(("scene-transition/", "course-load/")):
            continue
        a, b = before["event_ms"].get(key), after["event_ms"].get(key)
        transitions[key] = {"baseline": a, "candidate": b, "within_10_percent": b["p95"] <= 1.10 * a["p95"] if a and b else None}
    return {"baseline_revision": before["revision"], "candidate_revision": after["revision"],
            "baseline_apk_sha256": before.get("apk_sha256"), "candidate_apk_sha256": after.get("apk_sha256"),
            "frame_budget_ms": budget, "configured_target_matches": int(after["configuration"]["game_target_fps"]) == after["target_hz"],
            "baseline_frame_metrics": before["frame_metrics"], "candidate_frame_metrics": frame, "p95_within_budget": {
                k: v["p95"] <= budget if v else None for k,v in frame.items() if k in ("cpu_ms","gpu_ms","game_frame_ms")},
            "transitions": transitions, "baseline_event_ms": before["event_ms"], "candidate_event_ms": after["event_ms"],
            "baseline_world_saves_per_minute": before["world_saves_per_minute"], "candidate_world_saves_per_minute": after["world_saves_per_minute"],
            "baseline_memory_samples": before["memory_samples"], "candidate_memory_samples": after["memory_samples"],
            "baseline_battle_round_trips": before["battle_round_trips"], "candidate_battle_round_trips": after["battle_round_trips"],
            "baseline_verdant_first_passage": before["verdant_first_passage"], "candidate_verdant_first_passage": after["verdant_first_passage"],
            "baseline_route_economy": before["route_economy"], "candidate_route_economy": after["route_economy"]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    get = sub.add_parser("capture")
    get.add_argument("--adb", default="adb")
    for arg in ("serial","revision","scenario"):
        get.add_argument("--" + arg, required=True)
    get.add_argument("--tier", choices=("low","mid"), required=True)
    get.add_argument("--variant", choices=("baseline","candidate"), required=True)
    get.add_argument("--target-hz", type=int, choices=(30,60), required=True)
    get.add_argument("--seconds", type=int, default=0)
    get.add_argument("--warmup-seconds", type=int, default=0)
    get.add_argument("--out", type=Path, required=True)
    pair = sub.add_parser("compare")
    pair.add_argument("baseline", type=Path)
    pair.add_argument("candidate", type=Path)
    args = parser.parse_args()
    if args.command == "capture":
        if args.seconds < 0 or args.warmup_seconds < 0:
            parser.error("durations must be non-negative")
        capture(args)
    else:
        print(json.dumps(compare(json.loads(args.baseline.read_text()), json.loads(args.candidate.read_text())), indent=2))


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.TimeoutExpired) as error:
        raise SystemExit(str(error))
