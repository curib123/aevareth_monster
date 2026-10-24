# UI asset and screen inventory

## Current migration addendum — 2026-10-23

The initial inventory below records the incoming project. The continuation now applies 211 generated sprites and retires 127 decorative PNGs plus metadata. `UI_MIGRATION_REPORT.md` and `tools/ui-art/legacy_ui_map.json` supersede initial retain-all/additive decisions for these explicitly mapped UI textures. Existing gameplay and protected art remain unchanged.

| Inventory group | Count | Current action | Acceptance |
| --- | ---: | --- | --- |
| Original shared UI kit | 89 PNG/SVG pairs | Bound to existing surfaces, controls, theme and reusable templates | Static checks pass; Unity rendering pending |
| Original per-skill runes | 120 PNG/SVG pairs | Replaces each old skill rune in catalog and prefab references | Exact skill coverage and deterministic reproduction pass |
| Compatible mask/readability utilities | 2 PNG/SVG pairs | Replaces legacy circle and gradient without changing their roles | Alpha/import/reference checks pass |
| Superseded decorative UI textures | 127 PNG + 127 meta | Remove after exact-reference migration | Zero remaining live old references required |
| Protected PNGs inside old UI folder | 13 | Preserve monster, character, NPC and background content | Original remote blobs remain identical |
| Existing font and OFL | 2 files plus metadata | Preserve in place | No redistributed replacement or invented license |
| Reusable cue/template exports | 17 WAV + 12 prefabs | Reuse current handlers; unsupported commands remain inert | Native interaction/audio acceptance pending |

Responsive acceptance requires actual native renders and input at short/tall phones, tablet portrait and cutout cases; geometry source/tests do not establish all-device visual acceptance.

## Incoming repository audit (historical baseline)

## Audit scope and evidence

This audit targets **`curib123/aevareth_monster`**, not the separate `aevareth_monster_realm` repository. The source inventory was checked against the complete remote tree at commit `8ec2521052e9ca6c947d4b77eced21724713ca2e` and the downloaded first-party source snapshot. All 191 first-party C# files listed by that tree were present for the final source scan.

Read first: `AGENTS.md` and the complete `Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md`. The latter contains historical delivery receipts, including work dated 2026-10-23. Those receipts describe the incoming repository; they are not evidence that this UI change has passed those tests.

The current workspace has no usable Unity Editor, C# compiler, game-development CLI, or live Unity MCP session. Existing binary textures in the connector snapshot are Git LFS pointer content. Source names, import settings, authored YAML, and historical documentation can be audited here; the original textures cannot be treated as visually inspected or imported. A complete LFS checkout and an isolated Unity validation project are required for rendered acceptance.

## Framework and authorship

| Area | Observed implementation | Redesign consequence |
| --- | --- | --- |
| Engine | Unity `6000.5.6f1`, URP `17.6.0` | Keep existing packages and renderer. |
| UI | uGUI `2.5.0`; `Canvas`, `CanvasScaler`, `Image`, legacy `UnityEngine.UI.Text`, native `Button`/`InputField`/`Dropdown`/`ScrollRect` | Extend the current native UI instead of replacing the framework. |
| Input | Input System `1.20.0`, `JourneyInputModule`, explicit navigation and cancel handlers | Preserve the module, action ownership, callbacks, selection, and touch/controller/mouse/keyboard behavior. |
| Composition | `PortraitFrame`, 1080 × 1920 reference composition; screen-specific layout owners | Presentation theming must not rescale or reparent gameplay terrain, actors, maps, or existing layout roots. |
| Runtime | 62 existing UI C# files; `Aevareth.Runtime` also owns Core and Adventure domain code | New presentation components stay in `Aevareth.UI` and do not mutate domain state. |
| Authoring | Explicit builders in `Assets/_Aevareth_Monster_Realm/Editor` | Import must not trigger scene/data rebuilding; never author over an unsaved active scene. |
| Fonts | Existing `Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf` and `OFL.txt`; current body text uses native Unity text fonts | Retain the existing licensed heading font and font references; no new package or silent text-system migration. |
| Existing style | `FantasyUiStyle`, `AdventureUiBuilder`, `SanctuaryUi`; navy/teal, brass, parchment, elemental card frames | Reconcile a common theme with established visual roles; do not describe the incoming UI as unstyled. |

**IMGUI finding:** a source scan for `OnGUI`, `GUILayout`, and `GUI.` across all 191 first-party `.cs` files found no matches. `com.unity.modules.imgui` in `Packages/manifest.json` is a built-in module dependency, not evidence of a gameplay IMGUI screen. No IMGUI gameplay migration is indicated by this repository.

## Existing screens and supported interactions

Paths in this table are relative to `Assets/_Aevareth_Monster_Realm/`. Runtime filenames are under `Runtime/UI/` unless a different directory is shown.

| Screen or overlay | Current owner and authoring evidence | Existing behavior that must survive |
| --- | --- | --- |
| Bootstrap | `Runtime/Core/BootstrapController.cs`, `Runtime/Core/AppRoot.cs`; `Editor/StartupSceneBuilder.cs` | Creates persistent application/session ownership and opens Onboarding. |
| Title / Onboarding | `OnboardingScreen.cs`, `OnboardingLayout.cs`; `Editor/StartupSceneBuilder.cs` | One Continue action, focus, duplicate-load guard, recoverable navigation error; opens Character Creation. |
| Character Creation | `ChoiceSelectionScreen.cs`, `ChoiceSelectionLayout.cs`; `Editor/JourneySceneBuilder.cs` | Existing character choice, name/age validation, profile-save failure feedback, Save & Continue, Back. |
| Starter Selection | Same selection presenter, `CompanionCarousel.cs`, `SelectionAtmosphere.cs` | Existing three starters and retained art; selection must save successfully before opening the World Map. |
| Lanternroot Farm / Home | `HomeScreen.cs`, `HomeLayout.cs`, `SanctuaryScreen.cs`, `SanctuaryPresentation.cs`, `FarmRecoverySummary.cs`; `Editor/HomeSceneBuilder.cs`, `Editor/SanctuarySceneBuilder.cs` | Two-axis farm pan, three paddocks, resident placement/withdrawal, all-companion free recovery, saved party, campaign objective, My Farm, Codex, Companions, Explore, character edit and Title. |
| Companion collection | `CompanionCollectionView.cs`; `Editor/HomeSceneBuilder.cs` | Owned companion rows, active companion selection, saved HP/use status, training entry, scrolling and focus restoration; identity/starter choice is preserved. |
| Companion training | `CompanionTrainingView.cs`; `Editor/CompanionTrainingBuilder.cs` | Growth/skills tabs, earned manual point allocation, searchable/filterable skill library, learning and four distinct equipped slots through existing session methods. |
| Monster Codex | `MonsterCodexView.cs`, `.Details.cs`, `MonsterCodexCard.cs`, `CodexDropdown.cs`; `Editor/MonsterCodexBuilder.cs` | Home-owned full-screen view with nine reusable cards, search, element/discovery filters, pages, front/back forms, habitat/stat/skill reference, concealed undiscovered entries. Browsing is read-only. |
| Exploration | `WorldMapScreen.cs`, `WorldMapLayout.cs`, `AdventureFieldView.cs`, `AdventureFieldCamera.cs`, `FieldNodeView.cs`, `MapAdventureHud.cs`; `Editor/AdventureFieldBuilder.cs`, `Editor/MapSceneBuilder.cs` | Legal adjacent travel, actual arrival before save, guided camera, Next Stop, recenter, contextual NPC/event/dialogue, battle entry, pending save errors, return to farm. |
| World atlas | `WorldSelectionView.cs`, `WorldSelectionNodeView.cs`, `AtlasCircleGraphic.cs`; `Editor/WorldSelectionBuilder.cs` | Portrait container around a wide painted atlas; ten geographical entrances, manual two-axis pan, locked silhouettes, spatial focus, My Realm, read-only companion guide, exact pan/inspection restore. |
| World unlock reveal | `WorldMapScreen.WorldUnlock.cs`, `WorldUnlockReveal.cs`, `WorldUnlockGraphic.cs`; `Editor/WorldUnlockBuilder.cs` | Existing earned/seen notice authority, Skip/Cancel frame gate, interruption/retry behavior, camera restore, mute and reduced motion. |
| Battle | `BattleScreen.cs`, `BattleStageLayout.cs`, `BattleSkillPanel.cs`, `BattleSkillCardView.cs`, `BattleCinematicPlayer.cs`; `Editor/BattleSceneBuilder.cs` | Four visible equipped moves, committed intent, finite uses/cooldowns/statuses, synchronized impact HP, capture probability, retreat, sound/motion controls and save-error recovery. No added Fight button or energy gate. |
| Battle results / progression | `ProgressionSequenceController.cs`, `ProgressionCelebrationGraphic.cs`; `Editor/PostBattleProgressionBuilder.cs`, `Prefabs/UI/PostBattleProgression.prefab` | Immutable committed EXP/level/skill/evolution receipts; sequential produced forms, Continue/Skip/Cancel, reopen/interruption, no duplicate rewards. |
| Preferences | `BattleCinematicPlayer.cs` and consumers in reveal/progression/farm | Existing mute and reduced-motion preferences are `Aevareth.Presentation.Muted` and `Aevareth.Presentation.ReducedMotion`. There is no standalone general Settings scene in the incoming tree. |
| Help / guidance | `Runtime/Adventure/ExplorationGuidance.cs`, `WorldMapScreen.cs`, Codex reference and contextual text | Read-only exploration guidance exists. There is no general Help or tutorial-flow screen in the incoming tree. |

`ProjectSettings/EditorBuildSettings.asset` enables exactly seven scenes, in this order: Bootstrap, Onboarding, Character Creation, Starter Selection, Home, World Map, Battle. `Scenes/Monster Codex/Monster Codex.unity` is a retained legacy scene outside that enabled list. Preserve all scene paths, GUIDs, indices, and this intentional legacy scene.

## Domain coverage and missing systems

| Requested UI category | Domain evidence | Allowed presentation scope |
| --- | --- | --- |
| Monster roster, detail, growth and equipment | `MonsterDefinition`, `MonsterGrowth`, `MonsterCodexIndex`, `SkillLearning`, `WorldSession.Training/Skills`, existing presenters | Reskin current views and provide reusable cards/bars without rewriting ownership, stats or equipment rules. |
| Quests / journal | `CampaignJournal`, `LanternQuestContent`, story flags, `WorldSession.GetQuestObjective()` and node dialogue | Style the existing objective and read-only story presentation. A general quest list/accept/claim interface is absent; any reusable journal shell must not invent those commands. |
| Inventory / items | Coins and captured-companion IDs exist in `WorldProgress`; no item inventory model or item-use API was found | Asset/component framework only. Do not invent usable consumables, quantities, inventory saves or rewards. |
| Shop / economy | Coin rewards exist; no shop catalog, pricing, purchase, sale or currency-spend API was found | Asset/component framework only. No connected Buy/Sell actions or fabricated purchases. |
| Party | Single active companion plus owned collection and three farm residents | Preserve the actual active-companion rules; do not imply an unimplemented multi-member battle party. |
| Rewards | `WorldSession.Progression.cs`, `MonsterProgressionRecord`, `LastBattleProgression` | Animate only committed receipts; the UI does not calculate or grant rewards. |
| Loading / transitions | Existing scene presenters own guarded `LoadSceneAsync` and retry feedback; battle and unlock have bounded presentation sequences | Reusable visual treatment only unless connected to a real existing state; no artificial load progress. |
| General settings / help | Existing mute/motion keys and contextual guidance | Reusable settings/help presentation may use supported preferences and read-only instructions. Other controls require a real owner before they are exposed. |

## Existing asset inventory

Counts are from the incoming complete remote tree, before this change. Non-meta counts exclude `.meta` files but include source/provenance/license files.

| Existing directory | Non-meta files | PNG files | Contents and disposition |
| --- | ---: | ---: | --- |
| `Art/UI/Adventure` | 9 | 7 | `node-circle.png`; V2 back medallion and directional character atlases; Reference character/NPC art and provenance. **Retain all**, including character art located under UI. |
| `Art/UI/Fantasy` | 2 | 2 | `fantasy-panel-v4.png`, `element-cards-v4.png`; existing sliced panel and ten elemental card subassets. Retain files, GUIDs and subasset identities. |
| `Art/UI/Onboarding` | 3 | 3 | Crystal emblem, cover and readability gradient. Retain. |
| `Art/UI/Selection` | 12 | 8 | Starter/character portraits, sanctuary/backdrop/ornate frame, Cinzel font/license, generation provenance. Retain all originals. |
| `Art/UI/Skills` | 120 | 120 | Original rune art for all 120 skills. Retain alongside `Resources/Aevareth/SkillRunes.asset` lookup. |
| **`Art/UI` total** | **146** | **140** | 301 files including asset/folder metadata. No cleanup or overwrite. |
| `Art/Monsters` | 502 | 500 | Canonical 50 families / 225 produced forms / 450 front-back sprites plus 50 comparison sheets and manifests; **1,278 files including metadata**. Protected in full even if unreferenced. |
| `Art/Worlds` | 15 | 14 | Retained and current world/farm/atlas art and provenance; preserve. |
| `Art/Battle` | 10 | 10 | Existing arenas, including the V3 extension; preserve. |
| `Prefabs/UI` | 1 | 0 | `PostBattleProgression.prefab` and its metadata; preserve receipt presenter authority. |

Other protected associated content includes all existing `Data`, monster/skill prefabs, sprite metadata, Resources catalogs, original audio, scenes, packages, and existing documentation. This redesign places new assets in the sibling `Assets/_Aevareth_Monster_Realm/Art/UI/Generated` tree; it does not repurpose a canonical art directory.

## Explicit presentation surfaces

These names are evidence from current builders, not permission to theme every `Image` with a similar name. Require a known screen/component/parent role and preserve the original geometry, active state, mask, raycast behavior and callbacks.

| Authored surface names | Source evidence | Important restriction |
| --- | --- | --- |
| `Navy Glass`, `Gold Inlay` | `AdventureUiBuilder`, `BattleSceneBuilder` | Decoration only; leave elemental move-card presentation ownership intact. |
| `Ivory Button Face` under `BeginJourneyButton` | `StartupSceneBuilder` | Preserve title cover/emblem/gradients and existing Continue listener. |
| `Button Face`, `Card Interior`, `Panel Interior`, `Row Interior` | `HomeSceneBuilder` | Some old Home children are intentionally inactive after farm upgrade. Do not enable them. |
| `Sanctuary Button Surface` | `SanctuarySceneBuilder` | Active farm controls use this inserted face; it is the existing `targetGraphic`. |
| `Surface` under known `SanctuaryUi.Panel` roles | `SanctuaryUi`, `SanctuarySceneBuilder`, `MonsterCodexBuilder` | Incoming parchment `CodexEntry_*` and `Paddock Plaque` faces have dark text. The explicit `MonsterCodexCard` skin changes its card face and labels together to dark/ivory; keep the untouched paddock face/dark-ink pairing. |
| HP/XP tracks and fills | `BattleSceneBuilder`, `MonsterCodexBuilder`, progression builder | Never change values, fill direction/anchors, thresholds or update authority while adding a skin. |

Do not blindly skin `Viewport`/mask Images, terrain, title cover, emblem, avatar atlases, portraits, monster sprites, NPCs, runes, arena art, capture effects, map nodes, geographic atlas controls, custom mesh graphics, or dynamic status/element colors. Generic visual feedback must coexist with `BattleButtonMotion` and existing card selection logic rather than adding competing transforms.

## Documentation gaps

The full remote-tree search found no files with these case-insensitive names: `GAMEPLAY_UI_PLAYBOOK`, `ART_DIRECTION_3D`, `IMPLEMENTATION_STATUS`, `TRANSITION_INVENTORY`, or `all_plan`. They have not been silently assumed, fabricated, or imported from the other repository.

Authoritative alternatives in this repository are `UnityProjectContext.md`, `AGENTS.md`, `docs/ten-realms-delivery.md`, `docs/monster-skills.md`, `docs/world-atlas.md`, `docs/guided-exploration.md`, `docs/farm-recovery.md`, `docs/post-battle-progression.md`, `docs/sanctuary-codex.md`, and `docs/skill-vfx.md`. Associated historical design/work ledgers are preserved under `docs/archive/development-history/`; they are not active task instructions.

## Acceptance references

Retain the existing domain and native-input suites. In particular: `StartupFlowTests`, `JourneyProfileStoreTests`, `CompanionCollectionNavigationTests`, `CompanionTrainingFlowTests`, `CompanionTrainingSearchFlowTests`, `MonsterCodexTests`, `AdventureFlowTests.Codex`, `SanctuaryTests`, `FarmRecoverySummaryTests`, `PortraitAtlasContractTests`, `AtlasReviewRegressionTests`, `AdventureFlowTests.WorldAtlas`, `GuidedExplorationCameraTests`, `GuidedExplorationInteractionTests`, `AdventureFlowTests.GuidedExploration`, `InlineBattleLayoutTests`, `BattleGrowthViewTests`, `BattleCinematicPlayerTests`, `PostBattleProgressionTests`, `ProgressionSequenceViewTests`, and `AdventureFlowTests.Progression`.

Static inspection can verify asset formats, metadata/GUID uniqueness, reference paths, deterministic output, authored source boundaries and preservation against the incoming tree. It cannot certify C# compilation, Unity imports, actual screen readability, device input, playback quality or player performance. The implementation plan records those outstanding checks explicitly.
