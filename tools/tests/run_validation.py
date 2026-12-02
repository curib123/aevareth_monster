#!/usr/bin/env python3
"""Run the source-level gameplay checks used by CI, with per-check timings."""

import argparse
from concurrent.futures import ThreadPoolExecutor, as_completed
import os
from pathlib import Path
import subprocess
import sys
from time import perf_counter


ROOT = Path(__file__).resolve().parents[2]


def dotnet(project):
    return ("dotnet", "run", "--project", f"tools/tests/{project}.csproj", "--no-launch-profile")


CHECKS = {
    "gameplay": dotnet("gameplay-domain/GameplayDomain"),
    "saves": dotnet("save-domain/SaveDomain"),
    "ads": dotnet("advertising-domain/AdvertisingDomain"),
    "reward-receipts": dotnet("advertising-receipts/AdvertisingReceipts"),
    "picker-jvm": (sys.executable, "tools/tests/android-save-picker/run_tests.py"),
    "picker-domain": dotnet("save-picker-domain/SavePickerDomain"),
    "skill-prototypes": dotnet("skill-prototypes-domain/SkillPrototypesDomain"),
    "skill-catalog": (sys.executable, "-I", "tools/skills/skill_pipeline.py", "--check"),
    "campaign-assets": (sys.executable, "tools/tests/validate_gameplay_assets.py"),
    "asset-preflights": (sys.executable, "-m", "unittest", "discover", "-s", "tools/tests",
                         "-p", "test_asset_preflights.py", "-v"),
}

GROUPS = {
    "smoke": ("gameplay", "campaign-assets"),
    "adventure": ("gameplay", "saves", "reward-receipts", "skill-prototypes", "campaign-assets"),
    "persistence": ("saves", "reward-receipts", "picker-jvm", "picker-domain"),
    "all": tuple(CHECKS),
}


def run_check(name):
    start = perf_counter()
    try:
        result = subprocess.run(CHECKS[name], cwd=ROOT, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT, encoding="utf-8", errors="replace")
        return name, result.returncode, perf_counter() - start, result.stdout
    except OSError as error:
        return name, 1, perf_counter() - start, str(error)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("selections", nargs="*", metavar="check",
                        help=f"Check or group, default all. Choices: {', '.join((*GROUPS, *CHECKS))}.")
    parser.add_argument("--jobs", type=int, default=min(3, os.cpu_count() or 1),
                        help="Maximum simultaneous isolated checks. Use 1 for a serial timing comparison.")
    args = parser.parse_args()
    if args.jobs < 1:
        parser.error("--jobs must be at least 1")
    for selection in args.selections:
        if selection not in GROUPS and selection not in CHECKS:
            parser.error(f"Unknown check or group: {selection}")
    names = list(dict.fromkeys(name for selection in (args.selections or ("all",))
                               for name in GROUPS.get(selection, (selection,))))
    print(f"Running {len(names)} source-level checks: {', '.join(names)}", flush=True)
    start = perf_counter()
    failed = []
    with ThreadPoolExecutor(max_workers=min(args.jobs, len(names))) as pool:
        pending = [pool.submit(run_check, name) for name in names]
        for future in as_completed(pending):
            name, code, elapsed, output = future.result()
            print(f"[{name}] {'PASS' if code == 0 else f'FAIL ({code})'} in {elapsed:.2f}s", flush=True)
            if output.strip():
                print(output.rstrip(), flush=True)
            if code != 0:
                failed.append(name)
    print(f"{len(names) - len(failed)}/{len(names)} checks passed in {perf_counter() - start:.2f}s.")
    if failed:
        print("Failed checks: " + ", ".join(sorted(failed)))
    return bool(failed)


if __name__ == "__main__":
    sys.exit(main())
