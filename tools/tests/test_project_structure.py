"""Exercise the read-only structure command against disposable Unity fixtures."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


REPOSITORY = Path(__file__).resolve().parents[2]
COMMAND = REPOSITORY / "tools/project_structure.py"
GAME = "Assets/_Aevareth_Monster_Realm"
SCENES = ("Bootstrap", "Onboarding", "Character Creation", "Starter Selection", "Home", "World Map", "Battle")


class ProjectStructureTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        for relative in (
            "Assets/Settings", f"{GAME}/Art/UI/Generated", f"{GAME}/Audio/UI",
            f"{GAME}/Prefabs/UI/Components", f"{GAME}/Resources/Aevareth/UI", "Packages", "ProjectSettings",
            *(f"{GAME}/{folder}" for folder in (
                "Animations", "Art/Monsters", "Audio", "Data", "Docs", "Editor", "Prefabs",
                "Resources", "Runtime/Core", "Runtime/Adventure", "Runtime/UI", "Scenes",
                "Tests/EditMode", "Tests/PlayMode")),
        ):
            (self.root / relative).mkdir(parents=True, exist_ok=True)
        self.write("ProjectSettings/ProjectVersion.txt", "m_EditorVersion: 6000.5.6f1\n")
        self.write("Packages/manifest.json", '{"dependencies": {}}\n')
        self.write("Packages/packages-lock.json", '{"dependencies": {}}\n')
        for relative in (
            "Runtime/Aevareth.Runtime.asmdef", "Editor/Aevareth.Editor.asmdef",
            "Tests/EditMode/Aevareth.EditModeTests.asmdef", "Tests/PlayMode/Aevareth.PlayModeTests.asmdef",
        ):
            self.write(f"{GAME}/{relative}", (REPOSITORY / GAME / relative).read_text())
        entries = []
        for index, name in enumerate(SCENES, 1):
            path = f"{GAME}/Scenes/{name}/{name}.unity"
            self.write(path, "%YAML 1.1\n")
            entries.append(f"  - enabled: 1\n    path: {path}\n    guid: {index:032x}\n")
        self.write("ProjectSettings/EditorBuildSettings.asset", "EditorBuildSettings:\n  m_Scenes:\n" + "".join(entries))
        self.write(f"{GAME}/Runtime/Core/Example.cs", "namespace Aevareth.Core { class Example {} }\n")
        for path in list((self.root / "Assets").rglob("*")):
            relative = path.relative_to(self.root).as_posix()
            guid = hashlib.md5(relative.encode()).hexdigest()
            if path.suffix == ".unity":
                guid = f"{SCENES.index(path.stem) + 1:032x}"
            self.write(relative + ".meta", f"fileFormatVersion: 2\nguid: {guid}\n")

    def write(self, relative, content):
        target = self.root / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(content, encoding="utf-8")

    def run_audit(self):
        return subprocess.run(
            [sys.executable, str(COMMAND), "--root", str(self.root), "--json"],
            capture_output=True, text=True, cwd=self.temporary.name,
        )

    def assert_rejected(self, message):
        result = self.run_audit()
        self.assertEqual(result.returncode, 1, result.stderr + result.stdout)
        self.assertIn(message, "\n".join(json.loads(result.stdout)["errors"]))
        self.assertNotIn("Traceback", result.stderr)

    def test_valid_project_succeeds_from_another_directory_without_writing_files(self):
        before = {p.relative_to(self.root): p.read_bytes() for p in self.root.rglob("*") if p.is_file()}
        result = self.run_audit()
        self.assertEqual(result.returncode, 0, result.stderr + result.stdout)
        self.assertEqual(json.loads(result.stdout)["enabledScenes"], 7)
        after = {p.relative_to(self.root): p.read_bytes() for p in self.root.rglob("*") if p.is_file()}
        self.assertEqual(before, after)

    def test_missing_monster_folder_metadata_is_rejected(self):
        (self.root / f"{GAME}/Art/Monsters.meta").unlink()
        self.assert_rejected("Missing metadata: " + GAME + "/Art/Monsters")

    def test_retired_parallel_project_root_is_rejected(self):
        (self.root / "Assets/_Aevareth").mkdir()
        self.assert_rejected("Retired project root is present")

    def test_duplicate_guids_across_content_roots_are_rejected(self):
        guid = (self.root / f"{GAME}/Art/Monsters.meta").read_text()
        self.write("Assets/_Aevareth_Monster_Realm/Art/UI/Generated.meta", guid)
        self.assert_rejected("Duplicate GUID")

    def test_orphan_metadata_is_rejected(self):
        self.write(f"{GAME}/Art/Absent.png.meta", "guid: " + "f" * 32 + "\n")
        self.assert_rejected("Orphan metadata")

    def test_invalid_metadata_is_rejected(self):
        self.write(f"{GAME}/Art/Monsters.meta", "fileFormatVersion: 2\n")
        self.assert_rejected("Invalid metadata GUID")

    def test_runtime_assembly_cannot_reference_editor(self):
        path = f"{GAME}/Runtime/Aevareth.Runtime.asmdef"
        data = json.loads((self.root / path).read_text())
        data["references"].append("Aevareth.Editor")
        self.write(path, json.dumps(data))
        self.assert_rejected("Runtime assembly references editor/test code")

    def test_runtime_assembly_cannot_reference_editor_by_guid(self):
        guid = (self.root / f"{GAME}/Editor/Aevareth.Editor.asmdef.meta").read_text().split("guid: ")[1].strip()
        path = f"{GAME}/Runtime/Aevareth.Runtime.asmdef"
        data = json.loads((self.root / path).read_text())
        data["references"].append("GUID:" + guid)
        self.write(path, json.dumps(data))
        self.assert_rejected("Runtime assembly references editor/test code")

    def test_nested_player_assembly_cannot_take_over_playmode_tests(self):
        path = f"{GAME}/Tests/PlayMode/Nested.asmdef"
        self.write(path, '{"name":"Accidental.Player","references":[]}')
        self.write(path + ".meta", "guid: " + "f" * 32 + "\n")
        self.assert_rejected("Unexpected assembly definition")

    def test_assembly_reference_cannot_redirect_runtime_scripts(self):
        path = f"{GAME}/Runtime/UI/Redirect.asmref"
        self.write(path, '{"reference":"Aevareth.Editor"}')
        self.write(path + ".meta", "guid: " + "f" * 32 + "\n")
        self.assert_rejected("Unexpected assembly reference")

    def test_playmode_assembly_cannot_depend_on_editor(self):
        path = f"{GAME}/Tests/PlayMode/Aevareth.PlayModeTests.asmdef"
        data = json.loads((self.root / path).read_text())
        data["references"].append("Aevareth.Editor")
        self.write(path, json.dumps(data))
        self.assert_rejected("PlayMode assembly references editor code")

    def test_editor_assembly_must_be_editor_only(self):
        path = f"{GAME}/Editor/Aevareth.Editor.asmdef"
        data = json.loads((self.root / path).read_text())
        data["includePlatforms"] = []
        self.write(path, json.dumps(data))
        self.assert_rejected("Editor assembly must be Editor-only")

    def test_playmode_assembly_must_remain_a_test_assembly(self):
        path = f"{GAME}/Tests/PlayMode/Aevareth.PlayModeTests.asmdef"
        data = json.loads((self.root / path).read_text())
        data["optionalUnityReferences"] = []
        self.write(path, json.dumps(data))
        self.assert_rejected("Test assembly is missing TestAssemblies")

    def test_scripts_outside_existing_code_roots_are_rejected(self):
        self.write("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Accidental.cs", "class Accidental {}\n")
        self.write("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Accidental.cs.meta", "guid: " + "f" * 32 + "\n")
        self.assert_rejected("Script outside code roots")

    def test_enabled_scene_order_is_preserved(self):
        path = self.root / "ProjectSettings/EditorBuildSettings.asset"
        text = path.read_text().replace("/Bootstrap/Bootstrap.unity", "/Home/Home.unity", 1)
        path.write_text(text)
        self.assert_rejected("Enabled scene order")

    def test_scene_guid_must_match_its_metadata(self):
        self.write(f"{GAME}/Scenes/Bootstrap/Bootstrap.unity.meta", "guid: " + "f" * 32 + "\n")
        self.assert_rejected("Build scene GUID mismatch")

    def test_missing_local_package_is_rejected(self):
        self.write("Packages/manifest.json", '{"dependencies": {"com.example.tool": "file:missing.tgz"}}')
        self.assert_rejected("Missing local package")

    def test_invalid_configuration_reports_an_error_without_a_traceback(self):
        self.write("Packages/manifest.json", "{broken")
        self.assert_rejected("Cannot read JSON: Packages/manifest.json")

    def test_malformed_test_assembly_configuration_is_rejected_without_a_traceback(self):
        path = f"{GAME}/Tests/PlayMode/Aevareth.PlayModeTests.asmdef"
        data = json.loads((self.root / path).read_text())
        data["optionalUnityReferences"] = 123
        self.write(path, json.dumps(data))
        self.assert_rejected("Test assembly is missing TestAssemblies")


if __name__ == "__main__":
    unittest.main()
