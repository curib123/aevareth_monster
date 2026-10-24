# Post-battle progression implementation

Spec: docs/archive/development-history/specs/2026-10-23-post-battle-progression-design.md

1. Snapshot and sync the isolated validation project. Add failing tests for immutable progression receipts: no level, multi-level with excess EXP, every actual stage, manual points, learned skills, level cap and multiple eligible records.
2. Implement receipt derivation and the reusable presentation state machine. Add bounded ten-element UI effects, existing SFX, skip/Continue, reduced motion and lifecycle cleanup. Integrate committed receipts into BattleScreen, replace obsolete animation coroutine code, and author a reusable panel prefab/Battle scene through an explicit isolated builder.
3. Add native runtime/save/animation tests and captures. Verify failed writes, no duplicate awards, interrupted/reopened results, multi-record queues, cap/final forms, skill milestones and return to exploration. Run focused checks, full EditMode and standalone Windows suites, inspect portrait renders, and obtain one fresh independent final review. Correct material issues and verify them.
4. Build/package a new Windows preview, guard promotion against the current baseline, preserve all other inputs/GUIDs and update project context/delivery docs.

Ruling: the detailed user brief authorizes inline implementation without another design approval. Use the existing isolated CodexValidation/AevarethExplorationValidated project and retain evidence. No commit, merge, push or publication is requested. Executing-plans explicitly requires one fresh final review; no implementer delegation is used.
