# Skill learning and evolution presentation

Companions unlock skills at their authored learnset levels. New evolution thresholds are levels 15 and 40; schema 27 preserves forms already earned under the previous thresholds. Wild captures retain their encountered form and can advance one form per later earned level within the eligible stages. See [wild evolution stages](wild-evolution-stages.md) for the form and migration rules. This page describes how those events reach the player, how loadout changes are paid for, and what survives a reload. Save version 16 converts existing EXP to the current curve while preserving each companion's level and progress toward the next level.

## Skill states

| State | Meaning |
| --- | --- |
| Locked | The companion's level is below the skill's unlock level |
| Unlocked · Unequipped | Unlocked and available to learn into a slot |
| Equipped | In one of the four slots |

A skill becomes unlocked when the companion reaches its level. Unlocking is derived from the level and also recorded in the saved learned list. Replacing a move or skipping its free choice preserves the unlock.

Each companion's bonus moves are stored with their unlock levels. The authored family limit controls the size of a new roll. Later authored additions retain the saved bonus moves, even when all family milestones are full. If the family later learns one of those same moves, the earlier unlock applies to the companion and its library shows the move once.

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

`ProgressionSequenceController` presents receipts in Battle, on the Victory card, and on the standalone overlay used by Home and the World Map (prefab `AevarethProgressionSequence`). Home and the World Map present pending receipts automatically when no journey action is in progress.

Each participating companion plays its events in a fixed order. Nothing is skipped, duplicated or overlapped:

1. **EXP share.** The Victory card switches to the fighter. Its artwork grows in and its name fades up, and its chip on the **fighter strip** is highlighted. The strip has one chip per participant, showing that companion's own `+EXP` share, level and progress. Finished fighters show their final level and waiting fighters their starting level.
2. **Level-ups.** The bar fills through every level gained, with a level-up beat each time. The stat rows follow the animated level.
3. **Evolution.** Each earned form evolves in order, including consecutive stages, inside the Victory card's artwork. The current form charges with an elemental tint and particles from `ProgressionCelebrationGraphic`. It cross-fades into the new form at the authored reveal moment, where the charge cue ends and the element's reveal cue plays. The card then shows `EVOLVED!` with the new stage, sprite, level and stats. Battle no longer opens a separate evolution modal.
4. **Skill unlocks.** Only after every evolution has finished, each unlocked skill opens the **Skill Unlock modal**, in level order. The modal uses the Victory card's paper, gold rule and typography. The unlocked skill is shown on the shared Battle World elemental panel (`AevarethElementalSkillCard`): icon, name, element, type, effect and uses. The four equipment slots are compact elemental panels in slot order.
   - With a free slot, the skill's rune travels into that slot, which pops as it is equipped.
   - With a full loadout, the slots breathe gently while the player taps one to replace it for free, or chooses **Skip** to keep the loadout.
   - **Continue** is fixed at the bottom of the card. It stays visible but disabled while the card reveals or a slot is being chosen. Once the card has settled (`SkillLearned`), Continue becomes available; the card never closes on its own. Android Back confirms only a settled card.

Battle keeps the Victory card open for the whole queue. Its **Continue** (Return to Map) is disabled until every fighter's events have finished. The battle lesson waits for the queue without a deadline.

**Skip.** In Battle it sits on the Victory card beside the title and reads `NEXT` after an evolution. On the overlay it is labelled `SKIP ANIMATION`. Skip removes motion only. With saved receipts it fast-forwards silently and still records every acknowledgement, so the result is identical to watching. Full-loadout choices and each settled unlock card still wait for the player. Reduced Motion and Reduced Flash are respected throughout.

Timing, cue, layout and fighter-switch references are Inspector fields on the controller, `BattleScreen` and `ProgressionFighterChip`. The overlay is authored by `PostBattleProgressionBuilder`. Two explicit batch Editor tools author the presentation:

- `PostBattleProgressionBuilder.AuthorPresentationRedesignBatch` restyles the existing Battle and overlay unlock modals and adds the Victory fighter strip. It refuses to run on already-authored screens.
- `MonsterViewAuthoring.SkillLearning` authors the Skills tab confirmations.

`PostBattleProgressionSceneBuilder.RenderPreviews` renders camera previews of every phase on the saved Victory card from read-only sample receipts.

## Tests

- EditMode: `CompanionTrainingPersistenceTests` covers receipts, free choices, skipping, paid learning, failed saves, reloads, retired slots and unpresentable receipts. `ProgressionSequenceViewTests` covers the authored bindings (elemental panels, fixed Continue, Victory fighter strip and in-card Skip), inline battle evolution, and that Skip never dismisses a settled unlock card. `CodexCelestialTests` also covers the authored bindings.
- PlayMode (`AdventureFlowTests.Progression`, `.JourneyProgression`, `.BattlePartyUi`, `CompanionTrainingFlowTests`) covers the in-card battle evolution, the Continue-only unlock card and choice, Skip during evolution, strict EXP → level-up → evolution → unlock ordering across consecutive evolutions and two participants, the fighter strip switching between fighters, the Victory Continue waiting for the queue, Home resume without replay, food-earned unlocks, and paid learning from the Home Codex.
