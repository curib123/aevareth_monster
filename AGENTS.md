# Project rules

- Preserve all monster production content. `Assets/_Aevareth_Monster_Realm/Art/Monsters` is the canonical library: every family, evolution stage, front/back sprite, comparison sheet, manifest, and `.meta` file is intentional content, including assets not yet referenced at runtime.
- Asset cleanup must exclude monster content and its associated data, prefabs, codex, and documentation. Preserve original GUIDs when restoring or moving assets.
- The latest user request expands the game to ten elemental worlds: Land (the existing Grass enum/save value), Water, Fire, Air, Electric, Ice, Light, Dark, Poison, and Psychic. This supersedes the previous two-world/retired-Fire preference. Preserve existing world IDs, enum numeric values, saves, and all monster assets while extending them.
- Read `Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md` before substantial Unity work. Use explicit builders in an isolated validation project; do not overwrite an unsaved active scene or use the player's saves for testing.
- Develop and commit only on `main`. Do not create or restore other development/backup branches or Git worktrees unless the user explicitly requests them. This overrides skill defaults for feature branches and worktrees.
- Keep Unity builders/tests isolated using disposable filesystem project copies with a validation save identity. Existing detached worktree folders are preserved historical copies, not development targets; do not delete their files as branch cleanup.

## GPT/AI planning files

- Create and maintain every future GPT/AI Markdown plan, `PLAN.md`, implementation/revision/task checklist, temporary development instruction, and execution ledger exclusively in `docs/gpt-plans/`. This overrides tool and skill defaults such as `docs/plans/`, `docs/superpowers/`, and `.superpowers/`.
- `/docs/gpt-plans/` is ignored by Git. Never force-add its contents, commit plans elsewhere, or rewrite Git history to remove old plans. Recreate the directory locally when needed; Git does not track empty directories.
- Before starting a new task, remove or replace only obsolete GPT planning Markdown inside `docs/gpt-plans/`; keep only the latest relevant, actively required plans. Preserve a plan for other work still in progress. Never delete unrelated files or protected monster documentation as plan cleanup.
- Keep durable architecture, feature/delivery records, art provenance, QA evidence summaries, and project instructions in their established tracked locations. `docs/archive/development-history/` contains preserved historical game/monster records, not active task instructions or a destination for new plans. Update `AGENTS.md` and the existing Unity context for persistent rules; do not scatter new instruction files.
- During repository maintenance, preserve uncertain files, intentional production alternatives, original asset GUIDs, Resources keys, scene indices, world IDs, enum/save values, and all monster-associated content. Do not change gameplay, presentation, packages, or saves as incidental cleanup.
