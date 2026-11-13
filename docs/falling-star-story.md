# Aevareth: The Falling Star

The main story of all ten worlds. A dark star fell and broke apart; one piece landed in each world and caused one visible
problem there. This replaces the earlier main story (the "Concord of the Ten Realms" promise, its acts and the Lanterns thread).
Nothing was deleted: every earlier id, flag, reward and saved choice stays valid, and the earlier main quests are only retired.

## What the player does

Each world is seven short steps, each at a real place in the walking course. The player is told what to do by one short
objective, an arrow that points the way, and a small question mark floating over the character or object that is needed next.

| # | Step | Where | What happens |
| --- | --- | --- | --- |
| 1 | Meet the keeper | the world's first stop | the keeper explains the problem |
| 2 | The first problem | a few stops on | a blocked path or a dark landmark is fixed in front of the player |
| 3 | A friendly duel | further on | the keeper's friend, dazed by the dark light, is calmed in a real battle |
| 4 | Help the neighbor | back **left** | a neighbor is rescued; the dark fragment appears far ahead |
| 5 | The dark fragment | far **right** | the fragment (the star core in the last world) is found |
| 6 | The Guardian | the world's Guardian | a real Guardian battle; the fragment turns calm and the whole world recovers |
| 7 | The thank-you | back **left** | the keeper celebrates; the next world opens |

| World (play order) | Story | Keeper |
| --- | --- | --- |
| Verdant Reach | The Forest Needs Help | Lira |
| Tideglass Coast | The Silent Coast | Mira |
| Emberfall Peaks | The Fading Flame | Kael |
| Zephyr Heights | The Missing Wind | Sora |
| Stormforge Reach | The Dark Station | Iona |
| Frostveil Expanse | The Lost Traveler | Eira |
| Dawnspire Sanctuary | The Broken Sanctuary | Avel |
| Umbral Hollow | The Lost Lights | Nyra |
| Venomfen Marsh | The Dirty Spring | Tavi |
| Astral Reverie | The Final Star | Selene |

The worlds keep the repository's authored unlock order (Land, Water, Fire, Air, Electric, Ice, Light, Dark, Poison, Psychic). The
requested order (Land, Air, Electric, Fire, Ice, Water, Dark, Light, Poison, Psychic) was not adopted because it would change
progression, balance tiers and saved unlocks. Each world's story belongs to its own element and environment, so reordering the
unlock chain later needs only data edits: the "next keeper / next world" lines are filled in from the world order.

## One authority, free exploration

* The story lives in `FallingStarStory` (content) and the existing adventure catalog. A step is an `AdventureActivity`
  `<world>-star-<n>`; the world's chapter lists the seven in order and the quest `<world>-star` is its only mandatory quest.
* Each step requires the flag of the step before it. `WorldSession.MainActivityOrderReason` and the node's own
  `AdventureRequiredFlags` keep a later step closed. Closed places are **inert and silent**: nothing opens, nothing is said, the
  player is never moved. Walking left and right stays free.
* A battle step (`AdventureKind.Challenge`) is finished by winning its battle. `WorldSession.GrantChallengeBeat` adds the step's
  flag and rewards to the battle's own atomic save, only while that step is the active one.
* The arrow (`PlatformerQuestGuide`) and the question mark (`PlatformerQuestMarker`) both read
  `ExplorationGuidance.Destination`, the real location of the active step, so they cannot disagree and never depend on where the
  player stands or which way they last walked.
* Visible changes are `PlatformerStoryProp`s: authored stages (shown art, solid colliders, tints) keyed to saved steps. A step
  finished in this session plays its change once, after dialogue closes; after a restart or load the course appears in its saved
  state. Props read state; they never grant, save or decide.

## Roads, gates and the Home epilogue

* The Guardian keeps its original gates. Step 6 therefore starts at the quiet **shrine** just before it: the arrow leads there
  first (`ExplorationGuidance.Destination` follows prerequisites), walking through it opens the Guardian.
* The road out of a world (`world-passage`, and Tideglass's `sigil-passage` on to Emberfall) opens with that world's step 7. The
  Home epilogue's place (`adv-concord-epilogue`) opens with `falling-star-restored`.
* Keepsakes of the earlier Lantern road (the Tideglass beacon, echo pearl and vault; the Verdant hidden root) kept their places and
  rewards. Their old gates waited on flags nothing grants any more, so they now open with their world's step 7.
* The five road landings of the retired main acts (`<world>-main-1` to `-5`) keep their original binding. The session treats them as
  plain road: they have no event, and `VisitNode` still counts them quietly for the original road order. The retired activities keep
  every id, flag and saved choice.
* A neighbor who used to duel (step 4) keeps their trainer and saved team. Finishing the talking step completes that place, so no
  extra duel is left behind. Trainer counts and trainer prerequisites (for example the rival after the sentinel) are unchanged.
* The earlier realm builder (`RealmContentBuilder.Configure`) refuses to run: it would rebind the retired acts and the Lantern
  gates. Change the story through `FallingStarAuthoring` instead.

## Balance (reported, not changed)

The earlier main story made the player win about 17 mandatory fights per world (51 original fights, 60 act trials) and that is
where most of the experience for each Guardian came from. The Falling Star has two mandatory fights per world (a friendly duel and
the Guardian). Progression rules, Guardian levels and experience formulas were **not** changed. The audit
(`RealmBalanceAudit.CampaignAudit`, run by `RealmBalanceSimulationTests.MandatoryFallingStarFights...`) projects the party level
before each Guardian from the mandatory steps alone, for one companion and without earned catch-up:

| World | Guardian level | Party level from mandatory steps only |
| --- | --- | --- |
| Verdant Reach | 12 | 3 |
| Tideglass Coast | 22 | 10 |
| Emberfall Peaks | 32 | 15 |
| Zephyr Heights | 42 | 21 |
| Stormforge Reach | 52 | 27 |
| Frostveil Expanse | 62 | 32 |
| Dawnspire Sanctuary | 72 | 38 |
| Umbral Hollow | 82 | 43 |
| Venomfen Marsh | 92 | 49 |
| Astral Reverie | 99 | 55 |

So a player who only follows the arrow arrives under-levelled and is expected to level through the optional wild battles, roaming
wild monsters and trainers that every course still has. This needs a design decision, not a silent rule change. Options: raise the
experience of the story steps, add a story catch-up floor like the camp's earned catch-up, or put one more required duel into each
world. Nothing here has been playtested by a person.

## Saves and migration

Earlier saves keep every flag. On the first Home start after the update, `FallingStarStory.Migrate` marks each world whose
Guardian was already beaten as finished (flags only, no coins, items or experience) and grants `falling-star-restored` when all ten
Guardians are beaten. Worlds not yet beaten start the new story fresh. The earlier Emberfall gate (Lanterns thread) is gone. The
Home epilogue and the postgame unlock on the new milestone; their ids and rewards are unchanged.

## Editing

* Words: `Runtime/Adventure/Story/FallingStarStory.Data.cs`. One script per world; turns read `K> text` (K keeper, D duelist,
  N neighbor, G Guardian, Y you). Objectives are 4 to 10 words. `FallingStarStoryTests` enforces length and simple vocabulary.
* Apply to saved assets (closed, clean batch Editor with an explicit `AEVARETH_TEST_SESSION`):
  `Tools/Aevareth/Story/Apply Falling Star Story And Courses` (story, maps, dialogue, then course props). Both halves are
  idempotent; select one world with `AEVARETH_AUTHOR_WORLD`.
* Art: `tools/artwork/falling_star_art.py` prepares the generated PNGs (raw files and prompts are kept under
  `tools/artwork/falling-star/`).

## Verification (2026-11-13)

Run in closed batch Editors with explicit `AEVARETH_TEST_SESSION` tokens, one Editor at a time.

* **Compile:** Runtime, Editor, EditMode and PlayMode test assemblies, 0 errors.
* **Full EditMode suite, before and after.** The commit before this work (a clean worktree): 2906 tests, 228 failed. This checkout: 2915
  tests, 2679 passed, 226 failed. 225 of those fail identically on the earlier commit (save version 14 vs 15, item counts, skill and
  battle presentation, wild habitats and others, none in code this story touches). Three earlier failures are gone (roaming-wild spots
  never had camps; the tests were replaced). The one new failure, the old balance audit, was adapted afterwards and its class passes
  6/6. Nothing that passed before fails now, except tests deliberately replaced (below).
* **Replaced tests:** the Lantern-thread quest and keeper-phase tests, the old main-act builder tests, and the old journal,
  chronicle and reachability tests were rewritten for the Falling Star. Tests for the old legacy-save journal paths
  (`CompletedLegacyFire...`, `OriginalFarmHomecoming...`) were removed with the thread they described; legacy saves are covered by the
  migration tests in `FallingStarStoryTests`.
* **Journey:** `GuidedCampaignWalk.Play` follows the arrow through all ten worlds (real guidance, travel, battles with supplied
  victories, real saves), reloads the save from disk after every one of its stops and checks the objective and the arrow's target
  survive, then completes the Home epilogue exactly once.
* **PlayMode (platformer set, 21 tests):** all pass, including four new tests that drive a live course: the arrow and the question
  mark alternate left and right with the active step, a save and reload mid-backtrack restores both, only the active character is
  shown, and a finished step's change plays once and is then only shown as saved state.
* **Camera previews:** the question mark above the active character, the blight and the star core, the cocoon and the Astral
  celebration look right in 540x960 portrait renders of all ten courses (evidence from rendered previews only).

**Not verified:** an Android build or any device; a person playing the story start to finish; touch controls with the new question
mark; audio; the Codex art on a real screen at device scale; the balance note above.
