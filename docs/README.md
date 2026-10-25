# Documentation index

Read [project rules](../AGENTS.md), [Unity project context](../Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md), and the [project structure guide](project-structure.md) before changing Unity content. Paths shown in code blocks or backticks are relative to the repository root unless stated otherwise. Validation counts in delivery records describe their recorded snapshot.

## Project and tooling

| Document | Purpose |
| --- | --- |
| [Project structure](project-structure.md) | Folder ownership, assembly dependencies, placement and preservation rules |
| [Obsolete-file cleanup](project-cleanup.md) | Audited deletion list, unapplied status, guarded local cleanup command |
| [Tooling](../tools/README.md) | Structure audit, tool tests, UI pipeline, Android packaging |
| [Unity MCP](unity-mcp.md) | Existing pinned MCP setup and connection evidence |
| [Windows previews](windows-preview.md) | Isolated build procedure, previews, and validation limits |
| [Android release](android-release.md) | Release configuration, reproduction, signing and validation evidence |

## Gameplay and presentation records

| Document | Area |
| --- | --- |
| [Realm adventure](realm-adventure.md) | Expanded story, investigations, puzzles and earned postgame |
| [Balance and Prisms](realm-balance-and-prisms.md) | Configurable formulas, free progression and save compatibility |
| [Realm verification](realm-adventure-verification.md) | Final native, simulation, build and preservation evidence |
| [Ten realms](ten-realms-delivery.md) | Worlds, campaign, compatibility, and preservation |
| [World atlas](world-atlas.md) | Portrait world selection and unlock reveal |
| [Guided exploration](guided-exploration.md) | Field camera, travel, input, and guidance |
| [Monster skills](monster-skills.md) | Skill definitions, assignment, persistence, and combat |
| [Skill VFX](skill-vfx.md) | Native effects, audio, performance evidence, and constraints |
| [Post-battle progression](post-battle-progression.md) | Committed EXP, levels, skills, and evolutions |
| [Sanctuary and Codex](sanctuary-codex.md) | Home, collection, discovery, and modal navigation |
| [RPG Home hub](rpg-home-hub.md) | Terrace Home, active companion, shared navigation, Sanctuary tab and validation |
| [Farm recovery](farm-recovery.md) | HP and skill-use recovery feedback |

## UI system

UI records are grouped under `docs/ui`. Their original filenames are retained. Editable sources, manifests, and static receipts remain under [`tools/ui-art`](../tools/ui-art/README.md).

- [Design system](ui/UI_ASSET_DESIGN_SYSTEM.md)
- [Asset inventory](ui/UI_ASSET_INVENTORY.md)
- [Generated asset manifest](ui/UI_ASSET_MANIFEST.md)
- [Implementation record](ui/UI_IMPLEMENTATION_RECORD.md)
- [Implementation status](ui/UI_IMPLEMENTATION_STATUS.md)
- [Migration report](ui/UI_MIGRATION_REPORT.md)
- [QA report and remaining native acceptance](ui/UI_QA_TEST_REPORT.md)

## Supporting records

`art/` holds art provenance and production notes. [Development history](archive/development-history/README.md) preserves historical game/monster designs and execution records; it is not an active instruction source. `skills_reference/` contains existing workflow reference material. Local screenshots, test XML, receipts and backups live in ignored `Logs/`; release artifacts live in ignored `Builds/`.

Future GPT/AI Markdown plans, temporary instructions, and execution ledgers belong exclusively in ignored `docs/gpt-plans/`. Replace obsolete plans there before new work, retaining only relevant active work. Durable documentation remains tracked. See [persistent planning rules](../AGENTS.md#gptai-planning-files).
