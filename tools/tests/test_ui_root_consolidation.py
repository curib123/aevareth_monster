"""The merged root must keep established Unity identities when regenerated."""
import importlib
from pathlib import Path
import sys
import unittest
import uuid
import hashlib


REPOSITORY = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPOSITORY / "tools/ui-art"))
UI = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated"


class UiRootConsolidationTests(unittest.TestCase):
    def test_legacy_and_intermediate_paths_route_by_asset_type(self):
        paths = importlib.import_module("ui_paths")
        destinations = {
            "/Buttons/button_primary.png": UI + "/Buttons/button_primary.png",
            "/Audio/ui_click.wav": "Assets/_Aevareth_Monster_Realm/Audio/UI/ui_click.wav",
            "/Prefabs/AevarethButton.prefab": "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/AevarethButton.prefab",
            "/Theme/Resources/Aevareth/UI/AevarethUiTheme.asset": "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset",
            "/Audio.meta": "Assets/_Aevareth_Monster_Realm/Audio/UI.meta",
        }
        for old_root in ("Assets/_Aevareth/Content/UI", "Assets/_Aevareth_Monster_Realm/Content/UI"):
            for suffix, destination in destinations.items():
                self.assertEqual(paths.relocated_asset_path(old_root + suffix), destination)

    def test_sprite_guid_retains_original_identity_after_move(self):
        paths = importlib.import_module("ui_paths")
        self.assertEqual(paths.stable_guid(uuid.UUID("6ef9a55b-d321-4a36-9a17-858eac0d69ad"), UI + "/Buttons/button_primary.png"),
                         "03193c1983ab5e1589601187398b5f61")

    def test_immutable_migration_destination_resolves_to_the_merged_root(self):
        paths = importlib.import_module("ui_paths")
        self.assertEqual(paths.relocated_asset_path("Assets/_Aevareth/Content/UI/Buttons/button_primary.png"),
                         UI + "/Buttons/button_primary.png")

    def test_original_migration_inventory_resolves_to_existing_merged_assets(self):
        migration = importlib.import_module("migrate_legacy_ui")
        _, replacements, _ = migration.load_plan(REPOSITORY)
        self.assertEqual(len(replacements), 136)
        for replacement in replacements.values():
            self.assertTrue(replacement.new_path.startswith(UI + "/"))
            self.assertTrue((REPOSITORY / replacement.new_path).is_file(), replacement.new_path)

    def test_unrelated_asset_paths_do_not_change_identity(self):
        paths = importlib.import_module("ui_paths")
        unrelated = "Assets/_Aevareth_Monster_Realm/Art/Monsters/Original.png"
        self.assertEqual(paths.legacy_identity_path(unrelated), unrelated)
        self.assertEqual(paths.relocated_asset_path(unrelated), unrelated)

    def test_content_folder_metadata_relocation_uses_the_same_mapping(self):
        paths = importlib.import_module("ui_paths")
        self.assertIn("Assets/_Aevareth/Content.meta", paths.RETIRED_UI_METADATA)

    def test_similarly_named_roots_are_not_relocated(self):
        paths = importlib.import_module("ui_paths")
        path = "Assets/_Aevareth/ContentOther/Original.png"
        self.assertEqual(paths.relocated_asset_path(path), path)

    def test_relocated_lfs_asset_must_match_the_original_content_hash(self):
        validation = importlib.import_module("validate_ui_integration")
        data = b"original production bytes"
        pointer = b"version https://git-lfs.github.com/spec/v1\noid sha256:" + hashlib.sha256(data).hexdigest().encode() + b"\nsize 25\n"
        self.assertTrue(validation.preserved_git_content("original.png", pointer, data))
        self.assertFalse(validation.preserved_git_content("original.png", pointer, b"changed"))

    def test_binary_relocation_does_not_ignore_changed_line_ending_bytes(self):
        validation = importlib.import_module("validate_ui_integration")
        self.assertFalse(validation.preserved_git_content("original.png", b"bytes\r\n", b"bytes\n"))

    def test_moved_git_attributes_accept_git_checkout_line_endings(self):
        validation = importlib.import_module("validate_ui_integration")
        self.assertTrue(validation.preserved_git_content("UI/.gitattributes", b"*.png -filter\n", b"*.png -filter\r\n"))

    def test_prefab_guid_retains_original_identity_after_move(self):
        generator = importlib.import_module("build_ui_prefabs")
        self.assertEqual(generator.guid(REPOSITORY / "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/AevarethButton.prefab"),
                         "c44c964cea7958d39eebb657b598d5fd")

    def test_ui_audio_guid_retains_original_identity_after_move(self):
        paths = importlib.import_module("ui_paths")
        self.assertEqual(paths.stable_guid(uuid.UUID("6ef9a55b-d321-4a36-9a17-858eac0d69ad"),
                         "Assets/_Aevareth_Monster_Realm/Audio/UI/ui_click.wav"),
                         "1aaf00a32f355e5089c9041141608756")

    def test_theme_guid_retains_original_identity_after_move(self):
        generator = importlib.import_module("build_ui_theme")
        self.assertEqual(generator.guid("Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset"),
                         "c395dfa069d252459bc75092d6fa9796")


if __name__ == "__main__":
    unittest.main()
