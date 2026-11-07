#!/usr/bin/env python3
"""Read-only preflight for Aevareth's existing Android small-UI sprite imports.

Checks serialized Unity YAML only. Not a Unity Editor build or visual test.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
UI = ROOT / "Assets/_Aevareth_Monster_Realm/Art/UI"

# Folder, expected PNG count, Android max size, Unity ASTC importer format.
GROUPS = (
    ("Generated/Icons/Skills", 120, 256, 50),       # ASTC 6x6
    ("Generated/Icons/Navigation", 20, 256, 49),    # ASTC 5x5
    ("Generated/Icons/States", 13, 128, 50),
    ("Generated/Icons/Stats", 5, 256, 50),
    ("Generated/Icons/Items", 4, 256, 49),
    ("Generated/Icons/MonsterTypes", 4, 256, 49),
    ("Commerce/Items", 16, 256, 49),
    ("Generated/Elements", 10, 256, 49),
)
BATTLE = (
    ("battle_action_retreat_icon.png", 256, 49),
    ("battle_action_switch_icon.png", 256, 49),
    ("effectiveness_advantage.png", 256, 49),
    ("effectiveness_disadvantage.png", 128, 50),
    ("effectiveness_neutral.png", 128, 50),
)


def expect(condition: bool, message: str) -> None:
    if not condition:
        raise ValueError(message)


def field(section: str, key: str, expected: int, path: Path) -> None:
    actual = re.findall(rf"^\s+{re.escape(key)}: (-?\d+)$", section, re.MULTILINE)
    expect(actual == [str(expected)], f"{path}: expected Android {key}={expected}, got {actual}")


def verify(path: Path, max_size: int, texture_format: int, guids: set[str]) -> None:
    expect(path.is_file(), f"Missing icon PNG: {path}")
    meta = Path(str(path) + ".meta")
    text = meta.read_text(encoding="utf-8")
    guid = re.findall(r"^guid: ([a-f0-9]{32})$", text, re.MULTILINE)
    expect(len(guid) == 1 and guid[0] not in guids, f"Missing/duplicate GUID: {meta}")
    guids.add(guid[0])
    for key, value in (("enableMipMap", 0), ("isReadable", 0),
                       ("spriteMode", 1), ("textureType", 8)):
        actual = re.findall(rf"^\s+{key}: (\d+)$", text, re.MULTILINE)
        expect(actual == [str(value)], f"{meta}: {key} changed; inspect sprite importer")
    expect(len(re.findall(r"^\s+spriteID: [a-f0-9]{32}$", text, re.MULTILINE)) >= 1,
           f"{meta}: sprite ID missing")
    markers = re.findall(r"^    buildTarget: Android$", text, re.MULTILINE)
    expect(len(markers) == 1, f"{meta}: expected one Android texture override")
    android = text.split("    buildTarget: Android\n", 1)[1]
    android = android.split("\n  - serializedVersion: 4\n    buildTarget:", 1)[0]
    android = android.split("\n  spriteSheet:", 1)[0]
    for key, value in (
        ("maxTextureSize", max_size),
        ("textureFormat", texture_format),
        ("textureCompression", 1),
        ("compressionQuality", 70),
        ("crunchedCompression", 0),
        ("overridden", 1),
    ):
        field(android, key, value, meta)


def main() -> None:
    guids: set[str] = set()
    total = 0
    for directory, expected_count, max_size, texture_format in GROUPS:
        folder = UI / directory
        files = sorted(folder.glob("*.png"))
        expect(len(files) == expected_count,
               f"{folder}: expected {expected_count} icons, found {len(files)}")
        for path in files:
            verify(path, max_size, texture_format, guids)
            total += 1
    for name, max_size, texture_format in BATTLE:
        verify(UI / "Battle" / name, max_size, texture_format, guids)
        total += 1
    expect(total == 197, f"Unexpected UI icon count: {total}")
    print(f"PASS: {total} existing UI sprite GUIDs and Android import overrides; no Unity run.")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        sys.exit(1)
