# Sigil Gallery Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans task by task. The user approved the generated visual; continue implementation in this session.

**Goal:** Reuse the approved ten-element arched monster panel across Home selection, starter selection and Codex, with a clear four-destination game dock.

**Architecture:** A presentation-only `MonsterCardPanel` owns the shared shell, element palette, art fitting and context widgets. Existing screen controllers retain selection, discovery and HP authority. A focused editor builder creates one reusable prefab and upgrades the three existing scenes without changing their GUIDs.

**Tech Stack:** Unity 6000.5.6f1, native uGUI, existing theme/icons, two new generated UI sprites.

**Spec:** `docs/archive/development-history/specs/2026-10-24-sigil-monster-cards-design.md`

## Global constraints

- Preserve canonical monster content, original GUIDs, ten enum/save values, saves and gameplay mechanics.
- Keep three existing starter choices; recovery stays HP-only and authoritative in WorldSession.
- No Farm controls. Author and test in isolated CodexValidation identity only.
- Retain existing uncommitted automatic-rest delivery; copy only this task's validated changes back with backups.

## Review focus

- Unknown Codex cards must not disclose names, levels or owned HP.
- Rebinding between contexts must clear prior HP, selection, sleeping motion and listeners.
- Modal opening/closing must block and restore gallery/dock input without click-through.
- Long monster names and produced evolution silhouettes must fit at all four host sizes.
- Keyboard/controller focus must reveal horizontal cards and return to reachable Home controls.

### Task 1: Shared panel and ten elemental styles

**Files:** create `Runtime/UI/MonsterCardPanel.cs`, `Editor/MonsterCardPanelBuilder.cs`, new `Prefabs/UI/MonsterCardPanel.prefab`, `Art/UI/MonsterCards/`; test `Tests/EditMode/MonsterCardPanelTests.cs`.

**Interfaces:** `ShowOwned(WorldSession, MonsterDefinition, bool)`, `ShowStarter(MonsterDefinition, bool)`, `ShowCodex(MonsterCodexEntry)`; readonly `Portrait`, `IsSleeping` and status visibility for consumers/tests. All methods render state without saving or changing progress.

- [ ] Write and run failing prefab/context tests before implementation.
- [ ] Implement shared hierarchy, ten icon/palette styles, art bounds, selected/focus feedback, context resets and reduced-motion sleeping.
- [ ] Import generated shell/aura with Unity metadata and author prefab; run focused tests, including reused context and silhouette/unknown state cases.

### Task 2: Integrate selection screens and dock

**Files:** modify `MonsterRestCard/Collection`, `ChoiceSelectionScreen/Layout`, `MonsterCodexCard/View`, `HomeHubScreen`, collection preview and authoring builders; create focused `SigilGallerySceneBuilder.cs`; test `SigilGallerySceneTests.cs` and PlayMode flows.

**Interfaces:** consumes Task 1 prefab/panel. Existing session/save APIs remain unchanged. Home carousel keeps modal controls and explicit focus navigation; starter selection retains its IDs/confirmation; Codex retains query/detail APIs.

- [ ] Write/run missing-integration tests for the three scenes and four-tab dock.
- [ ] Upgrade Home carousel and dock, starter cards, Codex cards and Home management preview through the focused builder. Keep regular builders applying the new presentation.
- [ ] Run context selection, recovery wake, keyboard navigation, modal restoration, Codex discovery/filter/detail and starter confirmation tests. Capture long names, evolution and empty states.

### Task 3: Native validation and guarded delivery

- [ ] Run full EditMode and PlayMode suites, compare failures with recorded baseline; fix introduced regressions.
- [ ] Render/inspect portrait, tall, tablet, wide Home, starter, Codex and ten-element specimen; compare with approved image.
- [ ] Obtain a fresh read-only code review, fix correctness issues, verify protected hashes and code/doc whitespace.
- [ ] Apply only validated task changes with backups, verify all protected input hashes and original scene metadata; document actual test/render evidence and limits.
