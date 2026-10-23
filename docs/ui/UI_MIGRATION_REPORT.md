# Legacy UI migration

The migration replaces decorative UI and all 120 skill glyphs with the generated Aevareth kit. It preserves skill identities, rules, scene objects, component wiring, prefab identities, audio and production artwork. Unity import, compilation, rendering and gameplay validation remain pending; static reference checks do not establish those results.

## Exact retirement scope

The complete original tree `b685c96f95825938268855417fcc07e65d9143bf` (commit `8ec2521052e9ca6c947d4b77eced21724713ca2e`), contains 140 PNGs beneath `Assets/_Aevareth_Monster_Realm/Art/UI`. The migration classifies every one:

| Classification | PNGs | Treatment |
| --- | ---: | --- |
| Decorative UI | 7 | Replace with generated sprites, then retire original PNG and metadata |
| Skill glyphs | 120 | One distinct generated rune per unchanged skill ID, then retire original PNG and metadata |
| Embedded character artwork | 7 | Preserve original path, bytes and GUID |
| Embedded monster portraits | 3 | Preserve original path, bytes and GUID |
| Embedded environment paintings | 3 | Preserve original path, bytes and GUID |

The deletion allowlist contains exactly **127 PNGs and their 127 `.meta` files**. It authorizes no recursive directory removal. Remaining folders may contain protected artwork, font files or historical production records. Font and font-license files are separately protected.

The machine-readable source of truth is [`tools/ui-art/legacy_ui_map.json`](../../tools/ui-art/legacy_ui_map.json). It records each original path, GUID, sprite fileID and source blob hashes; each replacement path, GUID and fileID; protected exceptions; all 254 allowed file deletions; and a fingerprinted inventory of 2,546 original source, metadata and serialized files required for a complete scan. These identities were read from the original metadata, including the named atlas subassets.

## Decorative replacements

Paths below are relative to the original `Art/UI` directory. Target IDs resolve through the generated manifest.

| Original | Generated target | Behavior retained |
| --- | --- | --- |
| `Adventure/V2/back-medallion.png` | `nav_back` | Existing back/cancel callback |
| `Adventure/node-circle.png` | `state_node` | White circular mask and runtime state colors |
| `Fantasy/fantasy-panel-v4.png` | `panel` | Existing panel content and native layout |
| `Fantasy/element-cards-v4.png` | Ten `skill_frame_<element>` sprites | Exact element-to-frame mapping; legacy Grass uses the Land visual |
| `Onboarding/Aevareth Monster Realm Crystal Emblem.png` | `brand_emblem` | Existing branding placement; runtime branding also uses the generated wordmark |
| `Onboarding/readability-gradient.png` | `readability_gradient` | Transparent background shade and original orientation |
| `Selection/Enhanced/ornate-frame.png` | `frame_legendary` | Decorative framing only; no rarity or progression rule change |

The element atlas GUID is `9c5d6a11a1894ed4eaed6c0f2e2b2387`. Its actual named sprite fileIDs map as follows; every replacement is a Single Sprite with fileID `21300000`:

| Original subasset | Original fileID | Generated target |
| --- | ---: | --- |
| `card-grass` | 696213096 | `skill_frame_land` |
| `card-water` | 1676802430 | `skill_frame_water` |
| `card-fire` | 783295759 | `skill_frame_fire` |
| `card-air` | -879681709 | `skill_frame_air` |
| `card-electric` | 1421460974 | `skill_frame_electric` |
| `card-ice` | 1327126331 | `skill_frame_ice` |
| `card-light` | 703381259 | `skill_frame_light` |
| `card-dark` | -1755722541 | `skill_frame_dark` |
| `card-poison` | 1019074563 | `skill_frame_poison` |
| `card-psychic` | -785869301 | `skill_frame_psychic` |

The atlas's stale importer name table also contains older IDs. They are not silently guessed or mapped: any occurrence of an unclassified fileID blocks the migration.

## Skill identity and artwork

Each original `Skills/<skill-id>.png` maps to `Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Skills/rune_<skill-id>.png`. The 120 generated PNGs have distinct art and GUIDs. The legacy `grass-` prefix remains in skill IDs; the Land visual label does not rename saved skills or change enum values.

Only external Sprite references change in the skill presentation prefabs and `Resources/Aevareth/SkillRunes.asset`. Skill IDs, lookup order, power, element, role, behavior, uses, unlock conditions, animation timing, VFX data and audio references remain intact. New rune art retains element and role cues, with a distinct glyph for each skill; this avoids collapsing twelve skills into one generic element icon.

## Protected content

Protection covers the canonical monster production library, monster prefabs and definitions, every world/map/farm painting, battle arenas, VFX textures, character artwork and all existing gameplay data and rules.

The following original PNGs remain inside `Art/UI` because they are production content:

- `Adventure/Reference/chibi-map-wanderer.png`, `chibi-map-wayfarer.png`, `guide-lira.png`.
- `Adventure/V2/wanderer-directions-atlas.png`, `wayfarer-directions-atlas.png`.
- `Onboarding/onboarding-cover.png`.
- `Selection/Enhanced/aquafin.png`, `flampio.png`, `leafkit.png`.
- `Selection/Enhanced/medieval-sanctuary.png`, `realm-backdrop.png`.
- `Selection/Enhanced/wanderer.png`, `wayfarer.png`.

`Selection/Enhanced/Fonts/Cinzel.ttf` and its `OFL.txt` remain at their original paths, with original bytes and metadata. The mixed-art `generation-provenance.json` is retained as a historical record. Its one mention of `ornate-frame.png` is an explicit, hash-checked documentation exception; it is not a live load or generation path.

## Migration and safety checks

[`tools/ui-art/migrate_legacy_ui.py`](../../tools/ui-art/migrate_legacy_ui.py) defaults to a read-only audit. It scans all supported text files under `Assets`, `ProjectSettings` and `Packages`, including every original `.meta`, scene, prefab, ScriptableObject, material, animation, controller, template, input asset and source file. Missing files from the original reference inventory block mutation. Known retired PNG/metadata pairs may be absent after retirement.

Before mutation it verifies replacement manifest identities, PNG hashes and dimensions, Sprite import metadata and GUID uniqueness. It compares protected embedded artwork metadata to the original blob hashes; it also compares the original binaries when the checkout contains them. Source-only checkouts may omit production binary art, but cannot omit reference-bearing metadata or serialized files.

The tool recognizes exact `{fileID, guid, type}` references. Unknown sprite IDs, raw Texture2D references, non-asset types, bare legacy GUIDs and old builder/load paths are blockers. It changes only the mapped GUID and fileID tokens, preserving all other bytes, line endings and BOMs. Repeating an applied migration makes no additional changes. Retirement performs a fresh audit and requires zero remaining legacy references before unlinking only the explicit allowlist. A changed old PNG or metadata file blocks retirement rather than deleting unreviewed content.

The scan includes editor builders and tests so a later scene rebuild cannot silently regenerate retired assets. Builder integration must replace the old paths in `FantasyUiStyle`, `StartupSceneBuilder`, `AdventureUiBuilder`, `ElementalSkillAssetBuilder`, `GameBackButtonBuilder`, `AdventureFieldBuilder`, `CompanionTrainingBuilder`, `MapSceneBuilder`, `HomeSceneBuilder`, `JourneySceneBuilder` and the startup asset expectations.

```bash
# Audit the complete local snapshot without changing it.
python tools/ui-art/migrate_legacy_ui.py --summary --report tools/ui-art/migration_audit.json

# Apply only the exact mapped references after all gates pass.
python tools/ui-art/migrate_legacy_ui.py --apply --summary --report tools/ui-art/migration_audit.json

# Retire the allowlisted files after the mapped references are gone.
python tools/ui-art/migrate_legacy_ui.py --retire --summary --report tools/ui-art/migration_audit.json

# Exercise the migration's focused safety checks.
python tools/ui-art/migrate_legacy_ui.py --self-test
```

The map accepts the primary `manifest.json` and optional `skill_runes_manifest.json` / `utility_manifest.json` fragments. Duplicate entries must agree on path, GUID, fileID and hash, so merging a fragment into the main manifest remains deterministic.

## Validation status

The migration self-test passes exact-pair replacement, unknown fileID/type rejection, raw-source GUID rejection, unchanged skill identity, idempotence, CRLF/BOM preservation, path containment, partial-snapshot refusal, stale builder-path refusal and changed-old-file protection. Python syntax compilation passes.

The complete pre-application audit passed with all 2,546 required original reference files present, all 136 replacement PNG identities/hashes/importer records validated, zero unknown legacy references, zero stale source paths, and zero blockers. At that checkpoint 901 exact mapped Sprite references remained for the application step. Only the 127 legacy metadata files were materialized locally; their binary PNGs remained in the remote source tree. Repository retirement therefore uses all 254 paths in the allowlist, not only the locally present files.

The application replaced 901 remaining exact Sprite references in 128 files; 67 authored scene surfaces were applied separately. Local retirement removed the 127 present metadata files. The final audit reports zero old references, zero stale builder paths and zero blockers. Remote retirement explicitly includes all 254 paths. Receipts are `tools/ui-art/migration_apply_report.json`, `migration_audit.json` and `migration_final_audit.json`. A successful static audit establishes reference coverage and retirement scope only. Unity import/compile, native scene and prefab inspection, EditMode/PlayMode execution, build and device checks remain pending until performed in an isolated Unity validation project. Visual review must specifically check panel slicing, node tint, gradient transparency, protected background visibility, skill art differentiation and navigation/focus behavior.
