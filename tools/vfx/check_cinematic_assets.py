#!/usr/bin/env python3
"""Read-only Unity YAML/GUID preflight; not a substitute for Unity tests."""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets" / "_Aevareth_Monster_Realm"
PRESETS = ASSETS / "Art" / "VFX" / "Cinematic" / "Presets"
SKILLS = ASSETS / "Prefabs" / "Skills"

ELEMENTS = (
    ("Grass", 0), ("Water", 1), ("Fire", 2), ("Air", 3), ("Electric", 4),
    ("Ice", 5), ("Light", 6), ("Dark", 7), ("Poison", 8), ("Psychic", 9),
    ("Land", 10), ("Dragonic", 11), ("Mythic", 12),
)
# Only Vine Lash uses this legacy prototype's exact preset binding.
# Other seven completed skills have distinct authoring layouts; inspect
# their real sprite/audio bindings with Unity's eight-skill baseline audit.
DEMOS = (("grass-vine-lash", "Grass"),)
PRODUCTION_IDS = (
    "grass-leaf-dart", "grass-vine-lash", "grass-grove-focus",
    "grass-root-aegis", "grass-thornbind",
    "grass-seed-lance", "water-pressure-needle",
)


def require(condition: bool, message: str) -> None:
    if not condition:
        raise ValueError(message)


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def guid_for(path: Path) -> str:
    metadata = read(Path(str(path) + ".meta"))
    matches = re.findall(r"^guid: ([0-9a-f]{32})\s*$", metadata, re.MULTILINE)
    require(len(matches) == 1, f"{path}: expected one valid .meta GUID")
    return matches[0]


def check(elements_only: bool = False) -> None:
    palettes: dict[str, str] = {}
    for name, index in ELEMENTS:
        asset = PRESETS / f"{name}.asset"
        content = read(asset)
        require(re.search(rf"^  Element: {index}\s*$", content, re.MULTILINE) is not None,
                f"{asset}: element index does not match the enum")
        for field in ("Primary", "Secondary", "ImpactMask", "DeliveryMask"):
            require(f"  {field}: " in content, f"{asset}: missing {field}")
        palettes[name] = guid_for(asset)
    require(len(set(palettes.values())) == len(ELEMENTS),
            "Duplicate elemental preset GUIDs")

    passive = SKILLS / "ElectricPassiveIndicator.prefab"
    text = read(passive)
    passive_guid = guid_for(passive)
    original = re.search(
        r"^  Preset: \{fileID: 11400000, guid: ([0-9a-f]{32}), type: 2\}$",
        text, re.MULTILINE,
    )
    require(original is not None and original.group(1) == palettes["Electric"],
            "Passive prefab lost its original Electric palette")

    marker = "  ElementPresets:\n"
    require(text.count(marker) == 1,
            "Passive prefab must contain one serialized ElementPresets list")
    section = text.split(marker, 1)[1].split("\n  Sigil:", 1)
    require(len(section) == 2, "Malformed passive prefab palette list")
    refs = re.findall(
        r"^  - \{fileID: 11400000, guid: ([0-9a-f]{32}), type: 2\}$",
        section[0], re.MULTILINE,
    )
    require(refs == [palettes[name] for name, _ in ELEMENTS],
            "Passive palettes must reference all thirteen presets in enum order")
    for field in ("Sigil", "Spark"):
        require(re.search(rf"^  {field}: \{{fileID: [1-9][0-9]*\}}$", text, re.MULTILINE)
                is not None, f"Passive prefab: missing {field} binding")

    if elements_only:
        print("PASS: 13 reusable elemental presets and all saved passive palettes; retained Electric bindings preserved.")
        return

    used = set(palettes.values())
    require(passive_guid not in used, "Passive prefab reuses an elemental preset GUID")
    used.add(passive_guid)
    finished = {path.stem for path in SKILLS.glob("*.prefab")
                if path.stem != "ElectricPassiveIndicator"}
    require(finished == set(PRODUCTION_IDS),
            "The skill prefab directory must contain exactly the eight finished skills.")
    for skill_id in PRODUCTION_IDS:
        asset = SKILLS / f"{skill_id}.prefab"
        identifier = guid_for(asset)
        require(identifier not in used, f"{asset}: duplicate GUID")
        used.add(identifier)

    for skill_id, name in DEMOS:
        asset = SKILLS / f"{skill_id}.prefab"
        content = read(asset)
        binding = f"  ElementPreset: {{fileID: 11400000, guid: {palettes[name]}, type: 2}}"
        require(binding in content, f"{asset}: incorrect elemental preset binding")
        require("SkillAuthoredSequence" in content,
                f"{asset}: missing authored sequence")
    print("PASS: 13 reusable presets, 8 canonical skill prefabs, and the retained Vine Lash cinematic prototype.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--elements-only", action="store_true", help="Check current elemental foundations without the retained eight-skill prototype audit.")
    args = parser.parse_args()
    try:
        check(args.elements_only)
    except (ValueError, OSError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        sys.exit(1)
