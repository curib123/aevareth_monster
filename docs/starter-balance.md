# Starter level and the Verdant opening

The chosen first bond (Leafkit, Aquafin or Flampio) begins its journey at
`GameBalance.StarterLevel`, currently 3. Tune it in the Inspector on
`Resources/Aevareth/Adventure/GameBalance.asset`. It must be below
`EvolutionTwo`, so the starter keeps its first form.

`WorldSession.EnsureStarterLevel` applies it as explicit spawn
initialization. The first journey, Atlas entry and Home refresh call it. It
only ever raises the starter's saved experience to that level's threshold:
- Higher progress, other companions and pending encounters are untouched.
- A healthy starter stays at full HP; an injured one keeps its HP.
- Repeating it does not rewrite the save, and the save format is unchanged.

Existing journeys whose starter is below level 3 are raised the next time
they reach Home or the Atlas.

## Opening moves

Verdant Reach's natives are all Grass (Land). In the element chart, Land is
strong against Fire and Water. Every monster knows one move until level 5.
With Leaf Dart or Pressure Needle as their only move, Flampio and Aquafin lost
every seeded solo battle against the level-2 roaming wild, at level 1 and at
level 3. Their first two progression entries are now swapped:

| Starter | Opener (level 1) | Level 5 |
| --- | --- | --- |
| Leafkit | Leaf Dart | Lightning Dash (unchanged) |
| Aquafin | Lightning Strike | Pressure Needle |
| Flampio | Lightning Dash | Leaf Dart |

Each starter still knows the same moves from level 5 on. Neither species
appears in Verdant below level 5, so wild and trainer encounters are
unaffected.

## Verdant encounter levels

The saved course places Act II's second trial and both Act III trials
before most of the world's wild battles (see `VerdantCoursePrefabTests`).
Those trials sat above the levels a starter can reach there. They now follow
the course order. Teams keep the authored size rule: one monster at level 5
or below; two from level 6, with the reserve at 75% of the lead's level.
Willow Refuge trial B is now a single Tuskroot, so it drops its former
Leafkit reserve.

| Location | Before | After |
| --- | --- | --- |
| `wild-meadow` | 2 | 5 |
| Willow Refuge trial B | 7 / 5 | 5 (single) |
| Hollow Witness trial A | 8 / 6 | 6 / 4 |
| Hollow Witness trial B | 9 / 6 | 7 / 5 |

Saved battle checkpoints retain their original encounter level.

## Evidence

`StarterOpeningCurveTests` runs each starter alone through the saved Verdant
course order, from the configured level. The run uses balanced points, full
HP per battle, the audit's tactical move policy, no items and 24 seeds.
Before each battle, the simulated player replays the latest replayable wild
until the battle is an even fight. Total grinds for a whole Verdant run, per
starter:

| Configuration | Leafkit | Aquafin | Flampio |
| --- | ---: | ---: | ---: |
| Authored, starter level 3 | 31 | first battle unwinnable | first battle unwinnable |
| Openers, retuned levels | 9 | 8 | 15 |

The test requires every starter to win its first battle at least 90% of the
time. No battle may need more than 10 grinds, and a whole run may need at
most 25. The Act III trials remain the world's main check. Leafkit
replays the meadow about 8 times before Hollow Witness trial B. Aquafin and
Flampio replay it 6–10 times before trial A. Those two-monster Grass teams
become even fights only at levels 9–10, several levels above the trainers.
This is the element chart's intended Land advantage. The run is a solo
domain simulation: real players also capture Grass companions, and the run
is not a human or device playtest.

## Starter selection: stats, opening moves and recommendation (2026-11-14)

The starter selection screen now shows, for the focused companion, its stats at the starting level (`GameBalance.StarterLevel`, currently 3: HP, offence, defence, critical), its
four opening moves with their runes and learn levels, its first own-element skill, and how Verdant Reach's creatures match
up against it. All values come from the live game data (`MonsterStats.For`, `SkillLearning`, the element effectiveness
table), so they stay correct when monsters, skills or learnsets change.

**Leafkit is recommended.** The three starters share the same stats, and Verdant Reach's native creatures are Land:
Land attacks deal extra damage to Water and Fire but normal damage to Land, and Leafkit also learns five Land skills first.
Leafkit is the first card, carries a "Recommended" tab, and is the default choice for a new journey; a saved or drafted
choice still wins. `ChoiceSelectionScreen._recommendedId` holds the choice in the Inspector.

The panel, ribbons and layout are authored by `Tools/Aevareth/Onboarding/Author Starter Stats, Skills and Recommendation`
(`StarterInsightAuthoring`, additive and idempotent), previews by `Render Starter Selection Previews`, and checked by
`StarterInsightTests`. The carousel area is 600 reference units tall (was 820) to make room for the panel.
