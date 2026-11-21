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
`AppRoot` for the real game. While it is false and `RealmAdventureCatalog.ScenariosEnabled` is false:

- no location has an event, activity, story phase, objective or lock (`HasNodeEvent`, `AdventureCatalog` is empty,
  `GetActiveStoryPhase`, `GetQuestObjective`, `GetLockedReason`);
- every world is open on the Atlas and through passages (`GetWorldLockedReason`), and using a passage records no story;
- loaded progress, positions, flags, depleted encounters, inventory and reward claims are preserved. Disabling content no longer
  triggers a destructive save reset. `ExplorationResetFlag` remains recognizable for compatibility with documents already reset
  by the earlier version; missing historical story facts are not reconstructed.

A new journey goes straight from starter selection into Verdant (`JourneyProfile.SkipFirstJourney`): the story introduction and
Lira's four tutorial pages no longer play. The Home tutorial still runs.

Because every world is open, systems that read `IsWorldUnlocked` (shop stock and Wayfarer draw pools) now see all ten worlds.

## Visible boundaries

The narrow boundary authoring described in [platformer-boundaries.md](platformer-boundaries.md) adds start-edge scenery and
aligns each ending stop with its existing forward passage. It retains this cleared environment and all entry/landing points;
it does not restore any of the removed story or encounter content.

## Building new content

Use the configuration and existing presentation bindings documented in `docs/scenario-architecture.md`. New scenario content has
its own catalog opt-in; do not re-enable the retained legacy adventure to activate it. Author and validate the new definitions and
course actors before enabling scenarios. Preview visits do not become campaign unlocks. Keep stable new IDs separate from retained
legacy content. `ExplorationContentResetTests` checks the empty courses, open worlds, save preservation and onboarding skip.
