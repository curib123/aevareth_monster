#!/usr/bin/env python3
"""Audit, apply and retire the explicitly inventoried Aevareth decorative UI.

No Unity scenes are reauthored. Only exact external Sprite reference pairs are
rewritten. The default command is read-only; --apply changes references and
--retire also removes only the allowlisted PNG/.meta pairs after a fresh audit.
This static migration does not establish Unity import or visual acceptance.
"""
from __future__ import annotations

import argparse
import base64
from collections import Counter, defaultdict
from dataclasses import dataclass
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import sys
import tempfile
from ui_paths import relocated_asset_path


ROOT = Path(__file__).resolve().parents[2]
MAP_PATH = "tools/ui-art/legacy_ui_map.json"
OLD_ROOT = "Assets/_Aevareth_Monster_Realm/Art/UI/"
NEW_ROOT = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/"
# Audited repository cleanup, 2026-10-23. Keep the original snapshot inventory
# immutable while acknowledging only these deliberately removed stock/empty paths.
# This does not extend --retire's PNG/metadata deletion allowlist.
OBSOLETE_PROJECT_FILES = frozenset({
    "Assets/Settings/Lit2DSceneTemplate.scenetemplate",
    "Assets/Settings/Lit2DSceneTemplate.scenetemplate.meta",
    "Assets/Settings/Scenes/URP2DSceneTemplate.unity",
    "Assets/Settings/Scenes/URP2DSceneTemplate.unity.meta",
    "Assets/Settings/Scenes.meta",
    OLD_ROOT + "Fantasy.meta", OLD_ROOT + "Skills.meta",
})
SCAN_ROOTS = ("Assets", "ProjectSettings", "Packages")
SERIALIZED_SUFFIXES = {
    ".unity", ".prefab", ".asset", ".mat", ".anim", ".controller",
    ".overridecontroller", ".playable", ".spriteatlas", ".spriteatlasv2",
    ".scenetemplate", ".inputactions", ".rendertexture", ".terrainlayer",
    ".mask", ".physicmaterial", ".physicsmaterial2d", ".lighting", ".preset",
    ".meta",
}
CODE_SUFFIXES = {".cs", ".shader", ".hlsl", ".cginc", ".compute", ".uxml", ".uss"}
TEXT_SUFFIXES = SERIALIZED_SUFFIXES | CODE_SUFFIXES | {
    ".json", ".asmdef", ".asmref", ".xml", ".yaml", ".yml", ".txt", ".config",
}
GUID = re.compile(r"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])")
META_GUID = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)
REFERENCE = re.compile(r"\{[^{}]*\}")
FILE_ID = re.compile(r"\bfileID\s*:\s*(-?\d+)")
REF_GUID = re.compile(r"\bguid\s*:\s*([0-9a-fA-F]{32})")
REF_TYPE = re.compile(r"\btype\s*:\s*(\d+)")


@dataclass(frozen=True)
class Replacement:
    old_path: str
    old_guid: str
    old_file_id: int
    new_path: str
    new_guid: str
    new_file_id: int
    new_id: str


def git_blob_sha(data: bytes) -> str:
    return hashlib.sha1(b"blob " + str(len(data)).encode("ascii") + b"\0" + data).hexdigest()


def safe_path(root: Path, relative: str) -> Path:
    parsed = PurePosixPath(relative)
    if parsed.is_absolute() or ".." in parsed.parts or "\\" in relative:
        raise ValueError("Unsafe project path: " + relative)
    path = root / relative
    if not path.resolve().is_relative_to(root.resolve()):
        raise ValueError("Path leaves project root: " + relative)
    return path


def read_text(path: Path) -> str:
    # Preserve CRLF and BOM byte-for-byte except for the intended references.
    return path.read_bytes().decode("utf-8-sig")


def write_text_preserving_encoding(path: Path, text: str) -> None:
    original = path.read_bytes()
    prefix = b"\xef\xbb\xbf" if original.startswith(b"\xef\xbb\xbf") else b""
    path.write_bytes(prefix + text.encode("utf-8"))


def load_plan(root: Path, map_path: str = MAP_PATH):
    plan = json.loads(safe_path(root, map_path).read_text())
    if plan.get("schemaVersion") != 1:
        raise ValueError("Unsupported migration map schema")
    if plan.get("baselineTreeTruncated") is not False:
        raise ValueError("The baseline tree inventory must explicitly be complete")
    snapshot = plan["requiredSnapshotFiles"]
    fingerprint = hashlib.sha256(json.dumps(snapshot, sort_keys=True, separators=(",", ":")).encode()).hexdigest()
    if not snapshot or fingerprint != plan["snapshotFingerprint"]:
        raise ValueError("Snapshot inventory fingerprint is missing or inconsistent")
    snapshot_paths = [entry["path"] for entry in snapshot]
    if len(snapshot_paths) != len(set(snapshot_paths)):
        raise ValueError("Duplicate paths in snapshot inventory")
    for relative in snapshot_paths:
        safe_path(root, relative)
        if not relative.startswith(tuple(name + "/" for name in SCAN_ROOTS)):
            raise ValueError("Snapshot path outside project scan roots: " + relative)
    protected = {item["path"] for item in plan["protectedAssets"]}
    forbidden_roots = tuple(plan["protectedPrefixes"])
    replacements = {}
    retired = set()
    old_guids = set()
    paths = set()
    for asset in plan["retireAssets"]:
        path, guid = asset["oldPath"], asset["oldGuid"]
        safe_path(root, path)
        if not path.startswith(OLD_ROOT) or not path.endswith(".png"):
            raise ValueError("Retirement outside decorative UI PNG scope: " + path)
        if path in protected or path.startswith(forbidden_roots):
            raise ValueError("Protected asset in retirement map: " + path)
        if path in paths or guid in old_guids:
            raise ValueError("Duplicate retirement path/GUID: " + path)
        if not re.fullmatch(r"[0-9a-f]{32}", guid):
            raise ValueError("Invalid legacy GUID: " + path)
        paths.add(path)
        old_guids.add(guid)
        retired.update((path, path + ".meta"))
        for item in asset["spriteReplacements"]:
            target = relocated_asset_path(item["newPath"])
            safe_path(root, target)
            if not target.startswith(NEW_ROOT) or not target.endswith(".png"):
                raise ValueError("Replacement outside generated UI PNG scope: " + target)
            if not re.fullmatch(r"[0-9a-f]{32}", item["newGuid"]):
                raise ValueError("Invalid replacement GUID: " + target)
            key = (guid, int(item["oldFileId"]))
            if key in replacements:
                raise ValueError("Duplicate legacy Sprite identity: " + str(key))
            replacements[key] = Replacement(
                path, guid, key[1], target, item["newGuid"],
                int(item["newFileId"]), item["newId"],
            )
        if not asset["spriteReplacements"]:
            raise ValueError("No replacement Sprite identities for " + path)
    expected_deletions = set(plan["deletionAllowlist"])
    if retired != expected_deletions:
        raise ValueError("Deletion allowlist must contain exactly mapped PNG/.meta pairs")
    if old_guids & {r.new_guid for r in replacements.values()}:
        raise ValueError("Generated assets must not reuse legacy asset GUIDs")
    return plan, replacements, retired


def load_manifest_assets(root: Path, manifest_paths: list[str]):
    assets = {}
    for relative in manifest_paths:
        path = safe_path(root, relative)
        if not path.exists():
            continue
        data = json.loads(path.read_text())
        entries = data if isinstance(data, list) else data.get("assets", [])
        for entry in entries:
            identifier = entry["id"]
            previous = assets.get(identifier)
            if previous is not None and any(
                previous.get(k) != entry.get(k)
                for k in ("path", "guid", "spriteFileId", "sha256")
            ):
                raise ValueError("Conflicting manifest entries for " + identifier)
            assets[identifier] = entry
    return assets


def rewrite_references(text: str, replacements: dict, legacy_guids: set[str], *,
                       own_guid: str | None = None, mutable: bool = True):
    """Return rewritten text, recognized changes and unknown old GUID occurrences."""
    changes = []
    recognized_spans = []
    unknown = []

    def replace(match):
        block = match.group(0)
        guid_match, id_match = REF_GUID.search(block), FILE_ID.search(block)
        if guid_match is None or guid_match.group(1).lower() not in legacy_guids:
            return block
        old_guid = guid_match.group(1).lower()
        line = text.count("\n", 0, match.start()) + 1
        recognized_spans.append((match.start(), match.end()))
        if id_match is None:
            unknown.append({"line": line, "guid": old_guid, "reason": "Reference has no fileID"})
            return block
        key = (old_guid, int(id_match.group(1)))
        target = replacements.get(key)
        type_match = REF_TYPE.search(block)
        if target is None or not mutable or (type_match and type_match.group(1) != "3"):
            unknown.append({"line": line, "guid": old_guid, "fileId": key[1],
                            "reason": "Unmapped identity, non-asset type, or non-serialized source"})
            return block
        if len(REF_GUID.findall(block)) != 1 or len(FILE_ID.findall(block)) != 1:
            unknown.append({"line": line, "guid": old_guid, "reason": "Ambiguous reference block"})
            return block
        changes.append({"line": line, "oldGuid": old_guid, "oldFileId": key[1],
                        "newGuid": target.new_guid, "newFileId": target.new_file_id,
                        "newId": target.new_id})
        block = REF_GUID.sub(lambda m: m.group(0).replace(m.group(1), target.new_guid), block)
        block = FILE_ID.sub(lambda m: m.group(0).replace(m.group(1), str(target.new_file_id)), block)
        return block

    rewritten = REFERENCE.sub(replace, text)
    own_match = META_GUID.search(text) if own_guid else None
    for match in GUID.finditer(text):
        value = match.group(0).lower()
        if value not in legacy_guids:
            continue
        if own_match and value == own_guid and own_match.start() <= match.start() < own_match.end():
            continue
        if any(start <= match.start() < end for start, end in recognized_spans):
            continue
        unknown.append({"line": text.count("\n", 0, match.start()) + 1, "guid": value,
                        "reason": "Legacy GUID outside a recognized Sprite reference"})
    return rewritten, changes, unknown


def audit(root: Path, plan: dict, replacements: dict, retired: set[str]):
    errors = []
    manifests = load_manifest_assets(root, plan["manifests"])
    missing = []
    expected = {item["path"] for item in plan["requiredSnapshotFiles"]}
    for relative in sorted(expected):
        path = safe_path(root, relative)
        if not path.is_file() and relative not in retired and relative not in OBSOLETE_PROJECT_FILES:
            missing.append(relative)
    if missing:
        errors.append("Partial project snapshot: required source/serialized/metadata files are missing")

    # Validate the bytes and Sprite import identity before introducing a reference.
    targets = {r.new_path: r for r in replacements.values()}
    for target in sorted(targets.values(), key=lambda r: r.new_path):
        entry = manifests.get(target.new_id)
        if entry is None or (entry["path"], entry["guid"], entry["spriteFileId"]) != (
            target.new_path, target.new_guid, target.new_file_id
        ):
            errors.append("Missing/mismatched generated manifest entry: " + target.new_id)
            continue
        path = safe_path(root, target.new_path)
        meta = safe_path(root, target.new_path + ".meta")
        if not path.is_file() or not meta.is_file():
            errors.append("Missing generated Sprite or metadata: " + target.new_path)
            continue
        image_bytes = path.read_bytes()
        if hashlib.sha256(image_bytes).hexdigest() != entry["sha256"]:
            errors.append("Generated Sprite hash differs from manifest: " + target.new_path)
        if not image_bytes.startswith(b"\x89PNG\r\n\x1a\n") or image_bytes[12:16] != b"IHDR":
            errors.append("Replacement bytes are not a PNG: " + target.new_path)
        elif entry.get("dimensions") and (
            int.from_bytes(image_bytes[16:20], "big"), int.from_bytes(image_bytes[20:24], "big")
        ) != (entry["dimensions"]["width"], entry["dimensions"]["height"]):
            errors.append("Replacement PNG dimensions differ from manifest: " + target.new_path)
        metadata = read_text(meta)
        guid_match = META_GUID.search(metadata)
        if guid_match is None or guid_match.group(1) != target.new_guid:
            errors.append("Generated metadata GUID mismatch: " + target.new_path)
        if not re.search(r"^\s*spriteMode: 1\s*$", metadata, re.M):
            errors.append("Replacement is not imported as a Single Sprite: " + target.new_path)
        if not re.search(r"^\s*textureType: 8\s*$", metadata, re.M):
            errors.append("Replacement importer is not Sprite type: " + target.new_path)
        if target.new_file_id != 21300000:
            errors.append("Unsupported replacement Single Sprite fileID: " + target.new_path)

    # Protected embedded art metadata must stay byte-identical. Binaries may be
    # omitted from a source-only checkout; when present their original bytes are checked.
    protected_status = []
    for item in plan["protectedAssets"]:
        record = {"path": item["path"], "guid": item["guid"], "binaryPresent": False}
        for suffix, hash_key in (("", "gitBlobSha"), (".meta", "metaGitBlobSha")):
            path = safe_path(root, item["path"] + suffix)
            if path.is_file():
                if not suffix:
                    record["binaryPresent"] = True
                if git_blob_sha(path.read_bytes()) != item[hash_key]:
                    errors.append("Protected original bytes changed: " + item["path"] + suffix)
            elif suffix:
                errors.append("Protected metadata missing: " + item["path"] + suffix)
        protected_status.append(record)

    old_guid_by_path = {item["oldPath"]: item["oldGuid"] for item in plan["retireAssets"]}
    legacy_guids = set(old_guid_by_path.values())
    for item in plan["retireAssets"]:
        meta = safe_path(root, item["oldPath"] + ".meta")
        if meta.is_file() and git_blob_sha(meta.read_bytes()) != item["oldMetaGitBlobSha"]:
            errors.append("Legacy metadata no longer matches inventoried identity: " + item["oldPath"])
        if safe_path(root, item["oldPath"]).is_file() and not meta.is_file():
            errors.append("Legacy PNG exists without inventoried metadata: " + item["oldPath"])
        original = safe_path(root, item["oldPath"])
        if original.is_file() and git_blob_sha(original.read_bytes()) != item["oldGitBlobSha"]:
            errors.append("Legacy PNG bytes changed after inventory; refusing retirement: " + item["oldPath"])

    changes_by_file = {}
    replacements_by_file = {}
    unknown = []
    source_paths = []
    historical_mentions = []
    history_files = {item["path"]: item["gitBlobSha"] for item in plan.get("historicalPathMentionFiles", [])}
    # A new rune_foo.png must not be mistaken for an old foo.png path.
    retired_path_pattern = re.compile(r"(?<![A-Za-z0-9_])(?:" + "|".join(
        re.escape(token) for token in sorted(plan["retiredSourceTokens"], key=lambda value: (-len(value), value))
    ) + r")(?![A-Za-z0-9_])")
    guids_by_meta = defaultdict(list)
    suffixes = Counter()
    for directory in SCAN_ROOTS:
        for path in sorted((root / directory).rglob("*")):
            if not path.is_file() or path.suffix.lower() not in TEXT_SUFFIXES:
                continue
            relative = path.relative_to(root).as_posix()
            safe_path(root, relative)
            try:
                content = read_text(path)
            except UnicodeDecodeError:
                errors.append("Reference-bearing file is not UTF-8 text: " + relative)
                continue
            suffixes[path.suffix.lower()] += 1
            own_guid = None
            if path.suffix == ".meta":
                match = META_GUID.search(content)
                if match:
                    guids_by_meta[match.group(1)].append(relative)
                own_guid = old_guid_by_path.get(relative[:-5])
            rewritten, changes, unresolved = rewrite_references(
                content, replacements, legacy_guids, own_guid=own_guid,
                mutable=path.suffix.lower() in SERIALIZED_SUFFIXES,
            )
            if changes:
                changes_by_file[relative] = changes
                replacements_by_file[relative] = rewritten
            for item in unresolved:
                unknown.append({"path": relative, **item})
            if relative not in retired:
                for number, line in enumerate(content.splitlines(), 1):
                    matched = sorted(set(retired_path_pattern.findall(line)))
                    if matched:
                        entry = {"path": relative, "line": number, "tokens": matched,
                                 "source": line.strip()}
                        if relative in history_files and git_blob_sha(path.read_bytes()) == history_files[relative]:
                            historical_mentions.append(entry)
                        else:
                            source_paths.append(entry)

    duplicates = {guid: paths for guid, paths in sorted(guids_by_meta.items()) if len(paths) > 1}
    if duplicates:
        errors.append("Duplicate GUIDs in project metadata")
    if unknown:
        errors.append("Unmapped legacy references must be classified before applying or retiring")
    if source_paths:
        errors.append("Source still loads or regenerates retired UI paths")
    remaining_count = sum(len(changes) for changes in changes_by_file.values())
    present_retirement_files = sorted(p for p in retired if safe_path(root, p).is_file())
    result = {
        "schemaVersion": 1,
        "status": ("blocked" if errors else "ready-to-apply" if remaining_count else
                   "ready-to-retire" if present_retirement_files else "retired"),
        "baselineTreeSha": plan["baselineTreeSha"],
        "unityImportStatus": "Pending Unity Editor import, compilation, scene/prefab and visual validation",
        "requiredSnapshotFileCount": len(expected),
        "missingSnapshotFiles": missing,
        "scannedFileCounts": dict(sorted(suffixes.items())),
        "mappedLegacyPngs": len(plan["retireAssets"]),
        "mappedSpriteIdentities": len(replacements),
        "generatedReplacementPngs": len(targets),
        "mappedReferencesRemaining": remaining_count,
        "changesByFile": changes_by_file,
        "unknownLegacyReferences": unknown,
        "retiredPathSourceReferences": source_paths,
        "historicalPathMentions": historical_mentions,
        "duplicateGuids": duplicates,
        "protectedEmbeddedAssets": protected_status,
        "deletionAllowlist": sorted(retired),
        "presentRetirementFiles": present_retirement_files,
        "errors": errors,
    }
    return result, replacements_by_file


def self_test() -> None:
    old, new = "a" * 32, "b" * 32
    replacement = Replacement(OLD_ROOT + "Skills/grass-test.png", old, -345,
                              NEW_ROOT + "Icons/Skills/rune_grass-test.png", new, 21300000,
                              "rune_grass-test")
    table = {(old, -345): replacement}
    original = "---\r\n  _id: grass-test\r\n  _sprite: {fileID: -345, guid: " + old + ", type: 3}\r\n"
    rewritten, changes, unknown = rewrite_references(original, table, {old})
    assert len(changes) == 1 and not unknown and "_id: grass-test\r\n" in rewritten
    assert "fileID: 21300000, guid: " + new in rewritten
    assert rewrite_references(rewritten, table, {old}) == (rewritten, [], [])
    for bad in ("{fileID: 2800000, guid: " + old + ", type: 3}",
                "guid: " + old, "{fileID: -345, guid: " + old + ", type: 2}"):
        assert rewrite_references(bad, table, {old})[2]
    assert rewrite_references("guid: " + old + "\n", table, {old}, own_guid=old)[2] == []
    assert rewrite_references(original, table, {old}, mutable=False)[2]
    with tempfile.TemporaryDirectory() as directory:
        path = Path(directory) / "test.asset"
        path.write_bytes(b"\xef\xbb\xbf" + original.encode())
        write_text_preserving_encoding(path, rewritten)
        assert path.read_bytes() == b"\xef\xbb\xbf" + rewritten.encode()
        try:
            safe_path(Path(directory), "../escape")
        except ValueError:
            pass
        else:
            raise AssertionError("Traversal accepted")
        root = Path(directory)
        new_path = root / replacement.new_path
        new_path.parent.mkdir(parents=True)
        png = base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=")
        new_path.write_bytes(png)
        new_path.with_name(new_path.name + ".meta").write_text(
            "fileFormatVersion: 2\nguid: " + new + "\nTextureImporter:\n  spriteMode: 1\n  textureType: 8\n")
        old_path = root / replacement.old_path
        old_path.parent.mkdir(parents=True)
        old_path.write_bytes(png)
        old_metadata = "guid: " + old + "\nTextureImporter:\n  spriteMode: 1\n  textureType: 8\n"
        # The inventoried hash below is over these exact LF bytes on every OS.
        old_path.with_name(old_path.name + ".meta").write_bytes(old_metadata.encode())
        scene = root / "Assets/Scene.unity"
        scene.write_text(original)
        source = root / "Assets/Builder.cs"
        source.write_text("class Builder {}\n")
        manifest_path = root / "manifest.json"
        manifest_path.write_text(json.dumps({"assets": [{
            "id": replacement.new_id, "path": replacement.new_path, "guid": new,
            "spriteFileId": 21300000, "sha256": hashlib.sha256(png).hexdigest(),
        }]}))
        plan = {"baselineTreeSha": "test", "manifests": ["manifest.json"],
                "requiredSnapshotFiles": [{"path": "Assets/Scene.unity"}, {"path": "Assets/Builder.cs"}],
                "protectedAssets": [], "retiredSourceTokens": ["/Art/UI/Skills", "grass-test.png"],
                "retireAssets": [{"oldPath": replacement.old_path, "oldGuid": old,
                                  "oldGitBlobSha": git_blob_sha(png),
                                  "oldMetaGitBlobSha": git_blob_sha(old_metadata.encode())}]}
        retired = {replacement.old_path, replacement.old_path + ".meta"}
        result, updates = audit(root, plan, table, retired)
        assert not result["errors"] and result["mappedReferencesRemaining"] == 1
        # The later project cleanup deliberately removed these exact obsolete
        # template files and empty-folder metadata, not arbitrary snapshot input.
        cleaned_paths = (
            "Assets/Settings/Lit2DSceneTemplate.scenetemplate",
            "Assets/Settings/Lit2DSceneTemplate.scenetemplate.meta",
            "Assets/Settings/Scenes/URP2DSceneTemplate.unity",
            "Assets/Settings/Scenes/URP2DSceneTemplate.unity.meta",
            "Assets/Settings/Scenes.meta",
            OLD_ROOT + "Fantasy.meta", OLD_ROOT + "Skills.meta",
        )
        plan["requiredSnapshotFiles"].extend({"path": path} for path in cleaned_paths)
        assert not audit(root, plan, table, retired)[0]["missingSnapshotFiles"]
        plan["requiredSnapshotFiles"].append({"path": "Assets/Settings/Keep.scenetemplate"})
        assert audit(root, plan, table, retired)[0]["missingSnapshotFiles"] == ["Assets/Settings/Keep.scenetemplate"]
        plan["requiredSnapshotFiles"].pop()
        source.unlink()
        assert audit(root, plan, table, retired)[0]["missingSnapshotFiles"] == ["Assets/Builder.cs"]
        source.write_text('class Builder { string old = "/Art/UI/Skills"; }')
        assert audit(root, plan, table, retired)[0]["retiredPathSourceReferences"]
        source.write_text('class Builder { string current = "' + replacement.new_path + '"; }\n')
        assert not audit(root, plan, table, retired)[0]["retiredPathSourceReferences"]
        scene.write_text(updates["Assets/Scene.unity"])
        assert audit(root, plan, table, retired)[0]["mappedReferencesRemaining"] == 0
        old_path.write_bytes(b"modified user content")
        assert any("Legacy PNG bytes changed" in e for e in audit(root, plan, table, retired)[0]["errors"])
    print("Passed: exact pair rewrite, unknown IDs/types, source refusal, identity preservation, "
          "idempotence, CRLF/BOM preservation, path containment, partial-snapshot refusal, "
          "builder-path refusal, and modified-legacy-byte protection.")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=ROOT)
    parser.add_argument("--map", default=MAP_PATH)
    parser.add_argument("--apply", action="store_true", help="Rewrite inventoried Sprite references")
    parser.add_argument("--retire", action="store_true", help="Delete only allowlisted old PNG/.meta pairs after remapping")
    parser.add_argument("--report", type=Path, help="Optional JSON audit report path")
    parser.add_argument("--summary", action="store_true", help="Print counts and blockers instead of the full audit")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return 0
    root = args.root.resolve()
    try:
        plan, replacements, retired = load_plan(root, args.map)
        result, updates = audit(root, plan, replacements, retired)
        applied_files = []
        deleted_files = []
        if args.apply and not result["errors"]:
            # All input files and replacements were verified before the first write.
            for relative, rewritten in sorted(updates.items()):
                write_text_preserving_encoding(safe_path(root, relative), rewritten)
                applied_files.append(relative)
            result, updates = audit(root, plan, replacements, retired)
        if args.retire and not result["errors"]:
            if result["mappedReferencesRemaining"]:
                result["errors"].append("Cannot retire assets while mapped references remain; use --apply first")
                result["status"] = "blocked"
            else:
                # Re-read the full project before deletion, including current builder code.
                result, updates = audit(root, plan, replacements, retired)
                if not result["errors"] and not result["mappedReferencesRemaining"]:
                    for relative in sorted(retired):
                        path = safe_path(root, relative)
                        if path.is_file():
                            path.unlink()
                            deleted_files.append(relative)
                    result, updates = audit(root, plan, replacements, retired)
        result["appliedFiles"] = applied_files
        result["deletedFiles"] = deleted_files
        if args.report:
            args.report.parent.mkdir(parents=True, exist_ok=True)
            args.report.write_text(json.dumps(result, indent=2) + "\n")
        output = result
        if args.summary:
            output = {key: result[key] for key in ("status", "unityImportStatus", "requiredSnapshotFileCount",
                      "mappedLegacyPngs", "mappedSpriteIdentities", "generatedReplacementPngs",
                      "mappedReferencesRemaining", "errors")}
            output.update({"missingSnapshotFiles": len(result["missingSnapshotFiles"]),
                           "unknownLegacyReferences": len(result["unknownLegacyReferences"]),
                           "retiredPathSourceReferences": len(result["retiredPathSourceReferences"]),
                           "presentRetirementFiles": len(result["presentRetirementFiles"]),
                           "appliedFiles": len(applied_files), "deletedFiles": len(deleted_files)})
        print(json.dumps(output, indent=2))
        return 1 if result["errors"] else 0
    except (OSError, ValueError, KeyError) as error:
        print("Migration refused: " + str(error), file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
