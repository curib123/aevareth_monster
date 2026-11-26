import json
from hashlib import sha256
from pathlib import Path
import shutil
import tempfile
import unittest

from PIL import Image, ImageDraw

import monster_batches as batches
import monster_creator_import as creator
import monster_updates as updates


class ReviewedUpdateTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.staging = self.root / "staging"
        self.output = self.root / "tools/artwork/monster-batches/updates/fixture"
        self.mapping_path = self.root / "mapping.json"
        source = self.root / "inputs/Water/Common/Fixture.png"
        source.parent.mkdir(parents=True)
        Image.new("RGBA", (20, 20), (20, 40, 80, 255)).save(source)
        definition = self.root / batches.DEFINITIONS / "fixture.asset"
        definition.parent.mkdir(parents=True)
        refs, entries, stages = [], [], []
        for stage in range(1, 4):
            path = f"{batches.ART}/fixture/stage_{stage}/front.png"
            original = self.root / path
            original.parent.mkdir(parents=True)
            self.image(original, stage)
            guid = f"{stage:032x}"
            Path(str(original) + ".meta").write_text(f"guid: {guid}\nTextureImporter:\n  spriteMode: 1\n")
            refs.append(f"  - {{fileID: 21300000, guid: {guid}, type: 3}}\n")
            entries.append(dict(stage=stage, name="Original", artistNote="retain", inspection=dict(canonical=dict(width=1024, height=1024))))
            stages.append(dict(stage=stage, name=f"Updated {stage}", title="Reviewed fixture", targetSpritePath=path))
            generated = self.staging / "Water/Fixture" / f"stage-{stage}.png"
            generated.parent.mkdir(parents=True, exist_ok=True)
            self.image(generated, stage + 10)
            self.review(generated, stage)
            generated.with_suffix(".prompt.txt").write_text("Synthetic test artwork; no production visual certification.")
        definition.write_text("  Id: fixture\n  Element: 1\n  Type: 0\n  EvolutionFront:\n" + "".join(refs))
        Path(str(definition) + ".meta").write_text("guid: " + "f" * 32 + "\n")
        canonical = dict(production={}, unknownMetadata="retain", monsters=[dict(id="fixture", name="Original", element="water", stages=entries)])
        (self.root / batches.ART / "manifest.json").write_text(json.dumps(canonical))
        family = dict(familyId="fixture", gameElement="Water", elementEnum=1, monsterType="Common", sourcePath=str(source),
                      sourceRelativePath="Water/Common/Fixture.png", sourceElementFolder="Water", sourceSha256=batches.digest(source),
                      isNewFamily=False, definitionPath=definition.relative_to(self.root).as_posix(), displayName="Updated",
                      preserveDefinitionGuid="f" * 32, sourceSpecies="fixture creature", stages=stages)
        self.mapping_path.write_text(json.dumps(dict(inputRoot=str(self.root / "inputs"), families=[family])))

    @staticmethod
    def image(path, seed):
        image = Image.new("RGBA", (1024, 1024))
        ImageDraw.Draw(image).rectangle((100 + seed, 150, 850, 900 - seed), fill=(seed, 60, 120, 255))
        image.save(path)

    @staticmethod
    def review(image, stage):
        review = dict(sourceRelativePath="Water/Common/Fixture.png", stage=stage, approved=True, reviewer="synthetic fixture",
                      notes="Fixture flags only; this does not approve real monster artwork.", width=1024, height=1024,
                      sha256=batches.digest(image), **{flag: True for flag in updates.REVIEW_FLAGS})
        image.with_suffix(".review.json").write_text(json.dumps(review))

    def prepare(self):
        return updates.prepare(self.root, self.mapping_path, self.staging, self.output)

    def test_preparation_preserves_assets_metadata_and_accepted_pixel_bytes(self):
        before = {path: path.read_bytes() for path in (self.root / "Assets").rglob("*") if path.is_file()}
        plan = self.prepare()
        self.assertEqual(1, len(plan["families"]))
        for path, original in before.items():
            self.assertEqual(original, path.read_bytes())
        prepared = json.loads((self.output / "canonical-manifest.json").read_text())
        self.assertEqual("retain", prepared["unknownMetadata"])
        self.assertEqual("retain", prepared["monsters"][0]["stages"][0]["artistNote"])
        for stage in plan["families"][0]["stages"]:
            self.assertEqual((self.staging / "Water/Fixture" / f"stage-{stage['stage']}.png").read_bytes(),
                             (self.root / stage["acceptedPath"]).read_bytes())

    def test_missing_stage_blocks_the_whole_update_without_creating_output(self):
        (self.staging / "Water/Fixture/stage-3.png").unlink()
        with self.assertRaisesRegex(batches.ValidationError, "Missing generated"):
            self.prepare()
        self.assertFalse(self.output.exists())

    def test_art_only_update_preserves_unreviewed_forms_and_family_metadata(self):
        mapping = json.loads(self.mapping_path.read_text())
        family = mapping["families"][0]
        family.update(artOnly=True, stages=family["stages"][-1:])
        self.mapping_path.write_text(json.dumps(mapping))
        original = json.loads((self.root / batches.ART / "manifest.json").read_text())["monsters"][0]
        plan = self.prepare()
        updated = json.loads((self.output / "canonical-manifest.json").read_text())["monsters"][0]
        self.assertEqual([3], [stage["stage"] for stage in plan["families"][0]["stages"]])
        self.assertEqual(original["name"], updated["name"])
        self.assertEqual(original["stages"][:2], updated["stages"][:2])
        self.assertEqual(original["stages"][2]["name"], updated["stages"][2]["name"])
        self.assertIn("sha256", updated["stages"][2]["inspection"]["canonical"])

    def test_new_land_family_preserves_the_original_and_uses_distinct_terra_key(self):
        mapping = json.loads(self.mapping_path.read_text())
        family = mapping["families"][0]
        source = self.root / "inputs/Land/Common/Fixture.png"
        source.parent.mkdir(parents=True)
        shutil.copyfile(family["sourcePath"], source)
        shutil.copytree(self.staging / "Water", self.staging / "Land")
        family.update(familyId="new-fixture", gameElement="Land", elementEnum=10, isNewFamily=True,
                      definitionPath=f"{batches.DEFINITIONS}/new-fixture.asset", sourcePath=str(source),
                      sourceRelativePath="Land/Common/Fixture.png", sourceElementFolder="Land")
        for stage in family["stages"]:
            stage["targetSpritePath"] = f"{batches.ART}/new-fixture/stage_{stage['stage']}/front.png"
            review_path = self.staging / "Land/Fixture" / f"stage-{stage['stage']}.review.json"
            review = json.loads(review_path.read_text())
            review["sourceRelativePath"] = family["sourceRelativePath"]
            review_path.write_text(json.dumps(review))
        self.mapping_path.write_text(json.dumps(mapping))
        self.prepare()
        prepared = json.loads((self.output / "canonical-manifest.json").read_text())
        self.assertEqual(["fixture", "new-fixture"], [family["id"] for family in prepared["monsters"]])
        self.assertEqual("water", prepared["monsters"][0]["element"])
        self.assertEqual("terra", prepared["monsters"][1]["element"])
        self.assertFalse((self.root / batches.DEFINITIONS / "new-fixture.asset").exists())

    def test_tampered_pixels_and_missing_visual_reviews_are_rejected(self):
        review_path = self.staging / "Water/Fixture/stage-3.review.json"
        review = json.loads(review_path.read_text())
        review["anatomyReviewed"] = False
        review_path.write_text(json.dumps(review))
        with self.assertRaisesRegex(batches.ValidationError, "Full visual approval"):
            self.prepare()
        self.assertFalse(self.output.exists())
        review["anatomyReviewed"] = True
        review["sha256"] = "0" * 64
        review_path.write_text(json.dumps(review))
        with self.assertRaisesRegex(batches.ValidationError, "exact pixels"):
            self.prepare()

    def test_opaque_undersized_and_clipped_images_fail_native_quality_gate(self):
        path = self.root / "invalid.png"
        for size, box, message in (((1024, 1024), None, "transparent"), ((512, 512), (64, 64, 400, 400), "HD"),
                                   ((1024, 1024), (0, 50, 800, 900), "clipped")):
            with self.subTest(size=size, box=box):
                image = Image.new("RGBA", size, (60, 60, 60, 255) if box is None else (0, 0, 0, 0))
                if box:
                    ImageDraw.Draw(image).rectangle(box, fill=(30, 60, 90, 255))
                image.save(path)
                with self.assertRaisesRegex(batches.ValidationError, message):
                    updates.inspect_pixels(path)

    def test_near_opaque_provider_rounding_preserves_a_valid_transparent_sprite(self):
        path = self.staging / "Water/Fixture/stage-1.png"
        with Image.open(path) as original:
            image = original.copy()
        image.putalpha(image.getchannel("A").point(lambda value: 254 if value else 0))
        image.save(path)
        self.assertEqual([0, 254], updates.inspect_pixels(path)["alphaRange"])

    def test_existing_receipts_and_unsafe_targets_are_never_overwritten(self):
        self.output.mkdir(parents=True)
        with self.assertRaisesRegex(batches.ValidationError, "existing update receipt"):
            self.prepare()
        with self.assertRaisesRegex(batches.ValidationError, "outside|under"):
            updates.prepare(self.root, self.mapping_path, self.staging, self.root / "Assets/output")

    def creator_export(self, *, identity="sky-fixture", is_new=True):
        automation = self.root / "automation"
        references = automation / "references"
        references.mkdir(parents=True)
        master = references / "master_style.png"
        Image.new("RGBA", (20, 20)).save(master)
        master_hash = batches.digest(master)
        batches.write_json(references / "style_manifest.json", dict(version="2.0.0", sha256=master_hash,
            bytes=master.stat().st_size, format="PNG", mode="RGBA", width=20, height=20, alpha_range=[0, 0], require_exact_hash=True,
            reference_path="references/master_style.png"))
        config = automation / "config"
        config.mkdir()
        batches.write_json(config / "species.yaml", {"archetypes": [{"id": "manta_ray"}]})
        package = self.root / "export"
        package.mkdir()
        stages = []
        for number in range(1, 2 if is_new else 4):
            sprite = package / ("approved.png" if number == 1 else f"approved-{number}.png")
            self.image(sprite, 15 + number)
            stages.append(dict(stage=number, name="Test Stage", title="Test Title", path=sprite.name,
                               sha256=batches.digest(sprite), reviewPath=sprite.with_suffix(".review.json").name, pivot=[.5, .06]))
        preview = package / "lineup.png"
        Image.new("RGB", (20, 20)).save(preview)
        lineup = dict(reviewPolicyVersion=creator.REVIEW_POLICY_VERSION, referenceSha256=master_hash, score=9,
                      archetypeId="manta_ray",
                      scores=dict(aesthetics=9, anatomyAndSilhouette=9, cleanliness=9), passed=True, revisionStages=[],
                      reviewer="test fixture", notes="Synthetic test fixture only", reviewed="test fixture",
                      comparisonSha256=batches.digest(preview), archetypeCoherent=True, elementIntegrated=True,
                      aestheticallyCoherent=True, stageSha256={str(stage["stage"]): stage["sha256"] for stage in stages})
        if not is_new:
            lineup.update(naturalDevelopment=True, purposefulStageChanges=True, finalFormRefinementReviewed=True)
            lineup["scores"].update(evolutionLogic=9, identityContinuity=9, stageDifferentiation=9, finalFormRefinement=9)
        lineup_hash = sha256((json.dumps(lineup, ensure_ascii=False, indent=2, sort_keys=True) + "\n").encode("utf-8")).hexdigest()
        for stage in stages:
            review = package / stage["reviewPath"]
            flags = dict.fromkeys(creator.REVIEW_FLAGS, True)
            if stage["stage"] == 3:
                flags[creator.FINAL_REVIEW_FLAG] = True
            batches.write_json(review, dict(approved=True, passed=True, reviewer="test fixture", visualReviewer="test fixture",
                authorization="test fixture only", notes="Synthetic test fixture only", score=9, stage=stage["stage"], width=1024,
                height=1024, referenceSha256=master_hash, sha256=stage["sha256"], reviewPolicyVersion=creator.REVIEW_POLICY_VERSION,
                familyReviewSha256=lineup_hash, comparisonSha256="a" * 64, scores=dict.fromkeys(creator.STAGE_WEIGHTS, 9), **flags))
            stage["reviewSha256"] = batches.digest(review)
        batches.write_json(package / "manifest.json", dict(schemaVersion=1, styleVersion="2.0.0", referenceSha256=master_hash,
            reviewPolicyVersion=creator.REVIEW_POLICY_VERSION,
            families=[dict(familyId=identity, displayName="Test Import", description="Synthetic test fixture only",
                           worldId="tideglass-coast", gameElement="Water", monsterType="Common", isNewFamily=is_new,
                           archetypeId="manta_ray", lineupReview=lineup, lineupPreviewPath=preview.name, stages=stages)]))
        return package, automation, master

    def test_creator_export_prepares_one_stage_addition_without_writing_assets(self):
        package, automation, _ = self.creator_export()
        before = {path: path.read_bytes() for path in (self.root / "Assets").rglob("*") if path.is_file()}
        plan = creator.prepare(self.root, package, automation, self.output)
        self.assertEqual(2, plan["schemaVersion"])
        self.assertEqual(creator.REVIEW_POLICY_VERSION, plan["reviewPolicyVersion"])
        family = plan["families"][0]
        self.assertEqual("manta_ray", family["archetypeId"])
        receipt = self.root / family["lineupReviewPath"]
        self.assertEqual(family["lineupReviewSha256"], batches.digest(receipt))
        self.assertEqual(creator.read_json(receipt)["comparisonSha256"], batches.digest(self.root / family["lineupPreviewPath"]))
        self.assertFalse(plan["allowReplacement"])
        self.assertEqual([.5, .06], plan["families"][0]["stages"][0]["pivot"])
        updated = creator.read_json(self.output / "canonical-manifest.json")["monsters"][-1]
        self.assertEqual(("sky-fixture", 1, "tideglass-coast"), (updated["id"], updated["finalStage"], updated["worldId"]))
        self.assertEqual(before, {path: path.read_bytes() for path in (self.root / "Assets").rglob("*") if path.is_file()})

    def test_creator_export_prepares_read_only_preflight_without_replacement_authorization(self):
        package, automation, master = self.creator_export(identity="fixture", is_new=False)
        plan = creator.prepare(self.root, package, automation, self.output)
        self.assertFalse(plan["allowReplacement"])
        self.assertTrue(plan["families"][0]["artOnly"])
        authorized = creator.prepare(self.root, package, automation, self.output.with_name("authorized"), allow_replacement=True)
        self.assertTrue(authorized["allowReplacement"])
        Image.new("RGBA", (20, 20), (13, 17, 20, 255)).save(master)
        with self.assertRaisesRegex(batches.ValidationError, "master artwork checksum"):
            creator.prepare(self.root, package, automation, self.output.with_name("wrong-master"))

    def test_creator_export_refuses_tampered_review_and_path_traversal(self):
        package, automation, _ = self.creator_export()
        review = package / "approved.review.json"
        value = creator.read_json(review)
        value["textureReviewed"] = False
        batches.write_json(review, value)
        manifest = package / "manifest.json"
        export = creator.read_json(manifest)
        stage = export["families"][0]["stages"][0]
        stage["reviewSha256"] = batches.digest(review)
        batches.write_json(manifest, export)
        with self.assertRaisesRegex(batches.ValidationError, "visual review"):
            creator.prepare(self.root, package, automation, self.output)
        stage["path"] = "../mapping.json"
        batches.write_json(manifest, export)
        with self.assertRaisesRegex(batches.ValidationError, "out-of-package"):
            creator.prepare(self.root, package, automation, self.output)

    def test_creator_export_refuses_unapproved_lineup_archetype_and_old_policy(self):
        package, automation, _ = self.creator_export(identity="fixture", is_new=False)
        manifest = package / "manifest.json"
        export = creator.read_json(manifest)
        family = export["families"][0]
        family["lineupReview"]["finalFormRefinementReviewed"] = False
        batches.write_json(manifest, export)
        with self.assertRaisesRegex(batches.ValidationError, "whole-family lineup review"):
            creator.prepare(self.root, package, automation, self.output)
        family["lineupReview"]["finalFormRefinementReviewed"] = True
        family["archetypeId"] = "unapproved"
        batches.write_json(manifest, export)
        with self.assertRaisesRegex(batches.ValidationError, "whole-family lineup review"):
            creator.prepare(self.root, package, automation, self.output)
        export.pop("reviewPolicyVersion")
        batches.write_json(manifest, export)
        with self.assertRaisesRegex(batches.ValidationError, "mismatched Monster Creator export"):
            creator.prepare(self.root, package, automation, self.output)
        self.assertFalse(self.output.exists())


if __name__ == "__main__":
    unittest.main()
