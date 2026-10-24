# Automatic Monster Rest Implementation Plan

**Goal:** Implement the user's automatic sleeping, level-scaled HP regeneration, offline recovery and Home collection specification.

**Architecture:** WorldSession remains authoritative. Schema 11 adds per-monster UTC checkpoints, fractional HP and battle suspension to the existing atomic save; versions 1–10 migrate without granting unearned recovery. AppRoot advances a configured session on an unscaled cadence and on lifecycle boundaries. Home cards derive state from saved HP; presentation never heals.

**Tech stack:** Unity 6000.5.6f1, C#, native uGUI, existing EditMode/PlayMode runner.

**Constraints:** Preserve all canonical monster assets, Data and GUIDs, ten worlds, capture limits, training and combat. Author Home only in this isolated project. Never use player saves or modify the open production scene. Retain legacy serialized farm data for compatibility, with no visible farm or manual healing flow.

**Decisions:** Recovery starts at the first valid checkpoint for old saves. Future checkpoints rebase without awarding HP. Battle checkpoints persist suspension and current HP; interrupted battles rebase on restart so battle time never heals. Preserve fractional healing across writes. Evolution scales current HP by the old/new maxima; fainted monsters stay at zero until time-based recovery grants an integer HP. Ordinary HP stat allocation keeps its existing injury-preserving rule. Skill-use rules are outside this HP change.

## Tasks

- [x] 1. Write failing deterministic recovery tests: levels 1–100, fractional updates, offline reload, duplicate timestamps, legacy migration, future timestamps and atomic failure. Add recovery records and schema 11, then run focused tests.
- [x] 2. Test and implement battle suspension/resumption, saved battle HP, fainted/partially healed eligibility, cancellation and proportional evolution. Connect AppRoot lifecycle and Home/Map catalog registration.
- [x] 3. Add reusable sleeping/recovery card presentation and horizontal Home collection, live HP/ETA and normal full-HP idle. Preserve collection selection/training. Remove visible farm navigation using a focused Home upgrade builder.
- [x] 4. Run focused and full EditMode and PlayMode checks in isolation. Render/inspect portrait and wide Home cards, review diff and protected hashes, then apply the validated changed files with backups to the user's workspace. Document actual evidence and remaining limits.

## Review focus

Repeated polling/restarts must not duplicate fractional healing. Failed atomic saves must retain retryable progress. Invalid timestamps must not create HP or freeze healing indefinitely. Reserves recover during another monster's battle, while its participant cannot. Empty collections and scrolling focus must remain usable across responsive host sizes.

## Validation decisions

- Recovery scenarios advance an injected clock. Existing training and reward-presentation fixtures freeze the system clock so background healing cannot invalidate unrelated immutable-reward assertions.
- The removed Farm UI tests now exercise automatic Home rest and modal input; legacy serialized farm compatibility tests remain.
- Baseline EditMode run: 1,090 cases, 1,071 passed, 19 existing failures. Feature-run failures are compared against that independent baseline.
- Read-only review identified and closed the legacy epilogue gate, ancient positive timestamps, and upward gallery navigation.
- Final validation: 119 new checks passed; 14/14 affected PlayMode flows passed. EditMode 1,187/1,206 passed with the same 19 independent-baseline failures. Twelve remaining PlayMode failures reproduced on original source. Native Home renders cover Sleeping/Ready and four host layouts.
- Delivery uses a guarded per-file copy with original-file backups and a receipt under `Logs/MonsterRest/2026-10-24/`; canonical art/data/prefabs and player saves are excluded.
