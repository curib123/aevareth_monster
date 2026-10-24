# Ten Realms Combat Implementation Plan

**Goal:** Deliver ten elemental exploration worlds with shared cinematic skill prefabs, tactical combat, trainable companions, and the requested level/evolution/stat progression.

**Architecture:** Extend WorldSession/WorldProgress with version 8 training records. Deterministic domain skills/stats remain independent from prefab presentation. Explicit editor builders produce fifty definitions, ten worlds, skills/prefabs/sounds, and responsive training UI in isolation.

**Tech stack:** Unity 6000.5.6f1, URP 17.6, uGUI, Input System, original generated bitmap environments and locally authored sound effects.

**Spec:** `docs/archive/development-history/specs/2026-10-20-ten-realms-combat-design.md`.

## Execution and ownership

Use the dispatching-parallel-agents workflow only after the interfaces below are fixed. Independent workspaces are file ownership scopes in the shared checkout; only the parent launches Unity in the existing isolated validation project. No agent commits, deletes assets, runs Unity, or edits another scope. The parent integrates and verifies every result.

- Parent: Adventure runtime data/rules/persistence, BattleScreen integration, XP/evolution celebration, new art generation, tests, isolated authoring and delivery.
- Presentation track: new skill presentation components/editor builder and BattleSceneBuilder; do not edit domain or BattleScreen.
- World track: AdventureSceneBuilder, new elemental-world content authoring, WorldSelectionBuilder/View and exploration editor wiring. Do not edit domain, BattleScreen, HomeSceneBuilder, or sound/skill builders.
- Training track: CompanionCollectionView, new companion training view/editor builder, HomeSceneBuilder collection authoring only. Do not edit domain, map or battle builders.

## Shared contracts

- `MapElement`: Grass=0, Water=1, Fire=2, Air=3, Electric=4, Ice=5, Light=6, Dark=7, Poison=8, Psychic=9. `Elements.All`, `Elements.DisplayName(MapElement)`, `Elements.EffectivenessPercent(attacker,defender)`.
- `MonsterGrowth.MaxLevel=100`, `EvolutionStageForLevel(int level,int stageCount=5)`, `PointBudget(int level,int stageCount=5)`.
- `MonsterDefinition`: existing fields preserved; adds `int Defence`, `int CritPercent`, `PassiveKind Passive`. Existing `Attack` is offence. Existing evolution sprite getters remain.
- `MonsterStat { Offence, Defence, Hp, Critical }`; serializable `StatAllocation` has integer `Offence`, `Defence`, `Hp`, `Critical` and `Total`.
- `MonsterStats`: `MaxHp`, `Offence`, `Defence` (int), `CriticalChance` (float 0–1); `WorldProgress.GetMonsterStats(MonsterDefinition)`, `GetAllocation(string)`, `GetFreeStatPoints(MonsterDefinition)`.
- `SkillKind { Ranged, Direct, Buff, Shield, Debuff }`, `StatusKind { None, Empower, Guard, Focus, Weaken, Poison }`; `BattleSkill` preserves Id/DisplayName/Element/EnergyCost/PowerPercent and adds Kind/Status/DurationTurns/CooldownTurns/UnlockLevel/Description. `BattleSkills.All`, `Find(string)`, and `ForElement(element)` (four initial moves).
- `WorldProgress.GetKnownSkillIds(MonsterDefinition)` returns read-only IDs; `GetEquippedSkills(MonsterDefinition)` returns four `BattleSkill` entries. Native known skills are derived from level; saved cross skills extend them.
- `WorldSession.TryAllocateStat(string monsterId,MonsterStat stat,string starterId,MonsterDefinition[] catalog)`, `TryLearnSkill(string monsterId,string skillId,string starterId,MonsterDefinition[] catalog)`, `TryEquipSkill(string monsterId,string skillId,int slot,string starterId,MonsterDefinition[] catalog)` return bool with LastError.
- Presentation component API: `BattleCinematicPlayer.PlaySkill(BattleSkill skill, Image caster, Image target, BattleStageLayout layout, bool enemyCaster, int damage, bool critical)` returns IEnumerator; `ResetPresentation()`, `IsPlaying`, `ReducedMotion`, `Muted`. Skill prefabs/catalog are serialized into this component. Parent integrates BattleScreen calls.
- Editor presentation entry point `ElementalSkillAssetBuilder.Build()` authors catalog/prefabs/audio and is called by parent before battle authoring. BattleSceneBuilder wires the component and creates an arena group without moving the HUD.
- Training UI entry point `CompanionTrainingBuilder.Build(RectTransform canvas)` returns `CompanionTrainingView`; `view.Open(WorldSession,string starterId,MonsterDefinition[],string monsterId,Action changed,Action closed)`, `view.Close()`, `view.IsOpen`. BuildCollection must wire this overlay to the collection view for use on Home and World Map.
- World art paths: `Art/Worlds/V3/<world-id>-exploration.png`, `Art/Battle/V3/<world-id>-battle.png`; first two retain V2/current art. New world IDs in spec; all eight new art pairs will be produced by parent.

## Checklist

- [x] Inspect five reference videos and the current architecture; preserve baseline and define contracts.
- [x] Write and run failing domain tests for the requested progression/combat gaps.
- [x] Implement ten elements, stats/evolution accounting, learned/equipped skills and schema-8 migration.
- [x] Implement tactical battle rules, shared statuses/shields/passives and enemy intent.
- [x] Produce reusable prefabs, original sounds, camera choreography, and skill presentation.
- [x] Implement manual stat allocation and cross-element learning/equipment UI.
- [x] Produce eight distinct exploration/arena art pairs and author all ten worlds/fifty species.
- [x] Integrate XP fill, level-up and evolution presentation, controls, and interruption cleanup.
- [x] Run focused tests, then full suites; inspect native cast/layout/world samples, validate audio signals and cleanup, fix regressions.
- [x] Verify original monster preservation, references and applied hashes; update context and deliver.

## Delivery evidence

Final Unity runs passed 555 EditMode and 77 PlayMode tests, with zero failures/skips. Guarded application matched 450 authored/import files and 717 source/art files to the tested project, and all 1,188 restored monster backup files. No orphan metadata, duplicate GUIDs, or unresolved serialized GUID references were found. Full evidence is under `Logs/ElementalOverhaul/2026-10-20/`; the user-facing report is `docs/ten-realms-delivery.md`.

Reviewed and fixed trained-HP display discrepancies, flat collection navigation, blank legacy preview paths, actual painted-road grounding, and new elements falling back to leaf ambience. Static preview samples cover all sixty actual skill prefabs; automated checks cover audio signal/headroom and cleanup. Subjective device audio tuning and a target player build were not claimed.

## Review focus

Save failure must not consume points/skills or heal injuries. Old enum/world/species IDs must retain meaning. Skills must use their own element and never run from unlearned slots. Status and shield state must expire and clear on battle end. Effects, audio and camera transforms must reset on interruption. Previously restored monster content must remain byte-for-byte preserved.

## Rulings

The user's explicit request authorizes this reversible local expansion, the ten-world change, original art/sound work, and necessary gameplay additions. Existing uncommitted sanctuary work is the baseline and will be preserved. No repeated permission question is needed.
