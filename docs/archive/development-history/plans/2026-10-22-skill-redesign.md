# Monster Skill Redesign Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans for inline implementation, with a final independent review.

**Goal:** Execute the user's final skill redesign plan while retaining the ten-world campaign, saves, monster production library, and native turn-based combat.

**Architecture:** Extend BattleSkill/BattleState rules, WorldProgress instance training, the existing presentation prefab catalog, and BattleCinematicPlayer. Domain turns stay atomic; the visible impact remains the authoritative feedback event. No new package or parallel combat framework.

**Tech Stack:** Unity 6000.5.6f1, C#, URP, uGUI, Unity Test Framework.

**Spec:** User-supplied final implementation plan, preserved in `docs/superpowers/specs/2026-10-22-skill-redesign-request.txt`.

## Global Constraints

- Preserve every canonical monster asset and GUID, world ID and enum value.
- Work and run explicit builders in the existing isolated validation project; apply only reviewed files with baseline hashes and backups.
- Never open the player's saves or replace an active scene. Validation uses CodexValidation/AevarethExplorationValidated.
- Preserve old learned/equipped/cross-element moves and unknown future records. Existing ownership supports one companion per species; random assignments belong to that saved companion, never the shared definition.
- Finite uses remain the resource cost; energy remains compatibility data. Existing training allows deliberate cross-element learning, while randomized pools are native-element only.

## Review Focus

- Legacy saves must keep their old native unlocks and four slots without receiving every new variant.
- New loadouts must survive reload, failed writes and progression without rerolling existing choices.
- Requirements must apply in training, equipment, enemy selection and battle entry, including altered stats/forms.
- Interrupted/replaced casts must clear screen, transform and sound effects without cancelling committed combat transactions.
- Added assets must preserve existing prefab/catalog GUIDs and keep meshes, cache growth and screen intensity bounded.

## Tasks

### 1. Audit and isolate
- [x] Snapshot main workspace inputs and preserve the supplied request.
- [x] Synchronize the idle isolated validation project from current main inputs, retaining its validation identity.
- [x] Run baseline EditMode suite; record failures separately.

### 2. Catalog and tactical rules
Files: `Runtime/Adventure/BattleSkill.cs`, new `SkillLearning.cs`, `BattleState.cs`, EditMode skill tests.
- [x] Add failing tests for 120 distinct skills: two ranged/direct/buff/shield/debuff/ultimate roles per element.
- [x] Preserve all sixty IDs and legacy indices; add meaningful piercing, drain, alternate stance, cleansing ward, alternate debuff, shield-breaking ultimate behaviors.
- [x] Reuse level milestones 1/10/20/40/80, explicit stat/form checks, cooldowns, status caps and finite uses.
- [x] Verify tactical outcomes and eligibility boundaries.

### 3. Persistent randomized training
Files: WorldProgress training/copy, WorldSession persistence/training/battle/reward integration, CompanionTrainingView.
- [x] Add failing tests for variation across new sessions, deterministic replay, role diversity, progression, migration, future records, invalid requirements and failed writes.
- [x] Version additive seed/assignment data; maintain legacy derived first-six native skills.
- [x] Generate four initial learned/equipped choices from valid native pools and add bounded progression choices without rerolls; persist through existing atomic transactions.
- [x] Apply requirements consistently and show tier/requirements in training UI; preserve explicit cross-element learning.

### 4. Prefabs and cinematics
Files: BattleSkillPresentation, BattleCinematicPlayer, BattleSkillGraphic, ElementalSkillAssetBuilder, new screen graphic, asset/PlayMode tests.
- [x] Add failing tests for configurable ordered phases and screen cleanup.
- [x] Add per-prefab preparation/release/contact/recovery settings and bounded arena screen anticipation; remap existing geometry/choreography to each skill's timeline.
- [x] Give tactical variants distinct geometry/art/audio dynamics. Preserve original ten elemental finishers and existing animations.
- [x] Bound reused instances, clean stale iterators and disabled/destroyed targets, honor sound/reduced motion controls.
- [x] Build 120 prefabs and catalog explicitly in isolation, retaining old GUIDs.

### 5. Delivery verification
- [x] Run full EditMode and PlayMode/standalone suites and validate actual prefab geometry/references.
- [x] Render representative charge/release/impact/recovery previews and inspect them.
- [x] Obtain an independent review, resolve material findings and rerun affected checks.
- [x] Apply only validated runtime/editor/tests/skill assets with baseline checks and backups; prove all canonical monster files, definitions, packages and scene GUIDs are unchanged.
- [x] Update project context and delivery documentation with exact results and limits.

## Work ledger

Ruling: The supplied final implementation plan authorizes implementation; do not add another design approval loop. Execute inline and keep the user's existing uncommitted work intact.
Ruling: The game has five SkillKind enum values and a ranged ultimate role. Preserve enum values; expose six roles using an additive SkillRole property.

Task 1: complete. Baseline snapshot has 2,214 files. Preserved 23 stale validation-only files outside Assets after the first compile detected an obsolete partial WorldMapScreen. Clean baseline: 609/609 EditMode, zero failures/skips.

Task 2: catalog and core tactical implementation complete in candidate. Requirements RED: 3 intended failures (60 rather than 120 skills, identical new loadouts, absent anticipation). Tactical RED: piercing 22 rather than 27 damage and unchanged sunder defence. Domain GREEN: all six targeted tests passed.

Task 3: candidate implements additive save schema 10, stable seed hashing, per-capture seeds, four role-diverse initial moves and bounded milestone additions. Legacy v1–9 keep original derived native skills and explicit cross-element learning. A regression test proved base-stat edits could add another starting move; fixed by retaining materialized initial choices. Failed-write retry test passed before the correction.

Task 4: explicit asset build v1 succeeded with 120 prefabs, 120 runes and 80 phase/block cues. Full integration validation is running. Recovery tails and lightweight training rune lookup are being completed against additional sequence tests.

Task 4 continuation: asset build v2 succeeded with all 120 prefabs, 120 runes, 100 charge/release/impact/block/recovery cues and the sprite-only Resources library. Preparation/release/contact/recovery are independently configurable; live custom-contact and target-disable tests were added.

Final review: one independent read-only reviewer checked the full source diff and actual asset references. No Critical findings. Two Important findings reproduced: manual capacity blocked future unlocks, and tactical card hints advertised incorrect shield/status behavior. All five card regressions failed before correction. The capacity regression failed after manually filling the old limit and raising the level to 40.

Final: fixed progression capacity and card descriptions — `ExplicitTrainingCannotBlockLaterAutomaticDebuffsAndUltimates` and `SkillCardVariantTests` RED→GREEN; full EditMode suite 815/815, zero failures/skips. The review's minor recovery-CSV omission was corrected as part of completing the preview export; its final count will be checked with the rendered artifact.

Ruling: Retain the existing explicit learning rules; constrain automatic assignments to eight (four starting plus four existing milestones) and equipment to four. A newly introduced twelve-move manual cap would permanently block late skills for early learners and had no replacement flow in the existing game. Cost if wrong: players can deliberately learn broadly, as they could before, but cannot bypass level/stat/form checks or equip more than four skills.

Validation status: full Windows gameplay suite is building/running. A guarded dry-run application audit found 477 candidate files, zero excluded/unexpected changes, zero duplicate GUIDs, and unchanged 1,278 canonical files, 125 other Data files, 24 scene files and 3 package files. Nothing has been applied to main yet.

Ruling: Preserve the original sixty `BattleSkills.All` indices. Add new variants after those entries to retain old scene artwork-array meanings.
Ruling: Do not rewrite Home or World Map scenes to append rune references. A small Resources rune catalog will load sprites without battle prefabs/audio; this protects the user's active scene and avoids pulling the complete effect catalog into training.
Ruling: Combat remains an atomic domain transaction; prefab release/contact markers govern visible VFX, sound, movement and HP feedback. Interrupting presentation restores visuals without refunding a committed turn.

Final balance: standalone testing exposed a weak opening drain attack (140% power/cooldown 1). Seed 12 lost to the retained Renewal opponent; the new 32-seed authored-stats regression failed before correction. Drain now uses 180% versus the retained direct attack's 200%, cooldown 0 and 20% actual-damage healing. A focused explicit builder refreshed only the ten affected prefab rule fields, retaining presentation tuning. Full EditMode: 816/816 passed, no failures/skips, Unity exit 0.

Final Windows: original fixtures assumed no save existed before world selection and that slot 0 was always reusable. Updated them to verify the persisted initial assignments remain unchanged during browsing, use native spring recovery for repeat battles, preserve actual cooldowns after interruption and choose a usable move when shield absorption makes all damage previews zero. Intermediate standalone results were 83/88, then 88/89 twice; all failures are retained. Final `final-windows-v4`: 89/89 passed, no failures/skips, Unity exit 0.

Final visual evidence: explicit preview builder exit 0, 150 actual prefab frames, 20 contact sheets, 120 distinct skills and all 100 phase audio cues. Inspected all ten impact sheets and Land/Dark four-phase sheets. HUD/controls stay clear and recovery clears effects. Source PCM is non-silent and unclipped; maximum peak 0.620. Static captures do not prove live camera behavior or subjective audio quality.

Delivery: guarded application copied 482 validated files with original-file backups. Main hashes match the candidate. All 1,458 protected monster/data/scene/package/ProjectSettings files remain unchanged; main Assets has zero duplicate GUIDs. Three build-generated render-setting changes were excluded. The open main Editor's assembly reload was not observed; no active scene was saved or driven into Play Mode. See `docs/monster-skills.md` and `Logs/SkillRedesign/2026-10-22/` for exact receipts and limits. Physical-device, subjective audio and frame-time/cold-load benchmarks remain unverified.
