"""Prepare a Monster Creator export for the existing Unity reviewed-family importer."""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
import re

from PIL import Image

import monster_batches as batches
import monster_updates as updates


REVIEW_FLAGS = updates.REVIEW_FLAGS + ("textureReviewed", "styleReviewed", "elementReviewed",
                                       "fullSilhouetteReviewed", "noTextReviewed", "originalityReviewed")
ID = re.compile(r"[a-z0-9][a-z0-9-]*")
SHA256 = re.compile(r"[0-9a-f]{64}")


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def contained_file(directory, relative):
    path = directory / relative
    batches.require(not Path(relative).is_absolute() and path.resolve().is_relative_to(directory) and path.is_file(),
                    f"Missing or out-of-package input: {relative}")
    return path


def prepare(root, package_path, automation_path, output_path, *, allow_replacement=False):
    root, package, automation, output = (path.resolve() for path in (root, package_path, automation_path, output_path))
    batches.require(output.is_relative_to((root / "tools/artwork/monster-batches/updates").resolve())
                    and output != (root / "tools/artwork/monster-batches/updates").resolve(),
                    "Update output must be a child of tools/artwork/monster-batches/updates")
    batches.require(not output.exists(), "Preserve the existing update receipt; use a fresh output directory")

    style = read_json(automation / "references/style_manifest.json")
    master = contained_file(automation, "references/master_style.png")
    master_hash = style["sha256"]
    batches.require(style["reference_path"] == "references/master_style.png" and style["require_exact_hash"] is True
                    and SHA256.fullmatch(master_hash) and batches.digest(master) == master_hash
                    and master.stat().st_size == style["bytes"], "Approved master artwork checksum or size differs")
    with Image.open(master) as image:
        batches.require(image.format == "PNG" and image.mode == style["mode"] and image.size == (style["width"], style["height"]),
                        "Approved master artwork does not match its manifest")

    manifest = contained_file(package, "manifest.json")
    exported = read_json(manifest)
    families = exported["families"]
    batches.require(exported["schemaVersion"] == 1 and exported["referenceSha256"] == master_hash
                    and exported["styleVersion"] == style["version"] and families, "Invalid or mismatched Monster Creator export")
    batches.require(len({family["familyId"] for family in families}) == len(families), "Duplicate exported family ID")
    canonical_path = root / batches.ART / "manifest.json"
    canonical = read_json(canonical_path)
    existing = {family["id"]: family for family in canonical["monsters"]}
    reference_path = output / "master_style.png"
    plan = updates.make_plan(root, canonical_path, 2, referenceSha256=master_hash,
                             referencePath=reference_path.relative_to(root).as_posix(), allowReplacement=allow_replacement)
    copies = [(manifest, output / "export-manifest.json"), (master, reference_path)]
    sprite_hashes = set()

    for family in families:
        identity, element, role = (family[key] for key in ("familyId", "gameElement", "monsterType"))
        world, name, description = (family[key] for key in ("worldId", "displayName", "description"))
        batches.require(ID.fullmatch(identity) and ID.fullmatch(world) and name.strip() and description.strip()
                        and element in updates.ELEMENTS and role in ("Common", "Legendary", "AncientGuardian"),
                        f"Invalid family identity, world or classification: {identity}")
        is_new = family["isNewFamily"]
        batches.require(type(is_new) is bool and is_new == (identity not in existing), f"Existing family status changed: {identity}")
        definition = root / batches.DEFINITIONS / f"{identity}.asset"
        definition_meta = definition.with_suffix(".asset.meta")
        batches.require((not definition.exists() and not definition_meta.exists()) if is_new
                        else definition.is_file() and definition_meta.is_file(), f"Definition target changed: {identity}")
        item = dict(id=identity, name=name, description=description, element=updates.ELEMENTS[element],
                    type=updates.MONSTER_TYPES[role], isNew=is_new, artOnly=not is_new, worldId=world,
                    definitionPath=definition.relative_to(root).as_posix(), stages=[])
        if "learnsetElement" in family:
            batches.require(family["learnsetElement"] in updates.ELEMENTS, f"Invalid learnset element: {identity}")
            item["hasLearnsetElement"] = True
            item["learnsetElement"] = updates.ELEMENTS[family["learnsetElement"]]
        stages = family["stages"]
        numbers = [stage["stage"] for stage in stages]
        batches.require(numbers and numbers == sorted(set(numbers)) and all(type(number) is int and 1 <= number <= 3 for number in numbers)
                        and (not is_new or numbers == list(range(1, len(stages) + 1)))
                        and (not is_new or role != "AncientGuardian" or numbers == [1, 2, 3]),
                        f"Invalid evolution mapping: {identity}")
        if is_new:
            record = dict(id=identity, name=name, element="terra" if element == "Land" else element.lower(), type=role, worldId=world,
                          finalStage=len(stages), ready=True, stages=[],
                          identitySource=(output / "export-manifest.json").relative_to(root).as_posix())
        else:
            record = existing[identity]
            definition_text = definition.read_text(encoding="utf-8-sig")
            item.update(definitionGuid=batches.meta_guid(definition_meta), definitionSha256=batches.digest(definition))
            refs = batches.reference_array(definition_text, "EvolutionFront")
            batches.require(len(refs) == len(record["stages"]) and max(numbers) <= len(refs)
                            and int(batches.scalar(definition_text, "Element")) == item["element"]
                            and int(batches.scalar(definition_text, "Type", "0")) == item["type"],
                            f"Preserve existing classification and evolution stages: {identity}")

        for stage in stages:
            number = stage["stage"]
            sprite = contained_file(package, stage["path"])
            receipt = contained_file(package, stage["reviewPath"])
            review = read_json(receipt)
            pixels = updates.inspect_pixels(sprite, allow_canonical_canvas=True)
            batches.require(pixels["sha256"] == stage["sha256"] == review["sha256"] and batches.digest(receipt) == stage["reviewSha256"]
                            and review["referenceSha256"] == master_hash and review["stage"] == number
                            and review["width"] == pixels["width"] and review["height"] == pixels["height"]
                            and review["approved"] is True and 9 <= review["score"] <= 10
                            and all(review.get(flag) is True for flag in REVIEW_FLAGS)
                            and all(isinstance(review.get(key), str) and review[key].strip()
                                    for key in ("reviewer", "visualReviewer", "notes", "authorization")),
                            f"Full human approval and exact-pixel visual review required: {identity}/{number}")
            pivot = stage["pivot"]
            batches.require(len(pivot) == 2 and all(isinstance(value, (int, float)) and math.isfinite(value) and 0 <= value <= 1 for value in pivot),
                            f"Invalid sprite pivot: {identity}/{number}")
            batches.require(pixels["sha256"] not in sprite_hashes, "Repeated evolution artwork")
            sprite_hashes.add(pixels["sha256"])
            accepted = output / "accepted" / identity / f"stage-{number}.png"
            saved_review = accepted.with_suffix(".review.json")
            target = f"{batches.ART}/{identity}/stage_{number}/front.png"
            front = dict(path=target, width=pixels["width"], height=pixels["height"])
            if is_new:
                batches.require(not (root / target).exists() and not (root / (target + ".meta")).exists(),
                                "New sprite target exists: " + target)
            else:
                local_id, guid = refs[number - 1]
                front = batches.source_record(root, root / target, local_id, guid)
            item["stages"].append(dict(stage=number, name=stage["name"], title=stage["title"], pivot=pivot, front=front,
                                       acceptedPath=accepted.relative_to(root).as_posix(), acceptedSha256=pixels["sha256"],
                                       acceptedWidth=pixels["width"], acceptedHeight=pixels["height"],
                                       reviewPath=saved_review.relative_to(root).as_posix(), reviewSha256=stage["reviewSha256"]))
            copies.extend(((sprite, accepted), (receipt, saved_review)))
            if is_new:
                final = number == len(stages)
                entry = dict(stage=number, name=stage["name"], title=stage["title"], isFinal=final,
                             evolvesTo=None if final else number + 1, ready=True,
                             assets={view: target for view in ("front", "back", "canonical")})
                record["stages"].append(entry)
            else:
                entry = record["stages"][number - 1]
            pixels.update(asset=target, spriteName=f"{identity}_Stage{number:02d}")
            entry["inspection"] = {view: dict(entry.get("inspection", {}).get(view, {}), **pixels)
                                   for view in ("front", "back", "canonical")}
        if is_new:
            canonical["monsters"].append(record)
        plan["families"].append(item)
    return updates.finish_plan(root, output, plan, canonical, copies)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", type=Path, required=True)
    parser.add_argument("--automation", type=Path, default=batches.ROOT.parent / "monster_creator_automation")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--allow-replacement", action="store_true", help="Use only with explicit owner authorization for the listed production replacements")
    args = parser.parse_args()
    try:
        plan = prepare(batches.ROOT, args.package, args.automation, args.output, allow_replacement=args.allow_replacement)
    except (batches.ValidationError, OSError, ValueError, KeyError, TypeError) as error:
        parser.exit(1, f"Monster Creator import preparation failed: {error}\n")
    print(f"Prepared {len(plan['families'])} approved families at {args.output / 'import-plan.json'}. Unity assets remain unchanged.")
    if not plan["allowReplacement"] and any(not family["isNew"] for family in plan["families"]):
        print("Unity preflight is available. Applying existing pixel changes requires explicit owner authorization.")


if __name__ == "__main__":
    main()
