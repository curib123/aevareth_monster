#!/usr/bin/env python3
"""Synthetic tests for read-only sprite reachability classifications."""
from __future__ import annotations
import tempfile
import unittest
from pathlib import Path

from audit_sprite_references import audit


class SpriteAuditTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.scene = "Assets/Game/Scenes/Main.unity"
        self._write("ProjectSettings/EditorBuildSettings.asset",
                    "m_Scenes:\n  - enabled: 1\n    path: " + self.scene + "\n")
        self._write(self.scene, "%YAML 1.1\n")
        self._write(self.scene + ".meta", "guid: " + "a" * 32 + "\n")

    def _write(self, path, text):
        file = self.root / path
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(text, encoding="utf-8")

    def sprite(self, path, guid):
        self._write(path, "lfs-pointer-placeholder")
        self._write(path + ".meta", "fileFormatVersion: 2\nguid: " + guid + "\n")

    def rows(self):
        return {row["path"]: row for row in audit(self.root)["rows"]}

    def test_indirect_scene_prefab_reference_and_orphan(self):
        self._write(self.scene, "m_Prefab: {fileID: 1, guid: " + "b" * 32 + ", type: 3}\n")
        self._write("Assets/Game/Prefabs/Character.prefab",
                    "m_Sprite: {fileID: 21300000, guid: " + "c" * 32 + ", type: 3}\n")
        self._write("Assets/Game/Prefabs/Character.prefab.meta", "guid: " + "b" * 32 + "\n")
        shown = "Assets/Game/Art/visible.png"
        orphan = "Assets/Game/Art/orphan.png"
        self.sprite(shown, "c" * 32)
        self.sprite(orphan, "d" * 32)
        rows = self.rows()
        self.assertEqual(rows[shown]["category"], "scene_dependency")
        self.assertEqual(rows[orphan]["category"], "review_no_static_reference")

    def test_resources_and_reference_sheets_are_not_delete_candidates(self):
        resources = "Assets/Game/Resources/retained.png"
        reference = "Assets/Game/Art/UI/Adventure/Reference/sketch.png"
        self.sprite(resources, "e" * 32)
        self.sprite(reference, "f" * 32)
        rows = self.rows()
        self.assertEqual(rows[resources]["category"], "resource_always_included")
        self.assertEqual(rows[reference]["category"], "editor_or_reference_source")

    def test_unbuilt_prefab_reference_is_not_scene_dependency(self):
        referenced = "Assets/Game/Art/referenced.png"
        self.sprite(referenced, "1" * 32)
        self._write("Assets/Game/Prefabs/Unused.prefab",
                    "m_Sprite: {fileID: 21300000, guid: " + "1" * 32 + ", type: 3}\n")
        rows = self.rows()
        self.assertEqual(rows[referenced]["category"], "serialized_but_not_scene_reachable")
        self.assertEqual(rows[referenced]["serialized_ref_count"], 1)

    def test_project_settings_icons_are_build_dependencies(self):
        path = "Assets/Game/Art/launcher.png"
        self.sprite(path, "5" * 32)
        settings = "ProjectSettings/ProjectSettings.asset"
        self._write(settings, "  m_Icon: {fileID: 2800000, guid: " + "5" * 32 + ", type: 3}\n")
        row = self.rows()[path]
        self.assertEqual(row["category"], "scene_dependency")
        self.assertEqual(row["serialized_ref_examples"], settings)

    def test_disabled_build_scene_does_not_make_its_sprites_reachable(self):
        disabled = "Assets/Game/Scenes/Disabled.unity"
        path = "Assets/Game/Art/draft.png"
        self.sprite(path, "5" * 32)
        self._write(disabled, "  sprite: {guid: " + "5" * 32 + "}\n")
        self._write(disabled + ".meta", "guid: " + "6" * 32 + "\n")
        self._write("ProjectSettings/EditorBuildSettings.asset",
                    f"m_Scenes:\n  - enabled: 1\n    path: {self.scene}\n"
                    f"  - enabled: 0\n    path: {disabled}\n    guid: {'6' * 32}\n")
        row = self.rows()[path]
        self.assertEqual(row["category"], "serialized_but_not_scene_reachable")

    def test_unresolved_guids_show_serialized_and_importer_consumers(self):
        path = "Assets/Game/Art/launcher.png"
        self.sprite(path, "5" * 32)
        missing = "6" * 32
        builtin = "0000000000000000f000000000000000"
        self._write(path + ".meta", "guid: " + "5" * 32 + "\n  external: {guid: " + missing + "}\n")
        self._write(self.scene, f"  material: {{guid: {missing}}}\n  builtin: {{guid: {builtin}}}\n")
        report = audit(self.root)
        self.assertEqual(report["summary"]["unresolved_guid_count"], 1)
        self.assertEqual(report["unresolved_guids"], {missing: [path + ".meta", self.scene]})

    def test_code_path_references_protect_editor_source_sprite(self):
        path = "Assets/Game/Art/Special/spell-panel.png"
        self.sprite(path, "2" * 32)
        self._write("Assets/Game/Editor/SpellBuilder.cs",
                    'AssetDatabase.LoadAssetAtPath<Sprite>("' + path + '");')
        self.assertEqual(self.rows()[path]["category"], "code_path_reference")

    def test_empty_asset_bundle_name_does_not_protect_an_orphan(self):
        path = "Assets/Game/Art/unreferenced.png"
        self.sprite(path, "4" * 32)
        # Unity's TextureImporter normally emits both empty lines.
        self._write(path + ".meta",
                    "guid: " + "4" * 32 + "\n  assetBundleName: \n  assetBundleVariant: \n")
        self.assertEqual(self.rows()[path]["category"], "review_no_static_reference")

    def test_monster_art_is_protected_even_without_reference(self):
        path = "Assets/_Aevareth_Monster_Realm/Art/Monsters/leafkit/stage_5/front.png"
        self.sprite(path, "3" * 32)
        self.assertEqual(self.rows()[path]["category"], "protected_monster_art")


if __name__ == "__main__":
    unittest.main()
