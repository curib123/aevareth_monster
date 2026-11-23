# Main story

No main story is authored. "The Falling Star" (2026-11-13) was deleted on 2026-11-23 so a new story can be written from a clean
slate. The earlier Concord road it replaced stays retired.

What remains, and where a new story plugs in:

- `CampaignJournal.Objective` and `TryGetDestination` return nothing outside scenario sessions; `StoryChronicle.Entries` is empty.
- `RealmAdventureContent.CreateDefaults` retires every non-optional quest and leaves each `RealmChapter.MainActivityIds` empty. A
  chapter with no main activities counts as complete, so world unlocking is not blocked. `RealmContentBuilder.Configure` refuses
  to rebind the retired road.
- `RealmAdventureCatalog._worldStories` is empty. `PostgameRules.FinalStoryFlags` is empty.
- Map nodes keep their ids, triggers, positions and saved completions. Only their `AdventureId` and `AdventureRequiredFlags` story
  links were cleared, and so were the `-star-N` and `-local-` conversations in `StoryDialogueCatalog.asset`.
- The Concord towers and superboss still require `AdventureFlags.EpilogueDone`, so they stay closed until a new ending grants it.

Saved story flags from earlier versions stay in player saves. No code reads them.
