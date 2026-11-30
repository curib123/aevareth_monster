# Battle, capture and item lessons

Three guided lessons extend the Home tutorial into battle. They reuse its pieces: Lira's existing story dialogue,
the blinking Wayfarer arrow on the *real* control, the player's own tap, and progress saved in the journey profile.
A lesson never chooses a move, uses an item, takes a turn or awards anything.

```
Dialogue -> tap to continue -> arrow on the real control -> player's own tap -> real battle result -> next beat
```

## First battle (`TutorialLesson.Battle`)

The lesson starts in the first eligible wild or trainer battle. Boss battles and capture challenges have their own rules.

| Saved step | Teaches | Arrow | Completes when |
| --- | --- | --- | --- |
| 0 Introduction | The two fighters and their HP panels | none | dialogue acknowledged |
| 1 Skills | Equipped cards, element, type, uses, empty slots (new skill every 5 levels), dimmed cards | the usable damaging skill with the strongest real preview | the player attacks with a damaging skill |
| 2 Attack result | Real damage and matchup of that attack (advantage, neutral, resisted, or shield) | none | dialogue acknowledged |
| 3 Stats | HP, Offense, Defense and Critical Chance with the companion's real values | none | dialogue acknowledged |
| 4 Winning | Keep attacking; healing items help | the recommended attack each turn | a real victory |
| finish | Real experience and coins from the saved result | none | rewards dialogue acknowledged |

* With no attack ready, the guide says so and lets the player use an item or retreat; it never invents a move.
* A defeat or retreat ends the guide: the next battle retires an unfinished battle or capture lesson as skipped, because each guide is shown once (a defeat adds a short encouraging line).
* A victory before the last step still finishes the lesson; an early knockout explains its attack on the result screen.

## First capture (`TutorialLesson.Capture`)

Offered in the next eligible wild battle once the battle lesson is finished or skipped.

1. Use a Prism to capture a living wild monster. A trainer's monster stays with its trainer.
2. Arrow on the item bag (`BattleItemsButton`).
3. Prism elements: the matching Prism if owned, otherwise any owned Prism. The row is scrolled into view before the arrow appears.
4. The real capture chance from the normal formula, then the arrow on **Use this Prism**.
5. After the full capture sequence, the guide celebrates on the capture card and explains equipping the new companion
   from the Codex at Home. The card's automatic return pauses while the guide speaks.

With no Prism, the guide explains where to get one and the lesson stays owed.

### The first capture's odds

While the saved journey still owes the capture lesson and has finished the battle lesson, `AppRoot.World` sets
`WorldSession.TutorialCaptureOffered`. `WorldSession.IsTutorialCaptureTarget` marks the lesson's target when **all** of these hold:

* the claim `tutorial:first-capture:v1` is not yet in the world save;
* the battle is the active, unfinished wild encounter (`NodeTrigger.Wild`) and has no capture challenge requirement.
* the opponent is available for capture and the player owns no companion of that species.

When such a battle is created and the player holds any Prism, the opponent opens at the highest HP where every Prism's real
chance exceeds `WorldSession.TutorialCaptureChance` (50%), or a matching Prism's if no HP gets a non-matching one there. That
HP is saved in the battle checkpoint. The throw then uses the normal formula and roll: it can fail, costs one Prism and one turn,
and the lesson continues. Any successful capture writes the claim in the same atomic save as the capture.

### Divine capture odds

Every active Divine family uses the same health-based curve, including eligible hidden and Endless Adventure encounters. Matching elemental Prisms give the following per-throw probabilities; a nonmatching Prism gives 60% of those odds. Values between the listed HP points interpolate linearly, with a 25% maximum at 1% HP or less. A defeated opponent is not capturable.

| Remaining HP | Matching | Nonmatching |
| ---: | ---: | ---: |
| 100% | 1% | 0.6% |
| 75% | 3% | 1.8% |
| 50% | 5% | 3% |
| 25% | 10% | 6% |
| 10% | 18% | 10.8% |
| 1% or less (alive) | 25% | 15% |

This replaces the Wild resistance formula for Divine species only; ordinary Wild odds and tutorial behavior are unchanged. The bag displays the authoritative probability, rounded to at most one decimal for Divine opponents. The same odds drive the actual roll, including when a new Divine battle is resumed. Combat rule snapshots created before the update retain their accepted odds until that battle ends; subsequent encounters use the new curve. Failed throws consume one Prism and one turn; success is not guaranteed. Existing hidden requirements and authored revisit/cooldown policies are preserved (the campaign population author sets a 120-second cooldown for its Divine sites). No real-money purchase, new item, world save schema change, or guaranteed capture is introduced. The combat-rule snapshot advances to version 3, preserving versions 1 and 2. The non-inventory legacy capture path also uses the nonmatching Divine curve to prevent an easier bypass.

### Owned monsters

A monster already in the collection (the starter or any captured species) has a strict 0% Prism chance in every battle, saved or
resumed: `WorldSession.PrismCaptureChance` returns 0 and `BattleItemUseError` returns "Already owned.", so no Prism is spent.
The battle bag shows the 0% chance with that reason in place of the Use button.

## Item lessons

One lesson per distinct item behaviour, shown once at the first relevant moment of a player turn, at most one per turn:

| Bit | Behaviour | First relevant moment |
| ---: | --- | --- |
| 0 | Heal (all draught tiers) | active companion below 50% HP |
| 1 | Revive | a party member has fainted |
| 2 | Restore skill uses | an equipped skill has no uses left |
| 3 | Empower | a trainer battle, no buff active |
| 4 | Weaken | a trainer battle, the opponent has no debuff |
| 5 | Cleanse | Poison, Weaken or Sunder on the companion |
| 6 | Shield | below 60% HP with no shield |

The owned item must also be usable right now. The lesson is saved when shown, points at the bag and the item row, explains the
limits, and leaves the choice to the player: nothing is consumed unless the player taps **Use**. Prisms are taught by the capture
lesson. Bits are stable save data: never renumber a shipped bit.

## Persistence

Journey profile schema **5** (`journey-profile.json`) adds `battleTutorialStatus/Step`, `captureTutorialStatus/Step`,
`itemTutorialsOffered` and `itemTutorialsSeen`. Every finished step autosaves, so an interrupted lesson resumes at its next step.

* New journeys owe all three; profiles constructed already complete (fixtures, cheat builds) owe none.
* Version 1-4 profiles owe them only while they still owe the Home tutorial (they have not adventured yet).
* Corrupt lesson fields are rejected with the existing load error; the original file is preserved.
* Older builds reject version 5 files with the existing "newer version" handling.

## Skip

The dialogue's **Skip lesson** opens a confirmation (warm parchment, never black). Yes saves `Skipped` for that lesson and keeps
the rest of the battle quiet; No returns to the same lines. Android Back asks the same question.

The confirmation is a nested canvas with Override Sorting on (order 31200, above the guide arrow and every Battle sprite; the
story dialogue at 31500 is hidden while it is asked). The saved Battle and Home scenes had Override Sorting off, so the
monsters' sprites drew over it; `TutorialSkipDialogSortingTests` now guards both scenes.

## Authoring

`Tools/Aevareth/Tutorial/Author Battle Lessons` (batch: `Aevareth.Editor.BattleTutorialAuthoring.AuthorAllBatch`, closed Editor,
fresh `AEVARETH_TEST_SESSION`) is explicit, additive and idempotent. It creates `Data/Tutorial/BattleTutorialScript.asset` (all
wording, edited in the Inspector and never overwritten) and adds to `Battle.unity`: the shared `StoryDialogue` prefab, the
`TutorialWayfarerArrow` prefab, a skip confirmation, and the `Battle Tutorial` owner (`BattleTutorialController` and
`TutorialDialogueAdapter`), bound to `BattleScreen._tutorial`. Every added object is on the UI layer the battle camera renders.

Runtime owners: `BattleTutorialController` (the state machine), `BattleTutorialScript` (wording), and read-only accessors in
`BattleScreen.Tutorial.cs`, `BattleSkillPanel.MoveButton`, and `BattleItemView` (`SelectedItem`, `UseButton`, `RowFor`, `Reveal`).

## Verification

See the Phase 3-5 entries in the overhaul checkpoint for the exact runs. EditMode: `BattleLessonPersistenceTests`,
`TutorialCaptureChanceTests`, `BattleTutorialAuthoringTests`, plus the overlay-layer and render checks in
`BattleCapturePrismVisibilityTests`. PlayMode (`AdventureFlowTests.BattleLessons`): the first battle through a real victory,
the first capture above 50% through the real bag, row and Use button, and the healing lesson without consuming the item.
Not verified: a physical Android device, notched screens, touch latency and screen readers.
