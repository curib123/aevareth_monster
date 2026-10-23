# UI implementation and acceptance plan

## Outcome and execution boundary

Apply the new Aevareth UI kit to the six visible existing game screens, add reachable Home settings/help, and provide reusable native uGUI prefabs while preserving the game's rules, saves, original art and scene structure. `AevarethUiRuntime` installs the theme automatically; no manual scene rebuild is required for the runtime skin.

This is the implementation specification for the user's authorized redesign. It introduces no additional design-approval gate. Unity import, compilation, rendered screen and device acceptance remain outstanding because this workspace has no usable Unity Editor, C# compiler, live Unity MCP or game-development CLI. Existing historical receipts must not be reused as test results for this change.

The audit baseline is `curib123/aevareth_monster` at remote commit `8ec2521052e9ca6c947d4b77eced21724713ca2e` (tree `b685c96f95825938268855417fcc07e65d9143bf`). The separate repository with `_realm` in its name is outside scope. The full `AGENTS.md` and `UnityProjectContext.md` constraints apply.

## Concrete change map

| Delivery | Files / location | Responsibility and acceptance |
| --- | --- | --- |
| Inventory and source-of-truth decisions | `UI_ASSET_INVENTORY.md` | Records current uGUI screens, original assets, absent requested documents, implemented/missing domains and preservation boundaries. |
| Design contract | `UI_ASSET_DESIGN_SYSTEM.md` | Palette, all ten elements, export/import specs, states, typography, sound semantics and accessibility behavior. |
| Original UI assets | `Assets/_Aevareth/Content/UI/{Panels,Buttons,Bars,Elements,Icons,Frames,Ornaments,Branding,Audio}` | 89 PNGs and 17 WAVs with stable metadata. No original asset replacement. |
| Reproducible sources and provenance | `tools/ui-art/generate_ui_assets.py`, `tools/ui-art/sources`, `tools/ui-art/manifest.json`, `tools/ui-art/previews` | 89 editable SVGs, deterministic generator, source/output hashes, sizes, borders and original-synthesis provenance. Preview sheets must be labeled as asset previews. |
| Theme asset | `Assets/_Aevareth/Content/UI/Theme/Resources/Aevareth/UI/AevarethUiTheme.asset` | Maps actual delivered sprites/cues to IDs; loads through `Aevareth/UI/AevarethUiTheme`; no domain state. |
| Runtime installation | `Assets/_Aevareth_Monster_Realm/Runtime/UI/Theme/AevarethUiRuntime.cs` | BeforeSceneLoad installation, duplicate-instance guard, sceneLoaded subscription, missing-theme fallback, six explicit visible game scenes. |
| Scene skin | Same directory, `AevarethUiSkin.cs` | Explicit presentation surfaces and eligible native buttons; preserves artwork, callbacks, navigation, masks, layout/value ownership and dynamic elements. |
| Shared components | Same directory, `AevarethUiTheme.cs`, `AevarethUiPreferences.cs`, `AevarethUiAudio.cs`, `AevarethButtonFeedback.cs`, `AevarethProgressBar.cs`, `AevarethModal.cs`, `AevarethSafeArea.cs` | Reusable, bounded presentation and focus behavior with balanced lifecycle cleanup and existing preference compatibility. |
| Reachable preferences/help | Same directory, `AevarethSettingsPanel.cs`; targeted `Runtime/UI/HomeScreen.cs` integration | Home Settings entry, UI volume, shared mute/reduced motion, reduced screen flash preference, read-only How to Play; uses existing Home modal arbitration and restores focus. |
| Existing-state visual integrations | Targeted `Runtime/UI/ChoiceSelectionScreen.cs`, `BattleSkillCardView.cs`, `BattleButtonMotion.cs`, `BattleCinematicPlayer.cs`, `ProgressionSequenceController.cs` | Choice/frame presentation follows existing selected/move-element state; existing reduced motion/local-flash presentation honors preferences. No gameplay formula, rewards, save calls or schema changes. |
| Reusable prefabs | `Assets/_Aevareth/Content/UI/Prefabs` | Twelve actual native-uGUI templates, listed below; no scene replacement or invented domain binding. |
| Explicit editor validation/packing | `Assets/_Aevareth_Monster_Realm/Editor/AevarethUiAssetBuilder.cs` | Manifest/metadata/theme/prefab validation and optional atlas build restricted to the new kit. No import-triggered builder. |
| Focused regression tests | `Assets/_Aevareth_Monster_Realm/Tests/EditMode/AevarethUiSkinTests.cs`, `AevarethUiComponentTests.cs`, and `Tests/PlayMode/AevarethUiFeedbackTests.cs` | Preservation, safe-area, input, settings and lifecycle regressions; executable Unity tests remain unrun until an Editor is available. |

Reusable prefab names are `AevarethButton`, `AevarethPanel`, `AevarethModal`, `AevarethSkillCard`, `AevarethMonsterSlot`, `AevarethItemSlot`, `AevarethQuestCard`, `AevarethNotification`, `AevarethTooltip`, `AevarethProgressBar`, `AevarethTabs`, and `AevarethScreenTransition`, each with a `.prefab` extension. Their Buttons have empty persistent callbacks and are disabled until an actual screen binder supplies state/actions. Modal and transition groups begin hidden; art containers begin empty. Feedback audio is assigned by the host through `Configure`; progress-bar labels and semantic colors are supplied by the presenter. These are construction templates, not new shop/inventory/quest gameplay screens. `python tools/ui-art/build_ui_prefabs.py --validate-only` checks the authored templates without regenerating them.

## Implementation sequence and completion criteria

1. **Audit the selected repository.** Read all project rules/context, compare the local snapshot to the complete remote tree, enumerate current screens, identify explicit presentation names and find actual domain operations. Complete before selecting replacement surfaces. Preserve the absent-document finding rather than borrowing documents from another repository.
2. **Generate the asset vocabulary.** Produce original SVG/PNG UI and synthesized WAVs with deterministic paths, GUIDs and a hash manifest. Validate PNG integrity, dimensions, alpha and borders; validate WAV format, non-silence, duration, fades and bounded peaks. Inspect the final contact sheets after export finishes.
3. **Build the theme and reusable presentation layer.** Use actual manifest IDs, bounded motion/audio, legacy preference keys, safe-area handling for new containers only and modal focus restoration only while owned. Give absent IDs a safe no-op/fallback path.
4. **Connect existing screens.** Install once at runtime and apply only admitted presentation surfaces. Preserve scene indices, input modules, callbacks, interactive state, RectTransform geometry, terrain/pan, portraits and all save authorities. Add choice/skill frame theming within the existing state-aware presenters. New child decorations must not cover or intercept existing controls.
5. **Add Home Settings and Help.** Wire them into `HomeScreen.IsCollectionOpen`/existing background-control arbitration. Keep settings unavailable during another modal or navigation. Cancel first leaves Help, then Settings; it must not leak through into the farm on the same frame. Restore prior focus/pan and underlying interactable states on close, disable or teardown.
6. **Deliver reusable prefabs and an explicit validator.** Bind the theme where appropriate, keep template commands inert, and check local references and required components. An atlas is optional explicit authoring after import, not a requirement to rebuild scenes.
7. **Review the patch and publish only intended files.** Compare protected inputs against the incoming repository tree; exclude original LFS pointer material from uploads. Include the new files, targeted presentation source/tests and these documents. Do not publish a partial text snapshot over a remote tree or replace real binary assets with LFS pointer placeholders.
8. **Run Unity acceptance when an appropriate environment is available.** Use a separate validation project and disposable save identity. Compile/import before tests, then render the actual screens, exercise native input and build the relevant player. Record actual exit codes and fresh evidence; do not mark this step complete based on static analysis.

## Screen acceptance matrix

| Area | Required check |
| --- | --- |
| Onboarding | Original cover/emblem remain visible; Continue runs once, shows disabled/loading feedback and recovers on failed scene load. New button face has readable text. |
| Character/starter | All original portraits remain intact; selection/pressed/disabled distinctions remain clear; name/age errors and successful save transitions are unchanged; existing carousel/focus works. |
| Home/farm | Existing painting, character/residents, paddocks, free spring, recovery totals, objective and navigation remain readable. Pan/recenter and assignment/withdrawal behave identically. Added Settings fits without clipping recovery/status text. |
| Settings/help | Entry reachable with mouse, touch, keyboard and controller. Preferences survive reopening; mute/zero UI volume silence new cues; reduced motion/flash take effect within their documented scope. Nested Cancel and focus return are correct. No journey save mutation. |
| Collection/training | Selected/active/locked states are distinct; rows can scroll and reveal focus; growth/skill actions retain existing validation and save retry paths; four equipment slots/uses do not reset. |
| Codex | Read-only search/filter/page/front-back/form reference remains available. Unknown art/names stay concealed. Explicitly recognized cards use the new dark face with ivory labels/gold entry numbers; original monster art remains untouched. Dropdown/search cancel never closes the underlying farm unexpectedly. |
| Exploration | Original map/avatar/NPC/rune art, paths and captions stay intact. Legal travel and save-on-arrival remain unchanged; guided camera pauses/resumes through modals. No skin changes hit targets or markers. |
| Atlas/unlock | Original atlas and ten geographic nodes keep locked/open states, manual pan and spatial focus. Return restores inspected realm/pan. Reveal Skip/Cancel preserves committed unlock and consumes the input frame. |
| Battle | Original arena/monsters/VFX remain visible. Four moves/uses/intent/capture/retreat remain available and HP changes at impact. Element frames map Grass to Land without enum changes. New feedback does not compete with existing button/cinematic motion or combat audio. |
| Progression/results | Only `LastBattleProgression` receipts are presented. Level/skill/evolution sequences keep actual produced forms; skip/reopen/disable cannot alter EXP, allocations, learned skills, rewards or saves. |
| Reusable templates | Correct sprite references and slice edges; no missing script/GUID; bars clamp and snap safely; hidden modal/transition does not intercept input; adding listeners does not duplicate calls. |

## Preservation contract

Keep every original asset and metadata file under `Art/Monsters`, including all 1,278 canonical files, unreferenced forms and comparison sheets. Also preserve all incoming character/NPC/map/arena art, `Art/UI`, Data, original audio, monster/skill prefabs, Resources catalogs, scene content/GUIDs, packages and project settings. The retained legacy Monster Codex scene stays in place. New assets use new deterministic GUIDs.

The presentation patch must not change `MapElement` numeric values, IDs, `WorldSession`/`WorldProgress`, combat balance, rewards, growth/evolution thresholds, capture eligibility, quest/story progression, inventory/economy rules, save schema 10, save locations or the player's saves. Land is a display name for the existing Grass value. Poison and Psychic remain part of the ten-element set.

`WorldSession.LastBattleProgression` remains the authoritative post-save receipt source. A progress bar, reward ornament, sound or screen transition never grants EXP or commits a reward. Existing modal ownership remains with Home, World Map, collection/training and Codex presenters; the new modal helper does not replace their input arbitration.

## Static checks available in this workspace

Perform these checks against the final files, after concurrent generation is complete:

- Validate the manifest's 89 PNG/89 SVG/17 WAV entries, unique IDs, declared dimensions, source/output hashes and metadata GUIDs. Open/verify every final PNG; decode WAVs and confirm channels/sample format/rate and non-clipped, non-silent output. Check nine-slice borders against source geometry and small-size rendering.
- Scan new metadata for duplicate GUIDs and resolve every theme/prefab reference against new or existing metadata. Check missing scripts/components and validate hidden/inert template defaults from serialized data.
- Compare all protected original paths/hashes to the incoming remote baseline. Review all modified original source files; confirm that no Core/Adventure or save operations were introduced by presentation code.
- Check runtime scene allowlist, missing-theme fallback, event subscribe/unsubscribe balance and UI-only preference use. Verify art/control exclusions and native callback preservation in source plus focused tests.
- Check Python syntax/generator reproducibility and the final Markdown/file references. Review contact sheets at full size. Document any static failure honestly; do not equate a source scan with compiler success.

Static checks can identify malformed assets/references and obvious boundary violations. They cannot prove that Unity accepts the assets, that C# compiles, or that a screen is usable in a running player.

Recorded asset evidence:

| Evidence file | Recorded result | Scope |
| --- | --- | --- |
| `tools/ui-art/validation_report.json` | Passed: 89 PNGs, 89 SVGs, 17 WAVs, dimensions/format/hash/import-metadata checks and 106 unique generated asset GUIDs. | Generated source/export files only; no Unity import. |
| `tools/ui-art/reproducibility_report.json` | Passed: 303 generated files reproduced byte-for-byte; all 91 PNGs including both contact sheets passed checksum verification. | Same installed Python/Inkscape environment; no game rendering. |
| `tools/ui-art/integration_static_report.json` | Passed: generated-asset metadata present, no owned-asset GUID collisions found; 17 unique audio hashes, 9.42 seconds total, maximum peak approximately 0.68. | Static repository and waveform scan; no listening or performance certification. |

## Pending Unity and device validation

Restore the full original LFS content into an **isolated** Unity 6000.5.6f1 validation project. Use the separate `CodexValidation/AevarethExplorationValidated` identity or another disposable validation-only identity; never open or overwrite actual player saves. Set `AEVARETH_PREVIEW_DIR` outside `Assets`. Keep the user's active main scene untouched.

The explicit editor API is `Aevareth.Editor.AevarethUiAssetBuilder.CollectValidationErrors()` for error collection and `ValidateUiAssets()` for a throwing batch-mode check. Menus are `Aevareth/UI/Validate UI Assets` and `Aevareth/UI/Build UI Sprite Atlas`. `BuildUiSpriteAtlas()` authors only `Assets/_Aevareth/Content/UI/AevarethUi.spriteatlas` from manifest-listed PNG Sprite assets; it is not called on import and does not regenerate scenes or Data.

Run the project suites separately, using the existing project's Burst limitation guidance:

```text
Unity.exe -batchmode --burst-disable-compilation -projectPath <isolated-project>
  -runTests -testPlatform EditMode -testResults <editmode-results.xml> -logFile <editmode.log>

Unity.exe -batchmode --burst-disable-compilation -projectPath <isolated-project>
  -runTests -testPlatform PlayMode -testResults <playmode-results.xml> -logFile <playmode.log>
```

Start with the new UI tests, then the relevant existing suites listed in `UI_ASSET_INVENTORY.md`. Preserve the current standalone Windows native-navigation coverage for startup, farm/Codex, training, world travel/atlas, battle, progression and saves. Confirm no duplicate actions or persistent listener accumulation over repeated open/close and scene transitions.

Capture actual screens at 540×960 and 1080×1920, a tall phone ratio, tablet, wide host and safe-area cutouts. Inspect readable labels, disabled/focus states, portrait composition, sliced corners, underlying art visibility, clipped scroll content and modal blocking. Test native keyboard/controller navigation and real touch input. Audition the UI cues in the existing battle mix, verify mute and zero volume, and profile frame time, allocations, atlas use and UI memory on the intended player/device.

Compilation, imports, all Unity test runs, target build, actual in-game screenshots, subjective audio listening and physical-device/performance checks are **pending**, not passed. The incoming repository's earlier counts and Windows builds remain historical context only.

## Scope intentionally left as framework

The incoming domain has no item inventory/use API, shop catalog or purchase/sale API, general quest acceptance/claim system, species rarity model, speed-stat rule or multi-member battle party. The corresponding icons, slots, quest card and frame variants are delivered as reusable presentation assets/templates. They must not expose fabricated functional commands or placeholder rewards. Existing campaign objectives, coin rewards, roster/training, free recovery, capture and immutable progression remain the supported gameplay surfaces.
