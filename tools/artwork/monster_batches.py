"""Audit, prepare and validate complete-family monster artwork batches.

This offline tool never changes Unity assets. Generated sheets become eligible
for the explicit Editor migration only after automated checks AND visual review.
Requires Python 3.10+ and Pillow; use --help for the command-line contract.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import sys

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
ART = "Assets/_Aevareth_Monster_Realm/Art/Monsters"
DEFINITIONS = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters"
OUTPUT = "tools/artwork/monster-batches"
MANIFEST = OUTPUT + "/manifest.json"
MIN_CELL = 768
ALPHA_NOISE_MAX = 8
VISIBLE_ALPHA_MIN = 16
TYPE_NAMES = ("Common", "Rare", "Legendary", "AncientGuardian")
REF = re.compile(r"\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: 3\}")


class ValidationError(ValueError):
    """Input is incomplete or unsafe to admit into the production catalog."""


def require(condition, message):
    if not condition:
        raise ValidationError(message)


def digest(path: Path) -> str:
    with path.open("rb") as stream:
        result = hashlib.sha256()
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            result.update(chunk)
        return result.hexdigest()


def object_digest(value) -> str:
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":")).encode()).hexdigest()


def inside(root: Path, relative: str) -> Path:
    require(isinstance(relative, str) and relative and not Path(relative).is_absolute(),
            "Expected a nonempty project-relative path: " + str(relative))
    path = (root / relative).resolve()
    require(path.is_relative_to(root.resolve()), "Path escapes the project: " + relative)
    return path


def write_json(path: Path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(path.suffix + ".tmp")
    temporary.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    temporary.replace(path)


def scalar(text: str, name: str, default=None):
    match = re.search(r"^  " + re.escape(name) + r": (.*)$", text, re.MULTILINE)
    return match.group(1).strip() if match else default


def field_blocks(text: str) -> dict[str, str]:
    """Read top-level Unity serialized fields without interpreting YAML tags."""
    matches = list(re.finditer(r"^  ([A-Za-z_]\w*):", text, re.MULTILINE))
    return {match.group(1): text[match.start():matches[i + 1].start() if i + 1 < len(matches) else len(text)]
            for i, match in enumerate(matches)}


def reference_array(text: str, field: str):
    block = field_blocks(text).get(field, "")
    result = [(int(match[0]), match[1]) for match in REF.findall(block)]
    require(result, "Missing/non-reference sprite array: " + field)
    require(len(result) == len(re.findall(r"^  - ", block, re.MULTILINE)),
            "Null or malformed reference in " + field)
    return result


def meta_guid(meta: Path):
    match = re.search(r"^guid: ([0-9a-f]{32})$", meta.read_text(encoding="utf-8-sig"), re.MULTILINE)
    require(match, "Missing Unity GUID: " + str(meta))
    return match.group(1)


def sprite_rect(meta_text: str, file_id: int, width: int, height: int):
    mode = int(scalar(meta_text, "spriteMode", "0"))
    if mode == 1:
        require(file_id == 21300000, "Single sprite has an unexpected local object ID")
        return dict(x=0, y=0, width=width, height=height)
    require(mode == 2, "Referenced texture is not an imported sprite")
    for block in re.split(r"^    - serializedVersion:", meta_text, flags=re.MULTILINE)[1:]:
        identity = re.search(r"^      internalID: (-?\d+)$", block, re.MULTILINE)
        if not identity or int(identity.group(1)) != file_id:
            continue
        values = {}
        for key in ("x", "y", "width", "height"):
            match = re.search(r"^        " + key + r": ([\d.]+)$", block, re.MULTILINE)
            require(match, "Incomplete imported sprite rectangle")
            number = float(match.group(1))
            require(number.is_integer(), "Sprite pixel rectangle must use integer coordinates")
            values[key] = int(number)
        require(values["width"] > 0 and values["height"] > 0 and values["x"] >= 0 and values["y"] >= 0
                and values["x"] + values["width"] <= width and values["y"] + values["height"] <= height,
                "Sprite rectangle is outside its source PNG")
        return values
    raise ValidationError("Referenced sprite local object ID not found: " + str(file_id))


def source_record(root: Path, path: Path, file_id: int, guid: str):
    meta = Path(str(path) + ".meta")
    with Image.open(path) as image:
        require(image.format == "PNG" and image.mode == "RGBA", "Source must be an RGBA PNG: " + str(path))
        width, height = image.size
    return dict(path=path.relative_to(root).as_posix(), guid=guid, fileId=file_id,
                sha256=digest(path), metaSha256=digest(meta), width=width, height=height,
                bytes=path.stat().st_size,
                rect=sprite_rect(meta.read_text(encoding="utf-8-sig"), file_id, width, height))


def make_batches(families: list[dict], cell_size=MIN_CELL, families_per_batch=20):
    require(cell_size >= MIN_CELL and cell_size % 16 == 0,
            "Cell size must be a multiple of 16 and at least 768 pixels; never upscale generated artwork")
    require(families_per_batch == 20, "Production masters group exactly twenty complete families")
    require(len(families) >= 2, "At least two families are required for multi-family production")
    groups = [families[i:i + families_per_batch] for i in range(0, len(families), families_per_batch)]
    if len(groups[-1]) == 1:
        groups[-2].extend(groups.pop())
    result = []
    for index, group in enumerate(groups, 1):
        batch_id = f"batch-{index:03d}"
        # Native source tiles preserve detail when a provider cannot emit the UHD master.
        ordered = []
        rotated = []
        for family_index, family in enumerate(group):
            stages = family["stages"]
            offset = (family_index * 2) % len(stages)
            rotated.append(stages[offset:] + stages[:offset])
        for position in range(max(family["stageCount"] for family in group)):
            for family, stages in zip(group, rotated):
                if position < len(stages):
                    ordered.append((family, stages[position]))
        cells, sheets = [], []
        cell_height = max(1024, cell_size)
        for sheet_index, start in enumerate(range(0, len(ordered), 2), 1):
            selected = ordered[start:start + 2]
            sheet_id = f"master-{index:02d}-tile-{sheet_index:03d}"
            sheets.append(dict(id=sheet_id, status="pending",
                               layout=dict(columns=len(selected), rows=1, cellWidth=cell_size, cellHeight=cell_height,
                                           width=len(selected) * cell_size, height=cell_height, coordinateOrigin="top-left"),
                               referenceSheetPath=f"{OUTPUT}/references/{sheet_id}.png",
                               promptPath=f"{OUTPUT}/prompts/{sheet_id}.txt",
                               generatedSheetPath=None, generatedSheetSha256=None, review=None, qa=None))
            for column, (family, stage) in enumerate(selected):
                family_position = group.index(family)
                slots = 5
                master_column = (family_position % 2) * slots + stage["stage"] - 1
                master_row = family_position // 2
                cells.append(dict(familyId=family["id"], stage=stage["stage"], spriteName=stage["spriteName"],
                                  sheetId=sheet_id, column=column, row=0,
                                  rect=dict(x=column * cell_size, y=0, width=cell_size, height=cell_height),
                                  masterColumn=master_column, masterRow=master_row,
                                  masterRect=dict(x=master_column * cell_size, y=master_row * cell_height,
                                                  width=cell_size, height=cell_height),
                                  sourcePath=stage["front"]["path"], acceptedSpritePath=None, acceptedSpriteSha256=None))
        columns, rows = 10, math.ceil(len(group) / 2)
        result.append(dict(id=batch_id, familyIds=[f["id"] for f in group], spriteCount=len(cells),
                           defaultFacing="Left", status="pending", cells=cells, sheets=sheets, review=None,
                           layout=dict(columns=columns, rows=rows, cellWidth=cell_size, cellHeight=cell_height,
                                       width=columns * cell_size, height=rows * cell_height, coordinateOrigin="top-left"),
                           referenceSheetPath=f"{OUTPUT}/references/master-{index:02d}-native-reference.png",
                           promptPath=f"{OUTPUT}/prompts/master-{index:02d}.txt",
                           generatedSheetPath=None, generatedSheetSha256=None, masterOrigin=None, qa=None,
                           verifiedMasterSha256=None))
    return result


def audit(root: Path, cell_size=MIN_CELL, families_per_batch=20, production=True):
    root = root.resolve()
    canonical_path = inside(root, ART + "/manifest.json")
    canonical = json.loads(canonical_path.read_text(encoding="utf-8-sig"))
    entries = canonical["monsters"]
    require(not production or len(entries) == 80, "Production requires exactly eighty existing monster families")
    require(len({entry["id"] for entry in entries}) == len(entries), "Duplicate family IDs in canonical manifest")
    definitions = {p.stem: p for p in inside(root, DEFINITIONS).glob("*.asset")}
    require(set(definitions) == {entry["id"] for entry in entries}, "Manifest and definition family sets disagree")
    art_paths = {}
    for path in inside(root, ART).rglob("*.png"):
        guid = meta_guid(Path(str(path) + ".meta"))
        require(guid not in art_paths, "Duplicate artwork GUID: " + guid)
        art_paths[guid] = path
    families, used_sources, definition_guids, sprite_names = [], set(), set(), set()
    for entry in sorted(entries, key=lambda item: item["id"]):
        family_id = entry["id"]
        require(re.fullmatch(r"[a-z][a-z0-9_-]*", family_id), "Unsafe family identifier")
        definition = definitions[family_id]
        text = definition.read_text(encoding="utf-8-sig")
        require(scalar(text, "Id") == family_id, "Definition ID disagrees with file/manifest: " + family_id)
        definition_guid = meta_guid(Path(str(definition) + ".meta"))
        require(definition_guid not in definition_guids, "Duplicate definition GUID")
        definition_guids.add(definition_guid)
        fronts, backs = reference_array(text, "EvolutionFront"), reference_array(text, "EvolutionBack")
        count = len(fronts)
        require(count == 3 and len(backs) == count == len(entry["stages"]) == entry["finalStage"],
                "Authoritative stage-count mismatch: " + family_id)
        require([stage["stage"] for stage in entry["stages"]] == list(range(1, count + 1)),
                "Stage sequence is incomplete or reordered: " + family_id)
        stages = []
        for index, stage in enumerate(entry["stages"]):
            require(stage.get("isFinal") == (index == count - 1), "Final-stage flag mismatch: " + family_id)
            expected_next = 0 if index == count - 1 else index + 2
            require(stage.get("evolvesTo", 0) in ((0, None) if not expected_next else (expected_next,)),
                    "Evolution sequence mismatch: " + family_id)
            refs = {}
            for facing, (file_id, guid) in (("front", fronts[index]), ("back", backs[index])):
                require(guid in art_paths, f"Missing {family_id} stage {index + 1} {facing} artwork")
                expected_path = inside(root, f"{ART}/{family_id}/stage_{index + 1}/{facing}.png")
                require(art_paths[guid].resolve() == expected_path, "Cross-family or cross-stage sprite mapping: " + str(expected_path))
                require(guid not in used_sources, "Artwork is assigned to more than one stage/facing: " + guid)
                used_sources.add(guid)
                refs[facing] = source_record(root, expected_path, file_id, guid)
            name = re.sub(r"[^A-Za-z0-9_]", "", entry["name"]) + f"_Stage{index + 1:02d}"
            require(name and name not in sprite_names, "Duplicate generated sprite name: " + name)
            sprite_names.add(name)
            stages.append(dict(stage=index + 1, name=stage["name"], title=stage.get("title", ""), spriteName=name, **refs))
        kind = int(scalar(text, "Type", "0"))
        require(0 <= kind < len(TYPE_NAMES), "Unknown monster classification")
        blocks = field_blocks(text)
        gameplay = {key: value for key, value in blocks.items()
                    if not key.startswith("m_") and key not in ("Front", "Back", "EvolutionFront", "EvolutionBack", "BattlePresentation")}
        families.append(dict(id=family_id, name=entry["name"], type=TYPE_NAMES[kind], stageCount=count,
                             definitionPath=definition.relative_to(root).as_posix(), definitionGuid=definition_guid,
                             definitionSha256=digest(definition), gameplaySha256=object_digest(gameplay),
                             lockedEvolutionStage=int(scalar(text, "LockedEvolutionStage", "0")), stages=stages))
    require(used_sources == set(art_paths), "Unregistered produced artwork exists; preserve and reconcile it before generation")
    canonical_sha = digest(canonical_path)
    fingerprint = object_digest(dict(canonicalManifestSha256=canonical_sha, families=families))
    sizes = [stage[face]["bytes"] for family in families for stage in family["stages"] for face in ("front", "back")]
    protected_paths = [inside(root, "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Adventure/GameBalance.asset"),
                       inside(root, "Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Monsters/MonsterGrowth.cs")]
    protected_paths.extend(sorted(inside(root, "Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Combat").glob("*.cs")))
    protection = [dict(path=path.relative_to(root).as_posix(), sha256=digest(path)) for path in protected_paths if path.is_file()]
    return dict(schemaVersion=3, canonicalManifestPath=ART + "/manifest.json", canonicalManifestSha256=canonical_sha,
                sourceSnapshotSha256=fingerprint, defaultFacing="Left", minimumCellSize=MIN_CELL,
                gameplayProtection=protection, preparedCanonicalManifestPath=None, preparedCanonicalManifestSha256=None,
                summary=dict(families=len(families), stages=sum(f["stageCount"] for f in families), sourcePngs=len(sizes),
                             sourceBytes=sum(sizes), stageCountDistribution={str(n): sum(f["stageCount"] == n for f in families) for n in (3,)},
                             acceptedBatches=0, acceptedSprites=0),
                reviewPolicy="Automated checks cannot establish anatomy, identity, three-quarter angle or facing. Explicit visual review is mandatory.",
                families=families, batches=make_batches(families, cell_size, families_per_batch))


def find_batch(manifest, batch_id):
    result = [batch for batch in manifest["batches"] if batch["id"] == batch_id]
    require(len(result) == 1, "Unknown or duplicated batch ID: " + batch_id)
    return result[0]


def stage_lookup(manifest):
    return {(f["id"], s["stage"]): s for f in manifest["families"] for s in f["stages"]}


def find_sheet(batch, sheet_id):
    if sheet_id == batch["id"]:
        return batch
    require(sheet_id or len(batch["sheets"]) == 1, "Select --sheet-id; a complete-family batch contains multiple source sheets")
    result = [sheet for sheet in batch["sheets"] if sheet["id"] == sheet_id or sheet_id is None]
    require(len(result) == 1, "Unknown or duplicated source sheet ID: " + str(sheet_id))
    return result[0]


def sheet_cells(batch, sheet):
    return batch["cells"] if sheet["id"] == batch["id"] else [cell for cell in batch["cells"] if cell["sheetId"] == sheet["id"]]


def cell_rect(batch, sheet, cell):
    return cell["masterRect"] if sheet["id"] == batch["id"] else cell["rect"]


def cell_position(batch, sheet, cell):
    return (cell["masterColumn"], cell["masterRow"]) if sheet["id"] == batch["id"] else (cell["column"], cell["row"])


def validate_catalog(manifest, production=True):
    require(manifest.get("schemaVersion") == 3, "Re-audit the catalog for the four-master schema version 3")
    families, groups = manifest["families"], manifest["batches"]
    require(not production or (len(families) == 80 and len(groups) == 4 and all(len(b["familyIds"]) == 20 for b in groups)),
            "Production requires exactly four masters with twenty families each, covering all eighty families")
    ordered = [family["id"] for family in families]
    require(len(set(ordered)) == len(ordered) and ordered == sorted(ordered), "Family order must preserve the audited alphabetic catalog")
    require([fid for batch in groups for fid in batch["familyIds"]] == ordered,
            "Masters must cover consecutive complete families exactly once")
    require([batch["id"] for batch in groups] == [f"batch-{i:03d}" for i in range(1, len(groups) + 1)],
            "Master batch IDs must follow their audited catalog order")
    for batch in groups:
        validate_mapping(manifest, batch)


def validate_mapping(manifest, batch):
    require(re.fullmatch(r"batch-\d{3,}", batch["id"]), "Unsafe batch identifier")
    family_map = {f["id"]: f for f in manifest["families"]}
    require(2 <= len(set(batch["familyIds"])) == len(batch["familyIds"]) <= 20, "A batch must contain distinct complete families, at most twenty")
    require(all(fid in family_map for fid in batch["familyIds"]), "Unknown batch family")
    require(all(family_map[fid]["stageCount"] == 3 and
                [s["stage"] for s in family_map[fid]["stages"]] == [1, 2, 3] for fid in batch["familyIds"]),
            "Each batch family must contain stages 1, 2 and 3")
    expected = {(fid, s["stage"]) for fid in batch["familyIds"] for s in family_map[fid]["stages"]}
    keys = [(c["familyId"], c["stage"]) for c in batch["cells"]]
    require(len(keys) == len(set(keys)) == batch["spriteCount"] and set(keys) == expected,
            "Batch has missing, duplicated or nonexistent stages")
    sheets = batch["sheets"]
    require(sheets and len({s["id"] for s in sheets}) == len(sheets), "Missing or duplicate source sheets")
    require({c["sheetId"] for c in batch["cells"]} == {s["id"] for s in sheets}, "Cells and source sheets disagree")
    lookup = stage_lookup(manifest)
    for sheet in sheets:
        require(re.fullmatch(r"master-\d{2,}-tile-\d{3,}", sheet["id"]), "Unsafe sheet identifier")
        layout = sheet["layout"]
        require(layout["coordinateOrigin"] == "top-left" and min(layout["cellWidth"], layout["cellHeight"]) >= MIN_CELL,
                "Invalid cell resolution or coordinate origin")
        require(layout["width"] == layout["columns"] * layout["cellWidth"] and
                layout["height"] == layout["rows"] * layout["cellHeight"], "Inconsistent sheet dimensions")
        positions = set()
        for cell in sheet_cells(batch, sheet):
            x, y = cell["column"], cell["row"]
            require(0 <= x < layout["columns"] and 0 <= y < layout["rows"] and (x, y) not in positions,
                    "Overlapping or out-of-bounds sprite cells")
            positions.add((x, y))
            require(cell["rect"] == dict(x=x * layout["cellWidth"], y=y * layout["cellHeight"],
                                         width=layout["cellWidth"], height=layout["cellHeight"]), "Cell rectangle does not match its position")
            stage = lookup[cell["familyId"], cell["stage"]]
            require(cell["spriteName"] == stage["spriteName"] and cell["sourcePath"] == stage["front"]["path"],
                    "Cell identity does not match its authoritative stage")
    layout = batch["layout"]
    slots = 5
    require(layout == dict(columns=slots * 2, rows=math.ceil(len(batch["familyIds"]) / 2),
                           cellWidth=layout["cellWidth"], cellHeight=layout["cellHeight"],
                           width=slots * 2 * layout["cellWidth"], height=math.ceil(len(batch["familyIds"]) / 2) * layout["cellHeight"],
                           coordinateOrigin="top-left"), "Invalid final master grid")
    for cell in batch["cells"]:
        family_index = batch["familyIds"].index(cell["familyId"])
        column, row = (family_index % 2) * slots + cell["stage"] - 1, family_index // 2
        require((cell["masterColumn"], cell["masterRow"]) == (column, row) and
                cell["masterRect"] == dict(x=column * layout["cellWidth"], y=row * layout["cellHeight"],
                                           width=layout["cellWidth"], height=layout["cellHeight"]),
                "Master cells must preserve complete-family stage order")
        require((cell["rect"]["width"], cell["rect"]["height"]) == (layout["cellWidth"], layout["cellHeight"]),
                "Master assembly must preserve native tile resolution without scaling")


def verify_snapshot(root, manifest, batch=None):
    require(digest(inside(root, manifest["canonicalManifestPath"])) == manifest["canonicalManifestSha256"],
            "Canonical manifest changed since audit; regenerate the inventory")
    for source in manifest.get("gameplayProtection", []):
        require(digest(inside(root, source["path"])) == source["sha256"], "Protected gameplay source changed: " + source["path"])
    families = manifest["families"] if batch is None else [f for f in manifest["families"] if f["id"] in batch["familyIds"]]
    for family in families:
        require(digest(inside(root, family["definitionPath"])) == family["definitionSha256"],
                "Monster definition changed since audit: " + family["id"])
        for stage in family["stages"]:
            for facing in ("front", "back"):
                source = stage[facing]
                path = inside(root, source["path"])
                require(digest(path) == source["sha256"] and digest(Path(str(path) + ".meta")) == source["metaSha256"],
                        "Original artwork or metadata changed since audit: " + source["path"])


def reference_sheet(root, manifest, batch, sheet_id=None):
    validate_mapping(manifest, batch)
    verify_snapshot(root, manifest, batch)
    record = find_sheet(batch, sheet_id)
    layout, stages = record["layout"], stage_lookup(manifest)
    sheet = Image.new("RGBA", (layout["width"], layout["height"]), (0, 0, 0, 0))
    for cell in sheet_cells(batch, record):
        source = stages[cell["familyId"], cell["stage"]]["front"]
        r = source["rect"]
        with Image.open(inside(root, source["path"])) as image:
            # Unity sprite rectangles use a bottom-left origin; Pillow uses top-left.
            sprite = image.crop((r["x"], source["height"] - r["y"] - r["height"],
                                 r["x"] + r["width"], source["height"] - r["y"])).convert("RGBA")
        body = sprite.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox()
        require(body is not None, "Empty original reference sprite")
        sprite = sprite.crop(body)
        padding = max(32, layout["cellWidth"] // 16)
        sprite.thumbnail((layout["cellWidth"] - 2 * padding, layout["cellHeight"] - 2 * padding), Image.Resampling.LANCZOS)
        rectangle = cell_rect(batch, record, cell)
        sheet.alpha_composite(sprite, (rectangle["x"] + (layout["cellWidth"] - sprite.width) // 2,
                                       rectangle["y"] + (layout["cellHeight"] - sprite.height) // 2))
    output = inside(root, record["referenceSheetPath"])
    require(output.is_relative_to(inside(root, OUTPUT + "/references")), "Reference output must remain outside Assets")
    output.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(output)
    mapping = []
    for cell in sheet_cells(batch, record):
        stage = stages[cell["familyId"], cell["stage"]]
        column, row = cell_position(batch, record, cell)
        mapping.append(f"Cell column {column + 1}, row {row + 1}: {cell['familyId']}, existing stage {cell['stage']}, {stage['title']}; exact source reference in that same cell.")
    prompt = (f"Edit this original Aevareth monster reference sheet into a production canonical combat sprite sheet. "
              f"This is source sheet {record['id']} of complete multi-family batch {batch['id']}, covering "
              f"{', '.join(batch['familyIds'])} and all their actual evolution stages across its source sheets. "
              f"Return exactly {layout['width']}x{layout['height']} pixels, {layout['columns']} columns and {layout['rows']} rows, "
              f"each cell {layout['cellWidth']}x{layout['cellHeight']} pixels. " + " ".join(mapping) + " "
              "Preserve each referenced monster's original anatomy, identity, colors, elemental features, proportions and evolution characteristics. "
              "Revise the pose into a clear three-quarter SIDE VIEW combat angle, every creature facing LEFT with its muzzle or beak aimed left. "
              "No front-on or back-facing pose. Full creature entirely visible, clean separated silhouette, detailed hand-painted game artwork. "
              "Do not replace one evolution with another, merge creatures, add forms, or copy features between families. "
              "Use generous completely transparent padding, at least 32 pixels on every cell edge. "
              "Actual RGBA alpha-zero background everywhere outside the creature: no backdrop, no haze, no atmospheric glow spanning the canvas, "
              "no floor, no contact shadow, no labels, no border, no grid lines. Preserve localized intrinsic elemental details only. "
              "All monsters are independent game sprites and must remain suitable for horizontal flipping. Leave every unassigned cell empty. Do not upscale a smaller result.\n")
    prompt_path = inside(root, record["promptPath"])
    require(prompt_path.is_relative_to(inside(root, OUTPUT + "/prompts")), "Prompt output must remain outside Assets")
    prompt_path.parent.mkdir(parents=True, exist_ok=True)
    prompt_path.write_text(prompt, encoding="utf-8")
    return output


def inspect_sheet(manifest, batch, sheet_path, sheet_id=None):
    validate_mapping(manifest, batch)
    record = find_sheet(batch, sheet_id)
    active_cells = sheet_cells(batch, record)
    occupied = {cell_position(batch, record, cell) for cell in active_cells}
    layout, errors, cells, fingerprints = record["layout"], [], [], set()
    with Image.open(sheet_path) as source:
        require(source.format == "PNG" and source.mode == "RGBA", "Generated sheet must have actual RGBA PNG transparency")
        require(source.size == (layout["width"], layout["height"]),
                f"Generated resolution {source.size} does not match required {(layout['width'], layout['height'])}; upscaling is not accepted")
        sheet = source.copy()
    for cell in active_cells:
        r = cell_rect(batch, record, cell)
        crop = sheet.crop((r["x"], r["y"], r["x"] + r["width"], r["y"] + r["height"]))
        alpha = crop.getchannel("A")
        histogram = alpha.histogram()
        count = crop.width * crop.height
        body = alpha.point(lambda a: 255 if a > VISIBLE_ALPHA_MIN else 0).getbbox()
        padding_body = alpha.point(lambda a: 255 if a > ALPHA_NOISE_MAX else 0).getbbox()
        issues = []
        if body is None:
            issues.append("empty cell")
        else:
            padding = min(padding_body[0], padding_body[1], crop.width - padding_body[2], crop.height - padding_body[3])
            if padding < max(32, min(crop.width, crop.height) // 32):
                issues.append("silhouette crosses or approaches a cell boundary")
            coverage = sum(histogram[VISIBLE_ALPHA_MIN + 1:]) / count
            if not .03 <= coverage <= .85:
                issues.append("visible coverage outside 3%-85%")
            fingerprint = hashlib.sha256(crop.crop(body).tobytes()).hexdigest()
            if fingerprint in fingerprints:
                issues.append("duplicate artwork in batch")
            fingerprints.add(fingerprint)
        transparent = sum(histogram[:ALPHA_NOISE_MAX + 1]) / count
        if transparent < .15:
            issues.append("insufficient transparent background")
        if alpha.getextrema()[1] < 128:
            issues.append("sprite has no substantially opaque body")
        report = dict(spriteName=cell["spriteName"], passed=not issues,
                      transparentFraction=round(transparent, 6), exactTransparentFraction=round(histogram[0] / count, 6),
                      visibleBounds=list(body) if body else None, paddingBounds=list(padding_body) if padding_body else None, issues=issues)
        cells.append(report)
        errors.extend(cell["spriteName"] + ": " + issue for issue in issues)
    for row in range(layout["rows"]):
        for column in range(layout["columns"]):
            if (column, row) in occupied:
                continue
            x, y = column * layout["cellWidth"], row * layout["cellHeight"]
            unused = sheet.crop((x, y, x + layout["cellWidth"], y + layout["cellHeight"])).getchannel("A")
            if unused.getextrema()[1] > 8:
                errors.append(f"unassigned cell ({column},{row}) contains artwork; nonexistent stages are forbidden")
    return dict(passed=not errors, sheetSha256=digest(Path(sheet_path)), checks="exact-resolution, alpha, padding, coverage, duplicate-pixels, complete-stage-mapping",
                alphaNoiseThreshold=ALPHA_NOISE_MAX, visibleAlphaThreshold=VISIBLE_ALPHA_MIN,
                visualReviewRequired=True, cells=cells, errors=errors)


def accept_sheet(root, manifest, batch, sheet_path, reviewer, review_note, identity_reviewed, facing_reviewed, mapping_reviewed, sheet_id=None):
    require(reviewer.strip() and review_note.strip() and identity_reviewed and facing_reviewed and mapping_reviewed,
            "Explicit identity, three-quarter LEFT-facing angle and cell-mapping visual review is required")
    verify_snapshot(root, manifest, batch)
    record = find_sheet(batch, sheet_id)
    qa = inspect_sheet(manifest, batch, sheet_path, record["id"])
    require(qa["passed"], "Generated batch failed quality checks: " + "; ".join(qa["errors"]))
    # Do not destroy a previously accepted revision while attempting a failed repair.
    master = record["id"] == batch["id"]
    master_index = int(batch["id"].split("-")[1])
    destination = inside(root, f"{OUTPUT}/masters/master-{master_index:02d}.png" if master else
                         f"{OUTPUT}/generated/{record['id']}-{qa['sheetSha256'][:12]}.png")
    destination.parent.mkdir(parents=True, exist_ok=True)
    staging = destination.with_suffix(".png.tmp")
    shutil.copyfile(sheet_path, staging)
    require(digest(staging) == qa["sheetSha256"], "Sheet changed during acceptance")
    accepted_dir = inside(root, f"{OUTPUT}/accepted/{batch['id']}/{record['id']}/{qa['sheetSha256'][:12]}")
    accepted_dir.mkdir(parents=True, exist_ok=True)
    with Image.open(staging) as image:
        for cell in sheet_cells(batch, record):
            require(re.fullmatch(r"[A-Za-z0-9_]+", cell["spriteName"]), "Unsafe sprite filename")
            r = cell_rect(batch, record, cell)
            output = accepted_dir / (cell["spriteName"] + ".png")
            crop = image.crop((r["x"], r["y"], r["x"] + r["width"], r["y"] + r["height"]))
            crop.putalpha(crop.getchannel("A").point(lambda alpha: 0 if alpha <= ALPHA_NOISE_MAX else alpha))
            crop.save(output)
            cell["acceptedSpritePath"] = output.relative_to(root).as_posix()
            cell["acceptedSpriteSha256"] = digest(output)
    if master and destination.exists() and digest(destination) != qa["sheetSha256"]:
        previous = inside(root, f"{OUTPUT}/revisions/master-{master_index:02d}-{digest(destination)[:12]}.png")
        previous.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(destination, previous)
    staging.replace(destination)
    record.update(status="accepted", generatedSheetPath=destination.relative_to(root).as_posix(), generatedSheetSha256=qa["sheetSha256"], qa=qa,
                 review=dict(approved=True, reviewer=reviewer.strip(), notes=review_note.strip(), identityReviewed=True, facingReviewed=True, mappingReviewed=True,
                             scope="Every stage in this sheet compared with its original sprite; consistent three-quarter LEFT-facing pose"))
    batch["verifiedMasterSha256"] = None
    if master:
        batch["masterOrigin"] = "direct"
    else:
        batch["status"] = "partial"
        batch["review"] = None
    manifest["summary"]["acceptedBatches"] = sum(b["status"] == "accepted" for b in manifest["batches"])
    manifest["summary"]["acceptedSprites"] = sum(bool(c["acceptedSpritePath"]) for b in manifest["batches"] for c in b["cells"])
    return qa


def crop_rectangle(image, rectangle):
    return image.crop((rectangle["x"], rectangle["y"], rectangle["x"] + rectangle["width"], rectangle["y"] + rectangle["height"]))


def normalize_packing(root, manifest, batch, sheet_path, sheet_id):
    """Repack separated native cells by integer translation; never repair clipped artwork."""
    validate_mapping(manifest, batch)
    verify_snapshot(root, manifest, batch)
    record = find_sheet(batch, sheet_id)
    source_hash = digest(Path(sheet_path))
    output = inside(root, f"{OUTPUT}/packing/{batch['id']}/{record['id']}/{source_hash[:12]}")
    output.mkdir(parents=True, exist_ok=True)
    original = output / "raw.png"
    if Path(sheet_path).resolve() != original.resolve():
        shutil.copyfile(sheet_path, original)
    require(digest(original) == source_hash, "Provider output changed while preserving native packing input")
    receipt = dict(status="rejected", sourceSheetPath=original.relative_to(root).as_posix(), sourceSheetSha256=source_hash,
                   batchId=batch["id"], sheetId=record["id"], alphaNoiseThreshold=ALPHA_NOISE_MAX,
                   operation="integer-cell-translation-without-resampling", cells=[])
    try:
        layout = record["layout"]
        with Image.open(original) as source:
            require(source.format == "PNG" and source.mode == "RGBA" and source.size == (layout["width"], layout["height"]),
                    "Packing requires exact native RGBA PNG dimensions; resizing is forbidden")
            normalized = Image.new("RGBA", source.size)
            occupied = {cell_position(batch, record, cell) for cell in sheet_cells(batch, record)}
            for row in range(layout["rows"]):
                for column in range(layout["columns"]):
                    if (column, row) in occupied:
                        continue
                    empty = source.crop((column * layout["cellWidth"], row * layout["cellHeight"],
                                         (column + 1) * layout["cellWidth"], (row + 1) * layout["cellHeight"]))
                    require(empty.getchannel("A").getextrema()[1] <= ALPHA_NOISE_MAX,
                            "Packing cannot remove artwork in an unassigned cell")
            for cell in sheet_cells(batch, record):
                rectangle = cell_rect(batch, record, cell)
                crop = crop_rectangle(source, rectangle)
                crop.putalpha(crop.getchannel("A").point(lambda alpha: 0 if alpha <= ALPHA_NOISE_MAX else alpha))
                bounds = crop.getchannel("A").getbbox()
                require(bounds is not None, "Packing cannot create missing artwork: " + cell["spriteName"])
                require(min(bounds[0], bounds[1], crop.width - bounds[2], crop.height - bounds[3]) >= 1,
                        "Packing refuses content touching a source cell boundary; regenerate clipped or overlapping artwork: " + cell["spriteName"])
                body = crop.crop(bounds)
                padding = max(32, min(crop.width, crop.height) // 32)
                require(body.width + 2 * padding <= crop.width and body.height + 2 * padding <= crop.height,
                        "Native artwork cannot fit required padding without resizing: " + cell["spriteName"])
                x, y = (crop.width - body.width) // 2, (crop.height - body.height) // 2
                normalized.paste(body, (rectangle["x"] + x, rectangle["y"] + y))
                packed = normalized.crop((rectangle["x"] + x, rectangle["y"] + y,
                                          rectangle["x"] + x + body.width, rectangle["y"] + y + body.height))
                require(packed.tobytes() == body.tobytes(), "Packing altered native RGBA body pixels")
                receipt["cells"].append(dict(spriteName=cell["spriteName"], sourceBounds=list(bounds),
                                              offsetX=x - bounds[0], offsetY=y - bounds[1],
                                              bodySha256=hashlib.sha256(body.tobytes()).hexdigest(), nativePixelsVerified=True))
        target = output / "sheet.png"
        normalized.save(target)
        qa = inspect_sheet(manifest, batch, target, record["id"])
        require(qa["passed"], "Packed sheet still fails unchanged QA: " + "; ".join(qa["errors"]))
        receipt.update(status="packed-awaiting-visual-review", normalizedSheetPath=target.relative_to(root).as_posix(),
                       normalizedSheetSha256=digest(target), qa=qa)
        return receipt
    except ValidationError as error:
        receipt["error"] = str(error)
        raise
    finally:
        write_json(output / "receipt.json", receipt)


def reviewed(record):
    review = record.get("review") or {}
    return record.get("status") == "accepted" and review.get("approved") and review.get("reviewer") and review.get("notes") and all(
        review.get(name) for name in ("identityReviewed", "facingReviewed", "mappingReviewed"))


def assemble_master(root, manifest, batch):
    """Assemble reviewed native tile cells without interpolation or changing pixels."""
    validate_mapping(manifest, batch)
    verify_snapshot(root, manifest, batch)
    require(all(reviewed(sheet) for sheet in batch["sheets"]), "Every native source tile must pass visual review before master assembly")
    layout = batch["layout"]
    image = Image.new("RGBA", (layout["width"], layout["height"]))
    for sheet in batch["sheets"]:
        path = inside(root, sheet["generatedSheetPath"])
        require(digest(path) == sheet["generatedSheetSha256"], "Accepted source tile changed: " + sheet["id"])
        require(inspect_sheet(manifest, batch, path, sheet["id"])["passed"], "Accepted source tile no longer passes quality checks")
        with Image.open(path) as tile:
            for cell in sheet_cells(batch, sheet):
                rectangle = cell["masterRect"]
                image.paste(crop_rectangle(tile, cell["rect"]), (rectangle["x"], rectangle["y"]))
    temporary = inside(root, f"{OUTPUT}/assembly/{batch['id']}.png")
    temporary.parent.mkdir(parents=True, exist_ok=True)
    image.save(temporary)
    reviewers = ", ".join(sorted({sheet["review"]["reviewer"] for sheet in batch["sheets"]}))
    notes = "Lossless assembly of individually reviewed source tiles.\n" + "\n".join(
        sheet["id"] + ": " + sheet["review"]["notes"] for sheet in batch["sheets"])
    try:
        result = accept_sheet(root, manifest, batch, temporary, reviewers, notes, True, True, True, batch["id"])
        batch["masterOrigin"] = "lossless-tiles"
        return result
    finally:
        temporary.unlink(missing_ok=True)


def inspect_attempt(root, manifest, batch, sheet_path, prompt_path=None, visual_rejection=None, sheet_id=None):
    """Keep failed provider outputs and their reason without admitting any artwork."""
    validate_mapping(manifest, batch)
    record = find_sheet(batch, sheet_id)
    sheet_path = Path(sheet_path)
    source_sha = digest(sheet_path)
    output = inside(root, f"{OUTPUT}/attempts/{batch['id']}/{record['id']}/{source_sha[:12]}")
    output.mkdir(parents=True, exist_ok=True)
    copy_path = output / "sheet.png"
    if sheet_path.resolve() != copy_path.resolve():
        shutil.copyfile(sheet_path, copy_path)
    require(digest(copy_path) == source_sha, "Sheet changed while preserving the attempt")
    try:
        qa = inspect_sheet(manifest, batch, copy_path, record["id"])
    except ValidationError as error:
        qa = dict(passed=False, errors=[str(error)], visualReviewRequired=True)
    if visual_rejection:
        qa["passed"] = False
        qa["errors"].append("Visual review: " + visual_rejection)
    with Image.open(copy_path) as image:
        width, height = image.size
    receipt = dict(batchId=batch["id"], sheetId=record["id"], status="awaiting-visual-review" if qa["passed"] else "rejected",
                   originalPath=str(sheet_path.resolve()), preservedSheetPath=copy_path.relative_to(root).as_posix(),
                   sheetSha256=source_sha, width=width, height=height,
                   sourceSnapshotSha256=manifest["sourceSnapshotSha256"], qa=qa)
    if prompt_path:
        prompt = Path(prompt_path).read_text(encoding="utf-8-sig")
        (output / "prompt.txt").write_text(prompt, encoding="utf-8")
        receipt["promptPath"] = (output / "prompt.txt").relative_to(root).as_posix()
        receipt["promptSha256"] = digest(output / "prompt.txt")
    write_json(output / "receipt.json", receipt)
    return receipt


def prepare_import(root, manifest, production=True):
    """Prepare the canonical manifest; the guarded Editor owns actual migration."""
    validate_catalog(manifest, production)
    require(manifest["batches"] and all(batch["status"] == "accepted" for batch in manifest["batches"]),
            "Every family and valid stage must pass batch acceptance before preparing Unity import")
    verify_snapshot(root, manifest)
    accepted, fingerprints = {}, set()
    for batch in manifest["batches"]:
        validate_mapping(manifest, batch)
        review = batch.get("review") or {}
        require(review.get("approved") and review.get("reviewer") and review.get("notes") and
                all(review.get(name) for name in ("identityReviewed", "facingReviewed", "mappingReviewed")),
                "Incomplete visual review: " + batch["id"])
        require(batch.get("masterOrigin") in ("direct", "lossless-tiles"), "Master production origin is required")
        master_path = inside(root, batch["generatedSheetPath"])
        expected_path = inside(root, f"{OUTPUT}/masters/master-{int(batch['id'].split('-')[1]):02d}.png")
        require(master_path == expected_path, "Final masters must use the four canonical production PNG paths")
        require(digest(master_path) == batch["generatedSheetSha256"], "Accepted master changed: " + batch["id"])
        require(inspect_sheet(manifest, batch, master_path, batch["id"])["passed"], "Accepted master no longer passes quality checks")
        if batch["masterOrigin"] == "lossless-tiles":
            with Image.open(master_path) as master:
                for record in batch["sheets"]:
                    require(reviewed(record), "Source sheet has not passed complete visual review: " + record["id"])
                    path = inside(root, record["generatedSheetPath"])
                    require(digest(path) == record["generatedSheetSha256"], "Accepted sheet changed: " + record["id"])
                    require(inspect_sheet(manifest, batch, path, record["id"])["passed"], "Accepted sheet no longer passes quality checks")
                    with Image.open(path) as tile:
                        for cell in sheet_cells(batch, record):
                            require(crop_rectangle(master, cell["masterRect"]).tobytes() == crop_rectangle(tile, cell["rect"]).tobytes(),
                                    "Master pixels differ from their native source tile: " + cell["spriteName"])
        with Image.open(master_path) as master:
            master_pixels = master.copy()
        for cell in batch["cells"]:
            path = inside(root, cell["acceptedSpritePath"])
            require(path.is_relative_to(inside(root, OUTPUT + "/accepted")), "Accepted sprites must be outside Assets")
            require(digest(path) == cell["acceptedSpriteSha256"], "Accepted sprite changed: " + cell["spriteName"])
            with Image.open(path) as image:
                expected = crop_rectangle(master_pixels, cell["masterRect"])
                expected.putalpha(expected.getchannel("A").point(lambda alpha: 0 if alpha <= ALPHA_NOISE_MAX else alpha))
                require(image.mode == "RGBA" and image.size == expected.size and image.tobytes() == expected.tobytes(),
                        "Extracted pixels differ from their final master: " + cell["spriteName"])
                body = image.getchannel("A").point(lambda a: 255 if a > VISIBLE_ALPHA_MIN else 0).getbbox()
                require(body is not None, "Accepted extracted sprite is empty")
                fingerprint = hashlib.sha256(image.crop(body).tobytes()).hexdigest()
                require(fingerprint not in fingerprints, "Duplicate artwork across accepted source sheets: " + cell["spriteName"])
                fingerprints.add(fingerprint)
            key = (cell["familyId"], cell["stage"])
            require(key not in accepted, "A stage appears in more than one accepted batch")
            accepted[key] = cell
        master_pixels.close()
    originals = stage_lookup(manifest)
    require(accepted.keys() == originals.keys(), "Accepted artwork does not cover the exact original catalog")
    canonical = json.loads(inside(root, manifest["canonicalManifestPath"]).read_text(encoding="utf-8-sig"))
    canonical["schemaVersion"] = max(3, canonical.get("schemaVersion", 0))
    canonical["battleViews"] = {**canonical.get("battleViews", {}), "enemy": "canonical", "player": "canonical"}
    canonical["directions"] = {**canonical.get("directions", {}), "canonical": "three-quarter side view, facing left",
                               "front": "canonical, facing left", "back": "canonical; horizontal flip is presentation state"}
    for family in canonical["monsters"]:
        for stage in family["stages"]:
            key = (family["id"], stage["stage"])
            cell, original = accepted[key], originals[key]
            stage["assets"].update(front=original["front"]["path"], back=original["front"]["path"], canonical=original["front"]["path"])
            with Image.open(inside(root, cell["acceptedSpritePath"])) as image:
                alpha = image.getchannel("A")
                bounds = alpha.point(lambda a: 255 if a > VISIBLE_ALPHA_MIN else 0).getbbox()
                inspection = dict(asset=original["front"]["path"], width=image.width, height=image.height, mode=image.mode,
                                  alphaRange=list(alpha.getextrema()), transparentFraction=round(alpha.histogram()[0] / (image.width * image.height), 6),
                                  visibleBounds=list(bounds), sha256=cell["acceptedSpriteSha256"], spriteName=cell["spriteName"])
            stage["inspection"] = {**stage.get("inspection", {}), "front": inspection, "back": inspection, "canonical": inspection}
    production = canonical.setdefault("production", {})
    production.update(targetStageCount=len(accepted), targetSpriteCount=len(accepted), readySpriteCount=len(accepted),
                      pendingSpriteCount=0, readyFamilyCount=len(canonical["monsters"]), complete=False,
                      migrationStatus="artwork-reviewed-awaiting-unity-validation")
    native_sizes = {}
    for family in canonical["monsters"]:
        for stage in family["stages"]:
            inspection = stage["inspection"]["canonical"]
            size = f"{inspection['width']}x{inspection['height']}"
            native_sizes[size] = native_sizes.get(size, 0) + 1
    production["nativeSizes"] = native_sizes
    prepared = inside(root, OUTPUT + "/prepared/manifest.json")
    write_json(prepared, canonical)
    manifest["preparedCanonicalManifestPath"] = prepared.relative_to(root).as_posix()
    manifest["preparedCanonicalManifestSha256"] = digest(prepared)
    for batch in manifest["batches"]:
        batch["verifiedMasterSha256"] = batch["generatedSheetSha256"]
    return prepared


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=ROOT)
    commands = parser.add_subparsers(dest="command", required=True)
    inventory = commands.add_parser("audit", help="Audit authoritative stages and write complete-family batch inventory")
    inventory.add_argument("--cell-size", type=int, default=MIN_CELL)
    inventory.add_argument("--families-per-batch", type=int, default=20, choices=(20,))
    references = commands.add_parser("references", help="Compose original-art reference sheets outside Assets")
    references.add_argument("--batch", help="Only this batch; omission processes all")
    references.add_argument("--sheet-id", help="Only this source sheet; omission processes every sheet in selected batches")
    references.add_argument("--masters", action="store_true", help="Prepare complete twenty-family master references instead of native tile references")
    inspect = commands.add_parser("inspect", help="Check a generated batch without adopting it")
    inspect.add_argument("--batch", required=True)
    inspect.add_argument("--sheet-id", required=True)
    inspect.add_argument("--sheet", required=True, type=Path)
    inspect.add_argument("--prompt-file", type=Path, help="Preserve the exact generation prompt alongside this attempt")
    inspect.add_argument("--visual-rejection", help="Record a failed angle/identity/mapping review without accepting the sheet")
    packing = commands.add_parser("normalize-packing", help="Losslessly center separated native cell artwork, preserving raw output and offsets")
    packing.add_argument("--batch", required=True)
    packing.add_argument("--sheet-id", required=True)
    packing.add_argument("--sheet", required=True, type=Path)
    commands.add_parser("prepare-import", help="Prepare canonical manifest after every batch has passed review")
    assemble = commands.add_parser("assemble", help="Losslessly assemble reviewed native tiles into final UHD masters")
    assemble.add_argument("--batch", help="Only this batch; omission assembles all four")
    accept = commands.add_parser("accept", help="Slice an explicitly reviewed, passing sheet outside Assets")
    accept.add_argument("--batch", required=True)
    accept.add_argument("--sheet-id", required=True)
    accept.add_argument("--sheet", required=True, type=Path)
    accept.add_argument("--reviewer", required=True)
    accept.add_argument("--review-note", required=True)
    for field in ("identity", "facing", "mapping"):
        accept.add_argument(f"--{field}-reviewed", action="store_true")
    args = parser.parse_args(argv)
    root = args.root.resolve()
    manifest_path = inside(root, MANIFEST)
    lock = None
    lock_path = inside(root, OUTPUT + "/manifest.lock")
    try:
        if args.command in ("audit", "accept", "assemble", "prepare-import"):
            lock_path.parent.mkdir(parents=True, exist_ok=True)
            try:
                lock = lock_path.open("x", encoding="utf-8")
                lock.write(str(os.getpid()) + "\n")
                lock.flush()
            except FileExistsError as error:
                raise ValidationError("Another manifest mutation is active. Serialize audit/accept/assemble/prepare-import commands; inspect manifest.lock before recovering a crashed operation.") from error
        if args.command == "audit":
            manifest = audit(root, args.cell_size, args.families_per_batch)
            if manifest_path.exists():
                existing = json.loads(manifest_path.read_text(encoding="utf-8"))
                accepted = [b for b in existing["batches"] if b["status"] in ("partial", "accepted")]
                require(not accepted or existing["sourceSnapshotSha256"] == manifest["sourceSnapshotSha256"],
                        "Original sources changed after acceptance; preserve receipts and investigate before re-auditing")
                for old in accepted:
                    new = find_batch(manifest, old["id"])
                    require(new["familyIds"] == old["familyIds"] and
                            [(s["id"], s["layout"]) for s in new["sheets"]] == [(s["id"], s["layout"]) for s in old["sheets"]],
                            "Cannot change batching after a batch has been accepted")
                    manifest["batches"][manifest["batches"].index(new)] = old
                manifest["summary"]["acceptedBatches"] = sum(b["status"] == "accepted" for b in accepted)
                manifest["summary"]["acceptedSprites"] = sum(bool(c["acceptedSpritePath"]) for b in accepted for c in b["cells"])
            write_json(manifest_path, manifest)
            print(json.dumps(manifest["summary"]))
            return 0
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        validate_catalog(manifest)
        if args.command == "prepare-import":
            print(prepare_import(root, manifest))
            write_json(manifest_path, manifest)
            return 0
        if args.command == "references":
            batches = [find_batch(manifest, args.batch)] if args.batch else manifest["batches"]
            for batch in batches:
                sheets = [batch] if args.masters else [find_sheet(batch, args.sheet_id)] if args.sheet_id else batch["sheets"]
                for sheet in sheets:
                    print(reference_sheet(root, manifest, batch, sheet["id"]))
            return 0
        if args.command == "assemble":
            selected = [find_batch(manifest, args.batch)] if args.batch else manifest["batches"]
            for batch in selected:
                assemble_master(root, manifest, batch)
                write_json(manifest_path, manifest)
                print(batch["generatedSheetPath"])
            return 0
        batch = find_batch(manifest, args.batch)
        if args.command == "normalize-packing":
            print(json.dumps(normalize_packing(root, manifest, batch, args.sheet, args.sheet_id), indent=2))
            return 0
        if args.command == "inspect":
            result = inspect_attempt(root, manifest, batch, args.sheet, args.prompt_file, args.visual_rejection, args.sheet_id)
            print(json.dumps(result, indent=2))
            return 0 if result["qa"]["passed"] else 1
        result = accept_sheet(root, manifest, batch, args.sheet, args.reviewer, args.review_note,
                              args.identity_reviewed, args.facing_reviewed, args.mapping_reviewed, args.sheet_id)
        write_json(manifest_path, manifest)
        print(json.dumps(dict(batch=batch["id"], status=batch["status"], acceptedSprites=len(result["cells"]))))
        return 0
    except (ValidationError, OSError, KeyError, ValueError) as error:
        print("Monster batch validation failed: " + str(error), file=sys.stderr)
        return 1
    finally:
        if lock is not None:
            lock.close()
            lock_path.unlink(missing_ok=True)


if __name__ == "__main__":
    raise SystemExit(main())
