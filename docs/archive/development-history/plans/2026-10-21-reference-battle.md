# Reference battle presentation implementation plan

> Continue the accepted ten-realms combat design inline with the executing-plans workflow. This is a focused completion of the existing battle presentation, not a new combat system.

**Goal:** Make the existing 60 skills read like the supplied battle clips: anticipation, a distinct release, physical contact, a brief impact hold, and recovery.

**Architecture:** Extend the existing `BattleCinematicPlayer`, `BattleSkillGraphic`, and `BattleScreen`. Combat state, saves, skill IDs, prefab GUIDs, and progression remain authoritative in their existing owners. Work in the existing isolated validation project, then apply only verified source changes.

**Tech stack:** Unity 6000.5.6f1, native uGUI, existing skill prefabs, original artwork and audio, Coplay Unity MCP 10.3.0.

**Spec:** `docs/archive/development-history/specs/2026-10-20-ten-realms-combat-design.md`.

## Constraints and review focus

- Preserve all monster content and existing serialized references; no save-schema or balance changes.
- Keep charge/release/contact normalized markers at .27/.53 so existing prefabs and preview consumers remain compatible.
- Impact holds affect presentation time only; never change `Time.timeScale` or resolve additional combat turns.
- Reduced motion disables lunge, recoil, impact hold, and camera movement while retaining readable effects.
- Reverse casting, short distances, interruption, stale iterators, and repeated casts must restore original poses.
- Keep the HUD legible; local effects must not become full-screen flashes.

## Tasks

- [x] Inspect all five videos (four unique clips), current production code, existing design and native prefab captures. Confirm the live MCP project and validation save identity.
- [x] Add focused tests: direct attacks close most of the distance for either caster; critical contact briefly holds presentation without changing global time; reduced motion and interrupted/repeated casts remain safe. Watch the new tests fail against the current implementation.
- [x] Extend cinematic choreography with distance-based contact, a bounded impact hold, floating feedback, and an explicit impact state consumed by HP presentation. Preserve existing APIs and serialized fields.
- [x] Add target-centered, bounded ultimate geometry for all ten elements plus readable beam/projectile and slash releases. Test representative elemental strikes reach above the defender and every ultimate remains finite and bounded for reverse/short-range casting.
- [x] Render the updated production prefabs and exercise representative live casts in isolation. Review against the reference rhythm and inspect portrait/wide layouts.
- [x] Run relevant focused tests and full EditMode/PlayMode suites; use Unity MCP to inspect the isolated editor and final compilation/console state. Record baseline failures explicitly.
- [x] Obtain one independent code review, address material findings, verify preserved assets and dependencies, apply guarded source files, and update delivery/context notes.

## Execution notes

The user's instruction to continue building using the existing videos authorizes this local continuation. Use the existing isolated project at `C:/Users/studi/AppData/Local/Temp/am-sync-cad287bc`, with `CodexValidation/AevarethExplorationValidated` save identity. The active player editor is read-only. Evidence and the pre-change asset baseline are under `Logs/ReferenceBattle/2026-10-21/`. Do not commit unrelated uncommitted game work.

Focused red runs reproduced insufficient direct contact, missing impact hold, and undersized elemental finishers. The first green runs passed five cinematic PlayMode tests and 65 presentation EditMode tests. Subsequent coverage also exercises all ten finishers at reverse/point-blank/edge coordinates, blocked/reduced-motion variants, and complete reduced-motion ranged/direct/ultimate casts.

The first full MCP EditMode run exposed two unfinished scene-authoring expectations from the existing experience-polish plan: rune card bindings and readable enemy intent. Rebuilt only Battle in isolation using the existing `BattleSceneBuilder` and all fifty existing monster definitions. The scene GUID is preserved. One independent read-only review found no critical or important issues; its minor reduced-motion coverage suggestion was addressed.

The full MCP PlayMode run was interrupted by a forced Unity assembly recompile after twenty tests, with a test-runner error and a runtime button-cache exception during reload. This incomplete run is retained as evidence and is not counted as passing. Full suites are being checked in fresh isolated batch processes.

Final native captures include 90 actual prefab phase frames, twenty element contact sheets, and eighty elemental battle UI/layout samples. Full casts are exercised by PlayMode coroutines; no live gameplay video or subjective audio audition is claimed. All ten elemental finishers and representative portrait, tablet, wide, search, and empty-state captures were visually inspected.

The complete first batch PlayMode run passed 68/81 tests. It exposed four unfinished experience-polish scene integrations (field guide plus Home/World Map training templates) and nine startup input failures. Rebuilt Battle, Home, and World Map in isolation using the existing explicit progression builder, without recreating any monster or map data. Integration EditMode passed 581/581 with no skips; the integrated full PlayMode run remains the final gate.

Concurrent main-project additions of Unity AI Assistant and Inference changed only package manifests/locks. Preserve these newer package files; battle suites use the package snapshot from the start of this continuation. Their hashes and before/after dependency names are recorded in `concurrent-workspace-edits.json`. Main-editor pre-existing Burst JIT (DLL load error 4551) and exploration-avatar geometry errors are recorded separately and are not evidence of a clean player build.

Integrated final verification passed 581/581 EditMode and 72/81 PlayMode, with all 63 non-startup cases passing and no skips. The original 2,148-file snapshot reproduced the identical nine startup failures. A readiness-wait hypothesis was independently reviewed and tested but did not resolve them; all startup probe/readiness edits were reverted. The validated ten-file candidate was restored byte-for-byte and applied with preflight guards/backups, preserving concurrent package edits and all three scene GUIDs. See the current delivery notes for unresolved baseline limits; do not claim the entire PlayMode suite is green.
