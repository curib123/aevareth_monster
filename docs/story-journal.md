> **Retired (2026-11-23).** No main story is authored now and the Story tab is empty; see [main-story.md](main-story.md).
>
> **Updated (2026-11-13).** The Story tab now reads the Falling Star's saved steps (`StoryChronicle`): a page when a world's first step,
> dark-fragment step, Guardian step and final step are finished, plus the Home epilogue. The Lanterns pages described below are gone.
> The rules (a record, never a to-do list; plain language; read only) are unchanged. See [main-story.md](main-story.md).

# Story Journal

The Journal's **Story** tab is a record of the tale so far, written in plain storybook language. It tells only what
the player has already done. It is not a task list.

## Rules

1. **A record, never a to-do list.** A page exists only after its milestone is saved. Nothing about the next step,
   an unreached world or an unmet character appears, and the header shows a recap (`StoryChronicle.Recap`: how many
   pages are written and the latest page title) instead of the current objective. Objectives stay where they already
   live: Home and the Atlas.
2. **Part of the story.** Pages come only from story milestones: the lantern thread with Lira and Mira, each Crown
   Guardian, each realm's keeper, promise, sentinel and sigil shrine, the Concord homecoming and the Home epilogue.
   Mechanical activities (battles, chests, camps) never get a page.
3. **Plain language.** No ids, flags, step counts or game jargon. Titles are 5 to 52 characters, page text is 40 to
   260 characters and ends with a full stop. `StoryChronicleTests` enforces this and rejects technical words.
4. **Read only.** Reading the chronicle never writes to a save. There are no new save fields; save formats,
   identifiers and gameplay rules are unchanged.

## Where the pages come from

`StoryChronicle.Entries(WorldProgress)` (`Runtime/Adventure/Story/StoryChronicle.cs`) reads the same saved
milestones as `CampaignJournal.Objective`:

- story flags: the `lanterns-*` thread, `sanctuary-epilogue`, `concord-homecoming`, `<world>-welcomed`,
  `<world>-oath` and `AdventureFlags.EpilogueDone`
- completed nodes: `<world>/guardian`, `keeper`, `lorekeeper`, `sentinel` and `shrine`

World names, keeper names and promise names are reused from `CampaignJournal`, so the chronicle and the guidance
cannot disagree. Pages are listed in the order things happened and earlier pages never change or move.

To add story, add the milestone check to `StoryChronicle.Entries` and extend `StoryChronicleTests`: order, no
spoilers about unreached content, and plain language all have tests that cover new pages automatically when they are
part of the full-journey fixtures.

## What the tabs show

| Tab | Content |
| --- | --- |
| Story | "The Story So Far" pages, then "Tales you have followed": only tales with at least one finished step, labelled *A finished tale* or *A tale in progress*, each with **Read this tale** |
| Side quests | Only tales that have been started, plus the existing **Visit** shortcuts |
| Postgame | Unchanged |

**Read this tale** opens the existing read-only evidence view: the finished steps and the words the player chose
(`ShowEvidence`). It no longer shows the current objective. Wording that remains for legacy saves (a finished step
with no recorded choice) is also plain.

The summary that tops each realm's main tale used to be a technical sentence ("...reversible mechanisms and a
witnessed resolution"). It now reads "Every realm keeps a promise that was nearly forgotten. Here is what you have
uncovered so far." The text lives in `RealmAdventureContent` and in the ten saved
`Data/Adventure/WorldStories/*.asset` files; only the string changed, so ids, GUIDs and references are untouched.
Edit both places together.

## Verification

Run in clean batch Editors (Unity 6000.5.6f1, explicit `AEVARETH_TEST_SESSION` tokens, no interactive Editor).

* **EditMode**: `StoryChronicleTests` (9: no pages before the first, order, no spoilers, guardian pages, a finished
  journey, plain language, header recap, read only) and the updated `RealmJournalEvidenceTests` pass. The full suite
  (2506 tests) gave 2310 passed, 189 failed, 6 inconclusive and 1 skipped, the same failed and inconclusive counts
  measured on `main` earlier in this work. The 18 failures in the story, content and asset-reference classes
  (`RealmAdventureContentTests`, `AdventureAssetTests`, `ProjectAssetReferenceTests`) were compared by name with a
  run on `main` and are identical. `ExplorationGuidanceTests.OnlyUnfinishedNonCanonNpcsAndChestsRequireAnExplicitContextAction`,
  `UiRefinementLayoutTests.ShopCategoryAndQuantityControlsChangeStateWithoutPurchasing` (3 cases) and
  `TapDialogueAuthoringTests.MigrationRetainsEveryAuthoredPromptPhaseAndResponseVerbatim` fail identically on `main`.
  The other failure names (battle, skill and monster data) were not diffed against `main`.
* **PlayMode**: the three existing Journal flows pass with the new Story tab:
  `RealmJournalEvidenceNativeCancelReturnsToTheSameQuestThenClosesOnce`,
  `RealmJournalAndRestAreNativeReachableAndRestoreHomeFocus` and
  `RealmHomeEpilogueChoiceUnlocksSavedPostgameAndLaunchesTowerThroughJournal`.
* **Camera previews** (opt-in `JournalStoryTabCameraPreviewsAreRecordedWhenRequested`, set
  `AEVARETH_JOURNAL_CAPTURE_DIR`): 1080x1920 renders of a new tale, an early tale, a finished journey (52 pages), a
  tale's details and the empty Side quests tab. These are camera evidence, not device evidence.
* **Not verified**: a physical Android device, other aspect ratios (only 1080x1920 was previewed), the feel of
  touch scrolling through a long chronicle, and screen readers.
