> **Historical (2026-11-13).** These counts describe the earlier main story (425 main activities). It is retired but kept in the catalog.
> The Falling Star that replaced it was deleted on 2026-11-23; no main story is authored now ([main-story.md](main-story.md)).

# Existing storyline verification

Verified on 2026-10-29 in Unity 6000.5.6f1, using the disposable `C:/AevarethCleanupValidation-20261029` project with company `CodexValidation` and product `AevarethExplorationValidated`. The player's saves and main project scenes were not used for tests.

## Story progression

| Order | World | Saved world ID | Main activities |
| --- | --- | --- | --- |
| 1 | Land / Verdant Reach | verdant-reach | 29 |
| 2 | Water / Tideglass Coast | tideglass-coast | 32 |
| 3 | Fire / Emberfall Peaks | emberfall-peaks | 35 |
| 4 | Air / Zephyr Heights | zephyr-heights | 38 |
| 5 | Electric / Stormforge Reach | stormforge-reach | 41 |
| 6 | Ice / Frostveil Expanse | frostveil-expanse | 44 |
| 7 | Light / Dawnspire Sanctuary | dawnspire-sanctuary | 47 |
| 8 | Dark / Umbral Hollow | umbral-hollow | 50 |
| 9 | Poison / Venomfen Marsh | venomfen-marsh | 53 |
| 10 | Psychic / Astral Reverie | astral-reverie | 56 |

The guided campaign reaches all 425 main activities, ten guardians, the final Home epilogue, and the saved postgame unlock. Fresh UI progression deliberately accepts the eligible canonical correct choice through linear tap-to-advance presentation. Previously saved alternative witnesses remain authoritative; verification did not add choice menus or change the story.

## Executed verification

- The baseline story, guidance, journal, dialogue, node dispatch, legacy milestone, authority, content, and persistence selection passed **111/111 EditMode tests**.
- The extended authority fixture passed **6/6 tests**, including two new complete save-backed journeys: route-a and route-b. This yields **113 distinct passing EditMode cases** across the two runs.
- Each new journey reloaded **1,806 committed guided steps**. Reload preserves map, flags, completed nodes, coins, quest objective, next guidance, and exact saved JSON. An interrupted walk resumes at its last committed origin. The unchosen route witness is not fabricated.
- Both journeys require all ten guardians and all nine existing finale flags before completing the Home epilogue. Reload retains postgame unlock; retrying epilogue acceptance changes neither save JSON nor coins.
- Native PlayMode selection: initial run **23/24 passed**. The remaining legacy position fixture expects live buttons for every distant stop, contrary to the current connected-destination presentation. A diagnostic rerun with that assertion adjusted then reached a second stale assumption: the fixture tries to leave `wild-canopy` for `trail-wild-canopy-lorekeeper-1` while the required adventure resolution remains unfinished. The game correctly directs the player to the highlighted resolution. The diagnostic test edit was reverted; this legacy fixture remains failing and needs a separate rewrite around the current mandatory adventure route. No production gate was weakened.

Native cases cover dialogue flow, tutorial and introduction checkpoints, canonical puzzle continuation, journal cancellation, Home epilogue and postgame entry, guardian world unlock/revisit, wild encounter dispatch, exactly-once treasure/optional completion, automatic walking, crossing taps, optional journal guidance, and unlock notice dismissal. Raw local receipts are in `Logs/StorylineVerification/`: `baseline.xml`, `reload-journeys.xml`, `native-story.xml`, and `native-recheck.xml`, with corresponding Unity logs.

## Content and dependency inspection

The saved catalog contains **785 activities, 95 quests, and 51 challenges**. All activity world/node pairs exist and match their adventure IDs; all challenges bind existing battle nodes. All quest activities exist in the correct world. The 95 quests consist of 55 optional quests and 40 story quests (ten regional promises and thirty acts). Camps intentionally omit a quest ID; the Home epilogue's `concord-homecoming` ID is a campaign marker.

All activity prompts, choice responses, and authored phase/base dialogue keys resolve within **2,678 unique dialogue keys**, with normalized text matching saved catalog content. The guardian prerequisite chain follows the world order above. Tideglass's original Lanterns passage returns to Verdant while its sigil passage continues to Emberfall; Astral's homecoming also returns through Verdant.

Structural dependency inspection found no unknown flag producers or blocked flag cycles. It checked 1,155 requirement conjunctions against 1,009 choice-unique flags, including activity, choice, and node requirements, with no mutually exclusive requirement contradictions. This is a structural check of alternatives, not proof that every optional interaction was played.

## Preservation and limits

All **3,108 protected art, data, audio, monster-prefab and skill-prefab files** matched the pre-verification SHA-256 baseline in both source and validation projects. No production gameplay, story content, scene, prefab, package, save format, or world identifier was changed by this verification. No campaign progression blocker was reproduced in the complete guided domain journeys; native verification remains partial because of the failing legacy fixture. Changes consist of regression coverage and this record.

Complete domain journeys supply battle victories through the existing encounter resolution API. They verify progression authority and persistence, not combat balance or a full human campaign playthrough. Selected native UI tests exercise actual scene/input flows; they do not play all 425 activities through rendered UI or exhaust every optional encounter. No device or release-build validation was performed for this story-only task.


## Ten-course integration, 2026-11-05

All ten worlds now have independent saved platformer scenes and templates in the
Atlas registry and Build Settings. All 1,338 canonical map locations have authored
physical checkpoints. The original world IDs, 785 activities, 95 quests, 51
challenges and 425 main activities are preserved. Each world's predecessor story,
mandatory quests and guardian remain the unlock authority; the original Lanterns
of Home gates are retained.

Native Unity 6000.5.6f1 ran in the current checkout, in closed batch Editors with
fresh `AEVARETH_TEST_SESSION` values. Saved course, scenery, character, checkpoint,
content and unlock coverage passed 133/133 EditMode cases after integration fixes.
The six unchanged campaign authority cases also passed, including both chosen
routes, all ten guardians and the strict finale. Each save-backed route reloaded
1,806 committed steps, preserved the unchosen witness, and completed the Home
epilogue exactly once. These domain journeys supply battle victories through the
existing authority API; they do not certify combat balance or a human campaign
playthrough.

Local receipts are under ignored `Logs/CampaignCompletion/`. `integration-green.xml`
contains the 133 passing saved-course cases. The six campaign authority passes
are in `integration-red.xml`; that earlier integration run also exposed the scenery
and actor presentation defects subsequently corrected. Do not treat that whole
red run as passing.

Live PlayMode coverage passed 41 distinct cases across `play.xml` (39 passing
cases) and `play-retry.xml` (the two corrected new fixtures). The all-world
navigation journey uses previously visited legacy arrivals to isolate loading,
physical movement, camera/HUD ownership, Atlas caching/re-entry and Home
continuation; it does not bypass the separately tested modern unlock gates.
The Tideglass journey earns a real wild victory at a distant authored location
and checks the exact live return position, cleared encounter, saved checkpoint
and full scenery coverage. Guardian unlock/revisit, optional completion,
exactly-once treasure, physics, touch and modal input are covered by the other
passing live cases. The initial two failures were fixture setup errors (arrival
notices and retired graph travel), not suppressed production assertions.

The final presentation pass also passed 38/38 saved-binding cases in
`bindings-final.xml`. Native camera previews at 480 x 900 cover arrival and a
main-story midpoint in all ten worlds; their PNGs and receipt are under
`Previews/`. Location labels use compact wrapped text and a dark shadow, and
short-prop labels sit above the avatar. Camera previews use disposable authored
visibility, rather than a complete played story state. The later worlds reuse
existing elemental scenery and shared tinted terrain; they are not new bespoke
terrain art sets. No Android device or release-player build was verified.
