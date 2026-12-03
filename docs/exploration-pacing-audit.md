# Exploration pacing audit

Measured on December 2 and 3, 2026 from the saved course scenes in a closed batch Editor, then compared with the designed curves in
`GameBalance`. Distances are course-local units; the player walks 3 units per second. A world's route is the sum of its legs:
arrival, each Main objective site in order, then the Guardian. This records what is true today and what was changed. It does not
choose the direction for the larger items.

## Changed

| Finding | Change |
| --- | --- |
| Terra Crown's last walk to its Guardian passed the budget (144.5 against 140 units) and no test measured it | The planner ranks a last site that leaves more than the budget after every other. The saved-course test now checks the Guardian leg of all 24 worlds. `Author Guardian Legs` moved Terra Crown's trainer from 97.5 to 108.5 (133.5 units to the Guardian) |
| Later Guardians paid fewer coins than earlier ones (Eclipse 224, Verdant 250, Terra Crown 48 between two that paid 250) | A Guardian's first clear is the boss rate plus 210 coins: 250 at chapter one, rising 8 per chapter to 434. See [economy balance](economy-balance.md) |
| Visited courses stayed in memory for the whole session | The active course and the one just left stay loaded; every other course is destroyed and its assets released |
| Eclipse Eternum was 29 optional sites below the chapter 24 curve | A saved east lane adds 17 Wild sites, seven trainers and five chests across 20 reusable treads. The entrance, Main route and Origin passage retain their saved positions |
| Chapters 18–23 were 70 optional sites below the campaign curve | Six saved trails add 39 Wild sites, 18 trainers and 13 chests. Each course uses its own painted terrain in a reusable tread prefab |

## Course shape and route length

| Ch | World | Shape | Width | Steps | Route | Last walk | Wild / trainer / chest |
| ---: | --- | --- | ---: | ---: | ---: | ---: | --- |
| 1 | Verdant Reach | wing | 331 | 3 | 213 | 134 | 6 / 1 / 2 |
| 2 | Terra Crown Badlands | strip | 369 | 4 | 289 | 134 | 7 / 2 / 2 |
| 3 | Tideglass Coast | wing | 417 | 4 | 221 | 71 | 10 / 2 / 3 |
| 4 | Emberfall Peaks | wing | 489 | 5 | 286 | 62 | 10 / 4 / 3 |
| 5 | Zephyr Heights | wing | 562 | 5 | 305 | 63 | 12 / 4 / 3 |
| 6 | Cedarheart Grove | strip | 369 | 5 | 312 | 126 | 14 / 3 / 3 |
| 7 | Frostveil Expanse | wing | 697 | 6 | 260 | 19 | 16 / 5 / 3 |
| 8 | Stormforge Reach | wing | 632 | 6 | 238 | 20 | 18 / 5 / 4 |
| 9 | Venomfen Marsh | wing | 868 | 7 | 529 | 41 | 19 / 5 / 4 |
| 10 | Steelcrest Citadel | strip | 369 | 7 | 295 | 40 | 20 / 5 / 4 |
| 11 | Clearpane Terraces | strip | 369 | 7 | 279 | 11 | 22 / 6 / 4 |
| 12 | Sapphire Spires | strip | 369 | 7 | 288 | 86 | 24 / 6 / 4 |
| 13 | Neonvault Sanctum | strip | 369 | 8 | 243 | 45 | 26 / 7 / 5 |
| 14 | Dawnspire Sanctuary | wing | 758 | 8 | 506 | 33 | 26 / 6 / 4 |
| 15 | Umbral Hollow | wing | 815 | 8 | 564 | 29 | 28 / 7 / 4 |
| 16 | Astral Reverie | wing | 916 | 8 | 576 | 34 | 30 / 9 / 4 |
| 17 | Dragonspire Aerie | strip | 369 | 8 | 234 | 45 | 34 / 10 / 6 |
| 18 | Mythveil Gardens | strip | 399 | 9 | 319 | 17 | 36 / 10 / 6 |
| 19 | Emberfrost Rift | strip | 417 | 9 | 308 | 29 | 38 / 11 / 7 |
| 20 | Prismtide Lagoon | strip | 436 | 9 | 317 | 29 | 40 / 12 / 7 |
| 21 | Stormroot Wilds | strip | 465 | 9 | 317 | 29 | 43 / 13 / 8 |
| 22 | Twinfold Confluence | strip | 493 | 10 | 424 | 59 | 45 / 14 / 9 |
| 23 | Psionic Crystal Nexus | strip | 541 | 10 | 385 | 52 | 48 / 14 / 9 |
| 24 | Eclipse Eternum | strip | 570 | 10 | 378 | 52 | 50 / 15 / 10 |

- **Two shapes.** Ten older courses are wings: the player arrives mid-course with 183 to 624 units behind arrival, and widths
  run 331 to 916 and broadly grow with the chapter. Fourteen newer courses are strips. Their arrival sits at the west wall.
  Seven measure 369 or 370 units. The seven expanded strips range from 398.5 to 570 with their optional trails.
- **Route length does not rise with the chapter.** Wings run 213 to 576 (Astral Reverie, chapter 16, is the longest at 576, 192
  seconds), strips 234 to 424. Dragonspire Aerie follows Astral Reverie at 234, 59% shorter. Inside the strips the step count
  rises from 4 to 10 while the route stays 234 to 424, because every site must fit between arrival and a Guardian at x=242
  (226 in the last two): the walk per step falls from about 78 units at chapter 2 to 30 to 40 at chapters 17 to 24.
- **Late population.** Chapters 18 to 24 meet the default `CampaignPopulationTargets`. The added sites use ground east of the
  passage, outside the Main objective chain. The six newly expanded courses retain their prior Main-route walking distances.

![Saved width, content density, populations, route distances and guidance for all 24 chapters](figures/campaign-course-pacing.png)

The 24 plotted rows came from the saved scenes in `optional-trails-edit-final/results.xml`, Unity 6000.5.6f1, with
the schema 27 `GameBalance` configuration. `ObjectiveCurveTests` measures the inner boundary span and the horizontal
distances between saved arrival, Main objectives and Guardian. Site counts include bound, active ordinary Wild encounters,
trainers and treasure. Dashed curves use the production evaluators before map population overrides. All 24 step counts
match the objective curve, and every measured leg fits the 140-unit budget. Eclipse Eternum meets the default targets of
50 Wild sites, 15 trainers and 10 chests. Its ten-step Main route remains 377.7 units and starts with a 35.05-unit leg.

Main-route walking estimates range from 71 to 192 seconds at the saved speed of 3 units per second. The estimate excludes
battles, dialogue, jumps, pauses and optional play. The nearest optional stop before the Guardian is 2.7 to 18.4 seconds from arrival. The farthest is 25.8 to 76.0 seconds.
Both series divide horizontal distance by walk speed. Guide stops measure one aspect of authored guidance. Human completion
time and tutorial effectiveness still need observed runs. The project defines no uniform width or total-time target.

To reproduce the chart, run `ObjectiveCurveTests` in a closed, scoped batch Editor, then use Matplotlib on the same result:

```sh
python tools/unity/plot_course_pacing.py <editmode-results.xml> docs/figures/campaign-course-pacing.png
```

## Objective pattern

`ObjectiveStepKinds` is Guide, Wild, Trainer, repeating, so a ten-step world is three full cycles and then the Guardian. Verdant
Reach is the two-step tutorial. The pattern is data (`GameBalance.ObjectiveStepKinds`) and the planner accepts any length, but a
longer or varied pattern needs enough Guide sites (a course holds three) and a full re-author of every world's objectives.

## Origin Realm caps

Everything that grows with depth stops growing, and nothing grows after the last cap:

| Growth | Rule | Cap reached |
| --- | --- | --- |
| Champion team size | 2 + depth / 2, at most 4 | depth 4 |
| Trainer team size | 1 + depth / 2, at most 4 | depth 6 |
| Level | authored level + depth, at most +10 and 100 | before depth 10 (nodes start at 92 to 100) |
| Difficulty tier | node tier + depth / 3, at most 5 | depth 9 (Champion) to 12 (trainers) |
| Route steps | 3 + depth / 3, at most 10 | depth 21 |

Six rotating Champion conditions are bounded and do not compound with depth. The seeded choice of sites, species and conditions
continues to vary after the authored growth caps. Reopened Champion challenges and mastery rewards have their own saved receipts.

## Opening-world progression

The first Guardian's current skill-card trials used a level-11 solo starter, all 15 earned training points, recovery and a
Greater Vital Draught purchased after the first chest. The balanced support policy won 64 of 64 with Leafkit, 39 of 64
with Aquafin and 63 of 64 with Flampio. Recruitment remains probabilistic. The two initial chained policies reached Terra
Crown in 17 of 18 attempts and spent no coins in the shop.
[Starter balance](starter-balance.md) · [Chained campaign results](gameplay-balance.md#chained-campaign-attempts)

## Remaining verification

1. **Late course gameplay.** Six expansion trails meet the population curve, with saved ground and boundary verification.
   All six passed native traversal, chest interaction and Atlas checkpoint reopen. The new Wild and Trainer sites still need
   their own interaction and encounter restoration receipts. Eclipse's earlier expansion passed traversal, retreat and
   saved checkpoint verification.
2. **Objective variety.** Add route types only after confirming their Guide and encounter sockets. Keep each saved objective ID
   and check both fresh and already-started journeys through the changed sequence.
3. **Origin pacing.** Measure representative prepared parties beyond depth 21, where the existing scale plateaus. Use the
   production route and rewards to evaluate the difficulty plateau over several consecutive completions.
4. **Opening recovery.** A no-recruit Verdant run needs a full journey test with recovery and training. Track the number of
   optional encounters and Prisms needed before a repeatable Guardian win.

Before the expansion, the other six strips accounted for the 70 missing optional sites. The source audit matched every active saved actor to its
map entry. Actor spacing alone leaves room for at most 15 additions across the six strips. The existing placement rule
requires the interaction and standing capsule to share a solid tread. The remaining positions straddle tread joins, leaving
zero additional legal sites under that rule.

| Course | Sites missing | Upper bound from actor spacing |
| --- | ---: | ---: |
| Mythveil Gardens | 2 | 3 |
| Emberfrost Rift | 5 | 3 |
| Prismtide Lagoon | 8 | 2 |
| Stormroot Wilds | 13 | 2 |
| Twinfold Confluence | 17 | 3 |
| Psionic Crystal Nexus | 25 | 2 |

The six saved trails now contain 2, 5, 8, 13, 17 and 25 new sites, respectively. The 73 focused EditMode cases passed,
including checkpoint ground support, passage tap range, four portrait aspect ratios, authored combat levels, and the unchanged
Main objective chain. Direct3D 11 captured each arrival, passage and east stop at 540 × 960. The retained map nodes, scene
object IDs, and map and scene metadata were compared against `c1710a0d`. The native receipts, camera images and comparison
live in `Logs/BetaContinuation-20261203/optional-trails-*`.

The `physical-optional-trails` PlayMode batch passed all six passage-to-chest walks. The motor traveled 20.74 course units in
five courses and 26.21 in Emberfrost before the normal chest tap. The Atlas reopened each grounded chest checkpoint, and a
second collection preserved each saved wallet. Mythveil used the live approach. The other five cases paused automatic
encounters during the walk and restored them before the reward interaction.

## Eclipse west capacity preview

A scoped Unity 6000.5.6f1 graphics batch tiled the existing west ground in a disposable preview of the saved course.
It measured 30 legal sites across 22 new tiles ending at course x = -209. The optional population pass placed 17 Wild
sites, seven trainers and five chests, reaching the default 50/15/10 totals. The existing east wall, socket transforms,
sprite and material references matched the saved course. SHA-256 identified the same saved scene, prefab, map, Atlas
and build settings before and after the preview.

The three 540 x 960 renders show a level road lip at the old west edge, with backing behind the decorative join.
The moved stop frames the boundary when the preview places the player there. The saved first-entry view required a
separate check. In a rollback pilot, the explicit Editor writer reopened the staged course at 50/15/10. The four
native suites passed 222 of 226 cases. The saved first entry sat about 210 units from the new west edge, beyond the
three-unit limit. Its start camera failed framing, and the west wing left the retained Divine grove on the wrong side
of arrival for the authored rule. The west pilot restored the original 33/8/5 scene, map and Atlas bytes.

The preview records are in `Logs/BetaReadiness-20261202/eclipse-capacity-writer-reviewed-images/`. The native
`eclipse-capacity-rollback-v2-edit.xml` and the checksum restoration receipt in `eclipse-capacity-rollback-v2-pilot/`
record the result for the rejected west extension.

## Eclipse east capacity pilot

An optional lane after the retained Origin passage fit all 29 sites across 20 added treads. The four portrait renders
show the retained entrance and passage, the old east join, and the new stop. The first Main leg remains 35.05 units.
The writer reopened the candidate and passed the original 226 native EditMode cases, including the four west-side
failures. Structural comparison of the native scene output retained all 962 original local object IDs.

The first PlayMode run timed out in the loading overlay before movement. The Editor logged 32.97 s for the candidate
Eclipse scene, compared with 0.14–0.62 s in earlier warm loads of the original. These different runs establish a
load risk and need a matched comparison to measure the change. The pilot restored the saved 33/8/5 course.
Evidence is in `Logs/BetaReadiness-20261202/eclipse-east-lane-preview-images/`, the
`eclipse-east-lane-rollback-edit.xml` and `eclipse-east-lane-rollback-play.xml` receipts, and the rollback journal.

A later fresh Editor loaded the original from the same old saved passage. Atlas activation took 20.13 s and the
overlay released at 58.73 s. That original also exceeded the 12-second overlay wait used in the first east test.
The load observation was recorded before an unrelated fixture assertion failed on the normal landing checkpoint.
Source comparison also found that the first east writer stored 20 identical tread hierarchies separately, contributing
538,049 bytes of scene YAML. The reusable pilot authored one painted tread prefab with 20 instances. The staged scene and
prefab together used about 1.28 MB of YAML, down from 1.73 MB in the first east writer. The structural comparison kept
all 962 old course object IDs and all 19,559 old Atlas object IDs.

Three matched pairs used separate Editor processes and the same saved Eclipse passage checkpoint. The original and candidate
both normalized to `passage-next-landing` at x365. Seconds below are observed on this Editor host.

| Phase | Pair 1 original / candidate | Pair 2 original / candidate | Final pair original / candidate |
| --- | ---: | ---: | ---: |
| Atlas activation to loading overlay release | 1.193 / 1.661 | 2.098 / 20.339 | 84.104 / 5.190 |
| Eclipse engine scene load | 0.255 / 0.443 | 0.456 / 3.907 | 5.047 / 0.338 |
| Ground contact to input ready | 0.093 / 0.090 | 0.104 / 0.141 | 0.091 / 0.104 |

The second traversal reached the east wall and returned to new habitat `gameplay-wild-029`, entered its battle and used
the normal retreat control. Unity reopened the World Map and Eclipse scenes. The test timed out waiting for a grounded
motor with the story input ready. Both runs restored their starting assets. The original saved course then reproduced
the same immediate Wild re-entry. Refreshing actor colliders at the restored live position fixed that behavior.

A subsequent cold original took 65.985 seconds to activate the Atlas and exceeded the pilot's temporary 60-second
scene limit. The final pair used the project's 180-second native scene-operation budget and retained the 12-second
interaction limit. Host load times varied considerably across the three pairs. Physical Android load time remains deferred.

The final native run passed all 226 EditMode cases and walked to the new wall and back. Retreat reopened Eclipse at
the live encounter position x407.520, grounded with no reopened encounter. Leaving and reopening via the Atlas restored
the durable Wild checkpoint at x405.100. The writer restored its original files, then the exact tested scene, map,
Atlas registration and tread prefab were admitted from the archive.
Native evidence is in `Logs/BetaReadiness-20261202/eclipse-east-reusable-retreat-verified-*`.

## Saved objective types by world

This source audit reads the 25 registered Atlas entries and their saved world story assets. The
main-step column stops before the Guardian. The Origin row uses its own runtime progression.
The map inventory includes locations beyond the playable main route.

| Ch | World | Main steps before Guardian | Hunt or cache | Optional / hidden objectives |
| ---: | --- | ---: | --- | ---: |
| 1 | Verdant Reach | 2 | ? | 1 / 1 |
| 2 | Terra Crown Badlands | 3 | ? | 1 / 0 |
| 3 | Tideglass Coast | 3 | ? | 1 / 0 |
| 4 | Emberfall Peaks | 4 | ? | 1 / 0 |
| 5 | Zephyr Heights | 4 | ? | 1 / 0 |
| 6 | Cedarheart Grove | 4 | 2 | 1 / 1 |
| 7 | Frostveil Expanse | 5 | 5 | 1 / 1 |
| 8 | Stormforge Reach | 5 | 5 | 1 / 1 |
| 9 | Venomfen Marsh | 6 | 5 | 1 / 1 |
| 10 | Steelcrest Citadel | 6 | 2 | 1 / 1 |
| 11 | Clearpane Terraces | 6 | 2 | 2 / 1 |
| 12 | Sapphire Spires | 6 | 5 | 1 / 1 |
| 13 | Neonvault Sanctum | 7 | 2 | 1 / 1 |
| 14 | Dawnspire Sanctuary | 7 | 5 | 1 / 1 |
| 15 | Umbral Hollow | 7 | 5 | 1 / 1 |
| 16 | Astral Reverie | 7 | 5 | 1 / 1 |
| 17 | Dragonspire Aerie | 7 | 2 | 1 / 1 |
| 18 | Mythveil Gardens | 8 | 2 | 1 / 1 |
| 19 | Emberfrost Rift | 8 | 2 | 1 / 1 |
| 20 | Prismtide Lagoon | 8 | 5 | 1 / 1 |
| 21 | Stormroot Wilds | 8 | 5 | 1 / 1 |
| 22 | Twinfold Confluence | 9 | 5 | 1 / 1 |
| 23 | Psionic Crystal Nexus | 9 | 5 | 1 / 1 |
| 24 | Eclipse Eternum | 9 | 5 | 1 / 1 |
| 25 | Aevareth: Origin Realm | 0 | ? | 0 / 0 |

The 24 chapters contain 12 distinct sequences of requirement types. Each main route starts with
a Guide. Every chapter has one named optional chest objective. Verdant has a hidden second chest, and
chapters 6 through 24 have one hidden Divine capture objective each. The 19 alternate caches occupy the
second or fifth main step. Several chapter pairs share every main requirement type in the same order.
Clearpane also rewards a Glissel capture and victory in its optional sparring encounter. The proofs work in either order.
Players still complete the Guardian to advance the chapter.
Origin uses rotating objectives, six challenge rules and an independently saved convergence depth.
The underlying source receipt is `Logs/BetaReadiness-20261202/improvement-world-objectives.csv`.

The native saved-scene audit measured both physical branches of each alternate Main step. Four caches shorten the approach
and onward walk, four have the same walking estimate, and eleven add walking. The Umbral Hollow cache saves about 47 seconds.
The Stormroot Wilds cache adds about 39 seconds. Each approach and onward leg fits the existing 140-unit budget.
The estimates use the authored walking speed and exclude battles, jumps and dialogue.

![Walking differences across all 19 alternate trail caches](figures/trail-cache-walking-times.png)

To reproduce the figure, run `ObjectiveCurveTests.EveryObjectiveSiteIsASavedPointBeforeItsGuardianAndTheLegsStayWalkable`
and use its native XML:

```sh
python tools/unity/plot_trail_choices.py <editmode-results.xml> docs/figures/trail-cache-walking-times.png
```

The measured report uses `Logs/BetaReadiness-20261202/improvement-mastery-all-edit.xml`.
