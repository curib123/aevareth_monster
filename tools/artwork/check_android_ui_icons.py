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
    ("Generated/Icons/Navigation", 20, 256, 49),    # ASTC 5x5
    ("Generated/Icons/States", 13, 128, 50),
    ("Generated/Icons/Stats", 5, 256, 50),
    ("Generated/Icons/Items", 5, 256, 49),
    ("Generated/Icons/MonsterTypes", 4, 256, 49),
    ("Commerce/Items", 24, 256, 49),
    ("Generated/Elements", 10, 256, 49),
)
SINGLE_RUNES = {
    "rune_electric-lightning-dash", "rune_grass-leaf-dart", "rune_grass-root-aegis",
    "rune_grass-seed-lance", "rune_grass-thornbind", "rune_water-pressure-needle",
}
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


def verify(path: Path, max_size: int, texture_format: int, guids: set[str], quality: int = 70) -> None:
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
        ("compressionQuality", quality),
        ("crunchedCompression", 0),
        ("overridden", 1),
    ):
        field(android, key, value, meta)


def main() -> None:
    guids: set[str] = set()
    skills = UI / "Generated/Icons/Skills"
    runes = {path.stem for path in skills.glob("*.png")}
    expect(SINGLE_RUNES <= runes, f"Missing core rune art: {sorted(SINGLE_RUNES - runes)}")
    for name in sorted(runes):
        if name in SINGLE_RUNES:
            verify(skills / (name + ".png"), 256, 50, guids)
        else:
            small = name.endswith("-small")
            partner = name[:-6] if small else name + "-small"
            expect(partner in runes, f"Missing full/small partner for {name}")
            verify(skills / (name + ".png"), 256 if small else 512, 50, guids, quality=65)
    # Aliases can share an icon. Every rune referenced by the shipping theme must still resolve.
    theme = (UI.parents[1] / "Resources/Aevareth/UI/AevarethUiTheme.asset").read_text(encoding="utf-8")
    rune_refs = set(re.findall(r"(?m)^  - Id: rune_[^\n]+\n    Sprite: \{fileID: \d+, guid: ([0-9a-f]{32}),", theme))
    expect(bool(rune_refs) and rune_refs <= guids, f"Unresolved theme rune GUIDs: {sorted(rune_refs - guids)}")
    for directory, expected_count, max_size, texture_format in GROUPS:
        folder = UI / directory
        files = sorted(folder.glob("*.png"))
        expect(len(files) == expected_count,
               f"{folder}: expected {expected_count} icons, found {len(files)}")
        for path in files:
            verify(path, max_size, texture_format, guids)
    for name, max_size, texture_format in BATTLE:
        verify(UI / "Battle" / name, max_size, texture_format, guids)
    print(f"PASS: {len(guids)} UI sprites, including {len(runes)} skill runes, with valid Android import overrides.")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        sys.exit(1)
