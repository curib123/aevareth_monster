# Automatic monster rest

Home's Monster Collection now shows every owned companion in a horizontal gallery. Injured companions display **Sleeping**, current/max HP and an ETA, with breathing, a resting lean, floating Zzz and an HP shimmer. Full-HP companions display **Ready** and their normal idle motion. Fainted companions sleep too; their card explains the fainted condition. Selecting and training companions remains available through the existing collection. Motion preferences and modal input arbitration apply to the gallery.

## Recovery and saves

`WorldSession` owns recovery and HP; cards never heal monsters. The rate is:

```text
HP per minute = Max HP × (0.10 + min(Level × 0.0015, 0.10))
```

`AppRoot` settles UTC elapsed time once per unscaled second and on application pause, focus and quit callbacks. Recovery also settles when Home/World Map registers its catalog, before battle entry and before training changes the recovery rate. This permits recovery while the application is suspended or closed, without depending on animation frames. The lifecycle hooks follow Unity's [pause](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/monobehaviour/onapplicationpause) and [quit](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/application/quitting) guidance.

Schema **11** retains all existing progress and adds `monsterRecovery` records with species ID, UTC ticks, fractional HP and battle suspension. Integer HP remains in `monsterHealth`. Deep copies and the existing atomic save publish HP and timestamps together only after successful writes. Recovery checkpoints rotate one `.recovery-backup` file rather than creating an unbounded backup every second; ordinary transaction backups retain their existing behavior.

Versions 1–10 remain readable. A wounded legacy monster has no invented offline interval: its first recovery checkpoint starts now. Missing HP records retain the existing full-HP default. Negative, zero, pre-1970 or future checkpoints rebase without awarding elapsed healing. Valid UTC elapsed time is trusted device time; there is no server clock. Repeated timestamps award nothing. Fractions survive saves, polling and restarts; healing stops at maximum HP. Unknown records remain intact. Malformed duplicate or invalid fractional recovery records protect the original document and block writes through the existing load-error path.

## Combat and progression

Partially healed companions can battle at any integer HP above zero. Old paddock assignments no longer block entry. The active battle participant's recovery pauses; reserve companions continue recovering. Battle HP and suspension are checkpointed before presentation can be interrupted. A saved interrupted battle resumes recovery from the next valid load checkpoint, without awarding the elapsed battle interval. Result-save failures retain the existing retryable reward transaction.

After battle, recovery resumes from a fresh checkpoint. Actual evolution preserves the current HP ratio against the old/new maximum, including fractional progress; fainted HP remains zero. Ordinary HP stat allocation retains the existing injury-preserving increase and first settles elapsed recovery at the old rate. Capture restrictions, the three-per-element limit, ownership, skill assignments/uses, rewards and leveling rules remain unchanged.

This is an **HP-only** update: automatic rest does not refill finite skill uses. Exhausted moves remain visible and other learned moves can be equipped through training. No manual HP recovery control or Farm surface is exposed on Home. Legacy serialized farm records and compatibility APIs remain preserved. The retained homecoming story flag settles automatically on a Home visit so the removed manual Farm milestone cannot block the ten-realm journal.

## Authoring

Use `Aevareth.Editor.MonsterRestSceneBuilder.BuildAndRender` in an isolated project whose company name is `CodexValidation`, with `AEVARETH_PREVIEW_DIR` outside Assets. It upgrades only the existing Home scene and preserves its `.meta`/GUID. It never runs on import. The regular Home builder also applies this final upgrade, and the legacy Codex preview entry point no longer depends on a Farm component.

The portrait layout remains consistent on portrait, tall, tablet and wide hosts. Cards support horizontal dragging/wheel input and keyboard/controller focus reveal. Up reaches the upper Home controls; Down returns to Continue Adventure. Settings, Codex and collection modals block and restore gallery input synchronously.

## Validation record

Evidence is recorded under `Logs/MonsterRest/2026-10-24/` after guarded application. Tests and builders use the isolated `CodexValidation/AevarethExplorationValidated` identity and temporary fixture files. The actual player's saves are never opened for tests.

The baseline suite requires a small test-only correction: `InlineBattleLayoutTests` used an inaccessible private enum directly; the reflection invocation now parses that enum through its declaring type. Existing baseline failures are recorded separately from feature regressions.

All **119 new feature checks** passed: 116 EditMode recovery/Home cases and three PlayMode card/lifecycle/input cases. The final affected-flow run passed **14/14 PlayMode cases**, covering automatic recovery, persisted HP, modal/navigation input, training, evolution labels, immutable rewards, and the Home-to-battle story journey. That journey provisions finite move uses in its fixture only after asserting automatic HP recovery; production automatic rest remains HP-only.

The full final EditMode run passed **1,187/1,206**, with the same **19 failures** reproduced on the independent original-source baseline (1,071/1,090 passed). The initial full PlayMode run exercised 129 cases; feature-related failures were corrected and rerun. All **12 remaining gameplay failures** reproduced in an original-source baseline comparison. Existing failures concern battle HUD/input/layout, a batch-mode camera coroutine, and a skill-rune name expectation. The complete full PlayMode suite was not rerun after those focused corrections.

Native Unity renders of Sleeping and Ready states and portrait/tall/tablet/wide layouts were inspected. Exact suite counts and protected-input hashes are recorded in `verification.json` in that evidence directory. Physical mobile lifecycle behavior, device performance and an updated APK/release build are outside this validation. The live main-Editor MCP endpoint was unavailable; no main Editor scene save, builder or Play Mode command was issued.
