#!/usr/bin/env python3
"""Read-only serialized-source checks for Aevareth's Android monster atlases."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ATLAS_DIR = ROOT / "Assets/_Aevareth_Monster_Realm/Art/Atlases/Monsters"


def check() -> None:
    files = sorted(ATLAS_DIR.glob("batch-*.spriteatlas"))
    if [p.name for p in files] != [f"batch-{i:03d}.spriteatlas" for i in range(1, 5)]:
        raise ValueError("Expected the four canonical batch-001..004 monster atlases")
    all_guids: set[str] = set()
    for path in files:
        source = path.read_text(encoding="utf-8")
        metadata = Path(str(path) + ".meta").read_text(encoding="utf-8")
        if not re.search(r"^guid: [0-9a-f]{32}$", metadata, re.MULTILINE):
            raise ValueError(f"{path}: lost .meta GUID")
        if source.count("m_BuildTarget: Android") != 1:
            raise ValueError(f"{path}: expected one Android platform override")
        android = source.split("m_BuildTarget: Android", 1)[1].split("    packingSettings:", 1)[0]
        expected = {
            "m_MaxTextureSize": "4096",
            "m_TextureFormat": "49",  # Unity TextureImporterFormat.ASTC_5x5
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
        parts = source.split("    packables:\n", 1)
        if len(parts) != 2:
            raise ValueError(f"{path}: no serialized packables")
        packables = parts[1].split("\n    bindAsDefault:", 1)[0]
        ids = re.findall(
            r"^    - \{fileID: -?\d+, guid: ([0-9a-f]{32}), type: 3\}$",
            packables, re.MULTILINE,
        )
        if len(ids) != 100 or len(set(ids)) != 100:
            raise ValueError(f"{path}: expected 100 unique monster sprites")
        if all_guids.intersection(ids):
            raise ValueError(f"{path}: monster duplicated between atlas batches")
        all_guids.update(ids)
    print("PASS: four Android ASTC 5x5 monster atlases, 400 unique sprites, all atlas GUIDs retained.")


if __name__ == "__main__":
    try:
        check()
    except (OSError, ValueError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        sys.exit(1)
