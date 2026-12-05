#!/usr/bin/env python3
"""Regression checks for catalog-driven source preflights; no Unity or image decoding."""
import contextlib
import importlib.util
import io
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]


def load(name, relative):
    spec = importlib.util.spec_from_file_location(name, ROOT / relative)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


icons = load("icon_preflight", "tools/artwork/check_android_ui_icons.py")
cinematic = load("cinematic_preflight", "tools/vfx/check_cinematic_assets.py")
atlases = load("atlas_preflight", "tools/artwork/check_android_atlas_compression.py")
campaign = load("campaign_preflight", "tools/tests/validate_gameplay_assets.py")


class AssetPreflightTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="godmon-preflight-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.assets = self.root / "Assets/_Aevareth_Monster_Realm"
        self.write(self.assets / "Runtime/Adventure/Monsters/MonsterDefinition.cs",
                   "public enum MapElement { Grass = 0, Electric = 1, Metal = 2 }")

    @staticmethod
    def write(path, text):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    @staticmethod
    def guid(number):
        return f"{number:032x}"

    def test_campaign_trail_choice_requires_a_live_wild_and_treasure(self):
        header = ("  WorldId: sample\n  GameplayObjectives:\n  - Id: trail-hunt\n    Kind: 0\n"
                  "    Requirements:\n      All: []\n      Any:\n")
        wild_proof = "      - Kind: 21\n        Key: habitat\n"
        cache_proof = "      - Kind: 18\n        Key: cache\n"
        footer = "      None: []\n"
        story = header + wild_proof + cache_proof + footer
        wild = "  - Id: habitat\n    Trigger: 3\n"
        cache = "  - Id: cache\n    Trigger: 5\n"
        self.assertEqual(campaign.check_trail_choices("sample", story, [wild, cache]), 1)
        with self.assertRaisesRegex(AssertionError, "Invalid trail choice site cache"):
            campaign.check_trail_choices("sample", story, [wild, cache + "    IsRetired: 1\n"])
        with self.assertRaisesRegex(AssertionError, "before the cache"):
            reversed_proofs = header + cache_proof + wild_proof + footer
            campaign.check_trail_choices("sample", reversed_proofs, [wild, cache])

    def icon_fixture(self):
        keys = ("land", "electric", "metal")
        image_guids = {"element_" + key: self.guid(i + 1) for i, key in enumerate(keys)}
        commerce = {"prism-" + key: self.guid(i + 10) for i, key in enumerate(keys)}
        theme = "".join(f"  - Id: {name}\n    Sprite: {{fileID: 21300000, guid: {guid}, type: 3}}\n"
                        for name, guid in image_guids.items())
        catalog = "".join(f"  - Id: {name}\n    Icon: {{fileID: 21300000, guid: {guid}, type: 3}}\n"
                          for name, guid in commerce.items())
        self.write(self.assets / "Resources/Aevareth/Commerce/CommerceCatalog.asset", catalog)
        return theme, {"Generated/Elements": image_guids, "Commerce/Items": commerce}

    def test_icons_accept_current_catalog_without_historical_count(self):
        with patch.object(icons, "UI", self.assets / "Art/UI"):
            icons.verify_catalogs(*self.icon_fixture())

    def test_icons_reject_wrong_binding_even_with_same_counts(self):
        theme, images = self.icon_fixture()
        theme = theme.replace(images["Generated/Elements"]["element_metal"], self.guid(999))
        with patch.object(icons, "UI", self.assets / "Art/UI"), self.assertRaisesRegex(ValueError, "element_metal"):
            icons.verify_catalogs(theme, images)

    def test_icons_reject_missing_commerce_reference(self):
        theme, images = self.icon_fixture()
        images["Commerce/Items"].pop("prism-metal")
        with patch.object(icons, "UI", self.assets / "Art/UI"), self.assertRaisesRegex(ValueError, "prism-metal"):
            icons.verify_catalogs(theme, images)

    def cinematic_fixture(self):
        presets = self.assets / "Art/VFX/Cinematic/Presets"
        skills = self.assets / "Prefabs/Skills"
        for index, name in enumerate(("Grass", "Electric", "Metal")):
            self.write(presets / f"{name}.asset", f"  Element: {index}\n  Primary: 1\n  Secondary: 1\n  ImpactMask: 1\n  DeliveryMask: 1\n")
            self.write(presets / f"{name}.asset.meta", f"guid: {self.guid(index + 1)}\n")
        passive = f"  Preset: {{fileID: 11400000, guid: {self.guid(2)}, type: 2}}\n  ElementPresets:\n"
        passive += "".join(f"  - {{fileID: 11400000, guid: {self.guid(i)}, type: 2}}\n" for i in (1, 2, 3))
        passive += "  Sigil: {fileID: 2}\n  Spark: {fileID: 3}\n"
        self.write(skills / "ElectricPassiveIndicator.prefab", passive)
        self.write(skills / "ElectricPassiveIndicator.prefab.meta", f"guid: {self.guid(4)}\n")
        self.write(skills / "metal-probe.prefab", "--- !u!114 &17\nMonoBehaviour:\n  m_EditorClassIdentifier: Aevareth.Runtime::Aevareth.UI.BattleSkillPresentation\n  _skillId: metal-probe\n")
        self.write(skills / "metal-probe.prefab.meta", f"guid: {self.guid(5)}\n")
        self.write(skills / "metal-retired.prefab", "--- !u!114 &18\nMonoBehaviour:\n  m_EditorClassIdentifier: Aevareth.Runtime::Aevareth.UI.BattleSkillPresentation\n  _skillId: metal-retired\n")
        self.write(skills / "metal-retired.prefab.meta", f"guid: {self.guid(6)}\n")
        self.write(self.assets / "Runtime/Adventure/Combat/BattleSkill.cs", '    new BattleSkill("metal-probe", "Probe"),\n')
        self.write(self.assets / "Runtime/Adventure/Combat/BattleSkillPipeline.Roster.cs", "")
        catalog = self.assets / "Data/Adventure/Skills/ElementalSkillPresentations.asset"
        self.write(catalog, f"  _prefabs:\n  - {{fileID: 17, guid: {self.guid(5)}, type: 3}}\n")
        return presets, skills, catalog

    def check_cinematic(self, paths):
        presets, skills, _ = paths
        with patch.multiple(cinematic, ASSETS=self.assets, PRESETS=presets, SKILLS=skills), contextlib.redirect_stdout(io.StringIO()):
            cinematic.check()

    def test_cinematic_accepts_catalog_driven_membership(self):
        self.check_cinematic(self.cinematic_fixture())

    def test_cinematic_rejects_cataloging_an_unpublished_prefab(self):
        paths = self.cinematic_fixture()
        self.write(paths[2], paths[2].read_text() + f"  - {{fileID: 18, guid: {self.guid(6)}, type: 3}}\n")
        with self.assertRaisesRegex(ValueError, "Unexpected: metal-retired"):
            self.check_cinematic(paths)

    def test_cinematic_rejects_wrong_local_component_id(self):
        paths = self.cinematic_fixture()
        self.write(paths[2], paths[2].read_text().replace("fileID: 17", "fileID: 18"))
        with self.assertRaisesRegex(ValueError, "fileID"):
            self.check_cinematic(paths)

    def test_cinematic_rejects_null_extra_catalog_row(self):
        paths = self.cinematic_fixture()
        self.write(paths[2], paths[2].read_text() + "  - {fileID: 0}\n")
        with self.assertRaisesRegex(ValueError, "references"):
            self.check_cinematic(paths)

    def test_cinematic_rejects_swapped_passive_palettes(self):
        paths = self.cinematic_fixture()
        passive = paths[1] / "ElectricPassiveIndicator.prefab"
        self.write(passive, passive.read_text().replace(self.guid(3), self.guid(1)))
        with self.assertRaisesRegex(ValueError, "enum order"):
            self.check_cinematic(paths)

    def atlas_fixture(self):
        sprites = ["Assets/_Aevareth_Monster_Realm/Art/Monsters/probe/stage_1/front.png",
                   "Assets/_Aevareth_Monster_Realm/Art/Monsters/probe/stage_2/front.png"]
        for i, name in enumerate(sprites):
            self.write(self.root / name, "fixture: source preflight does not decode images")
            self.write(self.root / (name + ".meta"), f"guid: {self.guid(i + 1)}\nTextureImporter:\n  spriteMode: 1\n")
        manifest = {"monsters": [{"stages": [{"assets": {"front": path}} for path in sprites]}]}
        self.write(self.assets / "Art/Monsters/manifest.json", json.dumps(manifest))
        batches = {"batches": [{"id": "batch-001", "cells": [{"sourcePath": path} for path in sprites] + [{"sourcePath": "retired.png"}]}]}
        self.write(self.root / "tools/artwork/monster-batches/manifest.json", json.dumps(batches))
        directory = self.assets / "Art/Atlases/Monsters"
        path = directory / "batch-001.spriteatlas"
        source = "m_BuildTarget: Android\n"
        for key, value in (("m_MaxTextureSize", 4096), ("m_TextureFormat", 50), ("m_TextureCompression", 1),
                           ("m_CompressionQuality", 100), ("m_CrunchedCompression", 0), ("m_Overridden", 1)):
            source += f"      {key}: {value}\n"
        source += "    packingSettings:\n      generateMipMaps: 0\n  m_IsVariant: 0\n  m_MasterAtlas: {fileID: 0}\n    packables:\n"
        source += "".join(f"    - {{fileID: 21300000, guid: {self.guid(i)}, type: 3}}\n" for i in (1, 2))
        source += "    bindAsDefault: 1\n"
        self.write(path, source)
        self.write(Path(str(path) + ".meta"), f"guid: {self.guid(99)}\n")
        return directory, path

    def check_atlas(self, paths):
        with patch.multiple(atlases, ROOT=self.root, ATLAS_DIR=paths[0]), contextlib.redirect_stdout(io.StringIO()):
            atlases.check()

    def test_atlas_uses_current_manifest_membership(self):
        self.check_atlas(self.atlas_fixture())

    def test_atlas_rejects_wrong_member_even_with_same_count(self):
        paths = self.atlas_fixture()
        self.write(paths[1], paths[1].read_text().replace(self.guid(2), self.guid(3)))
        with self.assertRaisesRegex(ValueError, "membership mismatch"):
            self.check_atlas(paths)

    def test_atlas_rejects_duplicate_member(self):
        paths = self.atlas_fixture()
        self.write(paths[1], paths[1].read_text().replace(self.guid(2), self.guid(1)))
        with self.assertRaisesRegex(ValueError, "duplicate"):
            self.check_atlas(paths)

    def test_atlas_rejects_wrong_sprite_local_id(self):
        paths = self.atlas_fixture()
        self.write(paths[1], paths[1].read_text().replace("fileID: 21300000", "fileID: 999999999", 1))
        with self.assertRaisesRegex(ValueError, "fileID"):
            self.check_atlas(paths)

    def test_atlas_uses_current_slice_id_not_stale_importer_table(self):
        paths = self.atlas_fixture()
        metadata = self.assets / "Art/Monsters/probe/stage_1/front.png.meta"
        self.write(metadata, f"guid: {self.guid(1)}\nTextureImporter:\n  spriteMode: 2\n"
                   "  internalIDToNameTable:\n  - first:\n      213: 999999999\n    second: retired\n"
                   "  spriteSheet:\n    sprites:\n    - serializedVersion: 2\n      internalID: -7\n    outline: []\n")
        self.write(paths[1], paths[1].read_text().replace("fileID: 21300000", "fileID: -7", 1))
        self.check_atlas(paths)
        self.write(paths[1], paths[1].read_text().replace("fileID: -7", "fileID: 999999999", 1))
        with self.assertRaisesRegex(ValueError, "fileID"):
            self.check_atlas(paths)


if __name__ == "__main__":
    unittest.main()
