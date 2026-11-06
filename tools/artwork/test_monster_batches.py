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
        self.manifest = batches.audit(self.root, production=False)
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
            rectangle = batches.cell_rect(self.batch, record, cell)
            x, y = rectangle["x"], rectangle["y"]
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
        batches.assemble_master(self.root, self.manifest, self.batch)

    def inspect(self, path):
        return batches.inspect_sheet(self.manifest, self.batch, path, self.sheet["id"])

    def test_mixed_stage_counts_map_only_valid_stages(self):
        self.assertEqual([3, 4], [f["stageCount"] for f in self.manifest["families"]])
        self.assertEqual(7, self.batch["spriteCount"])
        self.assertEqual({("familya", n) for n in (1, 2, 3)} | {("familyb", n) for n in (1, 2, 3, 4)},
                         {(c["familyId"], c["stage"]) for c in self.batch["cells"]})
        self.assertFalse(any(c["spriteName"].endswith("Stage05") for c in self.batch["cells"]))

    def test_production_is_exactly_four_consecutive_twenty_family_masters(self):
        families = []
        for index in range(80):
            identity, count = f"family{index:03d}", (3, 4, 5)[index % 3]
            families.append(dict(id=identity, stageCount=count, stages=[
                dict(stage=stage, spriteName=f"{identity}_Stage{stage:02d}", front=dict(path=f"{identity}/{stage}.png"))
                for stage in range(1, count + 1)]))
        manifest = dict(schemaVersion=3, families=families, batches=batches.make_batches(families))
        batches.validate_catalog(manifest)
        self.assertEqual(4, len(manifest["batches"]))
        self.assertEqual(319, sum(batch["spriteCount"] for batch in manifest["batches"]))
        for index, batch in enumerate(manifest["batches"]):
            self.assertEqual([family["id"] for family in families[index * 20:(index + 1) * 20]], batch["familyIds"])
            self.assertEqual((7680, 10240), (batch["layout"]["width"], batch["layout"]["height"]))
            self.assertEqual(100, batch["layout"]["columns"] * batch["layout"]["rows"])
        with self.assertRaisesRegex(batches.ValidationError, "exactly four"):
            batches.validate_catalog(self.manifest)
        with self.assertRaisesRegex(batches.ValidationError, "exactly twenty"):
            batches.make_batches(families, families_per_batch=2)
        manifest["batches"][0]["familyIds"], manifest["batches"][1]["familyIds"] = manifest["batches"][1]["familyIds"], manifest["batches"][0]["familyIds"]
        with self.assertRaisesRegex(batches.ValidationError, "consecutive"):
            batches.validate_catalog(manifest)

    def test_production_audit_rejects_an_incomplete_catalog(self):
        with self.assertRaisesRegex(batches.ValidationError, "eighty"):
            batches.audit(self.root)

    def test_shorter_families_keep_the_importer_five_slot_master_grid(self):
        for count in (3, 4):
            families = copy.deepcopy(self.manifest["families"])
            for family in families:
                family["stageCount"] = count
                family["stages"] = [dict(stage=stage, spriteName=f"{family['id']}_Stage{stage:02d}",
                                          front=dict(path=f"{family['id']}/{stage}.png")) for stage in range(1, count + 1)]
            batch = batches.make_batches(families)[0]
            manifest = dict(schemaVersion=3, families=families, batches=[batch])
            batches.validate_catalog(manifest, production=False)
            self.assertEqual(10, batch["layout"]["columns"])
            self.assertEqual(count * 2, batch["spriteCount"])
            second = [cell for cell in batch["cells"] if cell["familyId"] == families[1]["id"]]
            self.assertEqual(set(range(5, 5 + count)), {cell["masterColumn"] for cell in second})

    def test_three_four_and_five_stage_families_all_preserve_their_counts(self):
        self.root = self.root / "mixed"
        self.create_catalog((3, 4, 5))
        manifest = batches.audit(self.root, production=False)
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
            batches.audit(self.root, production=False)

    def test_audit_rejects_missing_sprite_and_cross_family_reference(self):
        family = self.manifest["families"][0]
        definition = self.root / family["definitionPath"]
        wrong_guid = self.manifest["families"][1]["stages"][0]["front"]["guid"]
        definition.write_text(definition.read_text().replace(family["stages"][0]["front"]["guid"], wrong_guid))
        with self.assertRaisesRegex(batches.ValidationError, "Cross-family"):
            batches.audit(self.root, production=False)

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

    def test_padding_rejects_retained_alpha_eleven_but_allows_noise_eight(self):
        for alpha, passes in ((8, True), (11, False)):
            path = self.generated_sheet()
            with Image.open(path) as image:
                image.putpixel((30, 300), (230, 180, 70, alpha))
                image.save(path)
            result = self.inspect(path)
            self.assertEqual(passes, result["passed"])
            self.assertEqual([100, 100, 651, 651], result["cells"][0]["visibleBounds"])
            if not passes:
                self.assertEqual(30, result["cells"][0]["paddingBounds"][0])
                self.assertIn("boundary", result["errors"][0])
            else:
                self.accept(path)
                with Image.open(self.root / self.batch["cells"][0]["acceptedSpritePath"]) as extracted:
                    self.assertEqual(0, extracted.getpixel((30, 300))[3])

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
        prepared = batches.prepare_import(self.root, self.manifest, production=False)
        canonical = json.loads(prepared.read_text())
        self.assertEqual("keep", canonical["arbitraryTopField"])
        self.assertEqual("preserve this unknown field", canonical["monsters"][0]["stages"][0]["artistNote"])
        self.assertEqual([3, 4], [len(f["stages"]) for f in canonical["monsters"]])
        self.assertFalse(canonical["production"]["complete"])
        self.assertEqual("canonical", canonical["battleViews"]["player"])
        self.assertEqual(3, json.loads((self.root / batches.ART / "manifest.json").read_text())["monsters"][0]["finalStage"])

    def test_lossless_master_assembly_preserves_native_cells_and_stamps_verified_hash(self):
        with self.assertRaisesRegex(batches.ValidationError, "Every native source tile"):
            batches.assemble_master(self.root, self.manifest, self.batch)
        self.accept_all()
        self.assertEqual("lossless-tiles", self.batch["masterOrigin"])
        self.assertEqual(batches.OUTPUT + "/masters/master-01.png", self.batch["generatedSheetPath"])
        self.assertIsNone(self.batch["verifiedMasterSha256"])
        with Image.open(self.root / self.batch["generatedSheetPath"]) as master:
            for record in self.batch["sheets"]:
                with Image.open(self.root / record["generatedSheetPath"]) as tile:
                    for cell in batches.sheet_cells(self.batch, record):
                        self.assertEqual(batches.crop_rectangle(tile, cell["rect"]).tobytes(),
                                         batches.crop_rectangle(master, cell["masterRect"]).tobytes())
        batches.prepare_import(self.root, self.manifest, production=False)
        self.assertEqual(self.batch["generatedSheetSha256"], self.batch["verifiedMasterSha256"])

    def test_direct_master_acceptance_does_not_require_unused_source_tiles(self):
        path = self.generated_sheet("direct-master.png", self.batch)
        self.accept(path, self.batch)
        self.assertEqual("accepted", self.batch["status"])
        self.assertEqual("direct", self.batch["masterOrigin"])
        self.assertTrue(all(sheet["status"] == "pending" for sheet in self.batch["sheets"]))
        batches.prepare_import(self.root, self.manifest, production=False)

    def test_master_or_extraction_pixel_changes_cannot_be_hidden_by_rehashing(self):
        self.accept_all()
        path = self.root / self.batch["generatedSheetPath"]
        with Image.open(path) as image:
            image.putpixel((300, 300), (255, 240, 100, 255))
            image.save(path)
        self.batch["generatedSheetSha256"] = batches.digest(path)
        with self.assertRaisesRegex(batches.ValidationError, "Master pixels differ"):
            batches.prepare_import(self.root, self.manifest, production=False)
        batches.assemble_master(self.root, self.manifest, self.batch)
        cell = self.batch["cells"][0]
        path = self.root / cell["acceptedSpritePath"]
        with Image.open(path) as image:
            image.putpixel((300, 300), (255, 240, 100, 255))
            image.save(path)
        cell["acceptedSpriteSha256"] = batches.digest(path)
        with self.assertRaisesRegex(batches.ValidationError, "Extracted pixels differ"):
            batches.prepare_import(self.root, self.manifest, production=False)

    def test_master_mapping_rejects_reordered_stages_and_resampling(self):
        cell = self.batch["cells"][0]
        original = copy.deepcopy(cell)
        cell["masterColumn"] += 1
        with self.assertRaisesRegex(batches.ValidationError, "complete-family stage order"):
            batches.validate_mapping(self.manifest, self.batch)
        cell.update(original)
        layout = self.batch["layout"]
        layout["cellWidth"] = 1024
        layout["width"] = layout["columns"] * 1024
        for cell in self.batch["cells"]:
            cell["masterRect"]["x"] = cell["masterColumn"] * 1024
            cell["masterRect"]["width"] = 1024
        with self.assertRaisesRegex(batches.ValidationError, "without scaling"):
            batches.validate_mapping(self.manifest, self.batch)

    def test_native_packing_centers_pixels_without_resizing_or_changing_raw_output(self):
        path = self.generated_sheet()
        with Image.open(path) as image:
            first = image.crop((100, 100, 651, 651))
            image.paste((0, 0, 0, 0), (0, 0, 768, 1024))
            image.paste(first, (2, 100))
            image.save(path)
        raw_hash = batches.digest(path)
        self.assertFalse(self.inspect(path)["passed"])
        result = batches.normalize_packing(self.root, self.manifest, self.batch, path, self.sheet["id"])
        self.assertEqual("packed-awaiting-visual-review", result["status"])
        self.assertEqual(raw_hash, batches.digest(path))
        self.assertEqual(raw_hash, batches.digest(self.root / result["sourceSheetPath"]))
        self.assertTrue(result["qa"]["passed"])
        self.assertTrue(all(cell["nativePixelsVerified"] for cell in result["cells"]))
        self.assertEqual(106, result["cells"][0]["offsetX"])
        with Image.open(self.root / result["normalizedSheetPath"]) as packed:
            self.assertEqual((1536, 1024), packed.size)
            self.assertEqual(first.tobytes(), packed.crop((108, 236, 659, 787)).tobytes())
        self.assertEqual("pending", self.batch["status"])
        self.assertIsNone(self.batch["cells"][0]["acceptedSpritePath"])

    def test_native_packing_refuses_boundary_contact_overlap_and_resizing(self):
        for bounds, message in (((0, 100, 600, 650), "touching"), ((1, 100, 766, 650), "without resizing")):
            path = self.generated_sheet()
            with Image.open(path) as image:
                image.paste((0, 0, 0, 0), (0, 0, 768, 1024))
                ImageDraw.Draw(image).rectangle(bounds, fill=(20, 180, 90, 255))
                image.save(path)
            with self.assertRaisesRegex(batches.ValidationError, message):
                batches.normalize_packing(self.root, self.manifest, self.batch, path, self.sheet["id"])
            receipt_path = self.root / batches.OUTPUT / "packing" / self.batch["id"] / self.sheet["id"] / batches.digest(path)[:12] / "receipt.json"
            receipt = json.loads(receipt_path.read_text())
            self.assertEqual("rejected", receipt["status"])
            self.assertIn(message, receipt["error"])
        path = self.root / "undersized.png"
        Image.new("RGBA", (1024, 1024)).save(path)
        with self.assertRaisesRegex(batches.ValidationError, "resizing is forbidden"):
            batches.normalize_packing(self.root, self.manifest, self.batch, path, self.sheet["id"])

    def test_preparation_rejects_pending_or_tampered_extraction(self):
        with self.assertRaisesRegex(batches.ValidationError, "Every family"):
            batches.prepare_import(self.root, self.manifest, production=False)
        self.accept_all()
        sprite = self.root / self.batch["cells"][0]["acceptedSpritePath"]
        sprite.write_bytes(sprite.read_bytes() + b"modified")
        with self.assertRaisesRegex(batches.ValidationError, "Accepted sprite changed"):
            batches.prepare_import(self.root, self.manifest, production=False)

    def test_partial_multisheet_batch_cannot_be_prepared(self):
        self.accept(self.generated_sheet())
        self.assertEqual("partial", self.batch["status"])
        self.assertIsNone(self.batch["review"])
        self.assertEqual(0, self.manifest["summary"]["acceptedBatches"])
        self.assertEqual(2, self.manifest["summary"]["acceptedSprites"])
        with self.assertRaisesRegex(batches.ValidationError, "Every family"):
            batches.prepare_import(self.root, self.manifest, production=False)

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
