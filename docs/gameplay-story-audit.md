# Gameplay, story and exploration audit — 26–27 October 2026

## Verified fix checkpoint ? 27 October 2026

This checkpoint supersedes the original open-finding status below. The audited story guidance, dotted routes, Battle fallback, exploration readability, UI cue priority, native test fixtures and signing/tooling fixes are implemented. Original scene edits, monster assets, original metadata, world/save IDs and packages are preserved.

Fresh native verification: **1,490/1,490 EditMode**, **172/172 full PlayMode**, **4/4 focused flow cases**, **2/2 runtime art/route cases**, and **77/77 tooling tests** passed, with zero native failures or skips. The actual configured combat matrix completed **3,672 fights**, with zero stalls or illegal actions. All eight scenes and 139 prefabs have no missing-script/broken-reference findings after supported presentation initialization.

The blank editor preview was traced to a map definition unloaded across a Single scene switch; reloading after scene opening restores the painting. The renderer was unchanged. Runtime captures also confirm terrain behind the open Items drawer. Functional scene activation uses a bounded 180-second test allowance after an observed 87-second cold Editor load; overlay/input checks remain at 12 seconds. These are functional checks, not a load-speed certification.

The retained-certificate Android 1.0.3/code 4 build is in progress. The optional fresh Windows build was canceled on the user's request to build the APK immediately; no successful fresh Windows build is claimed. Bundled shader diagnostics remain under investigation and are not hidden. APK success, signature, manifest, integrity and alignment are not claimed until their receipts exist.

Evidence: `Logs/AuditFixes/2026-10-27/`. The historical audit and failed intermediate runs are retained. Device installation/touch/performance, subjective audio, human campaign pacing and unsaved Editor scene edits remain outside this validation candidate.

## Original audit record ? historical

This is the completed QA evidence record for the current `main` checkout based on `9c067d2`, including the scene/settings edits already present when the audit began. **Open findings remain; the checkout is not certified issue-free.** A passing build or a later passing repetition does not erase the failures retained below.

The requested Adventure map dotted travel/path lines are removed. Four confirmed story/guidance defects are corrected. Original monster content, world IDs, enum/save values, map connections, authored travel paths, rewards and scene indices remain unchanged.

## Findings

| ID | Severity / confidence | Finding and impact | Result |
| --- | --- | --- | --- |
| GST-001 | Medium; reproduced | Home and the exploration header used the older `CampaignJournal.Objective`, while the Journal used expanded quest state. A player could receive contradictory directions, and the expanded chapter/action separator was not handled by the Home card. | **Fixed.** Home, retained Sanctuary and field now read `WorldSession.GetQuestObjective`; the title/action views handle both separators. Three real UI fixtures failed before the fix and pass afterward. |
| GST-002 | Medium; reproduced | A landing completed by an older save could host a new unfinished investigation, but `HasNodeEvent` treated it as already explored. The footer offered Recenter and NEXT STOP could omit the investigation even though direct location dispatch could open it. | **Fixed.** Event availability recognizes the authored activity independently of old landing credit. Guidance checks activity/choice evidence, so an unavailable activity does not trap the player at the current stop. |
| GST-003 | Medium; reproduced | NEXT STOP skipped credited treasures and replayable return passages whose own story milestone was still missing. Existing interaction code could repair these records, but guidance did not direct the player back to it. | **Fixed.** The finite repair remains actionable until its flag exists. Reading guidance neither grants the flag nor repeats rewards. Treasure and portal regression cases pass. |
| GST-004 | Medium; reproduced | The old journal announced “story complete” from a completed Astral return node even when `concord-homecoming` was absent. Strict postgame rules correctly remained locked, contradicting the completion message. | **Fixed.** The final message requires the actual homecoming flag. The old record remains intact and can repair its milestone through the existing return interaction. No migration fabricates a choice or reward. |
| GST-005 | Low; requested presentation change | Synthetic dotted connectors covered the painted exploration paths and atlas. | **Changed.** The field/legacy map stop creating connectors; future atlas authoring omits them. Retained serialized connector components emit no mesh, so existing scenes also lose the dots. Original route metadata, adjacency and avatar path resolution are preserved. |
| GST-006 | Medium presentation defect; confirmed runtime fallback loss | Existing user-owned Battle scene edits removed the outer `Battle Environment` and `Atmospheric Shade`, clearing two outer-background bindings. Eight EditMode presentation/binding cases fail. Actual PlayMode captures confirm the inner painting renders in ordinary combat, but opening Items disables it while the outer fallback is absent; the backdrop becomes navy behind the fighters. Margins also lack the former outer fill. | **Open.** A narrow validation-only restoration clears all eight binding failures, proving their cause. It has **not** been applied to the active unsaved main scene. A review patch is retained as `battle-arena-repair.patch`; no inner-mesh fix is needed based on the runtime probe. |
| GST-007 | Medium; reproduced tooling failure | Five Python Battle HUD checks require obsolete object IDs, source hashes, a single skill row and older visibility rules. Their legacy migration fixture also fails on the present scene. | **Open.** 40/45 tooling checks pass. Do not run the legacy scene writer against production. Refresh its contract against the approved current presentation and guard its supported input before using it again. |
| GST-008 | Low; confirmed compiler warnings | Eleven distinct existing C# warnings cover deprecated object searches, the obsolete spritesheet importer API, a hidden `DestroyObject` method and an unused onboarding field. | **Open; pre-existing.** No warning suppression, package update or incidental API migration was performed. Exact sources are listed below. |
| GST-009 | Informational; observed environment warnings | The pinned local MCP archive is unsigned. Unity package resolution overrides requested versions, including requested URP 17.6.0 with the Editor's built-in 17.5.0 and several minimum dependency versions. | Recorded in the validation logs. Preserve the package inputs; these messages are not evidence of a gameplay failure. |
| GST-010 | Low; reproduced native test assumptions | The discovery/retreat test reused its pre-return seen-species set after revisiting a field that legitimately records more visible native creatures. A separate earlier unchanged-code run failed identically. Another functional flow demanded the retired outer Image instead of the surviving stage Image. | **Test contracts corrected and both rechecked passing.** Discovery now checks persisted current knowledge, retains every earlier sighting and rejects foreign additions. The flow still checks that the actual stage references the encounter's world art. GST-006 remains open. |
| GST-011 | Low; observed small-screen readability risk | At 360×640, exploration location/secondary feedback captions are difficult to read in the native camera renders. Main navigation and the recenter action remain distinguishable. | **Open.** Evidence: the ten `*-360x640.png` map captures. Font/zoom/placement changes need dedicated readability verification; physical-phone readability is not certified. |
| GST-012 | Medium test reliability risk; intermittent failure reproduced | `FieldStopsStayFixedWhileTheStorySkipsOptionalTrainerBranches` passes in the complete run, fails in the six-case follow-up with the sample-victory assertion, then passes on the final repeat. Its bot greedily selects damage for at most 12 turns and assumes victory in a legacy route fixture with varying encounter/skill state. Three other earlier same-HEAD transition/onboarding failures pass in both current runs. | **Open.** The observed variability is confirmed; a deterministic failing encounter state/root cause is not isolated. The failure message now records map/node, levels, turns, HP and equipped skills for the next failure. Do not retune gameplay or weaken victory assertions merely to obtain a green result. |
| GST-013 | Low QA tooling defect; reproduced preview/runtime disagreement | Direct edit-mode `PreviewBattle` captures omit the inner painting across the ten realms. Actual PlayMode captures show it correctly, with 1,075 custom-mesh vertices, an unculled renderer, the expected texture and opaque colors; disabling the mesh also renders the stock Image correctly. | **Open preview issue; not an ordinary-combat rendering defect.** Use actual PlayMode captures for visual closure. The exact edit-preview lifecycle cause remains unresolved. |

## Test evidence

Validation uses the separate filesystem project `C:/Users/studi/aevareth-gameplay-audit-20261026`, with the `CodexValidation/AevarethExplorationValidated` save identity. No production player save or historical detached worktree is a test target. No builder was run against the main project. Unity is 6000.5.6f1.

The copy contains saved files from disk. Additional unsaved edits in the active main Editor scene are preserved and are not included in this test candidate.

| Check | Result | Evidence / limit |
| --- | --- | --- |
| Full EditMode baseline | **1,441/1,449 passed; eight failed; zero skipped** | `editmode-baseline.xml`; 186.24 seconds. The eight failures are all GST-006. |
| Regression reproduction | **Nine failures / 11 cases; two passed** | `regressions-red.xml`. This includes the revised serialized connector expectation. |
| Targeted fixes and arena cause probe | **19/19 passed; zero skipped** | `regressions-green.xml`; 26.91 seconds. Eleven story/connector cases plus eight Battle cases with the arena repair present **only in validation**. The original audited Battle input was restored afterward. |
| Full EditMode after source fixes, original Battle input | **1,450/1,458 passed; the same eight failed; zero skipped** | `editmode-final.xml`; 172.33 seconds. No new failing case. |
| Full Python tooling | **40/45 passed; five failed** | `tooling-final.log`. The first run lacked PyYAML; rerunning with an isolated tool dependency produced the five concrete failures in GST-007. |
| Complete PlayMode | **169/171 passed; two failed; zero skipped** | `playmode-final.xml`; 1,161.73 seconds. The two original failures are the corrected assumptions in GST-010. |
| Six-case native follow-up | **5/6 passed; one failed; zero skipped** | `playmode-followup.xml`; 233.04 seconds. Both corrected cases and three earlier timing-sensitive cases pass; the field-route sample-victory case fails. |
| Final runtime diagnostics | **2/2 passed; zero skipped** | `runtime-diagnostics.xml`: the field-route case passes again, and a separate validation-only diagnostic captures real ordinary/custom-mesh, ordinary/stock-Image and item-drawer rendering. It does not erase GST-012's intermittent failure. |
| Native scene/prefab audit | **Eight scenes, 139 prefabs, 27,750 components inspected** | `native-inventory.json`; no missing-script/nonzero broken-reference findings. Two unassigned legacy outer-background bindings are recorded separately. Ten maps, 1,337 nodes, 785 activities, 95 quests, 225 puzzles, 51 challenges. |
| Actual configured combat matrix | **3,672 seeded fights; zero stalls or illegal actions** | `combat-audit.json`; 1,690 bot wins, 1,982 losses, 1–14 turns. Three original starters, generated native skills, none/balanced allocation, seeds 0/47/2026, equal encounter level, all configured target entries, 120-round cap. Losses are observations, not automatically bugs; this is not a human campaign or training-policy certification. |
| Map/Battle/Home visual captures | **44 native camera renders collected** | 37 map/arena/atlas/drawer editor previews, four Home objective host shapes, and three actual runtime Battle frames. The ten field previews show no synthetic dotted connectors. Editor previews are distinguished from real PlayMode states. |
| Windows64 Mono nondevelopment build | **Succeeded; zero errors, 487 warnings** | `build-receipt.json`; seven scenes, 795.58 seconds, 879,140,320 bytes. A successful build does not cancel failed presentation checks. |
| Built-player startup | **Alive at 30.41 seconds; no matched errors/exceptions** | `player-smoke.json` and `player-startup.log`. Startup survival only; no Android/device or complete Windows player campaign is claimed. |

Raw evidence is local under `Logs/GameplayStoryAudit/2026-10-26/`. The initial temporary audit helper used an API made obsolete-as-error by this Unity version; it was corrected to the locally reflected `objectReferenceEntityIdValue` before the successful native regression run. That helper exists only in the validation copy, not in production Assets.

The complete EditMode run includes both `RealmCampaignAuthorityReachabilityTests` route variants: actual activity/travel APIs reach all ten original guardians and the strict nine-flag ending. The oracle supplies battle victories. It does not demonstrate that a human played every encounter, optional branch or advertised duration.

## Remaining failure names

The eight current native EditMode failures are:

- `BattleExperienceTests.AuthoredManagedBindingsResolveToEveryVisibleCardAndBattleHeader`.
- `ReferenceBattleHudTests.VisibleFightersClearScreenEdgesAndHealthLabelsInEveryRealm` at the seven configured display/safe-area combinations: 1080×1760, 1080×1920, 1080×2400, 1080×2800, 1320×1760, 1080×2240 with 90/130 insets, and 1080×1920 with a 3840-wide display.

The five current Python failures are:

- `test_all_original_game_objects_and_gameplay_bindings_survive`.
- `test_arena_monster_and_combat_sources_are_unchanged`.
- `test_four_cards_share_one_row_with_equal_sizes_and_clear_gaps`.
- `test_old_containers_and_settings_are_not_visible`.
- `test_scene_migration_is_idempotent`.

## Compiler warnings

All eleven were present in the fresh baseline import before these fixes:

| Warning | Sources |
| --- | --- |
| CS0618: obsolete `FindFirstObjectByType` | `Editor/AdventureSceneBuilder.cs:766`, `Editor/BattleSceneBuilder.cs:272`, `Editor/MapSceneBuilder.cs:269`, `Tests/EditMode/CelestialHomeStarterTests.cs:53`, `Tests/PlayMode/AdventureFlowTests.Codex.cs:48` and `:90`, `Tests/PlayMode/AdventureFlowTests.HomeHub.cs:23` and `:50` |
| CS0618: obsolete `TextureImporter.spritesheet` | `Editor/GildedArtBuilder.cs:69` |
| CS0108: method hides inherited `DestroyObject` | `Runtime/UI/Theme/AevarethSettingsPanel.cs:534` |
| CS0414: assigned field is unused | `Runtime/UI/OnboardingScreen.cs:15` |

Paths above are relative to `Assets/_Aevareth_Monster_Realm`. The current player build reports 487 warning occurrences: the two retained runtime C# warnings and bundled inference shader variants. Its 42 distinct messages include integer division/modulus performance warnings, signed/unsigned mismatch, loop-variable shadowing, and unsupported `TRANSPOSE_OUTPUT`/`NON_UNIFORM_CONVGROUP_PER_OC` combinations. The shader messages come from the installed inference package (`Hidden/Sentis` and `ConvGeneric`); no package shader was edited or warning suppressed. The exact messages are retained in `build-receipt.json`.

## Additional source risks and unverified areas

- **Release signing risk, source-confirmed:** `tools/build-android.ps1:64–66` can generate a replacement key when the retained key is missing. For the established application, release tooling should fail closed and verify certificate continuity. This audit did not invoke signing, read passwords, replace keys or build an APK. The separate [production audit](production-audit.md) also tracks this hazard.
- **UI audio priority, possible user impact:** `AevarethUiAudio.Play` stops its single voice before each cue. A new incidental cue can replace a result cue. This is explicit current behavior; subjective impact and a priority/concurrency change require listening/runtime evidence. It was not altered here.
- **Human pacing and story quality:** the documented realm-hour targets remain unmeasured. Prompt counts, graph reachability and automated victories cannot prove a smooth 63–84-hour human campaign. First-play sessions must assess clue clarity, chosen witnesses, revisits, repetition and emotional continuity.
- **Physical/mobile performance and touch:** not certified by desktop Editor tests or a Windows build. No Android install/upgrade, store release, device FPS/memory/thermal, subjective audio or complete human completionist playthrough is claimed.
- **Coverage boundary:** revised native movement tests independently observe travel/save timing, but sample the production path resolver for the expected trace. Existing path unit tests assert authored bends and reverse traversal separately; visual alignment with paintings is checked through captures, not inferred from the shared resolver.

The four earlier cases referred to by GST-012 are `FieldStopsStayFixedWhileTheStorySkipsOptionalTrainerBranches`, `PointerAttackAndSkillDefeatTrainerAndSaveCompletionWithoutAllowingCapture`, `StarterSaveIsPermanentAndOwnershipIsDeduplicatedAcrossRestart`, and `TutorialPersistsEachPageAndCompletedJourneysNeverReplayIt`. Their earlier raw failures remain in `Logs/ProductionUpgrade/2026-10-26/playmode.xml`. Only the first reappears during this audit's scoped recheck; the other three are not reproduced.

## Preservation and review

The baseline hashes include 4,861 Unity project inputs, all **1,278 monster files**, and **2,594 original metadata files**. The current preservation check reports no change to protected input content: original monsters/metas, Data, Resources assets, scenes, prefabs, packages and Project Settings. Existing user edits are compared against their starting bytes, not reverted to Git HEAD. One new regression script has its own new metadata/GUID.

The gameplay C#, scenes, art, Data and original metadata in the validation copy match the delivered files. Expected copy differences are its separate save identity and Unity's nondevelopment-build serialization removing `RenderingDebuggerRuntimeResources` from the URP runtime-settings list. The original main URP asset remains byte-identical to the audit baseline. The context document now includes this delivery record; temporary audit/diagnostic helper scripts exist only in validation and local evidence.

All development remains on `main`. No worktree, branch change, commit, push or release was created for this audit. The main Editor's Battle scene was unsaved at baseline and remains outside the validation/authoring targets.

Independent read-only review found no confirmed actionable C# regression in the fixes. It specifically checked legacy credited nodes, activity/choice gates, chosen witness branches, finite milestone repair, finale requirements and retained travel/save behavior. The prepared arena patch remains a review artifact, not an applied production change.
