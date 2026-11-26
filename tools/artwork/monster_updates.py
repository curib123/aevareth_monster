"""Prepare reviewed family replacements/additions for explicit Unity admission.

This tool only writes outside Assets. It never enlarges, redraws or cleans pixels.
"""
from __future__ import annotations

import argparse
import copy
import json
from pathlib import Path
import re
import shutil

from PIL import Image

import monster_batches as batches


REVIEW_FLAGS = ("identityReviewed", "anatomyReviewed", "facingReviewed", "progressionReviewed",
                "lightBackgroundReviewed", "darkBackgroundReviewed")
MONSTER_TYPES = {"Common": 0, "Rare": 1, "Legendary": 2, "AncientGuardian": 3}
ELEMENTS = {"Grass": 0, "Water": 1, "Fire": 2, "Air": 3, "Electric": 4, "Ice": 5,
            "Light": 6, "Dark": 7, "Poison": 8, "Psychic": 9, "Land": 10,
            "Dragonic": 11, "Mythic": 12, "Metal": 13, "Crystal": 14, "Wood": 15,
            "Glass": 16, "Hybrid": 17, "Tech": 18}


def inspect_pixels(path, allow_canonical_canvas=False):
    with Image.open(path) as image:
        batches.require(image.format == "PNG" and image.mode == "RGBA", f"Not an RGBA PNG: {path}")
        batches.require(min(image.size) >= 1024 or (allow_canonical_canvas and image.size == (768, 1024)),
                        f"Native HD sprite required; never upscale: {path}")
        alpha = image.getchannel("A")
        histogram = alpha.histogram()
        batches.require(histogram[0] >= image.width * image.height * .1 and sum(histogram[250:]) > 100,
                        f"Real transparent surroundings and opaque anatomy required: {path}")
        bounds = alpha.point(lambda value: 255 if value > 16 else 0).getbbox()
        retained = alpha.point(lambda value: 255 if value > 8 else 0).getbbox()
        batches.require(retained is not None and min(retained[0], retained[1], image.width - retained[2],
                        image.height - retained[3]) >= 32, f"Empty or clipped silhouette: {path}")
        return dict(width=image.width, height=image.height, mode=image.mode,
                    alphaRange=list(alpha.getextrema()), transparentFraction=histogram[0] / (image.width * image.height),
                    visibleBounds=list(bounds), sha256=batches.digest(path))


def make_plan(root, canonical_path, schema_version=1, **fields):
    return dict(schemaVersion=schema_version, canonicalManifestSha256=batches.digest(canonical_path),
                families=[], protectedDefinitions=[
                    dict(path=definition.relative_to(root).as_posix(), sha256=batches.digest(definition))
                    for definition in sorted((root / batches.DEFINITIONS).glob("*.asset"))
                ], **fields)


def finish_plan(root, output_path, plan, updated, copies):
    sizes = {}
    batches.require(len({family["name"].casefold() for family in updated["monsters"]}) == len(updated["monsters"]),
                    "Updated names collide with retained family names")
    for family in updated["monsters"]:
        for stage in family["stages"]:
            details = stage["inspection"]["canonical"]
            key = f"{details['width']}x{details['height']}"
            sizes[key] = sizes.get(key, 0) + 1
    total = sum(sizes.values())
    updated["production"].update(familyCount=len(updated["monsters"]), targetStageCount=total,
                                 targetSpriteCount=total, readySpriteCount=total, pendingSpriteCount=0,
                                 readyFamilyCount=len(updated["monsters"]), nativeSizes=sizes, complete=False,
                                 migrationStatus="reviewed-update-awaiting-native-validation")
    # Publish all receipts together, leaving no importable plan if staging fails.
    temporary = output_path.with_name(output_path.name + ".staging")
    temporary.mkdir(parents=True)
    try:
        for source, destination in copies:
            staged = temporary / destination.relative_to(output_path)
            staged.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source, staged)
            batches.require(batches.digest(source) == batches.digest(staged), "Copy changed reviewed input bytes")
        prepared = temporary / "canonical-manifest.json"
        batches.write_json(prepared, updated)
        plan.update(preparedCanonicalManifestPath=(output_path / prepared.name).relative_to(root).as_posix(),
                    preparedCanonicalManifestSha256=batches.digest(prepared))
        batches.write_json(temporary / "import-plan.json", plan)
        batches.require(not output_path.exists(), "Preserve the existing update receipt")
        temporary.rename(output_path)
    finally:
        if temporary.exists():
            shutil.rmtree(temporary)
    return plan


def prepare(root, mapping_path, staging_path, output_path):
    root = root.resolve()
    mapping_path, staging_path, output_path = (path.resolve() for path in (mapping_path, staging_path, output_path))
    batches.require(output_path.is_relative_to((root / "tools/artwork/monster-batches/updates").resolve()),
                    "Update output must be under tools/artwork/monster-batches/updates")
    batches.require(not output_path.exists(), "Preserve the existing update receipt; use a fresh output directory")
    mapping = json.loads(mapping_path.read_text(encoding="utf-8-sig"))
    families = mapping["families"]
    batches.require(families and len({family["familyId"] for family in families}) == len(families),
                    "The reviewed update needs unique family IDs")
    canonical_path = root / batches.ART / "manifest.json"
    canonical = json.loads(canonical_path.read_text(encoding="utf-8-sig"))
    updated = copy.deepcopy(canonical)
    existing = {family["id"]: family for family in updated["monsters"]}
    names = {family["displayName"] for family in families}
    batches.require(len(names) == len(families), "Each updated family needs a distinct display name")
    plan = make_plan(root, canonical_path)
    copies = [(mapping_path, output_path / "mapping.json")]
    sprite_hashes = set()
    for family in families:
        identity = family["familyId"]
        batches.require(re.fullmatch(r"[a-z0-9][a-z0-9-]*", identity) is not None, "Unsafe family ID")
        element = family["gameElement"]
        batches.require(element in ELEMENTS and family["elementEnum"] == ELEMENTS[element], "Element mapping mismatch: " + identity)
        batches.require(family["monsterType"] in MONSTER_TYPES, "Invalid monster classification")
        source_relative = Path(family["sourceRelativePath"])
        batches.require(not source_relative.is_absolute() and ".." not in source_relative.parts, "Unsafe source path")
        batches.require(len(source_relative.parts) == 3 and source_relative.parts[0] == family["sourceElementFolder"] and
                        source_relative.parts[1] == family["monsterType"] and
                        ("Grass" if source_relative.parts[0] == "Nature" else source_relative.parts[0]) == element,
                        "Source element/classification does not match its target")
        source = Path(family["sourcePath"])
        batches.require(source.resolve() == (Path(mapping["inputRoot"]) / source_relative).resolve(),
                        "Source is outside its audited element/category mapping")
        batches.require(batches.digest(source) == family["sourceSha256"], "Source changed since visual audit: " + identity)
        is_new = family["isNewFamily"]
        art_only = family.get("artOnly", False)
        batches.require(not (is_new and art_only), "A new family requires a complete definition")
        world_id = family.get("worldId", "")
        guardian_world_id = family.get("guardianWorldId", "")
        learnset = family.get("learnsetElement")
        batches.require(not world_id or (is_new and family["monsterType"] == "Common" and
                        re.fullmatch(r"[a-z0-9][a-z0-9-]*", world_id) and learnset in ELEMENTS),
                        "A world assignment requires a new Common family, a world ID and an existing learnset element")
        batches.require(not guardian_world_id or (not world_id and not art_only and family["monsterType"] == "AncientGuardian"
                        and re.fullmatch(r"[a-z0-9][a-z0-9-]*", guardian_world_id) and learnset in ELEMENTS),
                        "A Guardian assignment requires a complete family, a world ID and an existing learnset element")
        definition_relative = f"{batches.DEFINITIONS}/{identity}.asset"
        batches.require(family["definitionPath"] == definition_relative, "Unexpected definition target")
        definition = root / definition_relative
        batches.require((identity not in existing and not definition.exists() and not Path(str(definition) + ".meta").exists())
                        if is_new else identity in existing and definition.exists(), "Addition/replacement target mismatch: " + identity)
        item = dict(id=identity, name=family["displayName"], element=ELEMENTS[element],
                    type=MONSTER_TYPES[family["monsterType"]], isNew=is_new, artOnly=art_only,
                    definitionPath=definition_relative, stages=[],
                    description=f"{family['displayName']} is a {family['sourceSpecies']} of the {element.lower()} element, growing through three distinct forms.")
        if world_id:
            item.update(worldId=world_id, learnsetElement=ELEMENTS[learnset])
        if guardian_world_id:
            item.update(guardianWorldId=guardian_world_id, learnsetElement=ELEMENTS[learnset])
        if not is_new:
            item["definitionGuid"] = batches.meta_guid(Path(str(definition) + ".meta"))
            batches.require(item["definitionGuid"] == family["preserveDefinitionGuid"], "Definition GUID changed: " + identity)
            item["definitionSha256"] = batches.digest(definition)
            text = definition.read_text(encoding="utf-8-sig")
            batches.require(int(batches.scalar(text, "Element")) == item["element"] and
                            int(batches.scalar(text, "Type", "0")) == item["type"], "Existing gameplay classification changed")
            refs = batches.reference_array(text, "EvolutionFront")
            batches.require(len(refs) == 3, "Retain the three supported forms")
        record = existing[identity] if not is_new else dict(id=identity, finalStage=3, ready=True, stages=[])
        if not art_only:
            record.update(name=item["name"], type=family["monsterType"],
                          identitySource=(output_path / "sources" / source_relative).relative_to(root).as_posix())
        if is_new:
            # Historical "land" entries are Grass. "terra" names the distinct Land enum without migrating old IDs.
            record["element"] = "terra" if element == "Land" else element.lower()
            if world_id:
                record["worldId"] = world_id
                provenance = Path("tools/artwork/common-world-families") / (world_id + ".png")
                batches.require(batches.digest(root / provenance) == family["sourceSha256"],
                                "World artwork must match its retained source sheet: " + world_id)
                record["identitySource"] = provenance.as_posix()
        if guardian_world_id:
            provenance = Path("tools/artwork/guardian-world-families") / (guardian_world_id + ".png")
            batches.require(batches.digest(root / provenance) == family["sourceSha256"],
                            "Guardian artwork must match its retained source sheet: " + guardian_world_id)
            record.update(guardianWorldId=guardian_world_id, identitySource=provenance.as_posix())
        stages = sorted(family["stages"], key=lambda stage: stage["stage"])
        numbers = [stage["stage"] for stage in stages]
        batches.require((bool(numbers) and numbers == sorted(set(numbers) & set(range(1, 4))))
                        if art_only else numbers == [1, 2, 3], "Invalid reviewed stage mapping")
        for stage in stages:
            number = stage["stage"]
            stem = staging_path / family["sourceElementFolder"] / source_relative.stem / f"stage-{number}"
            image_path, review_path, prompt_path = Path(str(stem) + ".png"), Path(str(stem) + ".review.json"), Path(str(stem) + ".prompt.txt")
            batches.require(all(path.is_file() for path in (image_path, review_path, prompt_path)),
                            f"Missing generated image, review or prompt: {identity}/{number}")
            review = json.loads(review_path.read_text(encoding="utf-8-sig"))
            pixels = inspect_pixels(image_path, allow_canonical_canvas=not is_new or bool(world_id or guardian_world_id))
            batches.require(review.get("approved") is True and all(review.get(flag) is True for flag in REVIEW_FLAGS),
                            f"Full visual approval required: {identity}/{number}")
            batches.require(review.get("sourceRelativePath") == source_relative.as_posix() and review.get("stage") == number and
                            review.get("sha256") == pixels["sha256"] and review.get("width") == pixels["width"] and
                            review.get("height") == pixels["height"] and review.get("reviewer") and review.get("notes"),
                            f"Review does not identify these exact pixels: {identity}/{number}")
            batches.require(pixels["sha256"] not in sprite_hashes, "Repeated stage artwork: " + identity)
            sprite_hashes.add(pixels["sha256"])
            target = f"{batches.ART}/{identity}/stage_{number}/front.png"
            batches.require(stage["targetSpritePath"] == target, "Unsafe or mismapped sprite target")
            accepted = output_path / "accepted" / identity / f"stage-{number}.png"
            saved_review = accepted.with_suffix(".review.json")
            form = dict(stage=number, name=stage["name"], title=stage["title"],
                        acceptedPath=accepted.relative_to(root).as_posix(), acceptedSha256=pixels["sha256"],
                        acceptedWidth=pixels["width"], acceptedHeight=pixels["height"],
                        reviewPath=saved_review.relative_to(root).as_posix(), reviewSha256=batches.digest(review_path),
                        front=dict(path=target, width=pixels["width"], height=pixels["height"]))
            if not is_new:
                local_id, guid = refs[number - 1]
                form["front"] = batches.source_record(root, root / target, local_id, guid)
            else:
                batches.require(not (root / target).exists() and not (root / (target + ".meta")).exists(),
                                "New sprite target already exists: " + target)
            item["stages"].append(form)
            sprite_name = f"{identity}_Stage{number:02d}"
            pixels.update(asset=target, spriteName=sprite_name)
            entry = record["stages"][number - 1] if not is_new else dict(stage=number, isFinal=number == 3, evolvesTo=number + 1 if number < 3 else None)
            if not art_only:
                entry.update(name=stage["name"], title=stage["title"], ready=True,
                             assets={view: target for view in ("front", "back", "canonical")})
            entry["inspection"] = {view: dict(entry.get("inspection", {}).get(view, {}), **pixels)
                                   for view in ("front", "back", "canonical")}
            if is_new:
                record["stages"].append(entry)
            copies.extend(((image_path, accepted), (review_path, saved_review), (prompt_path, accepted.with_suffix(".prompt.txt"))))
        plan["families"].append(item)
        if is_new:
            updated["monsters"].append(record)
        copies.append((source, output_path / "sources" / source_relative))
    return finish_plan(root, output_path, plan, updated, copies)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mapping", type=Path, required=True)
    parser.add_argument("--staging", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    plan = prepare(batches.ROOT, args.mapping, args.staging, args.output)
    print(f"Prepared {len(plan['families'])} reviewed families; Unity assets remain unchanged.")


if __name__ == "__main__":
    main()
