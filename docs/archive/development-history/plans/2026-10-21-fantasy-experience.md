# Fantasy Experience Implementation Plan

> Use `superpowers:executing-plans` inline, task by task. The user requested immediate implementation and supplied the visual direction and priority; proceed within that authorization.

**Goal:** Deliver a cohesive farm-first ten-realm monster RPG with clear exploration, four visible elemental skill cards, persistent balanced move uses, grounded fighters and polished presentation.

**Architecture:** Preserve deterministic domain ownership, native uGUI and explicit isolated builders. Share a small fantasy skin across existing presenters. Add persistent per-monster/per-skill depletion through the existing atomic save boundary, with compatible migration and free farm recovery.

**Tech Stack:** Unity 6000.5.6f1, uGUI, Input System, existing original monster catalog, built-in image generation, Coplay MCP 10.3.0.

**Spec:** `docs/archive/development-history/specs/2026-10-21-fantasy-experience-design.md`.

## Constraints and review focus

- Preserve canonical monster content, all IDs/GUIDs, old save data, unknown species/skills and prior uncommitted work.
- Never use the player's save for tests; never author over an unsaved active scene.
- Native keyboard/controller/touch navigation and repeated modal opens must remain reliable.
- Depleted, unknown, unequipped and cross-element skills must not refill through slot changes or failed writes.
- All-used moves must leave a clear retreat/recovery path; no hidden Fight action or empty primary button.
- Tall, wide and tablet layouts must keep four move cards and arena ground markers visible.

## Task 1: Shared art and farm home

Files: `Editor/FantasyUiStyle.cs`, `Editor/SanctuarySceneBuilder.cs`, `Runtime/UI/SanctuaryScreen.cs`, scoped `Runtime/UI/SanctuaryPresentation.cs`, existing Home builder/layout, new versioned art under `Art/UI/Fantasy` and `Art/Worlds/V4`; farm tests.

- [x] Snapshot main workspace, sync isolated project/current packages and record reference/generated-art provenance.
- [x] Import the generated farm, nine-slice panel and ten-card atlas without touching original monster art.
- [x] Add regression coverage for farm recovery/grounding/layout behavior that materially changes.
- [x] Build the farm-first layout with visible habitats, healing spring, readable party/objective information, native navigation and restrained ambient motion.
- [x] Author Home explicitly in isolation, run focused checks, inspect portrait/wide/tablet/resident captures, then guarded-apply the validated farm deliverable.

## Task 2: World selection and exploration UX

Files: `Editor/MapSceneBuilder.cs`, `Editor/AdventureFieldBuilder.cs`, `Runtime/UI/WorldSelectionView.cs`, `WorldSelectionNodeView.cs`, `AdventureFieldView.cs`, `FieldNodeView.cs`, `MapAdventureHud.cs`, `AdventureFieldCamera.cs`; existing world/node tests.

- [x] Add meaningful coverage for current/reachable/locked stops, non-progressing preview/guide actions, readable world requirements and navigation.
- [x] Restyle ten realm cards and exploration HUD with the shared skin; show progress/species counts and clear next objectives.
- [x] Repair marker/character/road alignment and label overlap while retaining saved IDs and authored road traces.
- [x] Render and inspect all ten worlds and native navigation, then guarded-apply validated scenes/source.

## Task 3: Ten-world capture and complete campaign

Files: `Runtime/Adventure/CampaignJournal.cs`, relevant `Editor/ElementalWorldContent*`/`LanternQuestContent*` and map authoring; content tests.

- [x] Audit all fifty native capturable families, three habitats per world, guardian gates and complete story reachability.
- [x] Fill concrete missing narrative/objective/reward links and enrich chapter presentation without replacing existing flags or saves.
- [x] Validate a fresh journey through the final homecoming and legacy progression; inspect journal/NPC/encounter previews.

## Task 4: Persistent balanced skill uses and farm refill

Files: `Runtime/Adventure/BattleSkill.cs`, `BattleState.cs`, scoped `WorldProgress.SkillUses.cs`, `WorldSession.SkillUses.cs`, save DTO/version/copy plumbing, sanctuary domain/presenter, training descriptions; focused domain/save tests.

- [x] RED: full legacy uses, one confirmed use decrements exactly one, exhaustion rejected, slot changes/reload preserve depletion, failure/stale encounter cannot spend a use or turn.
- [x] Implement balanced capacities (basic 25, direct 15, buff 10, shield 10, debuff 10, finisher 5), stable per-companion/per-skill records and compatible schema migration.
- [x] Extend the atomic session action boundary and free farm recovery for HP and uses; persist before the cinematic, preserve unknown records and encounter ownership.
- [x] GREEN: run migration, save-failure, battle, training, recovery and enemy-choice tests; update native labels to remaining/max uses.

## Task 5: Inline four-skill battle layout, grounding and elemental presentation

Files: `Editor/BattleSceneBuilder.cs`, `Runtime/UI/BattleScreen.cs`, `BattleSkillPanel.cs`, `BattleSkillCardView.cs`, `BattleStageLayout.cs`, ambient/cinematic/skill graphic files, `Editor/ElementalSkillAssetBuilder.cs`; presentation/UI/audio tests.

- [x] RED: four visible equipped slots without Fight/Skills toggle, used-up explanation, both-caster grounding over circles across all species/forms, interruption and reduced-motion safety.
- [x] Build a clear 2x2 elemental art-card HUD with capture/retreat utilities and native focus/shortcuts.
- [x] Correct alpha-bound grounding/circle/shadow coordinates and all-element background motion.
- [x] Enhance pooled VFX choreography and layered elemental audio; verify bounded meshes, finite samples, headroom and tails.
- [x] Render all ten elements and representative forms/layouts, exercise full casts and recovery in isolated native flows, then guarded-apply.

## Task 6: Defects, integration and delivery

- [x] Reproduce and fix startup input sequencing and avatar mesh errors with targeted evidence; distinguish OS Burst policy from code defects.
- [x] Run appropriate focused and full EditMode/PlayMode checks after integration; use current main package graph in isolation.
- [x] Obtain independent review as required by the executing-plans workflow, address material findings and verify every protected asset/GUID.
- [x] Guarded-apply remaining tested files, import while the user's editor is idle/clean, verify compilation and update context/delivery notes with exact results and limits.

## Execution record

2026-10-21: User confirmed persistent skill uses with free farm refill. Initial three generated assets are a new farm painting, reusable blue nine-slice frame, and ten elemental card frames. Execute inline in the existing isolated Unity project; prioritize delivering the farm before the later battle changes. No repeated authorization gate is needed for the user's requested redesign.
