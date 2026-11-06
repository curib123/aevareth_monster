"""Run with python -m unittest discover -s tools/artwork -p test_monster_batches.py."""
import copy
import hashlib
import json
from pathlib import Path
import tempfile
import unittest

from PIL import Image, ImageDraw

import monster_batches as batches


class MonsterBatchTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.create_catalog((3, 4))
        self.manifest = batches.audit(self.root)
        self.batch = self.manifest["batches"][0]
        self.sheet = self.batch["sheets"][0]

    def create_catalog(self, counts):
        entries = []
        for family_index, count in enumerate(counts):
            family_id = "family" + chr(97 + family_index)
            stages, refs = [], {"front": [], "back": []}
            for stage in range(1, count + 1):
                assets = {}
                for face in ("front", "back"):
                    relative = f"{batches.ART}/{family_id}/stage_{stage}/{face}.png"
                    path = self.root / relative
                    path.parent.mkdir(parents=True, exist_ok=True)
                    image = Image.new("RGBA", (32, 32))
                    ImageDraw.Draw(image).ellipse((4, 4, 27, 27), fill=(40 + family_index * 30, stage * 30, 90, 255))
                    image.save(path)
                    guid = hashlib.md5(relative.encode()).hexdigest()
                    Path(str(path) + ".meta").write_text(f"fileFormatVersion: 2\nguid: {guid}\nTextureImporter:\n  spriteMode: 1\n")
                    refs[face].append(f"  - {{fileID: 21300000, guid: {guid}, type: 3}}\n")
                    assets[face] = relative
                stages.append(dict(stage=stage, name=family_id, title=f"Form {stage}", assets=assets,
                                   isFinal=stage == count, evolvesTo=stage + 1 if stage < count else 0,
                                   artistNote="preserve this unknown field"))
            entry = dict(id=family_id, name=family_id.title(), finalStage=count, stages=stages, familyNote="keep")
            entries.append(entry)
            definition = self.root / batches.DEFINITIONS / (family_id + ".asset")
            definition.parent.mkdir(parents=True, exist_ok=True)
            definition.write_text("%YAML 1.1\nMonoBehaviour:\n  Id: " + family_id + "\n  Type: 0\n  EvolutionFront:\n" +
                                  "".join(refs["front"]) + "  EvolutionBack:\n" + "".join(refs["back"]) + "  MaxHp: 60\n  Attack: 12\n")
            Path(str(definition) + ".meta").write_text("guid: " + hashlib.md5(family_id.encode()).hexdigest() + "\n")
        (self.root / batches.ART / "manifest.json").write_text(json.dumps(dict(monsters=entries, arbitraryTopField="keep")))

    def generated_sheet(self, name="sheet.png", record=None):
        record = record or self.sheet
        layout = record["layout"]
        image = Image.new("RGBA", (layout["width"], layout["height"]))
        draw = ImageDraw.Draw(image)
        for cell in batches.sheet_cells(self.batch, record):
            i = (ord(cell["familyId"][-1]) - ord("a")) * 5 + cell["stage"]
            x, y = cell["rect"]["x"], cell["rect"]["y"]
            draw.ellipse((x + 100, y + 100, x + 650, y + 650), fill=(20 + i * 20, 80 + i * 10, 170, 255))
        path = self.root / name
        image.save(path)
        return path

    def accept(self, path, record=None):
        record = record or self.sheet
        return batches.accept_sheet(self.root, self.manifest, self.batch, path, "test-reviewer",
                                    "Fixture review only; this does not certify generated production art", True, True, True, record["id"])

    def accept_all(self):
        for record in self.batch["sheets"]:
            self.accept(self.generated_sheet(record["id"] + ".png", record), record)

    def inspect(self, path):
        return batches.inspect_sheet(self.manifest, self.batch, path, self.sheet["id"])

    def test_mixed_stage_counts_map_only_valid_stages(self):
        self.assertEqual([3, 4], [f["stageCount"] for f in self.manifest["families"]])
        self.assertEqual(7, self.batch["spriteCount"])
        self.assertEqual({("familya", n) for n in (1, 2, 3)} | {("familyb", n) for n in (1, 2, 3, 4)},
                         {(c["familyId"], c["stage"]) for c in self.batch["cells"]})
        self.assertFalse(any(c["spriteName"].endswith("Stage05") for c in self.batch["cells"]))

    def test_three_four_and_five_stage_families_all_preserve_their_counts(self):
        self.root = self.root / "mixed"
        self.create_catalog((3, 4, 5))
        manifest = batches.audit(self.root)
        self.assertEqual([3, 4, 5], [f["stageCount"] for f in manifest["families"]])
        self.assertEqual(12, manifest["batches"][0]["spriteCount"])
        self.assertEqual(6, len(manifest["batches"][0]["sheets"]))
        batches.validate_mapping(manifest, manifest["batches"][0])

    def test_odd_family_total_keeps_complete_families_together(self):
        families = copy.deepcopy(self.manifest["families"])
        third = copy.deepcopy(families[1]); third["id"] = "familyc"
        families.append(third)
        planned = batches.make_batches(families)
        self.assertEqual(1, len(planned))
        self.assertEqual(["familya", "familyb", "familyc"], planned[0]["familyIds"])
        with self.assertRaises(batches.ValidationError):
            batches.make_batches(families, cell_size=512)

    def test_audit_rejects_manifest_stage_disagreement(self):
        path = self.root / batches.ART / "manifest.json"
        canonical = json.loads(path.read_text()); canonical["monsters"][0]["finalStage"] = 5
        path.write_text(json.dumps(canonical))
        with self.assertRaisesRegex(batches.ValidationError, "stage-count"):
            batches.audit(self.root)

    def test_audit_rejects_missing_sprite_and_cross_family_reference(self):
        family = self.manifest["families"][0]
        definition = self.root / family["definitionPath"]
        wrong_guid = self.manifest["families"][1]["stages"][0]["front"]["guid"]
        definition.write_text(definition.read_text().replace(family["stages"][0]["front"]["guid"], wrong_guid))
        with self.assertRaisesRegex(batches.ValidationError, "Cross-family"):
            batches.audit(self.root)

    def test_mapping_rejects_duplicates_and_nonexistent_stages(self):
        self.batch["cells"][-1]["stage"] = 5
        with self.assertRaisesRegex(batches.ValidationError, "nonexistent"):
            batches.validate_mapping(self.manifest, self.batch)
        self.batch["cells"][-1]["stage"] = 3
        with self.assertRaisesRegex(batches.ValidationError, "duplicated"):
            batches.validate_mapping(self.manifest, self.batch)

    def test_reference_sheet_uses_audited_originals_and_dimensions(self):
        path = batches.reference_sheet(self.root, self.manifest, self.batch, self.sheet["id"])
        self.assertTrue(path.is_relative_to(self.root / batches.OUTPUT))
        with Image.open(path) as image:
            self.assertEqual((1536, 1024), image.size)
            self.assertEqual("RGBA", image.mode)
            self.assertIsNotNone(image.crop((768, 0, 1536, 1024)).getbbox())
        self.assertTrue((self.root / self.sheet["promptPath"]).is_file())

    def test_generated_dimensions_never_upscale_to_passing(self):
        path = self.root / "undersized.png"
        Image.new("RGBA", (1983, 793)).save(path)
        receipt = batches.inspect_attempt(self.root, self.manifest, self.batch, path, sheet_id=self.sheet["id"])
        self.assertEqual("rejected", receipt["status"])
        self.assertIn("upscaling is not accepted", receipt["qa"]["errors"][0])
        self.assertEqual("pending", self.batch["status"])
        self.assertFalse((self.root / batches.OUTPUT / "accepted").exists())

    def test_opaque_or_clipped_sheet_is_rejected(self):
        path = self.generated_sheet()
        with Image.open(path) as image:
            ImageDraw.Draw(image).rectangle((0, 0, 767, 1023), fill=(20, 80, 170, 255))
            image.save(path)
        result = self.inspect(path)
        self.assertFalse(result["passed"])
        self.assertTrue(any("boundary" in issue for issue in result["errors"]))
        self.assertTrue(any("transparent" in issue for issue in result["errors"]))

    def test_duplicate_artwork_and_phantom_stage_are_rejected(self):
        self.sheet["layout"]["columns"] = 3
        self.sheet["layout"]["width"] = 2304
        path = self.generated_sheet()
        with Image.open(path) as image:
            image.paste(image.crop((0, 0, 768, 1024)), (768, 0))
            image.paste(image.crop((0, 0, 768, 1024)), (1536, 0))
            image.save(path)
        result = self.inspect(path)
        self.assertFalse(result["passed"])
        self.assertTrue(any("duplicate" in issue for issue in result["errors"]))
        self.assertTrue(any("nonexistent" in issue for issue in result["errors"]))

    def test_visual_review_is_required_even_after_automated_pass(self):
        path = self.generated_sheet()
        self.assertTrue(self.inspect(path)["passed"])
        with self.assertRaisesRegex(batches.ValidationError, "visual review"):
            batches.accept_sheet(self.root, self.manifest, self.batch, path, "reviewer", "review", True, False, True, self.sheet["id"])
        self.assertEqual("pending", self.batch["status"])

    def test_nearly_transparent_noise_is_removed_without_altering_visible_pixels(self):
        path = self.generated_sheet()
        with Image.open(path) as image:
            image.putalpha(image.getchannel("A").point(lambda alpha: 1 if alpha == 0 else alpha))
            image.save(path)
        result = self.inspect(path)
        self.assertTrue(result["passed"])
        self.assertEqual(0, result["cells"][0]["exactTransparentFraction"])
        self.accept(path)
        first = batches.sheet_cells(self.batch, self.sheet)[0]
        with Image.open(self.root / first["acceptedSpritePath"]) as image:
            self.assertEqual(0, image.getpixel((0, 0))[3])
            self.assertEqual(255, image.getpixel((300, 300))[3])
        with Image.open(self.root / self.sheet["generatedSheetPath"]) as original:
            self.assertEqual(1, original.getpixel((0, 0))[3])

    def test_mutating_cli_refuses_a_concurrent_manifest_writer(self):
        output = self.root / batches.OUTPUT
        output.mkdir(parents=True)
        lock = output / "manifest.lock"
        lock.write_text("fixture-writer")
        self.assertEqual(1, batches.main(["--root", str(self.root), "audit"]))
        self.assertEqual("fixture-writer", lock.read_text())

    def test_original_change_prevents_acceptance(self):
        path = self.generated_sheet()
        definition = self.root / self.manifest["families"][0]["definitionPath"]
        definition.write_text(definition.read_text().replace("MaxHp: 60", "MaxHp: 999"))
        with self.assertRaisesRegex(batches.ValidationError, "definition changed"):
            self.accept(path)

    def test_acceptance_slices_exact_pixels_and_preparation_preserves_unknown_fields(self):
        self.accept_all()
        self.assertEqual(7, self.manifest["summary"]["acceptedSprites"])
        for record in self.batch["sheets"]:
            with Image.open(self.root / record["generatedSheetPath"]) as sheet:
                for cell in batches.sheet_cells(self.batch, record):
                    r = cell["rect"]
                    with Image.open(self.root / cell["acceptedSpritePath"]) as sprite:
                        self.assertEqual(sheet.crop((r["x"], r["y"], r["x"] + r["width"], r["y"] + r["height"])).tobytes(), sprite.tobytes())
        prepared = batches.prepare_import(self.root, self.manifest)
        canonical = json.loads(prepared.read_text())
        self.assertEqual("keep", canonical["arbitraryTopField"])
        self.assertEqual("preserve this unknown field", canonical["monsters"][0]["stages"][0]["artistNote"])
        self.assertEqual([3, 4], [len(f["stages"]) for f in canonical["monsters"]])
        self.assertFalse(canonical["production"]["complete"])
        self.assertEqual("canonical", canonical["battleViews"]["player"])
        self.assertEqual(3, json.loads((self.root / batches.ART / "manifest.json").read_text())["monsters"][0]["finalStage"])

    def test_preparation_rejects_pending_or_tampered_extraction(self):
        with self.assertRaisesRegex(batches.ValidationError, "Every family"):
            batches.prepare_import(self.root, self.manifest)
        self.accept_all()
        sprite = self.root / self.batch["cells"][0]["acceptedSpritePath"]
        sprite.write_bytes(sprite.read_bytes() + b"modified")
        with self.assertRaisesRegex(batches.ValidationError, "Accepted sprite changed"):
            batches.prepare_import(self.root, self.manifest)

    def test_partial_multisheet_batch_cannot_be_prepared(self):
        self.accept(self.generated_sheet())
        self.assertEqual("partial", self.batch["status"])
        self.assertIsNone(self.batch["review"])
        self.assertEqual(0, self.manifest["summary"]["acceptedBatches"])
        self.assertEqual(2, self.manifest["summary"]["acceptedSprites"])
        with self.assertRaisesRegex(batches.ValidationError, "Every family"):
            batches.prepare_import(self.root, self.manifest)

    def test_sheet_selection_and_complete_stage_coverage_are_required(self):
        with self.assertRaisesRegex(batches.ValidationError, "Select --sheet-id"):
            batches.inspect_sheet(self.manifest, self.batch, self.generated_sheet())
        self.batch["cells"][-1]["sheetId"] = "missing-sheet"
        with self.assertRaisesRegex(batches.ValidationError, "sheets disagree"):
            batches.validate_mapping(self.manifest, self.batch)

    def test_path_traversal_and_invalid_local_id_are_rejected(self):
        with self.assertRaises(batches.ValidationError):
            batches.inside(self.root, "../escape.png")
        self.batch["id"] = "../../Assets/overwrite"
        with self.assertRaisesRegex(batches.ValidationError, "Unsafe batch"):
            batches.validate_mapping(self.manifest, self.batch)
        with self.assertRaisesRegex(batches.ValidationError, "local object ID"):
            batches.sprite_rect("TextureImporter:\n  spriteMode: 1\n", 42, 32, 32)


if __name__ == "__main__":
    unittest.main()
