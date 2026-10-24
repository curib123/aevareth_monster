# Sanctuary and Codex Implementation Plan

> For agentic workers: use superpowers:executing-plans inline, task by task.

Goal: deliver a polished portrait sanctuary and real read-only monster encyclopedia.
Architecture: existing WorldSession remains authoritative; a pure Codex index
derives display information, pooled native views present it, focused builders
author Home. Seven scene indices and existing legacy Codex content stay intact.
Tech: Unity 6000.5.6f1, uGUI, Input System; no new dependencies.
Spec: docs/archive/development-history/specs/2026-10-23-sanctuary-codex-design.md

Global constraints: preserve all canonical monster content, original GUIDs, world
IDs/enum values, schema 10, recovery/party/skill/progression rules and player saves.
Use isolated CodexValidation/AevarethExplorationValidated; main Bootstrap stays open.
User explicitly delegates creative decisions and execution. No design reapproval,
commit/push/merge requested. One fresh final reviewer is required by executing-plans;
no implementer delegation. Retain a ledger and red/green evidence.

Review focus: undiscovered-name leaks; filtered pagination/focus; disappearing
species or produced forms; hidden modal input reaching the farm; all original
farm actions/recovery errors and portrait safe bounds remaining usable.

- [x] Task 1: Snapshot/sync candidate, preserve inputs. Add failing Codex index
  tests for all catalog entries, starter/captured/seen/unknown, unknown search
  privacy, combined element/status search, produced forms, habitats and no saves.
  Implement Runtime/Adventure/MonsterCodexIndex.cs from existing definitions and
  progress only. Run focused EditMode: expected red missing API then green.
- [x] Task 2: Add native failing Home/Codex integration tests. Implement reusable
  Runtime/UI/MonsterCodexView.cs and focused detail/paging helpers, shared styling
  and transition components; integrate HomeScreen modal arbitration/navigation.
  Build the full-screen Codex in Editor/MonsterCodexBuilder.cs. Preserve legacy
  Codex scene, collection/training and unknown species art. Expected focused
  native tests fail before integration then pass with saved JSON unchanged.
- [x] Task 3: Redesign SanctuarySceneBuilder and SanctuaryScreen presentation,
  portrait framing and recovery feedback, add bounded recenter/guidance; use new
  sibling Art/Worlds/V5 sanctuary painting and preserve V4. Author only Home in
  isolation and capture/inspect Home, residents, Codex grid/detail/forms/skills,
  empty state and tall/tablet/wide layouts. Existing farm tests remain applicable.
- [x] Task 4: Full EditMode and Windows suites, one fresh whole-feature review,
  correct material findings and verify. Build/package seven-scene Windows preview,
  audit protected files/GUIDs, apply exact tested candidate files with backups,
  update project context/delivery docs and final preservation/byte-match receipt.
