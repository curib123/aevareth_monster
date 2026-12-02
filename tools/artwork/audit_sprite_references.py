#!/usr/bin/env python3
"""Read-only static sprite-reference audit for Aevareth.

Runs on GitHub Actions without a Unity license. Results are REVIEW CANDIDATES:
only a Unity dependency/build report can confirm runtime inclusion and savings.
Never deletes, edits, imports, or renames any project asset.
"""
from __future__ import annotations

import argparse
import csv
import json
import re
from collections import Counter, defaultdict, deque
from pathlib import Path

IMAGE_EXT = {".png", ".jpg", ".jpeg", ".tga", ".psd", ".psb", ".webp", ".bmp", ".gif"}
# Text asset types which can carry Unity GUID references. Importer .meta files
# are scanned separately, excluding their own top-level guid declaration.
SERIALIZED_EXT = {
    ".unity", ".prefab", ".asset", ".mat", ".controller", ".anim", ".playable",
    ".spriteatlas", ".spriteatlasv2", ".rendertexture", ".overridecontroller",
    ".shadergraph", ".shadersubgraph", ".inputactions", ".json", ".uxml",
    ".uss", ".vfx", ".mask", ".preset", ".lighting", ".mixer",
}
GUID_RE = re.compile(r"\bguid:\s*([0-9a-fA-F]{32})\b")
META_OWN_GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
BUILTIN_GUID_RE = re.compile(r"^0{16}[0def]0{15}$")
SCENE_RE = re.compile(r"^\s*-\s+enabled:\s*1\s*\n\s*path:\s*(Assets/[^\r\n]+)", re.MULTILINE)


def read_text(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8-sig", errors="replace")
    except OSError:
        return ""


def is_resource(path: str) -> bool:
    # Only a Resources directory within the Unity Assets tree is build-relevant.
    return "/Resources/" in "/" + path + "/"


def is_streaming(path: str) -> bool:
    return "/StreamingAssets/" in "/" + path + "/"


def is_editor_source(path: str) -> bool:
    return ("/Editor/" in "/" + path + "/" or "/Tests/" in "/" + path + "/"
            or "/Reference/" in "/" + path + "/")


def is_monster_source(path: str) -> bool:
    return path.startswith("Assets/_Aevareth_Monster_Realm/Art/Monsters/")


def audit(root: Path) -> dict:
    assets = root / "Assets"
    if not assets.is_dir():
        raise ValueError("Missing Assets/ folder")
    project_settings = root / "ProjectSettings/EditorBuildSettings.asset"
    if not project_settings.exists():
        raise ValueError("Missing ProjectSettings/EditorBuildSettings.asset")

    # Own GUIDs come from .meta; Git LFS binary image contents are not needed.
    guid_to_path: dict[str, str] = {}
    image_meta: dict[str, str] = {}
    image_paths: list[str] = []
    asset_paths: set[str] = set()
    meta_text: dict[str, str] = {}
    duplicate_guids = []
    for file in sorted(assets.rglob("*")):
        if not file.is_file():
            continue
        rel = file.relative_to(root).as_posix()
        if file.suffix == ".meta":
            owner = rel[:-5]
            text = read_text(file)
            own = META_OWN_GUID_RE.search(text)
            if own:
                guid = own.group(1).lower()
                if guid in guid_to_path and guid_to_path[guid] != owner:
                    duplicate_guids.append((guid, guid_to_path[guid], owner))
                else:
                    guid_to_path[guid] = owner
                if Path(owner).suffix.lower() in IMAGE_EXT:
                    image_meta[owner] = text
            meta_text[owner] = text
        else:
            asset_paths.add(rel)
            if file.suffix.lower() in IMAGE_EXT:
                image_paths.append(rel)

    scene_paths = set()
    for path in SCENE_RE.findall(read_text(project_settings)):
        if path not in asset_paths:
            raise ValueError("Enabled scene is missing: " + path)
        scene_paths.add(path)
    if not scene_paths:
        raise ValueError("No enabled build scenes: cannot calculate reachability")

    # Edges model serialized GUID dependency links, not a Unity-managed build.
    outgoing: dict[str, set[str]] = defaultdict(set)
    incoming: dict[str, set[str]] = defaultdict(set)
    unresolved_guids: dict[str, set[str]] = defaultdict(set)

    def scan_references(owner: str, source: str, data: str) -> None:
        for guid in set(match.lower() for match in GUID_RE.findall(data)):
            dest = guid_to_path.get(guid)
            if dest and dest != owner:
                outgoing[owner].add(dest)
                incoming[dest].add(owner)
            elif not dest and not BUILTIN_GUID_RE.fullmatch(guid):
                unresolved_guids[guid].add(source)

    for rel in sorted(asset_paths):
        file = root / rel
        if file.suffix.lower() in SERIALIZED_EXT:
            scan_references(rel, rel, read_text(file))

    settings_roots = set()
    for file in sorted(project_settings.parent.glob("*.asset")):
        if file == project_settings:
            continue  # Its enabled scenes already form a separate set of build roots.
        rel = file.relative_to(root).as_posix()
        scan_references(rel, rel, read_text(file))
        settings_roots.update(outgoing[rel])

    # Dependencies in importer metadata can matter too (e.g. importer packables).
    # Exclude its own declaration, so a GUID doesn't count as self-referenced.
    for rel, data in meta_text.items():
        if rel not in asset_paths:
            continue
        scan_references(rel, rel + ".meta", META_OWN_GUID_RE.sub("", data, count=1))

    resource_roots = {p for p in asset_paths if is_resource(p) and not is_editor_source(p)}
    streaming_roots = {p for p in asset_paths if is_streaming(p)}
    roots = scene_paths | resource_roots | streaming_roots | settings_roots
    reachable = set(roots)
    queue = deque(roots)
    while queue:
        src = queue.popleft()
        for dest in outgoing.get(src, ()):
            if dest not in reachable:
                reachable.add(dest)
                queue.append(dest)

    # Direct code-path references are warning signals, not proof of inclusion:
    # AssetDatabase editor builders and Resources.Load dynamic names can be
    # intentionally absent from the Unity serialization graph.
    script_files = sorted((root / "Assets").rglob("*.cs"))
    script_files += sorted((root / "tools").rglob("*.py")) if (root / "tools").is_dir() else []
    code = []
    for file in script_files:
        rel = file.relative_to(root).as_posix()
        code.append((rel, read_text(file)))
    rows = []
    for rel in sorted(image_paths):
        referrers = sorted(incoming.get(rel, ()))
        # Restrict matches to full relative path or filename (not generic stem).
        filename = Path(rel).name
        short = rel.removeprefix("Assets/_Aevareth_Monster_Realm/")
        code_refs = [
            src for src, data in code
            if rel in data or short in data or (len(filename) >= 14 and filename in data)
        ]
        meta = image_meta.get(rel, "")
        labels = re.search(r"^[ \t]*assetBundleName:[ \t]*([^\s\r\n]+)[ \t]*$", meta, re.MULTILINE)
        bundle = bool(labels and labels.group(1))
        special = bool(re.search(r"\baddressable\b", meta, re.IGNORECASE))
        note = ""
        if is_monster_source(rel):
            category = "protected_monster_art"
            note = "Retain every monster form regardless of serialized reachability"
        elif is_resource(rel):
            category = "resource_always_included"
            note = "Resources content can be loaded at runtime without a serialized reference"
        elif is_streaming(rel):
            category = "streaming_asset"
            note = "StreamingAssets is packaged independently of scene references"
        elif rel in reachable:
            category = "scene_dependency"
            note = "Reachable through enabled scenes, project settings or packaged resources"
        elif bundle or special:
            category = "addressable_or_bundle"
            note = "AssetBundle or possible addressable metadata; inspect separately"
        elif is_editor_source(rel):
            category = "editor_or_reference_source"
            note = "May be required to rebuild art, scenes or original references"
        elif code_refs:
            category = "code_path_reference"
            note = "Referenced in code; could be dynamically loaded or editor-authored"
        elif referrers:
            category = "serialized_but_not_scene_reachable"
            note = "Referenced by an asset outside the traced shipping roots"
        else:
            category = "review_no_static_reference"
            note = "No GUID or code-path reference detected; NOT proof of runtime non-use"
        rows.append({
            "path": rel,
            "category": category,
            "serialized_ref_count": len(referrers),
            "serialized_ref_examples": "; ".join(referrers[:3]),
            "code_ref_count": len(code_refs),
            "code_ref_examples": "; ".join(code_refs[:3]),
            "scene_reachable": rel in reachable,
            "note": note,
        })

    counts = Counter(x["category"] for x in rows)
    return {
        "summary": {
            "sprite_image_count": len(image_paths),
            "asset_files": len(asset_paths),
            "enabled_scenes": len(scene_paths),
            "resources_root_count": len(resource_roots),
            "dependency_reachable_assets": len(reachable),
            "counts": dict(sorted(counts.items())),
            "missing_sprite_meta": sorted(set(image_paths) - set(image_meta)),
            "duplicate_guids": duplicate_guids,
            "unresolved_guid_count": len(unresolved_guids),
        },
        "unresolved_guids": {guid: sorted(paths) for guid, paths in sorted(unresolved_guids.items())},
        "rows": rows,
    }


def save_reports(report: dict, folder: Path) -> None:
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "sprite-reference-audit.json").write_text(
        json.dumps(report, indent=2) + "\n", encoding="utf-8"
    )
    with (folder / "sprite-reference-audit.csv").open(
        "w", encoding="utf-8", newline=""
    ) as target:
        columns = list(report["rows"][0]) if report["rows"] else ["path", "category"]
        writer = csv.DictWriter(target, fieldnames=columns)
        writer.writeheader()
        writer.writerows(report["rows"])


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--output", type=Path, default=Path("Builds/SpriteAudit"))
    parser.add_argument("--show", type=int, default=70, help="Maximum review candidates printed")
    args = parser.parse_args()
    report = audit(args.root.resolve())
    save_reports(report, args.output.resolve())
    summary = report["summary"]
    print(f"STATIC SOURCE AUDIT: {summary['sprite_image_count']} Unity image files, "
          f"{summary['enabled_scenes']} enabled scenes; no Unity Editor/build was run.")
    print("LFS pointer sizes are NOT APK or source-art sizes. No assets were deleted.")
    for key, n in summary["counts"].items():
        print(f"  {key:41} {n:4}")
    print(f"Unresolved GUIDs in the source graph (including possible package references): "
          f"{summary['unresolved_guid_count']}. See consumer paths in the JSON report.")
    review = [row for row in report["rows"]
              if row["category"] in {"review_no_static_reference", "serialized_but_not_scene_reachable"}]
    print(f"REVIEW LIST: {len(review)} candidate(s), never automatic deletion")
    for row in review[:args.show]:
        print(f"  [{row['category']}] {row['path']}")
    if len(review) > args.show:
        print(f"  ... plus {len(review)-args.show} candidates in CSV/JSON artifacts")
    print(f"CSV and JSON saved under {args.output.resolve()}")
    if summary["duplicate_guids"] or summary["missing_sprite_meta"]:
        raise SystemExit("Audit incomplete: duplicate GUID or missing sprite .meta. Inspect report.")


if __name__ == "__main__":
    main()
