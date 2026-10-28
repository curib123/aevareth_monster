# UI refinement and verification record

<!-- complete-execution-delivery:begin -->
## Complete execution delivery, 2026-10-28

This delivery implements the supplied nine-phase execution brief in the existing
project on `main`. The original checkpoint is `3d6d45c`; earlier phase changes
were subsequently committed in `1b1c6e7`. Explicit project instructions take
precedence over the brief's conflicting validation-folder policy: source is
edited in the original repository, while builders and native tests use the
already-existing disposable `aevareth-gameplay-audit-20261026` project with
`CodexValidation/AevarethExplorationValidated` identity. No new repository,
branch, worktree or validation project was created for this delivery. Main's
unsaved scene and player saves are excluded from authoring and tests.

| Phase | Delivered behavior and ownership |
| --- | --- |
| 1. Editor-first UI | One saved CommerceShell prefab supplies Inventory, Shop, Settings, Help and Identity in Home and World Map. Explicit additive authoring owns static controls; existing runtime controllers bind data, purchases, healing and callbacks. Reopening reuses the shell. |
| 2. Backgrounds | Commerce has one painted surface. Battle's outer Battle Environment owns the painting and its animated mesh; the inner stage retains geometry without a second visible Image. Existing art, arena contacts and VFX remain. |
| 3. Home recovery | Manual Home Rest controls and admission are removed. Existing automatic recovery and repeatable camp recovery remain authoritative. |
| 4. Monster details | Home artwork and Codex open the same MonsterCodexView. Locked evolution stages use silhouettes and hide back-art disclosure. Owned-monster Train enters existing training and restores focus on return. |
| 5. Battle clarity | HP/name reservations protect fighter art. Idle filler is hidden; meaningful results, statuses, counters, four equipped skills, inventory, capture, animations and sounds remain. Prism touch scrolling no longer snaps to the old focus every frame. |
| 6. Exploration | The authored field exposes quest/Journal above and one Continue/Talk/Open action below. Existing connected-route movement and canon prerequisites determine travel. Wild presentation lasts 2.5 seconds before automatic battle; no Battle/Maybe Later choices remain. Journal Side quests can guide visits to optional NPCs, camps, trainers, treasure and replayable habitats without changing canon progression. Empty stops grant no dialogue, combat or coins. Completion uses existing transactional autosave and claim keys. Field area increases by world order while preserving each painting's aspect ratio. |
| 7. Continue Adventure | Existing Home entry requests saved exploration return, restoring world/node state. New-game onboarding and pending-battle handling remain on existing startup/save paths. |
| 8. Items | Three stable IDs extend existing effects: Greater Vital Draught (50% heal, 45 coins), Empower Elixir (30% offence, five turns, 55 coins) and Weakening Flask (25% enemy offence reduction, five turns, 55 coins). Existing item IDs, prices and effects are retained. Shop exposes all 16 items; treasure grants the greater potion once, and each realm's main finale adds one elixir/flask while retaining its two matching Prisms. Existing completed claims receive no retroactive duplicate reward. |
| 9. Convergence | The unreferenced Nearby runtime UI partial and its metadata are removed after caller/GUID checks and native gates. Runtime fallback painting creation moves into explicit guarded scene authoring. Existing required builders use the shared linear field authoring layout. No broad asset cleanup is performed. |

The initial audit found a hybrid saved-scene/runtime UI, duplicated commerce and
battle painting, manual Home recovery UI, separate Home detail presentation,
branch controls and obsolete exploration instructions. The implementation reuses
WorldSession, WorldProgress, StoryRoute, commerce effects, codex, recovery,
movement, pooling and save ownership. It adds no dependency, save manager, combat
effect type, world ID, enum value or parallel controller.

Classification: **KEEP** dynamic products/targets, quest rows, stateful combat,
VFX/audio, automatic/camp recovery, saved-map data and all monster production
content. **MIGRATE** static commerce shell, field placement, battle painting and
Home details into their canonical authored/shared owners. **REMOVE** the proven
unreferenced Nearby factory/handlers and runtime missing-painting construction.
Inactive serialized field controls remain because current explicit editor
builders consume them; they are not visible runtime alternatives. Uncertain
production assets are retained rather than inferred dead from text search.

Actual Coplay MCP 10.3.0 calls inspected instance/project/scene state, compiled
source, executed guarded builders, saved/reopened authored assets, rendered
captures and ran native EditMode/PlayMode tests through the configured port 8080
server. The bridge was accessed using its installed Python MCP client because
Unity tools were not exposed directly in this session. No second provider or
package was installed. Builder operations target only the validation identity.
Verified authored assets are integrated at their original main-project paths
without replacing their `.meta` files.

Verification so far: final complete MCP EditMode run **1,642 passed, zero failed,
two batch-only guarded skips** (1,644 total, 690.36 seconds). The separate
startup-authoring batch passed **2/2**, zero failures/skips (3.82 seconds), covering
all **1,644 logical Editor cases** with passing latest results. Python tooling **79/79
passed**. Focused native gameplay gates cover authored commerce, shared details,
training, saved Home continuation, linear context actions, automatic wild
admission, chest persistence, optional visits, recovery focus, replayable habitat
return, Prism scrolling and accepted item/status checkpoint persistence. The
first GUI gameplay attempt was canceled after exposing old test callers for the
retired field World Map button. The subsequent full batch run executed all 205
cases: **190 passed, 15 failed, zero skipped** (1,941.86 seconds). Follow-ups
corrected obsolete UI callers/layout assertions and explicitly completed authored
transit camps through their native UI. The last four-case route/discovery check
passed **4/4** (161.66 seconds), including the full veteran route, fixed stop
positions, original rewards, optional replay, free camp recovery and pointer
travel. **All 205 logical gameplay cases have passing latest results across the
preserved broad and focused runs**, as recorded in `final-play-coverage.json`.
This is not a claim that the original full run passed. The earlier cold-load
180-second timeout passed unchanged in later runs; no timing budget was raised.
The signed Android 1.0.4/code 5 build succeeded directly through Unity
BuildPipeline: exit 0, zero BuildReport errors/warnings, 1,324.12 seconds.
Independent signature, manifest/version, ARM64-only ABI, non-debuggable portrait,
ZIP integrity and 16 KB ZIP/ELF alignment checks passed. The APK is
`Builds/Android/Aevareth-1.0.4-complete-execution-arm64.apk`, 811,372,095 bytes;
SHA-256 `e68e0006398fdd3045bcd3637f4a8f1b915df3cb7bf3f1487102d2a0d23bd492`.
See [Android release](android-release.md) for actual build/artifact evidence.

Local evidence lives in `Logs/CompleteExecution/2026-10-28/` (ignored):
`baseline.json`, actual MCP request/results, `final-full-edit-result.json`,
`tooling-final.txt`, `asset-integration.json`, commerce before/after captures,
battle before/candidate captures at 960/1200/1024 height, and 14 native field
renders in `field-current/`. Early Verdant and late Astral 360x640 renders were
visually inspected: quest/action remain separate, the avatar is visible, and
retired chrome is absent. Larger late-world maps make existing art softer; no
new terrain artwork or physical-device performance certification is claimed.

Final preservation (`final-preservation.json`): **4,679 invariant files unchanged**,
including **all 1,278 canonical monster files** and **2,706 retained original
metadata files**; zero violations or duplicate GUIDs. The only removed original
metadata belongs to the proven-unreferenced Nearby partial. Art/audio, Data,
world enums and save owners, seven build indices, Packages and main settings
remain protected. Production source/assets/packages matched the tested validation
candidate before build; post-build parity/identity restoration is recorded in
`final-candidate-parity.json`. The build-generated URP runtime-debugger-list
delta was preserved and restored only in the disposable candidate; main never
changed. Current documentation intentionally differs from the candidate. Ponytail shortcut/debt markers: zero; final diff
whitespace check passed. Uncertain production alternatives and original licenses
remain retained.
No physical Android install/upgrade, touch/FPS/thermals, subjective audio review
or human full-campaign pacing test is claimed.
<!-- complete-execution-delivery:end -->

Date: 2026-10-27. Comparison checkpoint: `1aa972e`.

## Scope and reference evidence

This delivery refines the existing Home, world-selection atlas, Journey Journal,
Codex, Inventory, Shop, Player Profile, shared header and three-destination dock.
It retains the parchment, antique gold, dark teal and original artwork language.
The supplied brief describes nine screenshots, but the attachments available to
this session contain the text brief only. No original screenshot-to-result pixel
comparison is claimed. Fresh native Unity captures establish the before/after
evidence instead.

The project uses a hybrid UI architecture: saved scenes and serialized component
bindings supply the existing objects and artwork; runtime layout components fit,
reparent and populate them. This change extends that architecture. It does not
rebuild production scenes or introduce replacement screenshot-based screens.

## Screen changes and observed results

| Surface | Before | Implemented behavior and reviewed result |
| --- | --- | --- |
| Home | Uneven section spacing and cramped collection metadata. | Existing safe-root placements now coordinate the featured monster, compact information panel, horizontal collection, Journal preview and Continue Adventure action. Collection art has separate text reservations; level and HP use larger text. The objective preview stops after its first sentence. Native 360, 720 and tall portrait captures retain separate artwork, metadata, Rest and navigation regions. |
| World-selection atlas | Large lock medallions and loosely placed map controls competed with the map. | Small, consistent medallions and lock icons retain muted-gold selected rings. Journal and recenter controls occupy the upper toolbar, and the selected-realm guide is compact. Corrected explicit atlas layout brings the recenter action to approximately 48 pixels when normalized to a 360-wide viewport; the earlier 30.6-pixel observation came from the incomplete preview layout. After V3, nameplates use fixed 44-unit wrapping text in a 400 × 164 plate with a 400 × 456 containing hit area, while medallion sizes stay small. Separate corrected atlas captures and runtime verification cover this last presentation change. |
| Journey Journal | Fixed-height cards mixed long lore with progress and large actions; lower entries and modal placement required correction. | Quest rows show title, classification, completion count, next objective and one View quest action. Full quest summaries and earned dialogue remain in the quest detail view. Story, Side quests and Postgame have distinct selected states. Per-tab position, selected evidence and focus are retained across reopening; the originating quest position is retained when returning from reopened evidence. Claims appear as enabled rewards only when earned; pending milestones have disabled explanatory states. V3 remeasures rows after layout/font changes, uses 144-unit actions and caps the short locked-Postgame panel. Targeted V3 captures confirm the previously clipped objective and challenge text are complete. |
| Codex detail | Stats occupied one cramped line, sections had fixed spacing, and only the skill subregion scrolled. | One viewport now contains identity metadata, art, description, evolution stages, a two-column stat grid, owned equipped skills and the complete skill archive. Skill cards measure their text in a Codex-specific reading layout. The final Reality Break card, including description and requirements, is visible in native bottom captures. Unknown entries retain silhouettes while suppressing names, elemental details, forms, stats and skills. Front/back controls appear only when a distinct back view exists. |
| Shop | Large products and permanent explanatory filler reduced useful space. | Equal-width two-column product cards show artwork, name and price. Items/Monsters retain their original categories, selection and purchase authority. The detail sheet contains quantity, total, availability and the existing Buy action; descriptions have a separate bounded reading viewport. Native captures distinguish owned/disabled monster purchases and show quantity changes without overlapping actions. |
| Inventory | Large cards, weak quantity emphasis and an always-visible selection hint. | Compact cards share the Shop design and emphasize owned quantities. Selection details appear only after selecting an item. Empty inventory has a genuine empty state. Healing targets retain their saved HP and existing use restrictions in a clipped target list. Native populated, empty and target-state captures retain reachable fixed controls. |
| Player Profile | The portrait expanded across its parent, overlapping the starter card and labels. | A dedicated aspect-fitting portrait slot prevents the previous expansion. The capped, centered profile panel separates title/close, portrait, saved identity and first-bond artwork/name. Native 360, 720 and 2400-high captures show no portrait/monster/text overlap. The profile reads saved identity and saved starter data; it does not reopen character or starter selection. |
| Shared chrome | Avatar, wallet and action sizing varied; selected navigation needed clearer treatment. | Existing shared header actions use consistent fitted targets and a compact wallet. The Home/Adventure/Codex dock keeps three equal destinations and a muted-gold selected marker. Identity and Settings hide commerce header/dock duplication. Full-display captures show fixed chrome within the rendered display. |

## Redundancy and presentation changes

- Removed the permanent Shop/Inventory selection hint when products already exist.
- Replaced full quest summaries in the main list with a short next objective;
  original summaries and saved responses remain accessible in quest details.
- Replaced repeated Evidence action captions with View quest.
- Removed the redundant profile persistence sentence and duplicate commerce
  header/dock from the profile modal.
- Removed duplicate compact-card elemental decoration while retaining elemental
  information on the featured monster and appropriate detail views.
- Shortened skill-state captions and removed repeated reference/no-cooldown
  metadata from the Codex reading layout where it added no decision information.
- Retired the old Codex reference hint from the scrolling detail flow. Existing
  learned/unlearned moves, equipment slots, values and requirements remain.

## Shared implementation

`PortraitResponsiveLayout` remains the safe-area and logical-coordinate utility.
`GildedLayout`, `CelestialHeader`, `CelestialNavigation`, `MonsterCardPanel` and
`CommerceUi` continue to supply shared placements, chrome and visual primitives.
No new production prefab or scene authoring is required.

`RealmPanel` now converts the actual canvas bounds into its possibly scaled and
offset owner's coordinates before fitting the modal. Layout observation tracks
the canvas, display, safe area and owner transform. Focus reveal occurs when focus
or layout changes, rather than every frame, so touch scrolling and inertia are
not continually canceled. Restored Journal scroll positions explicitly preserve
their offset through the initial focus update.

Journal row measurement has building/measuring guards, two bounded settling
passes and cached viewport/width metrics. Stable frames skip measurement and
scroll interruption; resizing or font rebuilding triggers remeasurement while
preserving the current scroll position. The short locked-Postgame view uses a
1300-unit maximum panel height without shrinking its established reading scale.

`CommerceHost` owns modal chrome and saved identity presentation.
`InventoryShopView` owns product selection and bounded detail/target viewports;
all purchases and item use still call the existing `WorldSession` authority.
`MonsterCodexView` reuses existing serialized objects inside one content flow.
`SkillCardPanel.LayoutArchive` applies only to Codex reading surfaces, leaving
other skill presentations on their established layout path. Its measurement
cache invalidates for width, compact mode, text, font identity, font atlas
revision, pixels per unit, font size, line spacing and font style. A normal
`Show` invalidates the cache and restores the shared presentation. Skill data
is populated once per immutable Codex entry snapshot; form/back previews reuse
that entry's unchanged learned/equipped/finite-use values.

## Data and project boundaries

The UI changes do not introduce a save schema, price, reward, combat, skill,
evolution, quest or world-unlock rule change. Unknown-monster concealment and the
completed-activity/recorded-choice checks remain in place. Browsing fixtures
compare private validation-save bytes before and after inspection.

Native validation uses the disposable project
`C:/Users/studi/aevareth-gameplay-audit-20261026` with identity
`CodexValidation/AevarethExplorationValidated`. Synthetic sessions use private
temporary files. The main project's active scene and player save identity are
not validation targets. Monster production assets, metadata and original GUIDs
remain protected by the project rules. Final verification found all 1,436
protected files unchanged, including all 1,278 canonical monster files.

## Evidence and actual verification

Evidence root: `Logs/UiRefinement/2026-10-27/`.

| Evidence | Status and interpretation |
| --- | --- |
| `baseline/` | Initial native 720 × 1280 captures. The original Journal host was incorrectly sized at 100 × 100; those Journal images are invalid comparison evidence. |
| `baseline-corrections/` | Corrected original Journal captures using a stretched host, plus populated Home baseline. Use these for Journal/Home comparisons. |
| `final/` and `final.log` | Earlier run ended with a validation-helper reflection argument mismatch before Journal/atlas/test completion. Retained as historical evidence, not a successful final run. |
| `final/rejected-inset-captures.json` | Twelve camera-viewport simulation images are explicitly rejected. Their camera/RenderTexture coordinate mismatch clipped fixed controls. They establish neither successful safe-area support nor a confirmed physical-device defect. |
| `final-v2/ui-layout-receipt.json` | 80 native full-display captures: 16 states at 360 × 640, 720 × 1280, 1080 × 1920, 1080 × 2340 and 1080 × 2400. Automated geometry reported zero failed cases. Independent visual review nevertheless found Journal text overflow, so this run is not accepted as final visual success. |
| `final-v2/editmode-ui-results.xml` and `editmode-ui-receipt.json` | 13 selected EditMode fixtures executed 147 cases: 143 passed, 4 failed, zero skipped/inconclusive. This is a failed historical run. |
| `final-v3/ui-layout-receipt.json` | 80 native full-display captures, zero failed cases with visible text overflow now treated as a capture failure. Independent visual inspection confirms complete first-quest objectives at 720 and 2400-high shapes, complete first earned-Postgame description at 720, and compact locked Postgame at 360. |
| `final-v3/editmode-ui-results.xml`, `editmode-ui-receipt.json` and `final-v3.log` | All 147 cases across the 13 selected EditMode fixtures passed: zero failures, skipped or inconclusive; 133.469 seconds; Unity exit 0. This run precedes the final atlas label/hit-area and Codex measurement-cache changes. It is not a full-project or final-source full-suite claim. |
| `atlas-final/` | Five native portrait captures of the initial enlarged nameplates report zero geometry failures. Visual review rejects this historical result: 720-wide captures lose second words from Astral Reverie, Verdant Reach, Zephyr Heights and Tideglass Coast. Superseded by `atlas-verified/`; geometry alone does not establish text completeness. |
| `atlas-verified/atlas-layout-receipt.json` and `atlas-verified.log` | Five corrected atlas captures, zero strict failures, Unity exit 0. Independent 360/720 inspection confirms full Astral Reverie, Verdant Reach and Zephyr Heights; the 2400-high capture also confirms complete two-line Tideglass Coast. At shorter heights its lower plate crosses the intended pan/scroll viewport boundary, rather than losing text within the label. Final atlas visual review is accepted. |
| `gameplay-ui.xml` and `gameplay-ui.log` | Fourteen selected PlayMode cases executed: 11 passed, 3 failed, zero skipped/inconclusive; 332.998 seconds. Failures were the 180-second Codex scenario timeout, unfinished required native atlas capture and first-time Starter Selection scene readiness while saved onboarding had advanced. This is a failed historical run against the earlier atlas label candidate; no 14/14 success is claimed. |
| `final-focused-editmode.xml` and `final-focused-editmode.log` | Latest-source focused EditMode: 68/68 passed, zero failures/skipped/inconclusive; 48.0665423 seconds; Unity exit 0. Coverage includes Codex, responsive UI layout, realm skills, skill variants, world discovery and world unlock notices, including the final cache and atlas changes. |
| `final-gameplay-followup.xml` and `final-gameplay-followup.log` | Latest-source native PlayMode follow-up: 5/5 passed, zero failures/skipped/inconclusive; 56.7708692 seconds; Unity exit 0. The previously timed-out Codex case passed without changing its 180-second timeout. Across the historical 11 passes and this follow-up, all 14 distinct selected gameplay cases have a passing execution; this is not a single uninterrupted 14/14 run. Optional screenshot-export gating was disabled for the functional follow-up, so no successful PlayMode screenshot export is inferred. |

The V2 Journal observation is concrete: the first quest's next objective lost its
final word at 720/1920/2340/2400 captures because preferred text height was about
84–86 logical units while the row reserved 49.6. Earned Postgame descriptions
also exceeded their allocated heights. The capture receipt recorded these as
observations rather than geometry failures; zero geometry failures must not be
reported as zero text defects.

The four V2 test failures were one Journal touch-target comparison of
43.9999695 against 44 pixels, and three Codex return-to-top bounds assertions.
The latter measured recursive descendant bounds, which include transparent
sprite padding, rather than the ScrollRect content rectangle. The corrected
test retains the final-skill reachability assertion and also checks that the
first metadata is visible. A corrected assertion is not itself a passing rerun.

## Acceptance limits

The reviewed full-display native images support the profile-overlap correction,
separate Home sections, compact commerce cards, readable detail organization,
unknown-monster concealment, distinct Journal tabs and final-skill accessibility.
V3 captures also support the Journal reflow correction, and all 147 selected
EditMode cases passed before the final atlas and Codex cache changes. The latest
source passed 68 focused EditMode cases and 5 native PlayMode follow-up cases;
all 14 distinct selected gameplay cases have passing evidence across the two
PlayMode runs. The successful capture passes produced 85 native PNGs. The final accepted
state/resolution set contains 80 frames: 75 common V3 frames plus five final
atlas frames, replacing the earlier five atlas views.
`Logs/UiRefinement/2026-10-27/accepted-captures.json` identifies that exact set. No outstanding Critical or Major defect was found
within this verified scope. This does not claim a fresh full-project suite on
the final source or physical-device acceptance.

The user explicitly chose to preserve the existing text system and finish the
UI refinement, superseding the original TextMeshPro request. These surfaces
retain `UnityEngine.UI.Text` and the established fonts for compatibility and to
avoid an unrelated migration. TextMeshPro is therefore not an outstanding
acceptance requirement. Body text is larger in the revised surfaces, but some
supporting text and map labels remain small at the 360-wide host. The compact
locked-Postgame modal was accepted by targeted V3 visual review.

These are native EditMode camera renders and synthetic-state assertions. They
do not certify physical Android touch targets, notches, gesture areas,
`Screen.safeArea` execution, TalkBack/accessibility compliance, device font
rendering, FPS, thermals, or an Android build/install/upgrade. No fresh full
PlayMode suite or APK is implied by this UI evidence. The five full-display
shapes do not replace asymmetric device-safe-area validation.

PlayMode checkpoint JSON is not automatically a screenshot receipt. The current
`runtime/` checkpoints report `captureStatus: missing-or-incomplete` where
`ScreenCapture` did not finish within three seconds and geometry alone was
retained. Such checkpoints support only their executed functional/geometry
assertions; the native EditMode PNGs remain the visual evidence for those states.

The Home/atlas preview header is not bound to a running `AppRoot` session and
can show a zero wallet/avatar independently of the synthetic party fixture.
Commerce preview shows its explicit fixture wallet and profile. Those images
cannot by themselves certify live header-to-save binding or real purchases.
The selected native PlayMode cases provide separate executed evidence for
commerce, first-time identity/startup and navigation behavior. Those assertions
do not make the unbound EditMode preview header a live-save visual receipt or
certify physical Android touch and device-specific startup timing.


## Shared close button, 27 October 2026

Panel-style multiplication-glyph controls are replaced by a shared native close
medallion: teal face, gold rim and font-independent X, with hover/focus, pressed
and disabled tints. CommerceUi.CloseButton creates the control with a 144-unit
square transparent hit target (48 logical pixels at 360-wide portrait).
GameCloseButtonGraphic.Apply upgrades the existing training Button in place,
retaining its listeners/navigation and hiding its former panel decoration.
Identity, inventory/shop selection, settings/help, realm panels, training and
battle item/prism drawers share the control. Existing Back/Return actions retain
their presentation. No scene/prefab authoring, art dependency or save change is needed.

[Current Settings preview](ui/game-close-button-2026-10-27/settings.png).
Isolated verification: 52/52 focused EditMode tests, zero failures/skips, Unity
exit 0. Pointer and submit dispatch confirm the original action fires once after
repeated styling. Twenty-one native EditMode captures cover seven actual views
at 360x640, 720x1280 and 1080x2400; 24 close geometry/mesh checks pass. Closing
inventory, item selection, identity, settings, training, realm and battle item
views uses their actual handlers and leaves the synthetic world save unchanged.
All 1,436 protected files, including 1,278 canonical monster files, are unchanged.
Evidence: `Logs/GameCloseButton/2026-10-27/`. No new PlayMode suite, APK build or
physical-device input qualification is claimed for this visual control change.


## Story-driven character dialogue, 2026-10-29

The story presentation is now a reusable authored bottom dialogue box, with
original character portraits above the box, fantasy parchment/brass/teal styling,
speaker names, named expression sprite overrides, smooth unscaled entry/line
transitions and a subdued continue indicator. The screen-wide native uGUI target
supports pointer/touch and keyboard/controller Submit. One admitted gesture
reveals or advances exactly one step. Long and rich text pages through TMP without
reflowing words as letters appear; Reduced Motion displays the page immediately.

The shared prefab replaces NPC story display, the dynamically generated activity
reading/details/Continue controls, and the separate tutorial panel/buttons. The
four tutorial checkpoints, eligible canon choices, accepted responses, quest
flags, rewards, return focus and retryable failed writes keep their original
WorldSession/AppRoot owners. Scene/component interruption releases presentation
without acknowledging content. Escape/controller Cancel retains intentional NPC
and activity cancellation; tutorial Cancel remains blocked. Encounter deferral/recovery, the introduction,
world unlocks, battle/progression cinematics and read-only Journal evidence retain
their existing purposes.

The serialized catalog migrates 2,678 keys and 59 speaker identities. Exact-content
verification covers every authored map dialogue, story phase, activity prompt,
choice response and tutorial page. Original strings and original portrait assets
are retained. Expression variants are Inspector-configurable sprite slots with a
safe original-portrait fallback; no new expression artwork was generated.

`StoryDialogueBuilder` explicitly authors the prefab, data and existing scene
bindings in isolation. The existing author-all pipeline includes the migration.
Nested scene canvases inherit the existing camera/render mode and use a normalized
local scale; responsive layout keeps the box and portrait separate across portrait,
tablet and landscape hosts without changing production orientation settings.
The existing BattleSerif/DejaVu Serif font supplies a baked 1024-square SDF atlas.
Only the mobile distance-field shader, its properties include and license were
copied from installed uGUI's TMP Essential Resources, preserving their GUIDs.
Provenance hashes are in `Logs/StoryDialogue/2026-10-29/tmp-resource-provenance.json`.
Packages, original metadata, world/enum IDs, saves, build indices, monster art and
associated data are preserved.

Validation used Unity 6000.5.6f1 in the disposable filesystem project with the
CodexValidation/AevarethExplorationValidated save identity. The full native
PlayMode run passed 207/212 cases; focused rechecks passed 50/52, followed by 2/2
remaining route cases. The latest result for all **214 distinct native cases is
passing**, with zero skips. This is combined coverage, not one final full green
run. `native-latest-results.json` maps each case to its latest XML result; failed
authoring and earlier test runs remain available rather than being overwritten.
Coverage includes page/speaker order, whole-screen pointer targeting, duplicate
submit/multitouch, save-failure retry, optional Cancel, tutorial checkpoint/restart
and same-frame disable, control restoration, encounter deferral, route/battle
return, saved epilogue rewards and existing gameplay integrations.

Eight actual Unity Editor camera renders cover Lira and Rowan at 1080x1920,
1920x1080, 2340x1080 and 1536x2048 in `previews-final/`. Visual inspection confirms
readable text and clear portraits above the bottom box. The wider dialogue host
does not change the existing field's portrait composition or production
orientation. Headless PlayMode capture requests yielded geometry receipts but
did not finish framebuffer PNGs; those are not runtime screenshot evidence.
Physical Android touch, a new APK/release build, device performance and main
Editor post-copy compilation are not qualified by these desktop checks.

The final broad EditMode run passed 1,639/1,649 cases. It caught one new inactive
Canvas prefab scale issue in addition to nine unchanged monster expectations.
Authoring beneath a temporary Canvas fixes the saved root scale without runtime
UI construction. Reauthoring and all five dialogue contract tests pass; the
affected Home/dialogue/responsive suite then passes **52/52**, zero skips and
Unity exit 0. Latest coverage is **1,640/1,649 passing Editor cases**, with the
remaining nine recorded in `unchanged-asset-checks.json`: eight habitat checks
expect five stages for species whose preserved data has three/four, and the
sanctuary check expects 225 produced stages versus the current 250. Their test,
type, monster and data inputs are unchanged from the starting hashes; their
pre-existing status is inferred from those identical inputs, not a separate
original-code baseline run. The production library was not altered to satisfy
those expectations. `editor-latest-results.json` retains the full result mapping.

The final native presenter recheck passes **8/8**, and the final affected Editor
recheck passes **52/52** after the Canvas-context fix. Unity serializes the
child-authored Canvas as World Space in the reusable prefab; standalone Open
explicitly selects Screen Space Overlay, while nested instances preserve their
authored host camera. Native raycasts cover all corners and the center.

Guarded application copied 19 validated authored/vendor files into `main`, backing
up replaced files locally first. `application.json` and `preservation-final.json`
confirm source/candidate asset and code parity, no duplicate GUIDs, no original
file deletions, and unchanged hashes for all 3,385 protected starting inputs,
including all 1,303 canonical monster files and 2,736 starting metadata files.
Only the Home/World Map saved scenes and FirstJourneyExperience prefab were
migrated; the main Editor's active scene was not operated or saved. The existing
encounter Back and recovery controls are retained because gameplay still uses
them. No production save, package, setting or build-order change was applied.
The repository tooling suite also passes **79/79** using its existing pinned
requirements in a local ignored dependency directory; the initial system-Python
run lacked PyYAML and is retained separately. Code/assembly/document whitespace
checks pass. `validation-summary.json` indexes the final combined evidence.
