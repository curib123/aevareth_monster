# Exploration world audit

This report records the November 13 build. The current widths, local jobs and
wildlife lifecycle are documented in [Platformer worlds](platformer-worlds.md).

An audit of all ten platformer courses (2026-11-13), made after the Falling Star landed. It read every saved course against its map,
adventure catalog and dialogue; replayed the whole guided story against the real saved courses; walked the scenery across each course;
and played the first world through the real app. Every defect it found is fixed or reported below, each with the check that proves it.

Nothing was rebuilt. Terrain, checkpoints, artwork, monster forms, story text, save formats, identifiers and the editor-first hybrid
setup are unchanged; the saved Verdant scene gained only the corrections listed here, made by an explicit tool.

## What was wrong, and what changed

| # | Symptom | Cause | Fix | Proof |
| --- | --- | --- | --- | --- |
| 1 | Verdant's Foxfire cache showed two chests side by side; one never opened | The original chest prop (its own artwork and animator) stayed when every treasure place later got a chest character. The story point opens the second chest, so the first was a closed chest nobody could open. | `ExplorationAuditAuthoring` removes the original's artwork, animator and orphan chest component in the saved scene (a prefab-instance override; the prefab and its tests are untouched). | `ExplorationWorldAuditTests`, `VerdantFoxfireCacheDrawsOneChestOpensItOnceAndStaysOpenAfterReload` |
| 2 | A calmed wild creature stayed standing on screen (Verdant, Emerald Falls) | Step three's character "stays" after the step, and that character is a wild creature there. | A creature never stays after a story step (`PlatformerStoryPresentation`, `WorldMapScreen.IsPlatformerCreatureLocation`); the saved data no longer asks it to. | `ExplorationPresentationRuleTests`, `VerdantRestlessCreatureLeavesTheCourse...` |
| 3 | Each world's road-out passage vanished after one use, but still opened and stayed the arrow's target | A passage was drawn only while unfinished, though walking into it always opens the way on. The arrow and the question mark were left with nothing to point at. | A passage is a standing place like a chest or a camp: drawn whenever it is usable (`WorldMapScreen.TryGetPlatformerActorState`). | `ExplorationPresentationRuleTests`, `ExplorationStateAuditTests` (all ten worlds) |
| 4 | A player already past the dark vines (Verdant) or the ice wall (Frostveil) could not get back to the first step | The barrier is a real collider while step two is open. A save made before the story changed can stand beyond it, with the keeper behind a wall. | A solid story stage lets a player on its far side walk back through and closes behind them once they are clear on the near side (`PlatformerStoryProp`). The barrier still blocks everyone coming from the near side. | `PlatformerStoryGateTests`, `VerdantStoryStartsAtItsFirstCharacter...` (the real course) |
| 5 | A dialogue with nobody speaking opened when a world was entered, at every plain waypoint, and again after a conversation ended; it also hid the question mark | `DispatchNode` showed "<place> explored. Your progress is saved." for any plain arrival, and `CompleteStoryDialogue` showed "<place> completed..." after a conversation. | Both saves are quiet now. Real errors still show a notice. | `VerdantStoryStartsAtItsFirstCharacter...` (no dialogue is open on entry, and the question mark is over the keeper) |
| 6 | A Guardian's authored words (step six: "The dark light hurts... please help me!") were never shown | Only trainers with a portrait had an introduction; a boss went straight to the battle prompt. | While that story step is active, the Guardian's words play first with its own picture, in the same conversation as the battle prompt (one tap flow, no new screen). A repeat fight for its reward goes straight to the prompt. | `GuardianSpeaksItsAuthoredWordsBeforeTheBattlePromptInOneConversation` |

## What was checked and found sound

`ExplorationWorldAudit` (read-only, one JSON fact file per world) and its test cover, for every world: story points (bound, trigger,
checkpoint, respawn, player, listed in the view), characters and creatures (a picture and a trigger for every location, no duplicate
triggers, matching world and location), chests (one prop per treasure location, animator, controller, no stacked pictures), story props
(step ids belong to the world, one more stage than steps, no empty references), the quest marker and guide (exactly one marker, bound),
the view's bindings, camera bounds, world transitions (unlock order, every portal's target world and arrival) and every live
conversation (no missing speaker, no empty or unfilled line, every step has a usable response).

`ExplorationStateAudit` replays the whole guided campaign in memory, with supplied battle victories and a real save reloaded after every
stop (99 committed states, 89 reloads), binds the real saved course to the real session at each and checks:

* nothing is drawn that cannot be opened, and nothing can be opened that is not drawn (with the player standing in the trigger, since
  only the nearest copy of a same-named character is drawn);
* a finished character or a defeated creature is gone unless the story keeps a friendly one;
* the question mark and the arrow lead to the active step, over a drawn carrier, with a walkable route from the entry;
* story props show the saved stage, and a reload looks exactly the same.

At the start and end of every world it also exercises every optional place on a copy of the save: 80 chests (one payout, no second,
stay drawn), 180 wild creatures (gone after the win, no second fight, back after leaving), 270 trainers and 64 conversations; and it
replays four saves from before the story change (zero, one, five and nine worlds beaten, the current world part walked).

`ExplorationParallaxAudit` walks the camera east, west and back on the real parallax component, from the saved arrival view, at five
portrait shapes (9:16 to 9:22.5) and the arrival, lowest and highest camera heights: every repeating depth covers the view without a gap
and some picture reaches the top and bottom edges. All ten courses pass.

Camera previews at 540x960 and 540x1350 (Verdant, Tideglass and Frostveil at every story step) show creatures and characters standing on
the road, the vines, the ice cocoon, the question mark and the labels where the story puts them. They are camera evidence only.

## Rules kept on purpose

* A defeated or captured wild creature is gone until the player leaves its place and comes back (or enters the world afresh), then its
  habitat offers a new one. Habitats of two species draw the first species; the encounter's own introduction shows the one that appears.
* Only the nearest copy of a same-named character is drawn. Optional trainers and camps reuse a world's character names, so a hidden copy
  becomes the drawn one as the player reaches its trigger.
* The low "Raised Route Crossings" in the nine later worlds are jumpable obstacles (0.55 to 0.70 high), not blockers; Verdant is a flat road.
* A trainer's companion monster shares the trainer's trigger and trade; both pictures belong to one place.
* A closed place stays inert and silent; walking left and right is free.

## Running it

Everything runs in a closed, clean batch Editor with an explicit `AEVARETH_TEST_SESSION`.

* Tests: `ExplorationWorldAuditTests`, `ExplorationStateAuditTests`, `ExplorationParallaxTests`, `ExplorationPresentationRuleTests`
  (EditMode); `PlatformerStoryGateTests` and `AdventureFlowTests.ExplorationAudit` (PlayMode).
* Facts without tests: `Tools/Aevareth/Platformer/Audit Exploration Worlds (Read Only)` and `... Audit Exploration States (Read Only)`
  write JSON and findings under `AEVARETH_AUDIT_DIR` (outside Assets); `AEVARETH_AUDIT_WORLD` selects one world.
* The unfiltered world audit also writes `exploration-inventory.md`. After changing map locations, copy its output to
  `docs/exploration-inventory.md`. EditMode compares that file against the current canonical map assets and checks every
  primary and alternative location against the physical story points in the registered saved course scene.
* The saved Verdant scene corrections: `Tools/Aevareth/Platformer/Apply Exploration Audit Fixes` (idempotent).

## Verification evidence and limits

All runs used Unity 6000.5.6f1 in closed batch Editors with explicit `AEVARETH_TEST_SESSION` tokens, one Editor at a time.

* **Full EditMode suite, branch against `main` (a723d6d2), compared by test name.** Branch: 2941 tests, 2709 passed, 222 failed, 9
  inconclusive, 1 skipped. Baseline: 2916 tests, 2684 passed, 222 failed, 9 inconclusive, 1 skipped. The failing sets are identical
  (231 not passing on each side), nothing passes on `main` and fails on the branch, and the 25 added tests all pass. The failures are the
  documented pre-existing ones (battle and skill presentation, element effectiveness, save-version 15 expectations, habitat asset cases).
* **Full PlayMode suite (graphics enabled), branch against `main`, compared by test name.** Branch: 475 tests, 330 passed, 127 failed, 18
  skipped. Baseline: 470 tests, 319 passed, 133 failed, 18 skipped. Nothing that passes on `main` fails on the branch; six tests that
  failed on `main` now pass (course pause, journal and Atlas navigation flows that the stray notice used to block); the 5 added tests pass.
  The remaining failures are the known battle-scene ones (`BattleMoveButton0 must be ready`) and distance-in-time movement assertions in
  batch mode, identical on `main`.
* **Real-app flows over the saved Verdant course** (World Map scene, physics triggers, shared dialogue UI): first steps and the question
  mark, the vines barrier with its far-side pass-through, the creature leaving once its encounter is won, the Guardian's words, and one
  Foxfire chest that opens once and stays open after a reload (4 of 4 pass).
* **Audits:** the world audit, the state audit (99 states, 89 reloads, 80 chests, 180 creatures, 270 trainers, 64 conversations, 4
  earlier saves) and the whole-course parallax audit report no findings after the fixes; before them they reported the defects above.
* **Camera previews** (540x960 and 540x1350): the Verdant cache now shows one chest; creatures stand on the road; the vines, ice cocoon
  and question mark sit where the story puts them.

Not verified: an Android build or any physical device; a person playing the story start to finish; touch controls with the question
mark; audio; real battles in PlayMode (they cannot run in this batch environment on `main` either, so fights are won through the
session, exactly as the battle scene commits them); the one remaining visual limit that cannot be seen in a render: Verdant's far
painting stops 0.5 units short of the top edge of a 9:22.5 screen, covered there by the foreground canopy.
