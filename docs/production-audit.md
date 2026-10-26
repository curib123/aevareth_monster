# Production audit — 26 October 2026

**Status: Stage 0 is incomplete. No production qualification or release is claimed.**

This audit follows the user's replacement `AEVARETH_COMPLETE_PRODUCTION_MASTER_PROMPT (1).md` (755 lines). Its parity migration, audio, visual/skill presentation and release scope preserves gameplay rules, authored map geometry, story, economy and save compatibility. The earlier expanded rebalance/story stages are superseded. This is a current evidence record, not an implementation plan.

## Source and recovery

Local and remote `main` were verified at `9c067d29cde664061853f3a41a647fb237cebde3`. Existing changes to `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` and `ProjectSettings/ProjectSettings.asset`, untracked Build Profiles and untracked `Data/Plugins` output are unrelated work and remain protected.

The byte-verified external checkpoint is `C:/Users/studi/AevarethProductionEvidence/2026-10-26-recovery-9c067d2/`. The new disposable Unity copy is `C:/Users/studi/aevareth-production-validation-20261026/`, with `CodexValidation/AevarethExplorationValidated` save identity. No Git worktree, historical validation folder, production save or signing material was copied or used for testing. The unrelated open Unity project is not a test target.

Raw receipts are local and ignored under `Logs/ProductionUpgrade/2026-10-26/`. The resumable task ledger is local and ignored under `docs/gpt-plans/production-recovery.md`.

## Current verified checks

| Check | Fresh result | Evidence / limit |
| --- | --- | --- |
| Input inventory | 5,307 files, 940,806,057 bytes; 367 C# files, eight scenes, 139 prefabs | `input-manifest.json`; 5,302 tracked and five untracked source inputs |
| Canonical monsters | All 1,278 files included and byte-verified in checkpoint/copy | No monster modification authorized by this audit |
| GUID/LFS scan | Zero duplicate GUIDs; zero unresolved LFS pointer files in inputs | Full path/hash and serialized-reference inventories retained |
| Structure tooling | Exit 0 | `structure.json` |
| Full tooling tests | **40 passed / 45; five failed** | `tooling-tests.log`; failures retained below |
| All map graphs | Ten maps, 1,337 nodes, 3,000 directed links | `map-graph.json`; no missing/duplicate/self/asymmetric edges, structurally unreachable nodes, missing node prerequisites, out-of-bounds field coordinates or exact position collisions |
| Catalog references | All 785 activities and 95 quests resolve | `narrative-dependencies.json`; conditional story logic and normal-player completion are not certified by a static graph |
| Skill bindings | 120 presentation profiles; each has four phase cues and separate recovery with resolved assets | `skill-presentation-baseline.json`; native playback, targets/status lifecycle and listening remain required |
| Audio PCM | 717 WAV files, including 17 UI cues; no silent files or full-scale sample peaks | `audio-clips.json`; waveform inspection is not listening, true-peak, loop-seam or acoustic qualification |
| Existing music | No dedicated BGM library in the audited audio tree | Source inventory; no original music has been produced during this audit |
| Battle art bindings | Ten world references resolve to existing source images | `battle-background-baseline.json`; native coverage, aspect handling and readability remain to be inspected |
| Retained signing key | Existing key and DPAPI secret readable; actual certificate matches recorded identity | `signing-preflight.json`; SHA-256 `7fe2b9cf6560807cae2024d2118c22a345ac22ef1e2d0c62e61052ca2784aeb3`; no key generation |
| Full EditMode | **1,449/1,449 passed; zero failures, skips or inconclusive cases** | `editmode.xml`; 239.71 seconds; Unity Test Runner explicitly reports exit code 0 in the log. The attached PowerShell observer did not retain an OS exit code. Fresh native import/compile, not historical evidence. |
| Unity/toolchain | Unity 6000.5.6f1 and Android SDK/NDK/OpenJDK present; license entitlement resolved during new import | Full PlayMode baseline is running with optional native UI capture enabled; results pending |
| MCP discovery | Existing 10.3.0 server restored; 31 actual tools enumerated | Initial probe found zero connected Editor instances; native target connection remains required |
| Android device inventory | No connected devices | Physical-device baseline and final install/upgrade/performance qualification are blocked |
| GitHub access | Connected account has repository push/admin permissions; repository is private | No source push, tag or release mutation performed |

## Findings, ordered by impact

| ID | Severity / confidence | Evidence and consequence | Reproduction / closure status |
| --- | --- | --- | --- |
| PROD-001 | Major release risk; confirmed source path | `tools/build-android.ps1` creates signing directory/secret and invokes `keytool -genkeypair` when retained files are missing. For an established application this can create an incompatible signing identity. | Source tracing confirms the path; deliberately not invoked against real signing storage. Existing key currently matches the record. **OPEN**; requires fail-closed missing-file/certificate checks and isolated regression fixtures before any build runner invocation. |
| PROD-002 | Moderate tooling defect; reproduced | Five `ReferenceBattleHudTests` fail on the current checkout. The suite still requires a single horizontal skill row, retired object/source fingerprints and an earlier visible-object set. Its migration-idempotence fixture also demonstrates that the legacy YAML writer changes a copy of the current Battle scene. | `python -m unittest discover -s tools/tests -v`, 45 cases, five failures. Source game scene unchanged. **OPEN**; distinguish superseded assertions from unsafe legacy-writer behavior without weakening gameplay/reference coverage. |
| PROD-003 | Required authoring migration; confirmed source ownership, native lifecycle unverified | `GildedLayout` writes serialized placements in edit/runtime layout; `PrismIconGraphic`, `AdventureFieldView` and commerce/realm views construct parts of their hierarchy dynamically. Inspector transform edits alone are not a reliable authoring source. | `ui-source-ownership.json` indexes 63 source owners; complete native hierarchy/binding/style ownership and lifecycle parity evidence pending. **OPEN**, not a reproduced gameplay failure. |
| PROD-004 | Moderate audio limitation; confirmed implementation, acoustic impact unverified | `AevarethUiAudio.Play` stops its sole voice before every cue. An incidental click can replace a still-playing important result cue. | Source at `Runtime/UI/Theme/AevarethUiAudio.cs`; native overlap/listening reproduction pending. **OPEN** for the single-authority audio stage, with priority/concurrency and immediate-mute tests required. |

The five failing tooling cases are:

- `test_all_original_game_objects_and_gameplay_bindings_survive`
- `test_arena_monster_and_combat_sources_are_unchanged`
- `test_four_cards_share_one_row_with_equal_sizes_and_clear_gaps`
- `test_old_containers_and_settings_are_not_visible`
- `test_scene_migration_is_idempotent`

No critical gameplay defect has been confirmed by the checks completed so far. This does not establish that the game is free of critical defects. Route rendering, Prism appearance and arena framing have source observations but no current native closure evidence; they are not reported as fixed or as measured failures.

## Coverage still missing

The whole audit remains open until native scene/prefab/missing-reference/persistent-event inspection, complete EditMode and PlayMode results, actual runtime hierarchy and all relevant UI state captures, baseline player build/smoke, save/encounter classification, full cue ownership/provenance and actual audio review are recorded. Player-facing behavior, conditional quest/story reachability, performance, Android install/upgrade and acoustics must not be inferred from file counts or historical results.

The user has volunteered to review prepared audio checkpoints on headphones and a phone speaker. No listening receipt exists yet. No physical Android test device is connected, so no device model, supported tier, frame rate, thermal behavior, touch, update continuity or mobile acoustic result is certified.

Gate status: **G0 IN_PROGRESS; G1–G3 NOT_STARTED; G4 physical-device qualification BLOCKED; G5 NOT_STARTED.** No APK, checksum, new source SHA/tag or release URL exists for this production task.
