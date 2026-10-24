# Celestial Crest UI Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans for coordinated implementation and superpowers:dispatching-parallel-agents for the independent component and Codex tasks. Track completed work here.

**Goal:** Implement the approved third UI direction as reusable native Unity panels and integrated Home/Starter/Codex flows.

**Architecture:** Presentation-only components bind authoritative existing state. Explicit editor builders author reusable prefabs and upgrade existing Home/Starter scenes in isolation, retaining their GUIDs. Codex owns read-only list/detail state and modal focus; Home retains existing navigation and recovery ownership.

**Tech Stack:** Unity 6000.5.6f1, uGUI, C#, existing PNG/vector source artwork and Test Framework.

**Spec:** `docs/archive/development-history/specs/2026-10-24-celestial-crest-ui-design.md`

## Global Constraints

- Preserve every monster asset, associated data, prefab, codex content, enum numeric value, save and original GUID.
- Ten elements: Land (stored Grass), Water, Fire, Air, Electric, Ice, Light, Dark, Poison, Psychic.
- No player-save testing or authoring in the active main Editor. Use CodexValidation identity.
- Currency and bag are UI only; no new screens or commerce logic.
- Reuse canonical monster/rune art, existing fonts and native input. No package changes.

## Review Focus

- Undiscovered monsters remain concealed during filtering/detail inspection.
- Four equipped skills are exact saved slots, including cross-element skills; empty/unowned slots stay honest.
- End-of-list and skill navigation reveals focused controls while Cancel restores list offset/focus.
- Open/close/disable and settings block all underlying collection inputs synchronously.
- Long names and short/tablet/wide portrait hosts keep cards, text and touch controls readable.

## Tasks

- [x] 1. Baseline: snapshot protected input hashes; use isolated worktree and disposable identity; record existing test failures and new failing acceptance tests.
- [x] 2. Shared panels: add `MonsterCardPanel`, `SkillCardPanel`, `CelestialPanelBuilder` and independent component tests. Public APIs: `MonsterCardPanel.Show(MonsterDefinition,int,bool,bool,string condition=null)`, `SetHealth(int,int,string eta=null)`, `HideHealth()`, `SetSelected(bool)`, `FitPortrait()`; properties `Portrait`, `Button`, `Element`. `SkillCardPanel.Show(BattleSkill,Sprite,int,string,bool,bool compact=false)`; properties `Icon`, `Skill`. Builder APIs: `CreateMonster(Transform,string,MonsterDefinition[])`, `CreateSkill(Transform,string,bool compact=false)`, `BuildAssetsAndPrefabs(MonsterDefinition[])`. Save new prefabs `AevarethCelestialMonsterCard` and `AevarethCelestialSkillCard` under existing UI Components. Keep raster/vector art additive under Art/UI/Celestial.
- [x] 3. Codex: update `MonsterCodexBuilder`, `MonsterCodexView` partials and `MonsterCodexCard`; add vertical pooled list and full-view details with four equipped panels and catalog skill scroll. Keep search/discovery/forms APIs; update obsolete pagination tests to approved continuous-scroll expectations. Add read-only equipped/stat snapshot data to `MonsterCodexIndex` only if needed. Do not change monster definitions or gameplay state.
- [x] 4. Integration: bind shared panels into Home rest cards and existing starter choices, preserving real select/confirm/recovery behavior. Add compact circular-avatar header and four-tab navigation through focused `CelestialChromeBuilder` / `CelestialSceneBuilder`. Ensure the existing theme cannot repaint shared panels. Add scene/input tests.
- [x] 5. Validate: author Home/Starter and prefabs explicitly in isolation; render Home, Starter, Codex and detail at portrait/tall/tablet/wide plus ten-element component preview. Run focused and full EditMode/PlayMode suites, compare baseline failures, inspect renders and review diff. Fix introduced failures.
- [x] 6. Apply: guarded source/art/prefab/scene copy with original-input checks and backups; preserve scene metadata and main Editor setup. Update project context and delivery evidence. Report exact passed checks and remaining limitations.

## Rulings and progress

- User selection of the displayed visual is design approval and permission to implement; no second approval flow is required.
- Native Unity scope supersedes the Product Design skill's web scaffolding instructions.
- Existing dirty validation worktrees contain another design and are preserved. This work uses `C:/Users/studi/aevareth-celestial-ui` on `codex/celestial-crest-ui`.
- Snapshotted 4,514 original project inputs, including all 1,278 canonical monster files. Main checkout started clean at `6a5cafc`.
- Initial full EditMode baseline: 1,216 cases, 32 failures: 19 retained project failures, 10 new expected feature RED failures, and 3 validation-product-name fixture failures. Restored the required validation product name before final runs; this setting is never delivered.
- All 14 focused initial feature tests failed for the expected missing components/sections. Shared component GREEN: 5/5. First authored feature run: 13/15, exposing a starter asset unload issue and an EditMode EventSystem fixture assumption. Added/fixed regressions for native starter bindings, circular tablet avatar, narrow typography, explicit requirement lines and collapsed filters.
- Native visual review prompted the compact toolbar, real blue crystal, event-driven square avatar, and appropriate starter asset reload after opening its scene. All gameplay authority remains in existing presenters/session.
- Reviewer identified filtered pooled-card focus restoration. RED reproduced visible Leafkit versus Close; fixed by ignoring inactive pooled slots when retaining the originating card. Final GREEN/navigation runs follow.
- Ruling: simple shell/sigil/socket/crystal geometry extends the repository-native UI rendering vocabulary rather than creating new raster art. Existing canonical monsters, runes and element symbols remain separate retained assets.
- Final verification: 20/20 Celestial EditMode and 35/35 affected native PlayMode cases passed, with zero skipped. Full EditMode: 1,226 total / 1,207 passed / 19 established baseline failures. Initial full native: 129 total / 113 passed / 16 failed; 12 retained baseline gameplay/environment failures and four UI regressions corrected and rechecked in the final focused run. Full-native green is not claimed.
- Native RED/GREEN fixes: pooled Codex slots release stale names/callbacks/content; obsolete rest/training test lookups target shared panel text; rest cards retain level with recovery status. Final Codex save-invariance fixture snapshots after existing Home recovery initialization, rather than expecting raw pre-initialization v10 JSON. Intermediate 37-case results retain both known Defeat/Exhausted failures and the fixture failure; the final 35-case UI filter leaves those two unrelated gameplay tests enabled outside its scope.
- Seventeen responsive native renders were produced and inspected. Guarded application receipt: `Logs/Celestial/2026-10-24/verification.json`; 54 delivered files / 4,492 protected original inputs / 1,278 canonical monster files / zero duplicate GUIDs. Backups and failed evidence are retained. No player-save test, main scene save, new release build or physical-device/performance claim.
