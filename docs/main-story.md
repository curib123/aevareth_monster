# Main story

No main story is authored. "The Falling Star" (2026-11-13) was deleted on 2026-11-23 so a new story can be written from a clean
slate. The earlier Concord road it replaced stays retired.

The [world progression foundation](world-progression.md) defines the 24 chapters, Eclipse Eternum as the campaign ending, and Origin Realm as the post-campaign world.

What remains, and where a new story plugs in:

- `CampaignJournal.Objective` and `TryGetDestination` return nothing outside scenario sessions; `StoryChronicle.Entries` is empty.
- `RealmAdventureContent.CreateDefaults` retires every non-optional quest and leaves each `RealmChapter.MainActivityIds` empty.
  The Atlas unlocks worlds through each map's authored completion milestone. `RealmContentBuilder.Configure` refuses
  to rebind the retired road.
- `RealmAdventureCatalog._worldStories` is empty. `PostgameRules.FinalStoryFlags` is empty.
- Map nodes keep their ids, triggers, positions and saved completions. Only their `AdventureId` and `AdventureRequiredFlags` story
  links were cleared, and so were the `-star-N` and `-local-` conversations in `StoryDialogueCatalog.asset`.
- The Concord towers and superboss still require `AdventureFlags.EpilogueDone`, so they stay closed until a new ending grants it.

Saved story flags from earlier versions stay in player saves. No code reads them.
