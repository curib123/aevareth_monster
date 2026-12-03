#!/usr/bin/env python3
"""Compare receipts produced by Aevareth.Editor.AndroidPlaytestBuild (no Unity required)."""
from __future__ import annotations

import json
import re
import sys
from collections import Counter
from pathlib import Path

METRICS = (
    ("apkFileBytes", "APK on disk"),
    ("bytes", "Unity build summary"),
    ("generatedMonsterTextureBytes", "Generated monster atlas textures"),
    ("packedMonsterBytes", "Packed monster-related assets"),
    ("unclassifiedTexture2DBytes", "Other generated textures"),
)


def mib(n: int) -> str:
    return f"{n / 1048576:,.2f} MiB"


def atlas_formats(receipt: dict) -> str:
    counts = Counter()
    for asset in receipt.get("generatedMonsterTextureAssets", []):
        match = re.search(r"ASTC \d+x\d+", asset.get("sourceAssetPath", ""))
        counts[match.group() if match else "unknown format"] += 1
    return ", ".join(f"{label}: {count}" for label, count in sorted(counts.items())) or "no atlas page details"


def main(before_path: str, after_path: str) -> None:
    before = json.loads(Path(before_path).read_text(encoding="utf-8"))
    after = json.loads(Path(after_path).read_text(encoding="utf-8"))
    for item in (before, after):
        if item.get("result") != "Succeeded":
            raise ValueError("Both Android playtest receipts must report a successful build")
    print(f"{'Metric':36} {'Before':>15} {'After':>15} {'Saved':>17}")
    for key, label in METRICS:
        if key not in before or key not in after:
            print(f"{label}: not present in both receipts")
            continue
        first, last = int(before[key]), int(after[key])
        saved = first - last
        fraction = 100 * saved / first if first else 0
        print(f"{label:36} {mib(first):>15} {mib(last):>15} {mib(saved):>11} ({fraction:+.1f}%)")
    print(f"Before atlas pages ({atlas_formats(before)})")
    print(f"After atlas pages ({atlas_formats(after)})")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("Usage: python tools/artwork/compare_android_build_receipts.py BEFORE.json AFTER.json")
    try:
        main(sys.argv[1], sys.argv[2])
    except (OSError, ValueError, json.JSONDecodeError) as exc:
        sys.exit(f"Could not compare receipts: {exc}")
