# Aevareth: The Falling Star

The main story of all ten worlds. A dark star fell and broke apart; one piece landed in each world and caused one visible
problem there. This replaces the earlier main story (the "Concord of the Ten Realms" promise, its acts and the Lanterns thread).
Nothing was deleted: every earlier id, flag, reward and saved choice stays valid, and the earlier main quests are only retired.

## What the player does

Each world has seven Falling Star milestones at real places in its walking course. Stormforge through Umbral add one
investigation between the neighbor's clue and the dark fragment. Venomfen and Astral add two. The Journal and course
guide follow these stops in order. The floating question mark follows the next actionable character or prop.

| # | Step | Where | What happens |
| --- | --- | --- | --- |
| 1 | Meet the keeper | the world's first stop | the keeper explains the problem |
| 2 | The first problem | a few stops on | a blocked path or a dark landmark is fixed in front of the player |
| 3 | Calm a creature or duelist | the encounter site | In Verdant, defeat or capture the restless wild at Emerald Falls. Later worlds feature a friendly duel. |
| 4 | Help the neighbor | the local settlement | A neighbor points out a clue. Later keepers ask the player to investigate where the fragment's effect travels. |
| 5 | The dark fragment | the source district | Discover the fragment or, in the final world, the star core. |
| 6 | The Guardian | the world's Guardian | a real Guardian battle; the fragment turns calm and the whole world recovers |
| 7 | The thank-you | near the shrine and passage | The keeper celebrates the restored world and sends a clue to the next keeper. |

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

* The existing adventure catalog serves the world-story assets. Each chapter includes seven `<world>-star-<n>` activities.
  The additional `<world>-inquiry-<name>` quests have their own physical locations and Journal entries.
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

## Jobs and returning characters

After a keeper's first meeting, residents can offer short, optional jobs. Tap **Accept job** in the conversation to take one.
The Journal's **Side quests** tab can point to an available giver, track an accepted job, return guidance to the main story,
or abandon unfinished work. Closing the offer leaves it available. The committed job controls its damaged, working and
restored artwork. Reaccepting an abandoned job keeps any individual creatures already calmed. Finishing a job pays once.

Verdant's standard job pays 25 coins. Each subsequent world adds three coins to that base. A longer delivery or crossing
pays one and a half times its world's base, rounded up. Calming the two medicine-landing creatures pays twice the base.
Each optional completion also awards 100 experience in Verdant, increasing by 15 per world. Linked investigations carry the
story forward and pay no additional coins or experience.

At the eight linked investigation sites, the player's choice must fit the clue. Fern's two water samples, for
example, identify the old drain as the source of the black grit. Choosing the clean intake explains the risk and
keeps the investigation open. The correct intervention advances the Journal and survives a reload. Each paid
main objective has one first-clear coin award, including Emerald Falls and the regional Guardians.

| World | Local jobs | Linked main investigations |
| --- | --- | --- |
| Verdant | Resolve the washed-out boardwalk | — |
| Tideglass | Recover the diver's bell | — |
| Emberfall | Clear the shelter chimney | — |
| Zephyr | Restore the courier windsock and garden span | — |
| Stormforge | Repair the station lamp and loading arm | Follow the tram's current to the dynamo |
| Frostveil | Recover the supply sled and raise the windbreak | Set the glacier rescue line |
| Dawnspire | Open the rill, mend the gate and polish the sundial | Align the second reflector |
| Umbral | Repair the watch lamp, choir bell and refuge door | Carry a light between safe pools |
| Venomfen | Fix the clinic tap, clear the medicine landing and plant the nesting mat | Trace the plume and compare two outflows |
| Astral | Restore the quiet lamp, star dial, walkway and memory seat | Set the first bearing and test both at the Orrery |

Rowan can recognize the player's Verdant meeting at the Tideglass pier. Sora's repaired windsock changes what Nessa
says at the glacier rescue line. At the Orrery, Lira and Mira remember the boardwalk and the diver's landing when the
player helped with them. Earlier choices control these lines on a revisit or after a restart.

WorldSession owns acceptance, tracking, abandonment, completion and rewards. The marker and arrow share its legal target,
including the shrine before a Guardian and either unfinished marsh creature during the medicine landing job. During free
exploration a nearby eligible giver can carry the mark. A resolved job, an inactive copy of a character or an ordinary
conversation leaves no question mark.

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

## Initial Falling Star balance projection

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

The original projection identified a shortfall on the guided route. The present campaign addresses it through the keeper,
restoration, neighbor and fragment rewards. Finding a fragment also earns training at a free rest while its Guardian still needs
help. The current targets and historical data are recorded in [the balance audit](../BALANCE.md).

## Saves and migration

Earlier saves keep every flag. On the first Home start after the update, `FallingStarStory.Migrate` marks each world whose
Guardian was already beaten as finished (flags only, no coins, items or experience) and grants `falling-star-restored` when all ten
Guardians are beaten. Worlds not yet beaten start the new story fresh. The earlier Emberfall gate (Lanterns thread) is gone. The
Home epilogue and the postgame unlock on the new milestone; their ids and rewards are unchanged.

A save that has already found a world's fragment receives completion credit for its new preceding investigations.
That conversion grants no currency, items or experience. Optional local jobs use new scoped IDs. Archived activities,
their rewards and choices, both kinds of Legendary discovery and the original Home epilogue retain their saved identities.

## Editing

* Words: `Runtime/Adventure/Story/FallingStarStory.Data.cs`. One script per world; turns read `K> text` (K keeper, D duelist,
  N neighbor, G Guardian, Y you). Objectives are 4 to 10 words. `FallingStarStoryTests` enforces length and simple vocabulary.
* Apply to saved assets (closed, clean batch Editor with an explicit `AEVARETH_TEST_SESSION`):
  `Tools/Aevareth/Story/Apply Falling Star Story And Courses` (story, maps, dialogue, then course props). Both halves are
  idempotent; select one world with `AEVARETH_AUTHOR_WORLD`.
* Art: `tools/artwork/falling_star_art.py` prepares the generated PNGs (raw files and prompts are kept under
  `tools/artwork/falling-star/`).
* `LocalAdventure` seeds the selected local jobs and investigations. Apply one world using
  `Aevareth.Editor.LocalAdventureAuthoring.Apply` in a clean closed batch Editor with `AEVARETH_TEST_SESSION` and
  `AEVARETH_AUTHOR_WORLD`. Run it after placing the course sockets. Inspect the staged sprite, actor, dialogue and
  checkpoint bindings in the saved world. The two painted landmark sheets under `Art/Worlds/Platformer/Adventure`
  each contain the same 25 named region IDs for a damaged or restored prop.

## Adventure expansion verification (2026-11-18)

The campaign EditMode runs passed all 23 cases in `LocalAdventureTests`, `FallingStarStoryTests` and
`SideQuestRetirementTests`. They checked the saved bindings and rewards in all ten maps, the Verdant
accept/abandon/reaccept loop, both Venomfen creature outcomes across a reload, returning residents' remembered
encounters and repairs, older saves, and the guided
journey through the restored final world. These session tests supply battle outcomes directly.

The Verdant boardwalk PlayMode check used the authored course and dialogue button. The mark went from the giver to
the worksite, the worker appeared alongside the damaged bridge, and the new crossing remained solid on re-entry.

## Original Falling Star verification (2026-11-13)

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
