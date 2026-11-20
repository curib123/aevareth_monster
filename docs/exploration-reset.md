# Exploration content reset

On 2026-11-20 the ten platformer worlds were emptied so a new storyline, quests, NPCs, wild monsters and trainers can be built
from scratch. Each world now holds only its environment, its passages and the playable chibi. This is an exploration reset, not a
game reset: monster collection, battles, inventory, progression, Home, Sanctuary, shops and saves outside exploration are unchanged.

## What was removed

`Tools/Aevareth/Platformer/Reset Exploration Content` (`ExplorationContentReset`, explicit, idempotent, batch Editor with
`AEVARETH_TEST_SESSION`; `AEVARETH_RESET_DRY_RUN=1` only logs) deleted from the nine course prefabs, `VerdantCourse.prefab` and the
Verdant scene:

- every character, creature, trainer, chest, camp and story-stop signpost (`PlatformerStoryPresentation` actors), except passage landmarks;
- practice-reserve signs, resident patrols, treasure chests, Legendary hides and their clues;
- the `Falling Star Story` and `Local restorations` groups (story props, blight, restorations, the quest marker);
- the quest compass and the objective line under the world name;
- every story trigger and its checkpoint, except passages, passage landings and each world's entry (its first location);
- the matching Verdant scene-only checkpoint names in the World Map course registry.

Kept: terrain, platforms, shelves, parallax, landmarks, district waymarks, ambient flights, climate, course boundaries, the HUD,
passages, the player, and the triggers at passages, landings and world entries. Those are the only places a position is saved and
the only respawn points, so a fall or a reload returns the player to the world's entry or the last passage used.

No art, monster, map, story, dialogue or catalog file was changed. `RealmAdventureCatalog`, `WorldStories`, `StoryDialogueCatalog`,
the `SimpleStory` scripts, the cast and chest artwork and `FirstWorldTutorialView` remain for reuse.

## Runtime switch

`WorldSession.ExplorationContent` (true by default, so the authored systems and their unit tests still work) is set to false by
`AppRoot` for the real game. While it is false:

- no location has an event, activity, story phase, objective or lock (`HasNodeEvent`, `AdventureCatalog` is empty,
  `GetActiveStoryPhase`, `GetQuestObjective`, `GetLockedReason`);
- every world is open on the Atlas and through passages (`GetWorldLockedReason`), and using a passage records no story;
- a loaded save forgets its exploration story once (`ExplorationResetFlag`, in `TryInitializeAdventure`): completed stops, saved
  positions and facings, wildlife depletion and every story flag except the migration markers and `sanctuary-first-rest`. Each world
  then resumes at its entry. Monsters, levels, skills, items, coins, crystals, commerce claims and the current world stay. A save with a battle in progress is reset after that battle.

A new journey goes straight from starter selection into Verdant (`JourneyProfile.SkipFirstJourney`): the story introduction and
Lira's four tutorial pages no longer play. The Home tutorial still runs.

Because every world is open, systems that read `IsWorldUnlocked` (shop stock and Wayfarer draw pools) now see all ten worlds.

## World sizes

The emptied courses were then cut to `160 + 24i` units, from Verdant (160) to Astral (376), with walls and a natural cliff at each
edge. See [exploration world sizes](exploration-world-sizes.md).

## Building new content

Author new characters, encounters and quests in the saved courses and data as before, then set `ExplorationContent` back to true
(or remove the switch) once the new story replaces the old catalog. Choose new story flag ids so nothing collides with the reset.
`ExplorationContentResetTests` checks the empty courses, the open worlds, the save reset and the onboarding skip.
