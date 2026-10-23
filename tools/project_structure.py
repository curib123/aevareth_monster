#!/usr/bin/env python3
"""Read-only checks for Aevareth's existing Unity layout; no Unity or packages required."""
from __future__ import annotations

import argparse
from collections import defaultdict
import json
from pathlib import Path
import re


ROOT = Path(__file__).resolve().parents[1]
GAME = "Assets/_Aevareth_Monster_Realm"
SCENES = ("Bootstrap", "Onboarding", "Character Creation", "Starter Selection", "Home", "World Map", "Battle")
ASSEMBLIES = {
    "Aevareth.Runtime": "Runtime/Aevareth.Runtime.asmdef",
    "Aevareth.Editor": "Editor/Aevareth.Editor.asmdef",
    "Aevareth.EditModeTests": "Tests/EditMode/Aevareth.EditModeTests.asmdef",
    "Aevareth.PlayModeTests": "Tests/PlayMode/Aevareth.PlayModeTests.asmdef",
}
GUID = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.MULTILINE)


def audit(root: Path) -> dict:
    errors = []
    if (root / "Assets/_Aevareth").exists() or (root / "Assets/_Aevareth.meta").exists():
        errors.append("Retired project root is present: Assets/_Aevareth; use the canonical game root")
    if (root / f"{GAME}/Content").exists():
        errors.append("Retired Content folder is present; use Art, Audio, Prefabs and Resources")

    def read(relative):
        try:
            return (root / relative).read_text(encoding="utf-8-sig")
        except (OSError, UnicodeError) as exception:
            errors.append(f"Cannot read: {relative}: {exception}")
            return ""

    def read_json(relative):
        text = read(relative)
        try:
            value = json.loads(text)
            if not isinstance(value, dict):
                raise ValueError("expected a JSON object")
            return value
        except ValueError as exception:
            errors.append(f"Cannot read JSON: {relative}: {exception}")
            return {}

    directories = (
        "Assets/Settings", f"{GAME}/Art/UI/Generated", f"{GAME}/Audio/UI",
        f"{GAME}/Prefabs/UI/Components", f"{GAME}/Resources/Aevareth/UI", "Packages", "ProjectSettings",
        *(f"{GAME}/{name}" for name in (
            "Animations", "Art/Monsters", "Audio", "Data", "Docs", "Editor", "Prefabs",
            "Resources", "Runtime/Core", "Runtime/Adventure", "Runtime/UI", "Scenes",
            "Tests/EditMode", "Tests/PlayMode")),
    )
    for relative in directories:
        if not (root / relative).is_dir():
            errors.append("Missing directory: " + relative)

    version = read("ProjectSettings/ProjectVersion.txt")
    if not re.search(r"^m_EditorVersion: \S+", version, re.MULTILINE):
        errors.append("Unity editor version is missing")
    manifest = read_json("Packages/manifest.json")
    read_json("Packages/packages-lock.json")
    dependencies = manifest.get("dependencies", {})
    if not isinstance(dependencies, dict):
        errors.append("Package dependencies must be a JSON object")
    else:
        for name, source in dependencies.items():
            if isinstance(source, str) and source.startswith("file:"):
                path = Path(source[5:])
                if not path.is_absolute():
                    path = root / "Packages" / path
                if not path.exists():
                    errors.append(f"Missing local package: {name}: {source}")

    metadata = {}
    identities = defaultdict(list)
    assets = sorted((root / "Assets").rglob("*"))
    for path in assets:
        relative = path.relative_to(root).as_posix()
        if path.suffix == ".meta":
            if not path.with_suffix("").exists():
                errors.append("Orphan metadata: " + relative)
            matches = GUID.findall(read(relative))
            if len(matches) != 1:
                errors.append("Invalid metadata GUID: " + relative)
            else:
                metadata[relative[:-5]] = matches[0]
                identities[matches[0]].append(relative)
        elif not any(part.startswith(".") for part in path.relative_to(root / "Assets").parts):
            if not Path(str(path) + ".meta").is_file():
                errors.append("Missing metadata: " + relative)
    for guid, paths in sorted(identities.items()):
        if len(paths) > 1:
            errors.append(f"Duplicate GUID {guid}: {', '.join(paths)}")

    expected_assemblies = {f"{GAME}/{path}" for path in ASSEMBLIES.values()}
    discovered_assemblies = []
    for path in assets:
        relative = path.relative_to(root).as_posix()
        if not relative.startswith((GAME + "/", "Assets/_Aevareth/")):
            continue
        if path.suffix == ".asmdef":
            discovered_assemblies.append(relative)
            if relative not in expected_assemblies:
                errors.append("Unexpected assembly definition: " + relative)
        elif path.suffix == ".asmref":
            errors.append("Unexpected assembly reference: " + relative)

    for name, relative in ASSEMBLIES.items():
        definition = read_json(f"{GAME}/{relative}")
        if definition.get("name") != name:
            errors.append("Assembly name mismatch: " + relative)
        references = definition.get("references", [])
        if not isinstance(references, list) or not all(isinstance(item, str) for item in references):
            errors.append("Invalid assembly references: " + relative)
            references = []
        # Unity accepts assembly references by either name or GUID.
        references = [
            next((assembly for assembly, path in ASSEMBLIES.items()
                  if metadata.get(f"{GAME}/{path}") == reference[5:]), reference)
            if reference.startswith("GUID:") else reference for reference in references
        ]
        if name == "Aevareth.Runtime" and any(
            reference in ("Aevareth.Editor", "Aevareth.EditModeTests", "Aevareth.PlayModeTests")
            or reference.startswith("UnityEditor") for reference in references
        ):
            errors.append("Runtime assembly references editor/test code")
        if name == "Aevareth.PlayModeTests" and any(
            reference in ("Aevareth.Editor", "Aevareth.EditModeTests")
            or reference.startswith("UnityEditor") for reference in references
        ):
            errors.append("PlayMode assembly references editor code")
        if name in ("Aevareth.Editor", "Aevareth.EditModeTests") and definition.get("includePlatforms") != ["Editor"]:
            errors.append("Editor assembly must be Editor-only: " + name)
        if name.endswith("Tests"):
            optional = definition.get("optionalUnityReferences")
            if not isinstance(optional, list) or "TestAssemblies" not in optional:
                errors.append("Test assembly is missing TestAssemblies: " + name)
            if definition.get("autoReferenced") is not False:
                errors.append("Test assembly must not be auto-referenced: " + name)

    code_roots = tuple(f"{GAME}/{path}/" for path in ("Runtime", "Editor", "Tests/EditMode", "Tests/PlayMode"))
    for path in assets:
        relative = path.relative_to(root).as_posix()
        if path.suffix == ".cs" and relative.startswith((GAME + "/", "Assets/_Aevareth/")):
            if not relative.startswith(code_roots):
                errors.append("Script outside code roots: " + relative)

    settings = read("ProjectSettings/EditorBuildSettings.asset")
    entries = re.findall(r"- enabled: ([01])\s+path: ([^\r\n]+)\s+guid: ([0-9a-f]{32})", settings)
    enabled = [(path.strip(), guid) for active, path, guid in entries if active == "1"]
    expected = [f"{GAME}/Scenes/{name}/{name}.unity" for name in SCENES]
    if [path for path, _ in enabled] != expected:
        errors.append("Enabled scene order must remain Bootstrap, Onboarding, Character Creation, Starter Selection, Home, World Map, Battle")
    for path, guid in enabled:
        if not (root / path).is_file():
            errors.append("Missing build scene: " + path)
        if metadata.get(path) != guid:
            errors.append("Build scene GUID mismatch: " + path)

    return {
        "errors": errors,
        "metadataFiles": sum(path.suffix == ".meta" for path in assets),
        "assemblies": len(discovered_assemblies),
        "enabledScenes": len(enabled),
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=ROOT, help="Unity project root; defaults to this repository")
    parser.add_argument("--json", action="store_true", help="Print a JSON result to stdout")
    arguments = parser.parse_args()
    result = audit(arguments.root.resolve())
    if arguments.json:
        print(json.dumps(result, indent=2))
    else:
        for error in result["errors"]:
            print("ERROR: " + error)
        print(f"Project structure {'FAILED' if result['errors'] else 'PASS'}: "
              f"{result['metadataFiles']} metadata files, {result['assemblies']} assemblies, "
              f"{result['enabledScenes']} enabled scenes, {len(result['errors'])} errors.")
        print("Read-only static checks; Unity compilation, gameplay and device behavior are not tested.")
    return 1 if result["errors"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
