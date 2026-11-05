# Monster size and ground contacts

`MonsterStageSizing` is the shared presentation policy for battle, courses and
monster UI. Its Inspector asset is
`Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/MonsterStageSizing.asset`.
Gameplay levels, evolution unlocks, combat, capture, rewards and saves remain
owned by their existing authorities.

## Data and fitting

The authored registry contains 800 front/back sprites: all five produced forms
of all 80 families. Ancients retain all their artwork but remain locked to their
existing fifth gameplay form. No monster images, sprite GUIDs, definitions or
manifest entries were removed or regenerated.

| Stage | Shared multiplier | Nominal world longest body axis |
| --- | ---: | ---: |
| 1 | 0.50 | 1.00 units |
| 2 | 0.67 | 1.34 units |
| 3 | 0.85 | 1.70 units |
| 4 | 1.10 | 2.20 units |
| 5 | 1.40 | 2.80 units |

The nominal world values use a 2.5-unit square reference and World fill 0.8.
Narrower container constraints and family proportions can reduce the fitted
longest axis. Other contexts default to fill 0.9. Battle keeps its existing
painting-specific near/far perspective and ground anchors.

Fitting uses the visible-body rectangles already authored in `CommerceUiTheme`,
not the PNG dimensions alone. A family envelope covers both facings and every
retained form. Each form is uniformly normalized by its longest visible axis,
then multiplied by stage size inside that stable envelope. Transparent padding
remains outside the visible body; the original sprite is never cropped or
rewritten at runtime. The full padded Image/renderer is uniformly scaled, so
source proportions are preserved even when parent transforms are nonuniform.

The catalog audit found that a linear prototype curve could make some evolved
forms lose visible area. The authored curve grows all 640 adjacent front/back
form pairs by bounding-box area, alpha-covered area and alpha-weighted area for
the current artwork. Native tests also verify strict longest-axis growth for
every family and supported display context. This is presentation normalization,
not a change to evolution requirements.

Inspector tuning is available through:

- `StageScales`: increasing shared multipliers. Retained forms map by their
  index in each definition's evolution arrays.
- `FamilyAdjustments`: one uniform multiplier per family, keeping stage ratios.
- `SpriteAdjustments`: optional normalized visible bounds and natural ground
  contact for unusual shapes. Contacts use original sprite coordinates.
- `Contexts`: fill limits for Home, Detail, Card, Sanctuary, Shop, Dialogue,
  Progression, Result, Identity, SkillCutIn, Battle and World, with Interface as
  the fallback.
- `WorldReferenceSize`: the world-space body container.

Family/context capacity is capped before applying the stage ratio, avoiding a
plateau where several later forms hit the same maximum. Artist tuning that
changes body bounds should be rechecked with the native suite and previews.
Form lookups and family envelopes are cached; no runtime texture reads are used.
Runtime edits to policy arrays must call `InvalidateCache`; Inspector edits do
so automatically.

## Existing presentation owners

`MonsterSilhouetteLayout` fits authored Image sockets. `MonsterArtworkSlot`
remembers the original anchors and offsets for owners that previously assigned
sprites directly, so repeated bindings and resizing do not shrink the slot.
Animation keeps ownership of transform scale/rotation. `MonsterIdleMotion`
breathes around the visible or overridden ground contact rather than transparent
texture padding.

Home and Codex continue to share `MonsterCodexView`. Existing owners also apply
the policy to collection/training/rest cards, Sanctuary, Atlas selection,
dialogue, shop details, battle party/results and skill cut-ins. Item art and
discovery silhouettes retain their existing behavior. Card visibility is bound
outside layout callbacks, preventing graphic disable/enable cycles during a
Canvas rebuild.

`BattleStageLayout` reserves space for the largest family form while framing the
arena, so the camera does not cancel evolution growth by zooming each form to
the same size. Ground pivots, contact shadows and cinematic visual centers use
the same visible-body geometry. Existing environment art and scene hierarchy
remain in place.

World sizing changes artwork-only transforms, preserving contact positions,
sorting, triggers, motor physics and story checkpoints. The author refuses a
monster artwork transform that owns a collider. Existing location captions are
raised only when needed to clear the larger body. The saved course camera has
a +0.5 horizontal composition offset and a minimum horizontal half-span measured
from the actual saved monster/checkpoint spacing (at least 3.1 units, 3.45 in
Astral). `PlatformerCamera` expands its vertical view on narrow portrait ratios
and restores the original lens when the viewport widens. The author retains
custom offsets and wider minimums, raising insufficient width when needed.
Existing distant scenery is proportionally enlarged only when it cannot cover
the authored camera bounds; no new background artwork or terrain is created.

## Explicit authoring and future content

After adding a monster/form to its canonical `MonsterDefinition` and generating
the existing visible-body metadata, run
`Aevareth.Editor.MonsterStageSizingAuthoring.Author` in a closed, clean batch
Editor with a fresh `AEVARETH_TEST_SESSION` token. The corresponding menu is
**Tools / Aevareth / Monsters / Author Evolution Stage Sizes**; the command
intentionally rejects interactive or unscoped use.

This narrow author registers retained forms, validates tuning, binds the saved
Battle scene and fits existing monster sockets in all ten course prefabs plus
Verdant's scene-owned additions. It does not rebuild any screen or level.
No import hook, startup callback or Play Mode entry performs structural work.
Adding an actual gameplay evolution stage still requires the existing gameplay
configuration; the presentation registry does not change those rules.

## Validation and reproducible visual evidence

Validation uses Unity 6000.5.6f1 in serial, closed batch Editors with unique
`AEVARETH_TEST_SESSION` tokens. `JourneySavePaths` isolates test documents and
preference keys. Local receipts and PNGs are under ignored
`Logs/MonsterSizing/`; they are not shipped assets.

- `final-edit.xml`: 188 passed, zero failed. Covers policy, grounding, UI
  resizing/rebinding, saved world content and references, and battle geometry
  for all 80 families in every available gameplay stage at seven portrait and
  safe-area configurations.
- `final-play.xml`: 17 passed, zero failed. Covers live breathing, Home/Codex
  navigation, shop/recovery flows, committed progression animation, and all ten
  realms' live encounters. Both sides execute ranged, direct and ultimate
  cinematics with largest-form geometry; all five ordinary forms are sampled.
  Presentation substitutions leave encounter levels and combat rules intact.
  The run produced 307 runtime frames and checks body bounds and pose recovery.
- `world-play.xml`: three passed, including physical traversal of all 1,414
  saved checkpoints, ten-world load/resume and story presentation.
- `camera3-edit.xml`: 125 passed, zero failed after the visual refinements.
  This follow-up covers the policy's mixed override cache, all saved monster
  approach bounds, background coverage at east/west/high checkpoints and three
  portrait shapes, authoring preservation, parallax seams and project references.
  Together with `final-edit.xml`, 224 distinct EditMode cases passed.
- `camera-play.xml`: seven passed, including camera resize/restore, physical
  traversal and ten-world resume. `camera3-play.xml` repeats five camera and
  ten-world resume checks against the final authored scenery; all passed.
- `camera3-author-repeat-idempotent.txt`: a repeated explicit author left all
  policy, scene and prefab bytes unchanged. `preservation-audit.json` confirms
  original record IDs remain in all 12 changed scenes/prefabs, new asset metadata
  is complete with unique GUIDs, and artwork/monster-definition/manifest files
  are unchanged.
- Saved-scene camera evidence includes 100 battle images covering all ten
  realms, stages 1–5, Rare/Legendary/Guardian forms, and tall/compact portraits;
  20 Home, shared detail, collection, shop and result images; and 40 final world
  approach images (`Previews/World-v4` and `Previews/World-tall-v3`). Visual review
  identified and drove the Guardian camera correction. An additional tall
  Astral `wild-meadow` render verifies the widest saved approach gap. Earlier
  failed diagnostic runs are retained locally and superseded by the passing
  runs above.

Camera previews are distinct from live PlayMode evidence. These runs do not
constitute a physical Android-device test, APK build, performance benchmark or
full human campaign playthrough.

To reproduce saved UI/battle previews, set `AEVARETH_PREVIEW_DIR` to a fresh
directory outside Assets and invoke `MonsterStageSizingAuthoring.RenderBattleSizes`,
`MonsterViewAuthoring.RenderSizingHomeAndDetails`, or
`MonsterViewAuthoring.RenderSizingCommerceAndProgression` with graphics enabled.
Shop fifth-form shots substitute only the preview image; they do not change
purchase levels. For course previews invoke `PlatformerCampaignPreview.Capture`
with `AEVARETH_PREVIEW_LOCATIONS=roaming-wild-1,guardian,secret`, optional
`AEVARETH_PREVIEW_SIZE=540x1200`, and `AEVARETH_PREVIEW_OUTPUT` beneath project
Logs. Defaults retain the established campaign-preview location and 540×960 size.
