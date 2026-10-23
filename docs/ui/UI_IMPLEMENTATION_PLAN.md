# UI implementation plan and execution record

The source and asset implementation is complete for the existing gameplay screens. Native Unity acceptance is still required. This document describes the current result, including the requested asset replacement and fullscreen portrait continuation.

## Milestones

| Phase | Implemented result | Remaining acceptance |
| --- | --- | --- |
| 0 — Audit | Complete repository/source/reference inventory, supported commands, protected art and legacy identities documented. | Native interaction/visual inspection. |
| 1 — Identity | Shared charcoal/midnight/antique-gold tokens, original branding, ten element identities and theme. | Final typography/contrast on real screens. |
| 2 — Assets | 211 PNG/SVG pairs, 17 synthesized cues, stable metadata/provenance. Includes 120 distinct skill runes. | Unity import and audio audition. |
| 3 — Components | Twelve actual uGUI templates, theme, feedback, modal, safe-area and settings helpers. | Native deserialization and input tests. |
| 4 — Integration | Existing startup, choice, Home, exploration/atlas/dialogue, collection/training, Codex, battle/results/progression and settings receive generated art. Serialized scene references and rebuild paths migrated. | Actual Unity screen capture and gameplay walkthrough. |
| 5 — Motion | Existing HP/EXP/combat/progression sequences retained; cosmetic feedback and committed ornaments added. | Animation/feedback timing, zoom and reduced-motion/flash review. |
| 6 — Audio | Central bounded UI voice; accepted UI/training and committed outcome cues; existing combat/progression SFX retained. | Subjective mix and device audio review. |
| 7 — Portrait | Variable safe-area logical frame, adaptive headers/docks/lists, fullscreen backdrop, original battle grounding and responsive overlays. | Small-phone/tablet/cutout/device touch and performance testing. |
| 8 — QA | Asset integrity/reproducibility, static reference graph, syntax/scope checks and independent source review. Native tests authored. | Unity compile, EditMode, PlayMode and player build. |
| 9 — Organization | New UI in requested content root, editable source under tools, deterministic GUIDs; exact 127 old decorative PNG/meta pairs retired. | Explicit SpriteAtlas packing/profile. |
| 10 — Delivery | Commit/sync development branch using true remote base tree and compare protected hashes/deletions. Six requested documents and migration report supplied. | Production acceptance follows native evidence. |

## Applied replacement sequence

1. Inventory every old UI PNG and Sprite subasset, including the ten-sprite atlas. Separate protected monsters, characters, NPCs, backgrounds and fonts from decorative UI.
2. Generate the 120 distinct runes and compatible circle/readability utilities, merge manifests and regenerate theme references.
3. Apply 67 known serialized Image surfaces and update runtime presenters/builders. Preserve all command components and scene object identities.
4. Remap 901 remaining old Sprite references in 128 files; require full 2,546-file reference coverage, no unknown IDs and no stale generation paths.
5. Retire only the 254 allowlisted PNG/meta paths after a fresh zero-reference audit. Preserve production art, source IDs, scene/prefab GUIDs, original skill audio and gameplay data.
6. Reflow all existing portrait layout owners. Keep physical safe-area inset at the outer owner; nested panels use already-safe coordinates. Preserve the battle arena's original coordinates and scale its complete presentation envelope as one unit.
7. Address review findings, rerun applicable static checks, commit and sync without overwriting unrelated remote changes.

## Authority contract

Do not change Core/Adventure, save schema 10, skill IDs/costs/targets, damage/turns, capture eligibility, route gates, story choices or reward/evolution transactions. A generated icon or success effect may only reflect existing committed state. Unsupported inventory, shop, quest claiming, storage or six-member party commands remain unbound visual frameworks.

Keep canonical monster content and associated definitions, protected character/NPC/world/arena/background art, original font/license and original audio. Exact inherited skill prefab/rune-catalog changes are Sprite substitutions. Scene changes are Image appearance only; adaptive layout lives in presentation scripts. Desktop resizing is the only project-setting change; existing portrait/fullscreen settings remain enabled.

## Reproducible validation

From the repository root:

```bash
python tools/ui-art/generate_ui_assets.py --renderer inkscape
python tools/ui-art/generate_ui_assets.py --validate-only
python tools/ui-art/build_ui_theme.py
python tools/ui-art/build_ui_prefabs.py --validate-only
python tools/ui-art/migrate_legacy_ui.py --self-test
python tools/ui-art/migrate_legacy_ui.py --summary
python tools/ui-art/validate_ui_integration.py --baseline <incoming-local-source-baseline>
git diff --check
```

Use the real incoming remote commit on a full checkout. The local hydration snapshot is documented in `UI_QA_TEST_REPORT.md` and is never used as the remote parent. Tree-sitter checks syntax only; skipped checks are reported explicitly.

## Native acceptance still required

Restore LFS content and open an isolated Unity 6000.5.6f1 project with a disposable validation save identity. Import/compile, run the UI asset validator and fresh EditMode/PlayMode suites, then build the configured target. Capture actual screens on short/tall phones, portrait tablets and safe-area cutouts; check art/text/control separation, masks, battle grounding/effects, Back/Cancel ownership, save-failure recovery and exactly-once commands. Build/profile the explicit new-kit atlas and audition audio. See `UI_QA_TEST_REPORT.md` for profiles and detailed acceptance. Do not report all-device readiness without those results.
