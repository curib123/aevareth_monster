#!/usr/bin/env python3
"""Apply known generated surfaces to serialized uGUI Images without reauthoring scenes.

Uses the runtime skin's exact surface-name allowlist. Changes only Sprite, image
type/PPU/tint and redundant decorative-child enabled fields. Commands, navigation,
transforms, raycast flags, masks, fills and every non-Image component are untouched.
The complete runtime skin is also applied by every scene builder before SaveScene.
"""
import argparse
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
IMAGE = "fe87c0e1cc204ed48ad3b37840f39efc"
DOCUMENT = re.compile(r"(?=^--- !u!\d+ &-?\d+.*$)", re.M)


def field(text, key, value):
    result, count = re.subn(r"(?m)^  " + re.escape(key) + r": .*?$", "  " + key + ": " + value, text)
    if count != 1:
        raise ValueError("Expected one serialized field: " + key)
    return result


def apply(text, sprites, surfaces, interiors):
    parts = DOCUMENT.split(text)
    names, images, parents, rect_go = {}, {}, {}, {}
    for i, part in enumerate(parts):
        match = re.match(r"--- !u!(\d+) &(-?\d+)", part)
        if not match:
            continue
        kind, identity = map(int, match.groups())
        if kind == 1:
            names[identity] = re.search(r"(?m)^  m_Name: (.*)$", part).group(1)
        elif kind == 224:
            go = int(re.search(r"m_GameObject: \{fileID: (-?\d+)\}", part).group(1))
            parent = int(re.search(r"m_Father: \{fileID: (-?\d+)\}", part).group(1))
            rect_go[identity] = go
            parents[go] = parent
        elif kind == 114 and "guid: " + IMAGE in part:
            go = int(re.search(r"m_GameObject: \{fileID: (-?\d+)\}", part).group(1))
            images[go] = i
    replacements = []
    admitted = set()
    for go, i in images.items():
        name = names.get(go, "")
        asset_id = surfaces.get(name)
        if asset_id is None:
            continue
        asset = sprites[asset_id]
        part = field(parts[i], "m_Sprite", "{fileID: 21300000, guid: " + asset["guid"] + ", type: 3}")
        part = field(part, "m_PixelsPerUnitMultiplier", "1")
        # Filled or anchored progress geometry belongs to the existing HP/XP presenter.
        if asset_id != "progress_fill":
            part = field(part, "m_Type", "1")
            part = field(part, "m_Color", "{r: 1, g: 1, b: 1, a: 1}")
        if part != parts[i]:
            replacements.append({"object": name, "sprite": asset_id})
        parts[i] = part
        if asset_id not in ("progress_fill", "progress_track"):
            admitted.add(go)
    for go, i in images.items():
        parent_go = rect_go.get(parents.get(go))
        if parent_go in admitted and names.get(go) in interiors:
            # Never disable a Selectable's own target image.
            identity = re.match(r"--- !u!114 &(-?\d+)", parts[i]).group(1)
            if "m_TargetGraphic: {fileID: " + identity + "}" in text:
                continue
            parts[i] = field(parts[i], "m_Enabled", "0")
    return "".join(parts), replacements


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    skin = (ROOT / "Assets/_Aevareth_Monster_Realm/Runtime/UI/Theme/AevarethUiSkin.cs").read_text()
    section = skin.split("Surfaces =", 1)[1].split("private static readonly HashSet", 1)[0]
    surfaces = dict(re.findall(r'\{ "([^"]+)", "([^"]+)" \}', section))
    section = skin.split("InteriorNames =", 1)[1].split("public static int Apply", 1)[0]
    interiors = set(re.findall(r'"([^"]+)"', section))
    sprites = {a["id"]: a for a in json.loads((ROOT / "tools/ui-art/manifest.json").read_text())["assets"]}
    report = []
    for path in sorted((ROOT / "Assets/_Aevareth_Monster_Realm/Scenes").rglob("*.unity")):
        before = path.read_bytes().decode()
        after, replacements = apply(before, sprites, surfaces, interiors)
        twice, _ = apply(after, sprites, surfaces, interiors)
        assert after == twice, "Surface migration must be idempotent"
        # Non-Image document bytes (including every command/listener) are invariant.
        old_parts, new_parts = DOCUMENT.split(before), DOCUMENT.split(after)
        assert len(old_parts) == len(new_parts)
        for old, new in zip(old_parts, new_parts):
            if old != new:
                assert "guid: " + IMAGE in old, "Changed a non-Image component"
        if args.apply and before != after:
            path.write_bytes(after.encode())
        report.append({"scene": path.relative_to(ROOT).as_posix(), "changedSurfaces": replacements})
    result = {"mode": "applied" if args.apply else "audit", "sceneCount": len(report),
              "surfaceCount": sum(len(r["changedSurfaces"]) for r in report), "scenes": report,
              "checks": ["Idempotent rewrite", "All non-Image documents byte-identical"],
              "unityValidation": "Not run; Editor unavailable"}
    (ROOT / "tools/ui-art/scene_surface_report.json").write_text(json.dumps(result, indent=2) + "\n")
    print(json.dumps({k: v for k, v in result.items() if k != "scenes"}, indent=2))


if __name__ == "__main__":
    main()
