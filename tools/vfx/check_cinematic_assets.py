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


def published_skill_ids() -> set[str]:
    combat = ASSETS / "Runtime/Adventure/Combat"
    definitions = read(combat / "BattleSkill.cs")
    roster = read(combat / "BattleSkillPipeline.Roster.cs")
    ids = re.findall(r'\bnew BattleSkill\("([a-z0-9-]+)"', definitions)
    ids.extend(re.findall(r'^\s*"([a-z0-9-]+)",\s*$', roster, re.MULTILINE))
    require(bool(ids) and len(set(ids)) == len(ids), "Published skill IDs are missing or duplicated")
    return set(ids)


def check(elements_only: bool = False) -> None:
    definition = read(ASSETS / "Runtime/Adventure/Monsters/MonsterDefinition.cs")
    enum = re.search(r"\benum MapElement\s*\{([^}]+)\}", definition)
    require(enum is not None, "Missing MapElement enum")
    elements = [(name, int(index)) for name, index in re.findall(r"(\w+)\s*=\s*(\d+)", enum[1])]
    require(bool(elements) and [index for _, index in elements] == list(range(len(elements))),
            "MapElement must retain its contiguous serialized indices")
    palettes: dict[str, str] = {}
    for name, index in elements:
        asset = PRESETS / f"{name}.asset"
        content = read(asset)
        require(re.search(rf"^  Element: {index}\s*$", content, re.MULTILINE) is not None,
                f"{asset}: element index does not match the enum")
        for field in ("Primary", "Secondary", "ImpactMask", "DeliveryMask"):
            require(f"  {field}: " in content, f"{asset}: missing {field}")
        palettes[name] = guid_for(asset)
    require(len(set(palettes.values())) == len(elements),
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
    require(refs == [palettes[name] for name, _ in elements],
            "Passive palettes must reference every current element in enum order")
    for field in ("Sigil", "Spark"):
        require(re.search(rf"^  {field}: \{{fileID: [1-9][0-9]*\}}$", text, re.MULTILINE)
                is not None, f"Passive prefab: missing {field} binding")

    if elements_only:
        print(f"PASS: {len(elements)} reusable elemental presets and all saved passive palettes; retained Electric bindings preserved.")
        return

    used = set(palettes.values())
    require(passive_guid not in used, "Passive prefab reuses an elemental preset GUID")
    used.add(passive_guid)
    prefabs: dict[str, Path] = {}
    for asset in sorted(SKILLS.glob("*.prefab")):
        if asset == passive:
            continue
        identifier = guid_for(asset)
        require(identifier not in used, f"{asset}: duplicate GUID")
        used.add(identifier)
        if asset.stem == "MonsterEnergyVfx":
            require("Aevareth.UI.MonsterEnergyVfx" in read(asset), f"{asset}: missing shared energy component")
            continue
        prefabs[identifier] = asset

    catalog = read(ASSETS / "Data/Adventure/Skills/ElementalSkillPresentations.asset")
    refs = re.findall(r"^  - \{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: 3\}$", catalog, re.MULTILINE)
    require(bool(refs) and len(refs) == len(re.findall(r"^  - ", catalog, re.MULTILINE))
            and all(int(file_id) != 0 for file_id, _ in refs)
            and len({guid for _, guid in refs}) == len(refs),
            "Skill presentation catalog has missing or duplicate prefab references")
    referenced = {guid for _, guid in refs}
    require(referenced <= prefabs.keys(), "Skill presentation catalog refers to an unknown prefab GUID")
    expected_ids = published_skill_ids()
    actual_ids = {prefabs[guid].stem for guid in referenced}
    require(actual_ids == expected_ids, "Skill presentation catalog differs from the published roster. "
            f"Missing: {', '.join(sorted(expected_ids - actual_ids)) or 'none'}. "
            f"Unexpected: {', '.join(sorted(actual_ids - expected_ids)) or 'none'}.")
    for file_id, guid in refs:
        asset = prefabs[guid]
        component = re.search(rf"^--- !u!114 &{re.escape(file_id)}\n(.*?)(?=^--- |\Z)",
                              read(asset), re.MULTILINE | re.DOTALL)
        require(component is not None and "Aevareth.UI.BattleSkillPresentation" in component[1],
                f"{asset}: catalog fileID does not resolve to its presentation component")
        ids = re.findall(r"^  _skillId: ([^\n]+)$", component[1], re.MULTILINE)
        require(ids == [asset.stem], f"{asset}: incorrect or missing presentation skill ID")
    print(f"PASS: {len(elements)} reusable presets, ordered passive palettes and {len(refs)} catalog-backed skill prefabs.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--elements-only", action="store_true", help="Check current elemental foundations without the production skill catalog.")
    args = parser.parse_args()
    try:
        check(args.elements_only)
    except (ValueError, OSError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        sys.exit(1)
