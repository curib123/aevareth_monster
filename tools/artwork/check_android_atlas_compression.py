#!/usr/bin/env python3
"""Read-only serialized-source checks for Aevareth's Android monster atlases."""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ATLAS_DIR = ROOT / "Assets/_Aevareth_Monster_Realm/Art/Atlases/Monsters"


def check() -> None:
    manifest = json.loads((ROOT / "Assets/_Aevareth_Monster_Realm/Art/Monsters/manifest.json").read_text(encoding="utf-8"))
    current_paths = {path for monster in manifest["monsters"] for stage in monster["stages"]
                     for path in stage["assets"].values()}
    batches = json.loads((ROOT / "tools/artwork/monster-batches/manifest.json").read_text(encoding="utf-8"))["batches"]
    expected_batches = {batch["id"]: {cell["sourcePath"] for cell in batch["cells"]} & current_paths
                        for batch in batches}
    if not expected_batches or len(expected_batches) != len(batches):
        raise ValueError("Missing/duplicate canonical batch IDs")
    files = sorted(ATLAS_DIR.glob("batch-*.spriteatlas"))
    if {path.stem for path in files} != set(expected_batches):
        raise ValueError("Authored monster atlas batches differ from the batch manifest")
    all_guids: set[str] = set()
    atlas_guids: set[str] = set()
    atlases = sorted(ATLAS_DIR.glob("*.spriteatlas"))
    for path in atlases:
        source = path.read_text(encoding="utf-8")
        metadata = Path(str(path) + ".meta").read_text(encoding="utf-8")
        atlas_guid = re.findall(r"^guid: ([0-9a-f]{32})$", metadata, re.MULTILINE)
        if len(atlas_guid) != 1 or atlas_guid[0] in atlas_guids:
            raise ValueError(f"{path}: missing/duplicate .meta GUID")
        atlas_guids.add(atlas_guid[0])
        if source.count("m_BuildTarget: Android") != 1:
            raise ValueError(f"{path}: expected one Android platform override")
        android = source.split("m_BuildTarget: Android", 1)[1].split("    packingSettings:", 1)[0]
        expected = {
            "m_MaxTextureSize": "4096",
            "m_TextureFormat": "50",  # Unity TextureImporterFormat.ASTC_6x6
            "m_TextureCompression": "1",
            "m_CompressionQuality": "100",
            "m_CrunchedCompression": "0",
            "m_Overridden": "1",
        }
        for key, value in expected.items():
            if not re.search(rf"^\s+{key}: {value}$", android, re.MULTILINE):
                raise ValueError(f"{path}: Android {key} must remain {value}")
        if "generateMipMaps: 0" not in source or "m_IsVariant: 0" not in source:
            raise ValueError(f"{path}: changed sprite packing contract")
        if "m_MasterAtlas: {fileID: 0}" not in source:
            raise ValueError(f"{path}: unexpected variant master")
        if path.stem not in expected_batches:
            continue
        parts = source.split("    packables:\n", 1)
        if len(parts) != 2:
            raise ValueError(f"{path}: no serialized packables")
        packables = parts[1].split("\n    bindAsDefault:", 1)[0]
        references = re.findall(
            r"^    - \{fileID: (-?[1-9]\d*), guid: ([0-9a-f]{32}), type: 3\}$",
            packables, re.MULTILINE,
        )
        ids = [guid for _, guid in references]
        if not ids or len(set(ids)) != len(ids) or len(ids) != len(re.findall(r"^    - ", packables, re.MULTILINE)):
            raise ValueError(f"{path}: missing/duplicate monster sprites")
        expected: set[str] = set()
        sprite_ids: dict[str, set[str]] = {}
        for relative in expected_batches[path.stem]:
            sprite = ROOT / relative
            if not sprite.is_file():
                raise ValueError(f"{path}: missing canonical sprite {relative}")
            sprite_metadata = Path(str(sprite) + ".meta").read_text(encoding="utf-8")
            guid = re.findall(r"^guid: ([0-9a-f]{32})$", sprite_metadata, re.MULTILINE)
            if len(guid) != 1 or guid[0] in expected:
                raise ValueError(f"{sprite}: missing/duplicate sprite GUID")
            expected.add(guid[0])
            mode = re.findall(r"^  spriteMode: ([12])$", sprite_metadata, re.MULTILINE)
            if mode == ["1"]:
                sprite_ids[guid[0]] = {"21300000"}
            elif mode == ["2"] and "  spriteSheet:\n" in sprite_metadata:
                sheet = sprite_metadata.split("  spriteSheet:\n", 1)[1].split("\n    outline:", 1)[0]
                sprite_ids[guid[0]] = set(re.findall(r"^      internalID: (-?[1-9]\d*)$", sheet, re.MULTILINE))
            else:
                raise ValueError(f"{sprite}: missing/invalid sprite importer mode")
        if set(ids) != expected:
            raise ValueError(f"{path}: canonical membership mismatch; missing={sorted(expected - set(ids))}, "
                             f"extra={sorted(set(ids) - expected)}")
        for file_id, guid in references:
            if file_id not in sprite_ids[guid]:
                raise ValueError(f"{path}: fileID {file_id} does not resolve to a current sprite for GUID {guid}")
        if all_guids.intersection(ids):
            raise ValueError(f"{path}: monster duplicated between atlas batches")
        all_guids.update(ids)
    print(f"PASS: {len(atlases)} Android ASTC 6x6 monster atlases, {len(all_guids)} unique canonical sprites, valid atlas GUIDs.")


if __name__ == "__main__":
    try:
        check()
    except (OSError, ValueError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        sys.exit(1)
