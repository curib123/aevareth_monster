# Skill learning and evolution presentation

Companions unlock skills at their authored learnset levels and evolve at their existing stage levels. This page describes how those events reach the player, how loadout changes are paid for, and what survives a reload. Save version 16 converts existing EXP to the current curve while preserving each companion's level and progress toward the next level.

## Skill states

| State | Meaning |
| --- | --- |
| Locked | The companion's level is below the skill's unlock level |
| Unlocked · Unequipped | Unlocked and available to learn into a slot |
| Equipped | In one of the four slots |

A skill becomes unlocked when the companion reaches its level. Unlocking is derived from the level and also recorded in the saved learned list, so a skill is never relocked or lost, including when it is replaced or skipped.

## The first unlock opportunity is free

When a battle victory or an EXP consumable takes a companion across an unlock level, `WorldProgress.AddMonsterExperience` records the unlock in the same save as the EXP.

- A free slot receives the skill immediately. A saved slot whose move was retired by an update also counts as free.
- With four equipped skills, nothing is overwritten. The player is offered one free choice: replace a chosen slot, or Skip and keep the loadout.

`WorldSession.TryResolveSkillUnlock` is the only free loadout change. It accepts the offer once, checks the slot still holds the skill the player saw, and saves atomically.

## Later changes use a Skill Memory Tome

After the first offer, any change uses `WorldSession.TryLearnSkill`: learning a skipped skill, relearning an unequipped one, or replacing an equipped one. It needs one Skill Memory Tome (`learn-skill-item`, 150 Coins; see [the Wayfarer economy](wayfarer-economy.md)).

The Home and Codex Skills tab and the training preview show the Tome count, the selected skill and the skill it replaces. They ask for confirmation, with Cancel focused. Browsing, selecting a slot and cancelling never write the save. The Tome is spent in the same atomic save as the change. A failed save, a stale slot or a missing Tome consumes nothing, and a repeated confirmation is a no-op. Existing loadouts stay equipped without charge.

## Durable receipts

Every level-up that brings an evolution or unlock saves a `PendingMonsterProgression` receipt: EXP range, unacknowledged evolution stages, unlocks with their slot, whether a choice was revealed, and `growthPresented`. Presenting a receipt never awards anything.

Each part is acknowledged exactly once:

- `TryCompleteEvolution` after the evolution cinematic.
- `TryRevealSkillUnlock` after the unlock animation (vacant-slot unlocks are then finished).
- `TryResolveSkillUnlock` for a full-loadout choice.

After a reload, the receipt resumes at what is still unacknowledged. A completed evolution or reveal never replays. Once any part was acknowledged, the EXP bar and level fanfare are skipped too. While a companion has a receipt, paid skill changes and releasing it wait.

Receipt parts that a later catalog can no longer present are dropped, so they cannot block a companion. Examples are a skill retired or moved outside the receipt's level range.

## Presentation

`ProgressionSequenceController` plays the battle result card (Battle) and the standalone overlay (Home and World Map, prefab `AevarethProgressionSequence`). Home and the World Map present pending receipts automatically when no journey action is in progress. Battle blocks Return to Map until the receipts it shows are acknowledged.

- **Evolution:** the current form charges with an elemental tint and particles from `ProgressionCelebrationGraphic`. It cross-fades into the new form at the authored reveal moment, where the charge cue ends and the element's reveal cue plays. The evolved form and its stage are then shown.
- **Skill unlock:** the skill card, element and role are revealed with sparkles and a cue. With a free slot, the skill's rune travels into that slot with a landing cue. With a full loadout, the four equipped skills and Skip are offered.
- **Skip:** offered once the sequence begins, including during the evolution. With saved receipts it fast-forwards silently and still records every acknowledgement, so the result is identical to watching. Full-loadout choices still wait for the player. Reduced Motion and Reduced Flash are respected throughout.

Timing, cue and layout references are Inspector fields on the controller. The overlay is authored by `PostBattleProgressionBuilder` and the Skills tab confirmations by `MonsterViewAuthoring.SkillLearning`, both as explicit batch Editor tools.

## Tests

- EditMode: `CompanionTrainingPersistenceTests` covers receipts, free choices, skipping, paid learning, failed saves, reloads, retired slots and unpresentable receipts. `ProgressionSequenceViewTests` and `CodexCelestialTests` cover the authored bindings.
- PlayMode (`AdventureFlowTests.Progression`, `.JourneyProgression`, `CompanionTrainingFlowTests`) covers the battle evolution and choice, Skip during evolution, Home resume without replay, rest-earned unlocks, and paid learning from the Home Codex.
