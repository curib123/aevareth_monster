# Unity project context

## Confirmed unused art cleanup, 2026-10-29

Removed only the unreferenced V2 `lanternroot-farm.png`, V4
`lanternroot-farm-v4.png` and Commerce Items `capture-sigil.png` images and their
metadata, plus the empty V4 directory metadata (9,633,880 image bytes). V2 retains
its original folder GUID and both active exploration paintings. The legacy
`capture-sigil` inventory/save ID remains unchanged. No folder renames are needed.

Before this documentation entry, all 5,096 retained project-subtree files match
their pre-cleanup SHA-256 hashes, including all 1,303 canonical monster files.
No surviving Assets, ProjectSettings or Packages text references deleted GUIDs
or image filenames. Retain editor/test sources, builder-loaded artwork, Resources,
licenses, provenance, reusable prefabs and protected monster-associated content;
absence from one running scene does not establish that these are obsolete.

Fresh Unity 6000.5.6f1-x86_64 batch EditMode attempts in the disposable
`C:/AevarethCleanupValidation-20261029` copy failed before tests: both the cleaned
copy and restored pre-cleanup assets produce the same 922 distinct compiler
diagnostics (missing UI/Input System dependencies in the current package setup).
Both logs terminate with return code 1. No EditMode, PlayMode, player build or
runtime success is claimed. Packages were not repaired as incidental cleanup.
Validation uses CodexValidation/AevarethExplorationValidated; player saves and
main scenes were untouched. Raw hashes, recovery files, reference checks and
baseline/candidate logs are local under `Logs/AssetCleanup/`.


## Offline preflight repair applied, 2026-10-29

The missing exploration author output is now applied: eleven reusable marker
instances cover all current/adjacent-node junctions; tutorial pages 1/2 match
their existing source. ExplorationNodeBuilder already supported the disposable
identity/path, so no author guard change was needed. Long feedback uses measured
height; stale presentation assertions and native route framing are reconciled.

Fresh isolated verification: 1,670/1,670 full EditMode and 2/2 native pointer/wild
journey cases, zero failures/skips. Reference scan: 8 scenes, 142 prefabs, 31,428
components, zero problems. Exactly eleven hash-verified candidate files were
applied; all 1,303 monster files, original metadata/GUIDs, map Data, world/save IDs,
other scenes, packages, production settings/signing and player saves are preserved.
The full PlayMode baseline and M1–M8 remain pending; no APK/device qualification
is claimed. The initial red baseline below remains historical evidence. Current
details and raw receipts: docs/gameplay-story-audit.md and
Logs/OfflineMigration/2026-10-29/.

## Initial offline gameplay migration preflight, 2026-10-29

Migration M0 at `b21845bc10772cf3a9008ac3b5141d4eec16dba2` is blocked; no
Search, roster, battle/checkpoint or release migration has been applied. Fresh
isolated results: structure passes, Python 79/79, EditMode 1,627/1,670 (43 failed),
focused PlayMode 10/11 (one failed). The full PlayMode attempt was canceled after
repeated exploration exceptions and is not a completed suite.
The read-only native reference scan passes for eight scenes, 141 prefabs and
30,887 components; valid references do not resolve the functional marker failure.

The initial saved World Map binds one exploration marker, while
AdventureFieldView now requires current plus adjacent markers: two at arrival,
up to eleven at existing junctions. This causes 42 Editor failures and the native
exploration failure. The other Editor failure is tutorial/1 source/catalog text
drift. Preserve these as baseline failures; do not start the gameplay migration
until isolated authoring and native regression checks restore this gate.

All 5,825 tracked inputs have a hash-verified external recovery snapshot; all
1,303 canonical monster files, original metadata/IDs, scenes, player saves,
production settings/packages and signing remain unchanged. Validation uses
`C:/AevarethOfflineValidation` with `CodexValidation/AevarethExplorationValidated`.
Some older authors require `C:/Users/studi/aevareth-sigil-validation`, whose parent
cannot be created on this host; their guards were not bypassed. There is no
connected Android target or verified Unity MCP session. See
`docs/gameplay-story-audit.md` for the complete current M0 receipt and
`Logs/OfflineMigration/2026-10-29/` for raw evidence. Historical successful runs
below do not override this fresh failing baseline.

## Revised monster artwork framing and dialogue focus, 2026-10-29

Art revisions require updating primary sprite crops and the serialized visible
bounds used by Home, starter cards, codex, field and battle. Run the explicit
`MonsterPresentationBoundsBuilder.Refresh` only in an idle disposable validation
project with external `AEVARETH_MONSTER_FRAMING_OUTPUT`. It rejects production and
validation Assets output, expands only active primary crop rectangles at the
existing alpha threshold of 32, checks every sprite identity after import, and
rebakes cached rectangles using stable GUID/local-ID keys across scene changes.
Do not use complete SpriteRect provider writes for a crop-only repair: they
normalize unrelated pivots/root IDs. Preserve all other metadata properties,
unused sprite slices, PNGs, active manifest limits, and the 250 retained pairs.
Copy only verified changed assets after tests; never operate unsaved main scenes.

`StoryDialogueView.Close` also clears its own disabled selection when a valid
return target no longer exists, while preserving focus already transferred to
another view. Native regressions cover absent/inactive/destroyed targets.

The current pass has 1,655 distinct passing Editor cases (1,654 broad plus the
new guard case), 10 focused native presenter cases, 18 Android-tooling checks,
a clean native scene/prefab inventory and 3,672 stall-free/legal configured
combat trials. The full gameplay run/new APK remain pending; final evidence and
limitations belong in `docs/gameplay-story-audit.md`, `docs/android-release.md`
and `Logs/GameIssues/2026-10-29/`. Prior receipts below retain their historical
counts and do not describe this newer source state.

## Tap-to-advance character dialogue, 2026-10-29

NPC speech, expanded-realm activity prompts/responses and the four saved Lira
checkpoints use one authored `StoryDialogue` prefab and `StoryDialogueCatalog`
resource. `StoryDialogueView` owns only presentation: ordered speakers, original
portraits, named expression sprite overrides, native TMP pagination/typewriter,
unscaled fades, safe-area layout and one screen-wide pointer/submit target.
A tap reveals the current page; another acknowledges it. Frame/time admission,
primary-pointer ownership and completion-version guards prevent duplicate events.
Reduced Motion reveals each page immediately. Optional NPC/activity conversations
preserve Escape/controller Cancel without accepting a choice; tutorial Cancel is
consumed. Disable/unload never acknowledges story content and releases the overlay
and its host controls.

`WorldMapScreen`, `AdventureActivityView` and `FirstWorldTutorialView` retain the
existing WorldSession/AppRoot completion authorities. Every tutorial checkpoint
still saves separately. Activity eligibility, permanent choices, rewards and save
retry remain domain transactions; reading and paging grant nothing. A successful
activity shows its accepted response before returning control. Locked activities
show their existing reason and return to exploration. The encounter briefing,
its Back/defer and recovery actions, the eight-second introduction, unlock reveal,
battle cinematics and Journal evidence remain separate retained flows.

The new catalog contains 2,678 conversation keys and 59 speaker entries. Original
map/phase/activity/choice text remains in its original assets and is copied
verbatim into editable line arrays. Keys are `node/<map>/<node>/<phase-or-base>`,
`activity/<id>/prompt`, `activity/<id>/response/<choice>`, and `tutorial/<page>`.
`{player}` and `{starter}` resolve only for display. Match a line's Expression to
its speaker's named sprite variants; absent variants fall back to the original
portrait. Existing portrait artwork is retained; the migration does not invent
new facial-expression art. Authoring appends missing keys without overwriting
existing Inspector-authored conversations.

Use explicit `StoryDialogueBuilder.BuildAndRender` only in the disposable
CodexValidation/AevarethExplorationValidated filesystem copy, with preview output
outside Assets. It refuses the main project and dirty loaded scenes. The existing
author-all pipeline runs dialogue authoring last. Scene instances nest under the
existing canvas with its camera/render mode and unit local scale; dialogue layout
normalizes against that root's scale, including landscape hosts. Platform
orientation settings remain unchanged. Original resource/scene GUIDs stay intact.
Author the reusable inactive prefab under a temporary Canvas to retain unit scale;
standalone Open uses Screen Space Overlay, while nested instances retain the host
camera. This handles Unity's nested-Canvas serialization without creating UI at runtime.
The native serif atlas is authored from the existing BattleSerif font and retained
at build; the mobile SDF shader/include and license come from the already installed
uGUI package. No package or save-format change is required.

Delivery evidence and limitations belong in `docs/ui-refinement.md` and
`Logs/StoryDialogue/2026-10-29/`. Never validate against player saves or save the
main Editor's active scene from memory.

Delivery validation: 214 distinct native PlayMode cases have passing latest
results; the final presenter recheck is 8/8 and affected Editor recheck is 52/52,
zero skips. Latest broad/focused Editor coverage is 1,640/1,649; nine unchanged
monster-stage/habitat expectations remain, documented in the QA record. All
3,385 protected starting inputs, including 1,303 canonical monster files and
2,736 starting metadata files, retain their hashes. Nineteen validated authored
and vendor files were applied with source/candidate parity and no original asset
deletion or duplicate GUID. Eight responsive Editor camera renders were inspected.


<!-- complete-execution-current:begin -->
## Nine-phase execution update, 2026-10-28

The current delivery supersedes older descriptions of manual Home Rest,
branch-oriented field chrome and a runtime Battle backdrop fallback. One saved
CommerceShell owns static commerce/settings/help/profile controls; runtime data,
transactions and focus bind to those authored controls. Battle's outer painting
owns its mesh; the disabled inner Image retains arena geometry. Missing painting
construction belongs only to explicit scene authoring.

Home and Codex share MonsterCodexView, including locked-stage silhouettes and an
owned-monster Train action. Home Continue Adventure uses the existing saved-field
return intent. Automatic Home recovery and repeatable camps retain their existing
save authority; manual Home Rest is unavailable.

The field has a top quest/Journal control and one bottom Continue/Talk/Open action.
Canon guidance uses the existing connected route and story prerequisites. Wild
presentation automatically enters battle after 2.5 seconds. Journal Side quests
can guide optional visits, including trainers and replayable habitats; opening
the atlas cancels the transient visit. Empty nodes grant no base coins. Existing
completion transactions, reward claim keys and old-save state remain canonical.
Field area grows by world order while preserving each painting's aspect ratio.

Three item IDs append existing effects: greater-vital-draught (50% heal),
empower-elixir (30% offence/five turns), weakening-flask (25% enemy offence
reduction/five turns). Original catalog entries are preserved. The guarded
Append Expanded Consumables author appends missing records and reward grants;
do not use the older full-copy RealmRulesResourceBuilder as a migration command.
Treasure grants the greater potion through its original one-time claim; main5
finales retain two matching Prisms and add one elixir/flask. No schema change or
retroactive grant occurs.

The proven-unreferenced AdventureFieldView.Nearby partial/handlers are removed.
Inactive serialized controls still used by explicit builders remain retained.
All monster production content, Data maps, original retained GUIDs, world and
save numeric values, packages and seven build indices stay protected. The
original main scene must not be overwritten from unsaved Editor memory.

Current verification: MCP EditMode 1,642 passed/zero failed/two batch-only guards,
then startup-authoring batch 2/2 passed with zero failures/skips: all 1,644 logical
Editor cases have passing latest results. Python tooling 79 passed. Focused native gameplay gates passed across commerce,
details/training, Continue, field actions, optional visits, automatic battles,
recovery, chest/item/checkpoint persistence and Prism scrolling. The first full
PlayMode attempt was canceled to update retired-button callers. The full batch
run then recorded 190/205 passed, 15 failed, zero skips. Corrected focused runs
now provide passing latest results for all 205 logical gameplay cases; the final
four route/discovery cases passed 4/4. The original failures and unchanged-budget
cold-load timeout remain recorded. Signed Android 1.0.4/code 5 succeeded through Unity BuildPipeline, exit 0,
zero BuildReport errors/warnings. Independent signature, package/version,
ARM64-only IL2CPP, portrait/non-debuggable, ZIP integrity and 16 KB ZIP/ELF
alignment checks passed. The actual APK is `Builds/Android/Aevareth-1.0.4-complete-execution-arm64.apk`.
Final preservation: 4,679 invariant files unchanged, including all 1,278 monster
files and 2,706 retained original metadata; zero violations or duplicate GUIDs.
Production source/assets/packages match the tested candidate; only current
documentation differs. Build restored its validation identity. Main settings,
packages, build order and player saves remain protected. No physical-device
install/performance or human full-campaign pacing certification is claimed. Durable phase-by-phase details and actual final evidence belong
in `docs/ui-refinement.md`; raw receipts are under
`Logs/CompleteExecution/2026-10-28/`.
<!-- complete-execution-current:end -->

<!-- audit-fixes-delivery:begin -->
## Current audit-fix delivery and Android 1.0.3, 2026-10-27

This section supersedes the initial audit status below. GST-001–008 and GST-010–013 are closed for the saved-file candidate: shared expanded quest guidance/finite milestone repair/strict homecoming; retired dotted connectors; idempotent runtime and Preview Battle backdrop fallback without source scene edits; current 2×2 skill/input contracts with a read-only Python guard; supported C# APIs; readable exploration footer and independently bounded camera/occlusion checks; deterministic veteran route fixtures with actual native victories; and capture exporters that reload definitions after scene replacement. The original failing RNG snapshot was not recovered and no gameplay/balance/reward retune was made.

Scene activation has its own **180-second functional test budget**, derived from `SCENE_TRANSITION phaseBudgetSeconds` in the final full/runtime XML. The earlier 60-second run retained an activation timeout while the Editor ultimately completed a measured **87.15-second cold Battle load**; its failed evidence remains preserved. Loading-overlay checks retain the independently recorded 12-second budget, and other input/interaction waits remain 12 seconds. These are functional host-readiness limits, not performance certification. The route fixture's final output records 24 actual-domain fights across 3 seeds (0/47/2026). UI audio retains one bounded voice with result-priority protection and mute/disable cleanup. Android signing fails closed and verifies the retained certificate before build setup.

Final isolated receipts: **EditMode 1,490/1,490; PlayMode 172/172; focused native 4/4; restored-input runtime 2/2; tooling 79/79**. All pass; native runs have zero failures/skips/inconclusive cases. Android 1.0.3 / code 4 is an independently verified signed APK from **Unity native export + Gradle assembleRelease recovery**, with final Gradle exit **0**. The original Unity invocation remains **Failed**, **3 reported errors / 1 warning(s)**; original diagnostics and separate Gradle/Java notices are retained and classified in `docs/android-release.md`, without a false Unity-success or zero-warning claim. Unchanged packages can still emit informational Editor resolution/signing notices (GST-009). The unused inference shader policy retains its runtime-use guard and does not edit package sources. The optional Windows audit build was canceled before completion to prioritize the user's APK request: no fresh Windows BuildReport, final Windows player artifact or native startup/smoke result is claimed.

The Gradle recovery reuses the tested Unity native/player code. A later Editor-only signing fix clears inherited password environment values before `BuildPipeline`; two actual-source compiled success/failure fixtures are included in the final current tooling log and do not imply an APK player-code change or physical-device certification.

The fresh configured domain combat receipt records **3,672 trials**, **1,690 wins / 1,982 losses**, **0 stalls / 0 illegal actions**, and **1–14 turns** across 3 original starters, 2 allocation policies and 3 seeds at equal encounter levels. Rows reconcile and cover every declared combination; these are bot observations, not human balance/pacing certification. Fresh native inventory: **8 scenes / 139 prefabs / 27,753 components / 10 maps**, zero reported problems after `PreparePresentation` prepares the fallback in memory, without source scene writes.

Preservation: 3,484 protected baseline files, including all 1,278 canonical monster files; zero protected violations/duplicate GUIDs. No source scenes, Data, original metadata or monster content changed. The 2 explicit isolated Gilded import passes preserve 48 subasset identities across 8 texture metadata inputs; their copy-only top-level Sprite-ID metadata edits were restored from source before final verification/builds. World IDs, enum/save values, rewards, scene indices, main settings/packages and the unsaved active main Battle scene remain protected. The APK includes saved files plus code and excludes unsaved scene edits.

### Persistent capture asset-lifetime rule

Before replacing an Editor scene with `OpenSceneMode.Single`, retain stable asset paths/IDs and reacquire the map asset after opening the destination scene. Validate every map/player/sprite reference used by `PreviewBattle` or rendering; the exporters defensively reload definitions by path. In the controlled navy-versus-painted probe, only the preloaded `MapDefinition` became Unity-null: the player definition and BattleArt sprite survived. Reloading the map restored the painting. Do not infer that monsters or sprites were unloaded from that result, and do not add a Graphic-invalidation patch for this asset-lifetime failure. Distinguish direct EditMode previews from actual PlayMode rendering when diagnosing art.

Continue using explicit builders only in disposable projects with the validation save identity; never overwrite an unsaved active main scene or use real player saves. Final evidence: `Logs/AuditFixes/2026-10-27/`; durable details: `docs/gameplay-story-audit.md` and `docs/android-release.md`. Earlier red/partial runs are retained as historical evidence. No physical Android device was connected; device installation/upgrade/touch/FPS/thermals, subjective audio and a human 63–84-hour campaign are not certified.
<!-- audit-fixes-delivery:end -->

## Preferred supplied OST and mix, 2026-10-27

The supplied Aevareth_OST_Unity_Game_Ready.zip now defines the preferred soundtrack.
Twelve original OGGs map exactly to Home, ten worlds and ordinary Battle without
byte changes; nineteen other slots use matching supplied-MIDI-derived arrangements.
All31 cue IDs/resource paths/GUIDs remain stable; the current library is22m42.087s /
22.18MiB source. Per-cue gain matches -23LUFS; the importer retains48k player output.
Do not rebuild the older soundtrack over these assets: its renderer now writes
only ignored AudioProduction/LegacyMusicCandidates. Use tools/ost-integration for
current sources; original alternatives/archive/masters remain retained locally.

Music handoffs fade outgoing before starting incoming, preserving the first phrase,
identical requests, overlays and quick reversions. Tempo metadata is quarter-note
BPM; meter and total transitionSeconds are explicit, with no gameplay bar wait.
The8s prologue/Continue contract and read-only state authority remain unchanged.
Short organic33non-skill cues replace tuned arpeggios. Six fixed voices share
headroom and protect meaningful results; existing17UI files are unchanged but
artistically calibrated at playback, with click repetition suppression. Refresh
SFX preferences at event admission as well as lifecycle/preference events so
preview hosts and direct key writes cannot use stale cached volume.

Verification:151/151EditMode,14/14native,zero failures/skips; all4,125protected
inputs/metadata including1,278monster files unchanged. No scene/gameplay/schema
change, new APK, human/device listening or performance certification is implied.
See docs/game-audio.md, docs/ost-integration-production.md and
Logs/OSTRefinement/2026-10-27/. This supersedes the original music slate below.

## Music and non-skill audio, 2026-10-27

The existing persistent AevarethUiRuntime owns the old UI voice, two lazy-loaded
music streams and six bounded non-skill SFX voices. Thirty-one original sequenced
music cues (26 loops, eight-second prologue, four reserved stingers) and 33 original
short effects are available. Music follows actual Character/Title/Starter/Home,
atlas/saved field, verified encounter and accepted epilogue state. Overlays duck
rather than restart the bed; intro Continue immediately stops the score. Existing
result/unlock owners stay active, so reserve stingers do not duplicate them.

Use AevarethUiRuntime.PlayCue with existing ui_* IDs or new semantic sfx_* IDs only
from actual presentation/accepted-result events. No audio path owns gameplay/save
commands. Preserve Audio/Skills, BattleCinematicPlayer, all 120 skill prefabs and
the original 17 UI cue files/keys. GameAudioImportPolicy affects only the new
Resources/Aevareth/Audio/Music and Sfx folders (Streaming Vorbis / short mono PCM).
Shared Settings retains existing preferences and adds independent MusicVolume
(default .35) / WorldSfxVolume (.8) keys. The owning root gates AudioListener.volume
for global mute/background silence and restores its prior level on destruction;
it does not add listeners or alter legacy playback timing.

Verification: 145 focused EditMode passes; ten distinct native passes across
runs, including final3/3 master/Home/battle regression; 21 native layouts. Initial
cold World Map activation caused an existing test timeout; it passed unchanged
with read-only asset warmup, not an increased timeout or performance claim.
All 3,115 protected files/1,278 monster files unchanged. See docs/game-audio.md,
docs/audio-music-production.md and Logs/MedievalAudio/2026-10-27/. Source MIDI/JSON,
renderer/license receipts are tracked; local ignored AudioProduction/ retains
lossless masters/stems. Human/device listening, Android performance and a new APK
remain unverified. This supersedes older UI-only audio descriptions.

## Shared game close control, 2026-10-27

Use CommerceUi.CloseButton for icon-only dismissal controls. Its native teal/gold
GameCloseButtonGraphic draws the X without a decorative-font dependency and uses
a 144-unit square touch target. Existing training controls are upgraded in place
with GameCloseButtonGraphic.Apply, preserving Button callbacks/navigation. This
replaces panel-style X controls in identity, inventory/details, settings/help,
realm panels, training and battle item/prism drawers. Back/Return actions remain.
No scene/prefab rebuild is required. Isolated verification: 52/52 focused EditMode
checks, 21 native captures/24 close geometry checks and actual close-handler
save-preservation checks; 1,436 protected files/1,278 monster files unchanged.
See `docs/ui-refinement.md` and `Logs/GameCloseButton/2026-10-27/`.
No fresh PlayMode suite, APK or physical-device input certification is claimed.

## Onboarding presentation refresh, 2026-10-27

The first-journey intro is now the original stationary ?The lantern road?
prologue in the existing parchment/teal/gold style: immediate Continue, at most
eight active seconds, same reduced-motion composition, pause/focus-aware clock.
Completion/retry uses the existing saved checkpoint authority. Character name/age
and Save & Continue avoid the visible software keyboard and restore afterward;
Android's empty-area fallback requires visible keyboard plus focused identity.
Starter Selection has minimal native-geometry chevrons and generous transparent
targets; navigation changes only the draft, with bounds/loading guards.

Use FirstJourneySceneBuilder.BuildIntroductionAndRender in the disposable project
for intro-only edits. Existing resource GUID, flow binding bytes and all 47 tutorial
objects are preserved. No production scene, loading resource, save schema or monster
content changed. Validation: 109/109 focused EditMode and 16/16 native onboarding
cases, zero failures/skips; final native chevron case rerun 1/1 (same distinct
case). Accepted 60-state/shape frames (keyboard geometry is
simulated, not OS/device execution). All 1,436 protected inputs, including 1,278
monster files, unchanged. See `docs/first-journey-onboarding.md` and
`Logs/OnboardingRefresh/2026-10-27/`. No new release build, physical-device test or
main Editor post-copy compilation is claimed.

## Responsive UI refinement, 2026-10-27

The existing hybrid uGUI architecture is retained. CommerceHost contains the saved
character portrait inside its own fitting slot and separates profile information
from the permanent first bond. InventoryShopView uses compact product grids,
conditional details, measured descriptions and real empty states; transactions
remain in WorldSession. Home metadata, collection text and shared chrome have
clearer sizing and spacing. Atlas medallions are smaller, names wrap inside their
own plates, and Journal/recenter controls share an aligned toolbar.

AdventureJournalView measures and reflows existing quest/challenge/evidence rows
after viewport or font changes, retaining navigation and scroll. RealmPanel fits
scaled/offset owners, supports a compact locked-Postgame sheet, and reveals focus
only after a real focus/layout change. Codex uses one complete detail scroll,
aligned authoritative stats, actual skill counts and conditional back art.
SkillCardPanel.LayoutArchive is exclusive to Codex; Battle and training keep their
existing presentation path. Form/back previews reuse the immutable entry's skill
snapshot; archive measurements invalidate on text, width, font and scale changes.
The user explicitly chose to preserve the existing
Text system for compatibility and speed instead of a TextMeshPro migration.

No production scene rebuild, package change, save migration or monster/data/art
change is required. Validation uses the disposable project and separate identity.
See `docs/ui-refinement.md` and `Logs/UiRefinement/2026-10-27/` for exact receipts,
accepted/rejected captures and physical-device limits.
Verification: 147/147 UI EditMode checks, then 68/68 focused regressions after the
final cache/map refinements (156 distinct EditMode cases across these runs).
Fourteen selected gameplay cases are confirmed across the initial run and final
5/5 follow-up; the exhaustive fifty-species/forms Codex case passed in 36.7 seconds
without changing its timeout. The 80-frame portrait matrix and five final atlas
renders passed; asymmetric inset math is tested separately from unverified actual
device safe-area rendering. All 1,436 protected inputs, including 1,278 canonical
monster files, remain unchanged. No new APK or physical-device certification is
claimed.

## Exploration overlay removal, 2026-10-27

Exploration no longer displays its Back button or circular minimap. AdventureFieldView
retires both on enable/layout, including existing authored scenes; AdventureFieldBuilder
also keeps them inactive in future authoring. Keyboard/controller links use the shared
Adventure dock and Journal instead of the retired Back control. Legacy serialized
references and art remain preserved. Focused validation evidence belongs under
`Logs/ExplorationOverlayRemoval/2026-10-27/`; no scene rebuild or save migration is needed.
All four focused PlayMode cases passed across the initial run (3/4, one 180-second
timeout) and unchanged controller-disable rerun (1/1). No full-suite or APK rebuild
is claimed for this UI removal.

## Audit-fix verification checkpoint, 2026-10-27

This supersedes the initial audit status below: full EditMode1490/1490, full PlayMode172/172, focused flows4/4, runtime art/route2/2 and tooling77/77 pass. Story objectives/milestone guidance/strict homecoming, retired dotted routes, Battle backdrop fallback, readable exploration feedback, UI cue priority, current native HUD/tooling contracts and fail-closed signing are implemented. The fresh3672-fight matrix has zero stalls/illegal actions; eight scenes/139prefabs have no missing-script/broken-reference findings after presentation initialization.

Editor capture exporters must reload definitions by stable asset path after replacing a scene with OpenSceneMode.Single: a managed map reference can remain while its native object has unloaded. This caused the navy previews; no renderer or Graphic-invalidation patch was needed. Scene-activation functional tests allow180s after a measured87s cold Editor load; overlay/input limits stay12s, and no load-performance certification is implied.

All original monster content/metas/Data, IDs, saves, packages/settings and the unsaved main Battle scene remain protected. Android1.0.3/code4 is currently building with the retained signing identity; final artifact verification is pending. The optional fresh Windows build was canceled for the user's APK priority. No fresh Windows success, physical-device qualification or human campaign-duration result is claimed. Current receipts: Logs/AuditFixes/2026-10-27/; original audit below is historical.


## Historical initial gameplay, story and exploration audit, 2026-10-27

The following initial audit status is preserved for history and is superseded by the current delivery above.

Home, the retained Sanctuary and exploration now share WorldSession's expanded
quest objective with the Journal. Credited legacy landings can still expose new
investigations; guidance checks actual activity/choice evidence and recognizes
finite missing treasure/return-passage milestones. The final story message now
requires `concord-homecoming`, matching the strict ending rules. No save value,
reward, world/node ID, connection or authored movement path changed.

Synthetic dotted travel connectors are retired in the field, legacy map and
atlas authoring. Existing MapRouteGraphic metadata/components remain compatible
and emit no mesh. Actual avatar travel still uses the original MapRoutePath.

Fresh isolated evidence on 26–27 October: EditMode 1450/1458 with the same eight
pre-existing outer-Battle-background binding/presentation failures; full PlayMode
169/171, then the two stale discovery/background assumptions were corrected and
rechecked. A six-case follow-up passed 5/6; its field-route sample-victory case
failed intermittently, then passed in the final two-case diagnostic run. It is
not declared fixed. Current C# changes have no new confirmed failing case.
The actual 3672-fight matrix has 0 stalls/illegal actions. Windows64 Mono build:
0 errors/487 warnings; validation player alive at 30.41 seconds without matched errors.

Actual PlayMode capture confirms the inner arena painting works in normal combat.
The user-owned saved Battle scene lacks its outer painting/shade and bindings;
opening Items hides the inner painting and exposes navy. A narrow repair was
validated only in the disposable copy and left unapplied to the unsaved active
main scene. Direct edit-mode battle previews also omit otherwise working inner
art; use actual PlayMode renders before diagnosing an ordinary-combat art failure.
Small exploration captions, one intermittent native fixture, five obsolete Python
HUD checks and retained warnings remain recorded concerns. All 1278 monster files,
original metadata, Data, Resources assets, scene indices, packages and starting
settings bytes remain preserved. Full findings/limits: `docs/gameplay-story-audit.md`.
Validation/evidence: `C:/Users/studi/aevareth-gameplay-audit-20261026` and
`Logs/GameplayStoryAudit/2026-10-26/`; never use player saves or the main active scene.

## Ten-realm adventure, Prisms and shared skills, 2026-10-26

The existing save authority now owns authored branching investigations/puzzles,
three main acts per realm, 60 added trials and an earned Concord postgame. Catalog:
785 activities/95 quests/225 puzzles/174 free camps;1,337 nodes preserve all 541 original
IDs/positions/edges. Later worlds have 36→78campaign interactions. Map 4–12h targets
assume 45–60min/day and remain unverified human pacing budgets, not measured hours.

World schema 13 extends 12; profile 3 and permanent first journey remain unchanged.
All battle commands checkpoint deterministic copies before publication. Frozen
legacy stats/RNG/moves/planner/rules and encounter levels resume; accepted equipment
does not reapply changed current evolution eligibility. Inventory Prisms replace
free capture; ten elemental IDs work on legal wild targets, stock spends once,
legacy Sigils exchange 1:1 to Land and explicit freeRest/Camps support a shared 3 floor.
Full trusted reward stacks compensate in bounded coins. Choices, clue evidence,
legacy story repairs, claims, postgame and Codex milestones share atomic saves.

GameBalance Resources centralizes bounds, soft caps, damage, EXP and encounter
ranges. Defaults 0.5 battle/0.08 quest EXP, unchanged thresholds; explicit free rest
raises earlier owned companions to earned-realm floors without lowering saved EXP,
allocations/seeds/equipment. New enemies equip 4 moves; Renewal's damage-relative
heal limit eliminates measured new-battle sustain stalls. No ad/purchase gate.

Shared SkillArtworkView/SkillCardPanel renders circular centered runes and actual
uses in 2×2 equipped layouts. Starter uses a horizontal confirmable carousel. Native
Journal/evidence/activity/Rest/Prism sheets reuse Gilded surfaces, responsive grids,
safe portrait framing and current header/dock routes. Companion navigation remains
retired. Fresh/returning storage initialization failures expose a retry without
replaying completed onboarding.

Final isolated evidence: 1449/1449EditMode;171PlayMode cases confirmed across a
complete run(169/171)and scoped map/modal follow-up(17/17); no cases skipped/unverified.
14,280 seeded fights, 0 stalls/illegal actions,100 capture pairs/2,400 probabilities/300 stat bounds.
Windows64 Mono nondevelopment build 0 errors/487 warnings; validation launch
remained alive without matched errors at25.16s. Physical/mobile/store,
performance and human-duration certification remain unverified. All1278monster
files and 2,512 original metas remain byte-identical; world/enum/save IDs and seven
scene indices preserved. Main settings/active scene/player saves are not test targets.

Use explicit RealmValidationPipeline.AuthorAll only in the disposable validation
project/identity: rules→content→level tuning→UI; never import-author automatically.
Run RealmBalanceAudit/RealmLoadoutPolicyAudit separately. See docs/realm-adventure.md,
docs/realm-balance-and-prisms.md and docs/realm-adventure-verification.md. This section
supersedes older schema 12/four-item/vertical-starter/1×4skill descriptions below.


## Commerce and shared Gilded UI, 2026-10-26

The approved ten-screen proposal is implemented. Header bag opens real Inventory
and Shop; one saved coin wallet replaces the former display-only counters.
Avatar shows readonly saved identity/first bond; shared gear exposes existing
preferences, Help and Title. Growth/Skills use independent element backgrounds,
original creature sprites, trained stats/HP, allocations, produced evolution
milestones and all120moves/four slots. Starter Back is hidden/blocked. Codex main
Back/search/filters are retired; all50species, unknown concealment and known
detail/form/back/skill inspection remain. Home/Adventure/Codex is the shared dock.

World save schema 12 extends11 with inventory, operation-bound receipts, reward
claims and an optional accepted item-battle checkpoint. Profile schema3 and
first-journey permanence remain unchanged. Four configured items,250-coin
eligible level-one monster products and first-completion item rewards use the
same WorldSession authority. Accepted item turns save a private deterministic
state before publication, and World Map resumes pending battles before normal
recovery/exploration. Save faults consume nothing; result/reward receipts prevent
double resolution. Existing mechanics, coin/story rewards, VFX/SFX, all canonical
monster content, world IDs and seven scene indices remain authoritative.

CommerceCatalog/CommerceUiTheme Resources assets centralize data/art. Native
CommerceHost/UI primitives, InventoryShopView, SharedSettingsView and BattleItemView
own presentation; explicit navigation includes chrome and modal route cleanup.
No flattened reference screenshot is used as an interactive screen. The explicit
CommerceCatalogBuilder, CommerceSceneBuilder and CommerceValidationBuild refuse
the main project and require the disposable validation path/identity. Builders
never run automatically on import. Do not author/test against main active scenes
or real player saves.

Final isolated verification:1,317/1,317 EditMode and80/80 selected native PlayMode
checks, zero failures/skips. Forty native captures cover ten states/four shapes.
Windows64 Mono nondevelopment build succeeded with0errors/487warnings; retained
code and bundled inference shaders emit warnings, with no equivalent old player
build run for count comparison. The validation player survived startup without
logged errors/exceptions. Physical devices, store identity/signing, performance
certification and all remaining PlayMode scenarios are not certified by this
delivery. Main settings and saved scene setup are unchanged; all1278canonical
monster files/metas are byte-identical. See docs/inventory-shop.md and the durable
verification/provenance records linked there; local raw evidence is under
Logs/CommerceImplementation/2026-10-25. This section supersedes older inert bag,
zero-wallet, legacy Settings and unverified-build descriptions below.

## First-time journey, 2026-10-25

Fresh saves now launch Character Selection -> committed adventurer -> Starter
Selection -> committed starter -> loading -> brief original illustrated prologue
-> Verdant Reach exploration -> four saved Lira tutorial pages -> normal gameplay.
Profile schema 3 stores monotonic onboarding and tutorial checkpoints. Returning
schema 1/2 established journeys migrate to Complete in memory and resume the
saved field without repeating onboarding. The existing seven scene indices,
world IDs, collection authority and world save schema remain unchanged.

The loading resource now uses the exact existing onboarding background and an
animated horizontal async progress bar. A separate reusable first-journey
Resources prefab owns the stationary parchment/teal/gold prologue, immediate
Continue, recovery UI and tutorial. The introduction lasts at most eight active
seconds; Reduced Motion retains the same readable composition. Legacy star/crawl
objects are preserved inactive. Selection, introduction and dialogue checkpoints advance
only after successful writes. Restart restores the first unfinished stage/page.
Saved character/starter choices are permanent; the avatar opens read-only Settings.

Use explicit FirstJourneySceneBuilder.BuildIntroductionAndRender for prologue-only
changes in the disposable CodexValidation/AevarethExplorationValidated project.
It edits only the introduction subtree of the existing resource, preserving its
GUID, flow bindings and tutorial. BuildAndRender authors both onboarding resources
and is reserved for changes that require that wider scope. Builders refuse
modified loaded scenes and restore validation scene setup.
Main Editor scenes and player saves are never builder/test targets. See
`docs/first-journey-onboarding.md` and `Logs/FirstJourney/2026-10-25/` for exact
native verification, responsive renders, preserved inputs and delivery receipt.
This supersedes older startup/loading descriptions below. Release builds, physical
devices and main Editor post-copy compilation remain unverified.

## Gilded Sigil presentation, 2026-10-24

The seven approved screens in `docs/ui/sigil-review-2026-10-24/` supersede the
visible Celestial Crest composition below. Onboarding, character/starter setup,
loading, Home, Codex and the Adventure atlas use ivory parchment, ink teal,
antique brass and native shared components. Header and three-tab dock are shared:
Home, Adventure and Codex. Currency remains display-only zero and bag is inert.

The dedicated Companions destination has no visible launchers. Home collection
card bodies select the active monster; their artwork and the active nameplate
open retained training directly. Training an owned non-active monster does not
select it. Existing training/collection APIs, all monster assets, evolution,
recovery, skills, world IDs and save rules remain authoritative. Settings retains
return-to-title navigation. Unknown Codex entries conceal their elemental sigils,
forms and values; discovered detail/front/back/form/skill inspection is retained.

Adventure Codex opens locally and restores atlas camera/inspection or field focus
without visiting Home. Native navigation/gating covers the new header/dock/field
controls. The loading Resources prefab wraps existing async scene transitions
without adding scenes or delays. `GildedLayout` owns editable reference placements
and safe portrait fitting; `GildedArtBuilder` and `GildedChromeBuilder` centralize
surfaces and chrome. Live values, text and canonical creature art are independent.

Use explicit `GildedSceneBuilder.BuildAndRender` only in the disposable
CodexValidation/AevarethExplorationValidated project, with previews/fixture saves
outside Assets. The builder authors five existing scenes, preserving all seven
scene indices and original metadata, and refuses modified loaded scenes. It does
not execute on import. Main Editor active/unsaved scene and player saves are not
validation targets. See `docs/gilded-sigil-ui.md`, `docs/art/gilded-sigil.md`, and
the exact render/test/application receipts in `Logs/Sigil/2026-10-24/`.

Final isolated validation on 25 October: 1,228/1,239 EditMode passed, with exactly
11 established ReferenceBattleHud baseline failures and zero skips; all ten new
acceptance checks passed. Thirty-five affected native journeys are verified
across final runs, including 9/9 rechecked after the final layout fixes. Explicit
authoring exited 0, with 36 responsive screen/state renders and no C# compiler
errors. Independent bounded review has no remaining actionable finding. Main
Editor post-copy compilation, a release player build and physical devices remain
unverified. See the delivery record for exact filters, retained failed evidence
and protected-input/application receipts.

## Celestial Crest presentation, 2026-10-24

The user approved the third displayed Celestial Crest direction. `MonsterCardPanel`
is shared by the Home automatic-rest collection, the three retained starters and
the Codex; `SkillCardPanel` composes independent existing rune icons for the four
saved equipped slots and the read-only catalog. The ten elemental variants keep
Land's Grass enum/save identity and all canonical creature artwork/GUIDs.

Codex now uses one continuous vertical list, compact search/filter controls and a
full-view detail modal with produced form/front/back inspection, current or
labelled reference stats, four equipped slots and a separate scroll of all 120
learned/unlearned skills. Unknown entries remain concealed. Header uses a circular
saved-character head crop, display-only zero coin/crystal components, inert bag
and existing settings; the dock has Home/Adventure/Companions/Codex.

Use explicit `CelestialSceneBuilder.BuildAndRender` only in the isolated
CodexValidation/AevarethExplorationValidated project; previews and fixture saves
belong outside Assets. It authors the existing Home/Starter scenes and two new
UI component prefabs, never on import. Retain original scene metadata. No gameplay,
recovery, skills, data or save-schema changes are part of this UI work.
See `docs/celestial-crest-ui.md`, the approved board in `docs/ui/`, and the delivery
receipt/native captures under `Logs/Celestial/2026-10-24/` for final verification.

Delivery validation: 20/20 Celestial EditMode checks and 35/35 affected native
PlayMode journeys passed, zero failures/skips. Full EditMode: 1,207/1,226 passed,
with the same 19 established baseline failures. Initial full native: 113/129
passed, 16 failed (12 pre-existing; four UI regressions subsequently corrected
and rechecked green). The complete suite is not claimed green. Seventeen native
renders cover four host shapes and ten-element components. Guarded application
delivers 54 files with backups, preserving 4,492 original inputs including all
1,278 monster files, all Data, original GUIDs and the main Editor scene setup.
No new player build, physical-device/performance check or main Editor post-copy
compile is claimed. Exact filters, failed evidence and receipts remain in Logs.

## Current Home and recovery, 2026-10-24

Home uses `MonsterRestCollection` directly in the RPG hub. All owned injured companions sleep and recover automatically using UTC elapsed time, including offline intervals; full HP shows Ready. Save schema 11 preserves versions 1-10 and fractional HP/checkpoints. Battle participants pause recovery, reserves continue, and actual evolutions preserve HP proportionally. Home exposes no Farm surface or manual healing controls; old farm records remain compatible. Returning Home settles the retained homecoming story milestone automatically. Skill-use counts remain finite and unchanged.

Use focused `MonsterRestSceneBuilder.BuildAndRender` only in the isolated CodexValidation identity. The regular Home builder also applies the final automatic-rest upgrade. See `docs/automatic-monster-rest.md` and `Logs/MonsterRest/2026-10-24/` for current implementation and verification. Historical Farm delivery notes below describe earlier versions.


Updated 2026-10-23. Project: `C:/Users/studi/aevareth_monster`.

## Environment and ownership

Unity 6000.5.6f1, URP 17.6.0, uGUI 2.5.0, Input System 1.20.0, Unity Test Framework 1.7.0.
First-party content lives under `Assets/_Aevareth_Monster_Realm`. Runtime namespaces are `Aevareth.Core`, `Aevareth.Adventure`, and `Aevareth.UI`. Serialized private fields use `_camelCase`.

The former parallel `Assets/_Aevareth` UI root is consolidated by asset type under
`Assets/_Aevareth_Monster_Realm`: textures and icons in `Art/UI/Generated`, cues in
`Audio/UI`, templates in `Prefabs/UI/Components`, and the runtime theme in
`Resources/Aevareth/UI`. The empty `Content` tree is retired. Asset metadata and
GUIDs are retained; the theme lookup remains `Aevareth/UI/AevarethUiTheme`.
Current builders/manifests use these paths; UI generator UUID5 inputs retain the
original path identity through `tools/ui-art/ui_paths.py`.

`Aevareth.Runtime` contains the journey profile, world session, combat, growth, and presenters. `Aevareth.Editor` explicitly authors scenes and definitions; no builder runs automatically on import. EditMode tests cover domain rules, persistence, authored data, and editor tooling. PlayMode tests exercise native input, navigation, travel, collection, combat, animation, and saves.

Coplay MCP for Unity 10.3.0 is installed as a pinned local UPM archive. The local HTTP server is configured in Codex as `unityMCP` at `http://127.0.0.1:8080/mcp`; editor auto-start is enabled on this machine. A live MCP probe read this project's active scene, installed package version, and Console on 2026-10-21. Start a new Codex session to discover the configured tools. Setup and package provenance are in `docs/unity-mcp.md`; connection evidence is under `Logs/UnityMcp/2026-10-21/`. Continue using isolated validation projects for builders and tests. Never author over an unsaved active scene or use the player's saves for validation.

## Scenes and startup

Enabled scenes, in order, are Bootstrap, Onboarding, Character Creation, Starter Selection, Home, World Map, and Battle. All paths are under the first-party `Scenes` directory. The unused Main Menu and Unity SampleScene have been removed.

Bootstrap creates the persistent `AppRoot` and opens Onboarding. Continue opens Character Creation, including when editing an existing character. Save & Continue validates the character name and age, then opens Starter Selection. Confirmation saves the selected companion before opening World Map. Home is now Lanternroot Farm, with the saved adventurer and active companion, three recovery paddocks, collection, character editing, title navigation, and exploration.

The Input System is the active backend. `JourneyInputModule` owns an isolated runtime clone of the project's UI actions. Preserve mouse, keyboard, controller, and touch navigation.

## Ten connected worlds

The latest user request supersedes the earlier two-world/retired-Fire scope. Ten playable worlds cover Land (the legacy Grass enum value), Water, Fire, Air, Electric, Ice, Light, Dark, Poison, and Psychic. Existing enum values and world/species IDs remain stable. Verdant Reach and Tideglass Coast retain their original content; Emberfall Peaks, Zephyr Heights, Stormforge Reach, Frostveil Expanse, Dawnspire Sanctuary, Umbral Hollow, Venomfen Marsh, and Astral Reverie extend the guardian-gated circuit.

Each world has a distinct exploration painting and battle arena with its own geography and architecture. The first two use their retained V2/current art. Eight original exploration/arena pairs live under `Art/Worlds/V3` and `Art/Battle/V3`; prompts and provenance are in `docs/art/ten-realms-art-prompts.json`. `ElementalPaintedRoads` traces the actual delivered paintings; routes retain stairs and bridges. New fields preserve native aspect and span at least 3200 wide and 5600 tall. World selection uses one painted wide atlas with ten geographical circle entrances inside a portrait frame, two-axis swipe and spatial keyboard/controller focus reveal.

All fifty canonical families are playable. Each world's three wild habitats cover its five native species. Early habitats begin at level 2 in Verdant, 5 in Tideglass, then 10/17/25/34/45/57/70/84 across the remaining worlds. Deeper habitats, trainers, and guardians rise in difficulty. Wild species are capturable; trainer and guardian companions are protected. Existing starters retain their identities.

`LanternQuestContent` owns the cross-world Lanterns Beneath the Tide story. `LanternFieldGeometry` traces the distinct terrain. `ExplorationPacing` subdivides those traces to put four quiet travel stops between main encounters, retaining existing location IDs, prerequisites, story flags, and rewards. New `trail-*` stops are connected, reversible, and award no coins. Arrival remains immediately connected to the first keeper.

`CampaignJournal` retains the Lanterns Beneath the Tide chapters and farm epilogue, then guides eight local sigil stories to Concord Homecoming. Final completion requires the Astral return portal's `concord-homecoming` flag. Each new realm has keepers, lore, ambient dialogue, optional trainers, a sentinel, guardian, treasure, and return/forward portals. Legacy milestones continue to advance the journal.

The two retained exploration canvases are 3200 units wide and approximately 5686 units tall; new realms use the minimum dimensions described above while preserving aspect. Terrain, paths, stops, and the adventurer share the same content transform controlled by `AdventureFieldCamera`. The retained ScrollRect has both manual axes, inertia and wheel sensitivity disabled. Exploration is inside `PortraitFrame` and keeps its 1080×1920 composition on every host. Quiet stops use smaller markers and contextual captions. Characters are grounded by their feet: the adventurer is 128 units tall, ordinary creatures fit 112 units, and guardians fit 150 units. NPC alpha bounds are baked alongside monster bounds.

`AdventureFieldCamera` owns exploration pan and uniform zoom. It fits the avatar, recommended stop and every legal adjacent branch between the portrait HUD and footer, with a dead zone, smooth following and limited vertical margins for edge-authored landings. Walking keeps the chosen destination visible. Modals freeze position/scale while retaining unfinished framing for resume. Gold NEXT halos pulse unless reduced motion is enabled; current is cyan, completed green and inaccessible gray. Buttons use `WorldSession.CanTravelTo`; locked/disconnected stops reject taps. Captions stay inside the viewport and leave the avatar clear. NEXT STOP reveals the shared read-only guidance; RECENTER restores the saved location. Camera movement never changes location or awards rewards; genuinely visible wild species can still be recorded as discoveries. The separate world chooser retains manual swiping.

Travel saves the destination only after successful arrival. Cancellation and failed writes preserve the prior location. Wild victory/capture depletes that location through reload; actually departing permits a fresh encounter. Failed saves retain retryable pending results. Optional NPCs and trainers do not block the main route. The collection preserves the character identity and starter choice while allowing another owned companion to be active.

The 2026-10-22 portrait atlas continuation replaces the vertical chooser with one original wide medieval fantasy painting and ten geographical circular realm controls. `WorldSelectionView` and the unlock reveal remain inside the existing `PortraitFrame`; the chooser never switches to a landscape layout. The 3600 by 1800 terrain at .75 scale pans in both axes, with spatial navigation, black silhouettes for locked realms and a read-only companion guide. Closing Companions restores the inspected realm and exact manual pan. MY REALM recenters and is reachable through keyboard/controller navigation. Desktop and Web defaults are 540 by 960; mobile landscape rotations stay disabled. Builders use existing definitions without rewriting Data.

`WorldSession.WorldUnlocks` records additive earned and prior-visit snapshot flags within the first guardian victory transaction, plus a seen flag on reveal finish/Skip. These records remain compatible with skill save schema 10; historical unlocked/visited destinations do not receive retrospective reveals. Visiting a newly unlocked destination after earning its reveal does not erase a pending notice. `WorldUnlockReveal` presents unscaled rune/terrain animation over the existing World Map scene; Skip/Escape/controller Cancel restores the live field and camera. External interruption and failed acknowledgment keep the notice pending without undoing unlocks. A frame gate consumes reveal Cancel before exploration can handle it. Mute/reduced-motion preferences are shared with battle. See `docs/world-atlas.md` and `Logs/WorldAtlasPortrait/2026-10-22/` for current validation and delivery evidence.

## Combat and animation

Battle consumes `AppRoot.World.Encounter`. Grounded creature art, contact shadows, elemental skills, capture, retreat, rewards, and growth remain native uGUI. The ten-element effectiveness chart retains the original Grass/Water/Fire triangle. Each move uses its own element, including cross-element equipment. Stats and equipment are snapshotted when an encounter starts.

`WorldSession.CreateBattle` returns the session-owned encounter snapshot at saved HP and move uses. `TryUseBattleSkill` commits exactly one use before advancing the turn; failed saves and foreign/stale battle snapshots cannot act. Reopening the current encounter reuses its battle snapshot. `ResolveBattle` commits injuries, captures, experience, coins, story completion and final depletion together; failed writes leave the result retryable. HP and uses persist through retreats, companion selection and reloads. Defeated or fully exhausted participants return directly to the farm spring; ordinary retreats return to exploration. Capture controls show current probability.

All fifty definitions reference their 225 available front/back forms. `MonsterDefinition` selects stage 1 initially and later forms at levels 10, 20, 40, and 80, capped by actual produced stages. The level cap is 100. The existing XP curve is extended; peer wild battles award roughly one level, with larger trainer/guardian rewards. Every level after the first grants one manual stat point; each actual evolution grants five. The deterministic budget prevents duplicate rewards. Offence/defence points add 2, HP points add 5, and critical points add 0.5 percentage points (base trained crit cap 50%). Battle, exploration, collection, and farm use trained HP and the correct form.

120 immutable skills provide twelve per element, two for each ranged, direct, buff, shield, debuff and ultimate role. All sixty original IDs and catalog positions remain stable; `SkillKind` numeric values are unchanged and `SkillRole` exposes the six player-facing categories. New journeys receive four seeded, role-diverse initial moves and up to four automatic milestone additions at levels 10/20/40/80. Added tactics include piercing, draining, alternate stances, cleansing shields, sunder and shield-breaking ultimates. `SkillLearning` checks level, native automatic pools, stats and available forms. Legacy companions retain their original native unlocks. Explicit free cross-element training and four distinct equipped slots remain; manual learning cannot block later automatic progression. Unknown future records survive saving and use safe runtime fallbacks. See `docs/monster-skills.md`.

`BattleState` resolves offence/defence, seeded criticals, finite shields/statuses/cooldowns, finite enemy move uses and committed intent, and bounded Renewal/Siphon/Momentum/Stonehide/Precision/LastStand passives. Momentum grants 10% offence above half HP. Four equipped skill cards are always visible; the authored scene has no Fight button or Skills toggle. Basic/ranged moves have 25 uses, direct moves 15, buff/shield/debuff moves 10 and finishers 5. Energy properties remain for API compatibility but do not gate moves. Phase snapshots keep HP feedback synchronized with impact even though domain turns resolve atomically. Keyboard/controller navigation includes four moves, capture, retreat, sound and motion controls.

Each skill has a reusable prefab, original rune PNG and independently authored preparation/release/contact/recovery markers, camera strength and arena anticipation intensity. Two original sound palettes per element provide charge/release/impact/block/recovery (100 cues). `BattleCinematicPlayer` retains at most twelve cached instances, maps each prefab's timing onto the existing animations/meshes, synchronizes visible impact feedback and restores presentation on interruption or target loss. `ArenaAnticipationGraphic` stays clear of HUD/controls and respects reduced motion. `BattleSoundMix` retains bounded dynamics/headroom. Training uses the sprite-only `Resources/Aevareth/SkillRunes` lookup, avoiding scene reauthoring and battle audio/prefab dependencies. Existing elemental card frames, arenas, ambient motion and committed XP/evolution celebrations remain.

The 2026-10-21 reference-battle continuation adds distance-based direct lunges, slash/beam releases, recoil, floating feedback, and ten distinct elemental finisher patterns through `BattleSkillGraphic.Ultimates.cs`. Shared release/contact markers remain .27/.53. `HasImpacted` synchronizes HP presentation with contact; ordinary/critical impact holds affect only the local animation clock (65/100 ms), never `Time.timeScale` or combat resolution. Reduced motion removes these movements and holds. Battle now has rune cards and readable intent. Home and World Map were reauthored with their existing builders to connect the already-implemented training search/rune templates and exploration guide.

## Farm and persistence

`WorldProgress.Sanctuary` stores per-species HP and three paddock occupants. Save schema 10 reads versions 1–9, retains spent move counts keyed by companion/skill and adds journey/per-capture skill seeds. Captures retain their actual encounter assignment; saved starting moves never reroll on reload or base-stat changes. Legacy moves begin full; re-equipping and reloading do not refill them. Unknown future records survive, malformed documents remain protected, and updates use deep copies and atomic writes. HP allocation adds only the maximum increase, preserving injury. The free farm spring restores HP and known move uses for all owned companions, including travellers outside paddocks; the older assigned-resident rest API remains compatible.

`SanctuaryScreen` presents a native two-axis farm inside a consistent 1080×1920 portrait composition, using the new sibling V5 lantern-lit painting and shared teal/brass/parchment styling. V4 is retained. Three alpha-grounded habitats, free recovery, MY FARM recenter, quest/party header and a Codex/Companions/Explore dock remain clear across portrait, tall, tablet and wide hosts. Background farm Selectables pause during modals and restore their prior states; hidden focus cannot move the terrain. HomeLayout defers per-frame layout to the farm resize guard, avoiding redundant forced canvas updates. Selecting a paddock opens the owned-companion list or resident card with HP, free rest and withdrawal. The spring refills every owned companion immediately without timers or coins. Modal focus, Escape, keyboard/controller navigation, row reveal and mouse/touch input remain native uGUI. Resting or fainted companions cannot enter battle; withdraw a recovered resident to travel. `SanctuarySceneBuilder.Upgrade` extends Home authoring while retaining identity, collection and training.

`ExplorationAvatarView` creates four-direction sprites from the retained atlases. `ExplorationAvatarMesh` clips each pose using the baked convex hull in native uGUI; it does not call Sprite.OverrideGeometry or make textures readable. UVs stay inside the frame and feet pivots/visible height remain stable through directional animation.

## RPG Home hub, 2026-10-23

HomeHubScreen now owns Home presentation and Home/Sanctuary tab state, with a shared profile/coin/settings header and five-destination dock. HomeScreen retains navigation and collection/Codex/settings arbitration; SanctuaryScreen retains farm transactions. The active companion uses its saved evolution and condition, and the journal uses the campaign objective. Defeat or exhaustion of every equipped move selects Sanctuary on arrival. Tab changes do not write saves. Modal control changes synchronize immediately through HomeScreen, including the new dock, and Cancel cannot close a modal and leave Sanctuary in the same frame.

HomeHubSceneBuilder.BuildAndRender explicitly authors Home and six previews in isolation. The old composition is removed before saving; the Home scene GUID remains unchanged. The original generated terrace and Unity metadata live under Art/UI/Home. See docs/rpg-home-hub.md and docs/art/rpg-home-hub.md for scope, validation and the exact art prompt. Existing monster content, associated Data, world IDs and enum/save values remain protected.

## Asset maintenance

All monster content removed during the earlier cleanup was restored from `7bf8620`: 50 families, 225 stages, 450 front/back sprites, comparison sheets, manifest, original metadata, monster prefab scaffolding, and codex. The entire production library remains preserved; all families now have runtime definitions. Root `AGENTS.md` protects this content from cleanup. Fire is playable again under the latest ten-world request.

Preserve texture GUIDs and sprite subasset identities. The world paintings and back button are imported as Single sprites; the directional atlases are texture assets. Applying authored scenes/definitions requires their validated PNG metadata as well. Copying old import settings over newly authored sprite references can leave missing sprite subassets even when GUIDs are unchanged.

## Authoring and validation

`ElementalOverhaulSceneBuilder.BuildAndRender` first builds the 120 skill prefabs/catalog/art/audio, then authors all fifty monster definitions, ten maps, World Map, Battle, and farm Home. All sixteen V3 paintings are required before content authoring. `AdventureSceneBuilder.BuildMapsAndRender` refreshes maps from the existing catalog. `SkillPresentationPreviewSceneBuilder.RenderPreviews` captures actual prefab instances. `ElementalSkillAssetBuilder.RefreshRuleMetadata` updates rule identity/power metadata without resetting per-prefab presentation tuning. Other focused builders retain their responsibilities. Use `AEVARETH_PREVIEW_DIR` outside Assets. Author in isolation before applying validated scenes, data, and import metadata.

Run EditMode and PlayMode separately:

```text
Unity.exe -batchmode --burst-disable-compilation -projectPath <isolated-project>
  -runTests -testPlatform <EditMode|PlayMode>
  -testResults <results.xml> -logFile <editor.log>
```

Validation uses the separate `CodexValidation/AevarethExplorationValidated` save identity. Validation does not open the player's real save directory. Current farm/campaign evidence is in `Logs/SanctuaryCampaign/2026-10-20/`; prior exploration and cleanup evidence remains in `Logs/ExplorationRefresh/2026-10-20/`. The historical design and work ledger are preserved under `docs/archive/development-history/`. Farm art generation details and the final prompt are in `docs/art/lanternroot-farm.md`.

Windows x86_64 preview validation is recorded in docs/windows-preview.md. Physical devices remain untested.

Check the current campaign delivery receipt for exact final counts and asset checks rather than treating historical test totals as current validation.

Current farm/world/battle verification: **604/604 EditMode and 83/83 PlayMode passed**, zero failures and skips, in the isolated validation identity using the current package snapshot. The startup suite now passes 18/18: input ownership is cleaned from UnityTearDown even after nested coroutine failures; scene I/O has a separate 30-second test budget while native input remains at ten seconds. Runtime JourneyInputModule is unchanged. Evidence, captures, reviews, failing-before-fix traces, XML results and guarded application receipts are under `Logs/FantasyExperience/2026-10-21/`; see `docs/ten-realms-delivery.md`. All 1,416 protected monster/data/package/scene-meta files match baseline, including all 1,278 canonical monster files and 126 Data files. The Windows Burst JIT DLL-load error 4551 remains an environment limitation; suites disable Burst compilation. Those are Editor suite results; the Windows preview continuation below adds target-player validation. Physical-device, subjective audio and cold-load performance claims remain unmade.

Ten-realm validation passed 555 EditMode and 77 PlayMode tests. Evidence and guarded application receipts are under `Logs/ElementalOverhaul/2026-10-20/`. The apply process compares against the pre-overhaul uncommitted workspace baseline, preserves every monster file, and backs up changed authored files. It does not run builders inside the user's open editor. See repository `docs/ten-realms-delivery.md` for the current delivery and verification scope.

## Windows preview, 2026-10-22

A separate Windows x86_64 Mono player passed all 83 gameplay tests, with no failures or skips. The non-development preview built all seven game scenes with zero errors, launched on Windows 11 / Direct3D 11, advanced from title to character creation using native hardware Return input, and exited with code 0. The preview uses CodexPreview/AevarethTenRealms saves and starts in a resizable 540 x 960 window. Its ZIP, file hashes and exclusion of test assemblies were verified. All 2,162 build inputs matched the isolated candidate; all 1,416 protected files remain unchanged. Main Unity stayed idle on Bootstrap. See docs/windows-preview.md and Logs/WindowsBuild/2026-10-22/ for exact artifacts, captures, shader warnings and limits. No gameplay source or package changes were required for this build continuation.

## Farm readiness and recovery feedback, 2026-10-22

FarmRecoverySummary derives missing HP, learned move uses and affected companion counts from read-only progress. SanctuaryScreen shows those counts on all three recovery controls, uses totals on habitat/resident/assignment labels, and committed refill totals or retryable save errors. Known unequipped and cross-element moves count; future records stay preserved. No gameplay/save rules, authored scenes or protected assets changed. All 609 EditMode and 86 standalone Windows tests passed with zero failures/skips. Native Windows captures confirm uses changing 57/60 to 60/60 and an evolved Bramblekin plaque fitting. Six source/test files were applied with backups; main compilation has zero C# errors and all 1,416 protected files remain unchanged. The updated non-development preview is in Builds/Windows/2026-10-22-farm-recovery-v1/. See docs/farm-recovery.md and Logs/FarmRecovery/2026-10-22/ for validation, package hashes and limits.

## Monster skill redesign continuation, 2026-10-22

The 120-skill redesign is applied. Four persistent randomized starting moves and up to four automatic milestone additions respect native element, level, trained stats and produced forms; save schema 10 preserves legacy assignments and unknown records. Explicit cross-element training remains available. Drain uses 180% offence, zero-turn cooldown and 20% actual-damage healing against the retained direct attack's 200% power. Prefabs add independent timing/camera/screen tuning, tactical motifs, recovery audio and bounded interruption cleanup.

Final isolated verification: **816/816 EditMode and 89/89 standalone Windows gameplay tests passed**, zero failures/skips, both Unity exit 0. Actual prefab previews cover 150 frames and 20 contact sheets; all ten elemental impact sheets and representative phase sheets were inspected. All 100 source cues are non-silent and unclipped. The guarded copy applied 482 files with backups; hashes match the validated candidate, all 1,458 protected inputs remain unchanged and there are zero duplicate GUIDs. The player's saves and active main scene were untouched. Main Editor post-copy reload, physical-device behavior, subjective audio audition and frame-time/cold-load benchmarks are not claimed. Evidence is in `Logs/SkillRedesign/2026-10-22/`; see `docs/monster-skills.md` for architecture, compatibility decisions and exact receipts.

## Portrait atlas delivery, 2026-10-22

The previously staged atlas is now applied, with the user's portrait-only correction. Final isolated verification passed **830/830 EditMode and 98/98 standalone Windows gameplay tests**, zero failures/skips, both Unity exit 0. Native captures verify circle/terrain panning, sealed/illuminated unlock, immediate Skip/Cancel and return to the same exploration field/camera. Thirty-two source/scene/art/settings files were applied with backups; all 1,278 monster files, existing skill assets and 2,594 other original inputs are unchanged. World Map keeps its original scene GUID. The open main scene remains Bootstrap; no forced main reload or Play Mode was used. A non-development seven-scene Windows preview built with zero errors at `Builds/Windows/2026-10-22-atlas-portrait-v1/`, including the 120-skill system. See `docs/world-atlas.md`, `docs/windows-preview.md` and `Logs/WorldAtlasPortrait/2026-10-22/` for artifacts, exact receipts and limits.

## Guided exploration delivery, 2026-10-23

The exploration camera/input and guidance update is applied. Verification: **845/845 EditMode**, **103/103 full standalone Windows gameplay**, and **16/16 final native navigation checks** after the last caption refinement, all zero failures/skips and Unity exit 0. Native journeys cover optional branches and return travel without focus helpers, blocked manual gestures, highlighted walking, and camera pause/resume. The guarded copy applied 13 source/test/scene files with backups; original World Map GUID, all 1,278 canonical monster files, world data, skill content and save schema 10 remain intact. Builders/tests used the isolated validation identity; the active main Bootstrap scene and actual player saves were preserved. The non-development seven-scene build is `Builds/Windows/2026-10-23-guided-exploration-v1/`. See `docs/guided-exploration.md`, `docs/windows-preview.md` and `Logs/ExplorationGuidance/2026-10-22/` for exact receipts, captures, review and limits. Main Editor post-copy compilation, physical touch devices and frame-time benchmarks are not claimed.

## Post-battle progression delivery, 2026-10-23

Battle results use immutable `MonsterProgressionRecord` receipts published by
`WorldSession.LastBattleProgression` only after its existing authoritative save.
The reusable `ProgressionSequenceController`/`ProgressionCelebrationGraphic` panel
animates floating EXP, every level boundary, per-level stats/manual points, learned
skills and sequential actual produced evolutions, with ten-element effects and
existing skill audio. Stage 5 is Essence only for produced fifth forms. Continue,
Skip/Cancel, Return, disable/reopen, reduced motion and mute preserve committed
rewards. Current combat still awards only its victorious active companion; the
reusable presenter also supports multiple eligible immutable receipts. No save
schema, eligibility, Data, monster art, original GUID or reward formula changed.

Use explicit `AdventureSceneBuilder.BuildBattleProgressionAndRender` in isolation
to author only Battle and the reusable `Prefabs/UI/PostBattleProgression.prefab`.
Do not use broad progression builders merely to refresh this UI. Final validation:
860/860 EditMode and 107/107 standalone Windows tests, zero failures/skips, exit 0;
native reward/evolution/queue/lifecycle/save captures; 33 portrait/element renders;
independent review corrected authored floating EXP placement. Guarded application:
29 files, all 1,278 canonical monster files preserved, main Bootstrap scene intact.
The non-development seven-scene Windows x86_64 Mono build succeeded with zero
errors (existing 485 shader warnings), under `Builds/Windows/2026-10-23-post-battle-progression-v1/`.
See `docs/post-battle-progression.md`, `docs/windows-preview.md`, and
`Logs/PostBattleProgression/2026-10-23/`. Actual player saves were not used for
testing. Main Editor post-copy compilation, physical touch devices, audio listening,
release-package launch and performance benchmarks remain unverified.

## Sanctuary and Codex delivery, 2026-10-23

`MonsterCodexView` is a dedicated full-screen native Home view, authored by
`MonsterCodexBuilder` and opened through HomeScreen modal arbitration. All seven
scene/build indices and the intentional legacy Monster Codex scene are preserved.
Read-only `MonsterCodexIndex` derives all 50 families, starter/captured/seen states,
actual forms, habitats and known skills. Nine reusable cards support paged search
and ten-element/discovery filtering; undiscovered names/art stay concealed.
Detail pages show actual front/back forms, threshold/reference stats, passives,
elemental relationships and skill reference, including produced Essence stages.
No discovery, ownership, training or reward mutation occurs while browsing.

Native popup lifetime (`CodexDropdown`) and search-end-edit frame gating keep
Cancel at the top overlay. Keyboard/controller focus cannot reach the hidden farm.
Closing/reopening restores farm pan/focus and recovery state. Existing manual
points, skills, farm actions and schema 10 remain authoritative and unchanged.
Use explicit `SanctuaryCodexSceneBuilder.BuildAndRender` in isolation; it authors
Home only and captures Home/Codex without touching the canonical legacy Codex scene.
New art/provenance: `Art/Worlds/V5/lanternroot-sanctuary-v5.png` and
`docs/art/lanternroot-sanctuary-v5.md`; old V4 and all monster content remain intact.

Final verification: 868/868 EditMode, 16/16 focused Editor UI/farm and 116/116
standalone Windows tests, zero failures/skips. Fifteen authored responsive frames
and native captures inspected. Independent review's two input findings were
reproduced and corrected. Guarded application: 30 files, all 1,278 monster files,
original GUIDs/Data/audio/legacy Codex preserved, active main Bootstrap unchanged.
Windows x86_64 Mono non-development seven-scene build succeeded with zero errors,
existing 485 shader warnings. Preview: `Builds/Windows/2026-10-23-sanctuary-codex-v1/`.
See `docs/sanctuary-codex.md`, `docs/windows-preview.md` and
`Logs/SanctuaryCodex/2026-10-23/`. Tests/builders use isolated validation identity,
without actual player saves. Physical devices, main Editor post-copy compilation,
subjective audio, release-package launch and FPS/memory benchmarks remain untested.


## Native skill presentation polish (2026-10-27)

The explicit skill-polish request supersedes the prior audio-task restriction
against editing skills/BattleCinematicPlayer. All 120 existing prefab identities,
rule metadata, durations and phase landmarks remain intact. Editable v2 native
recipes add four phase topologies/envelopes and elemental contours. Prefab-owned
SkillCinematicProfile/SkillCinematicCutIn adds stage-only camera choreography and
transient-caster artwork ribbons. Sixty real persistent skills carry dormant
SkillStatusPresentation designs; BattleScreen's bounded SkillStatusController
reads completed BattleState snapshots for actual turns/shield HP, without
advancing mechanics or revealing the atomic enemy action early. Instant healing
and cleanse do not invent duration. Native layers, cut-ins and legacy accents
honor reduced motion/flash; reset clears all owned presentation.

All 600 V2 skill sounds are refined in place; original 100 cues, OST/non-skill audio,
canonical monster content, Data, scenes, saves and packages remain protected.
Shared alpha-blended native materials use a one-sample shaded edge for bright
arena contrast. No additional render pass, light, sampler or particle budget.
Tools/Aevareth/Skill Prefab Studio previews VFX/cut-ins/authored camera curves in
a disposable preview scene; sound references select clips for Inspector audition.
It never opens/saves the active scene or starts combat. Author only in isolation
using native VFX, sound BuildAndBind, cinematic and status upgrade helpers. Broad
elemental authoring preserves existing prefab objects/tuning and invokes all four
stages; visual-only native authoring no longer regenerates sound. See
docs/skill-vfx.md and Logs/SkillPolish/2026-10-27 for current validation evidence.
Cast elapsed time now begins at actual admission, avoiding prior frame load work
skipping preparation; impact holds remain local. Final isolated verification:
1,621/1,621 broad EditMode, 280/280 final focused EditMode and 18/18 native PlayMode
checks, zero failures/skips. All 120 warmed native layers peak at 112 particles
with zero managed allocations; host CPU samples exclude uGUI/GPU/device costs.
480 prefab frames/twenty sheets, real status renders and Studio scene isolation
were checked. Guarded copy preserves 4,323 original inputs/all 1,278 monster files,
original prefab objects/GUIDs/timing, Data/scenes/settings/packages and player
save isolation. No new release/APK build or physical-device qualification.

## Native skill presentation continuation (2026-10-23)

All 120 original skill prefabs now include four bounded native Particle Systems, two Trail Renderers, a ground Line Renderer and an animated rune accent, with a named recipe for every element/role/behavior. Three shared unlit URP materials and procedural textures avoid additional packages. The original prefab objects/GUIDs, rules, damage, Data, scenes and canonical monster library remain intact. Six hundred unique mono phase textures extend the preserved 100 original cues. BattleCinematicPlayer owns three reused independent audio voices and stage-only camera/actor accents; exact contact, mute, reduced motion and pooled cleanup are retained. Direct target ribbons are gated to contact. Native sampling observed a peak112 particles under budget192 and zero managed allocations after warm-up across every skill; desktop sampling excludes GPU/uGUI costs and physical-phone validation remains open. Explicit NativeSkillVfxSceneBuilder upgrades existing prefabs only in the isolated validation identity; the full elemental asset builder invokes it too. See docs/skill-vfx.md and Logs/SkillVfx/2026-10-23 for individual audits, render/gallery/movie evidence, regression suites, build receipts and the MCP launcher restriction.

## Gilded gameplay enhancement delivery, 2026-10-25

Onboarding commit `95a9935` was synchronized first. Unknown Adventure/Codex art
now uses black base-form silhouettes; only locked world medallions are black,
with a gold lock and a visible-glyph unlock reveal. Available worlds retain
elemental colors. Existing discovery/access/save authority remains unchanged.

Exploration reuses the shared header and Home/Adventure/Codex dock. Camera framing
keeps both travel subjects visible during outward curves and zoom easing, retains
its target across disable/re-enable, centers explicit initial focus and refreshes
arrival from the committed node. Settings restores field focus/input. Battle
health/actions/feedback/results use reusable Gilded presentation; turn feedback
remains visible and result overlays preserve contrast/order. Combat, progression,
VFX/SFX and all monster production content remain unchanged.

Final isolated verification: **1267/1267 EditMode tests**, **33/33 final native gameplay checks**, **11/11 native camera/guided-travel checks**, and the focused battle-feedback regression **1/1**, all zero failures/skips and Unity exit 0. There are **44 distinct native test cases** across those runs; the focused feedback test is also included in the final gameplay run.
The explicit `GildedSceneBuilder.EnhanceGameplayAndRender` authors only World Map
and Battle in the disposable validation identity; do not run it in the active
main project. It captures six states in four responsive shapes. The guarded
39-file application preserves original GUIDs, all 1,278 monster files, data,
other scenes, settings/packages, seven build indices and main scene setup.
Player saves were not used.
See `docs/gameplay-sigil-enhancements.md`, `docs/ui/gameplay-sigil-2026-10-25/`
and local `Logs/GameplayEnhancement/2026-10-25/` for evidence and limits.
Main Editor post-copy compilation, a new release build and physical-device
validation were not performed for this delivery.
