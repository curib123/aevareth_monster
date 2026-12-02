# Level scaling and objective guidance

## Balance contract

`GameBalance` remains the combat-stat authority. Additional enemy training
points are assigned to the largest cumulative strategy deficit, keeping every
previous allocation when the budget increases. For a fixed species, strategy
and difficulty tier, increasing the level cannot reduce HP, offence, defence
or critical chance. Different species, elemental matchups, learned skills and
player training still affect the outcome.

All campaign maps now leave ordinary wild HP uncapped and offence at 100%.
This removes the severe reduction in the ten older maps without changing the
24-world level curve. The one opening allowance is addressed explicitly by
`OpeningEnemyMapId` and `OpeningEnemyNodeId`: Verdant's required level-3
`gameplay-wild-006`. Captured companions retain normal species stats.

The first victory at that location uses the existing configured EXP milestone
mechanism, with start level 3 and target level 11. A solo starter reaches level
11; multiple party members share one fixed pool through normal contribution
rules. Unconfigured encounters keep ordinary rewards. The existing completion
receipt prevents the milestone from being paid again after a reload, repeat
encounter or regional regeneration. No exploration or retreat EXP is added.

Verdant's level-12 Guardian retains full HP and an introductory 90% offence /
90% defence budget. Its new effective stats are 124 HP, 18 offence and 10
defence, compared with the previous 79 / 8 / 6. The other named Verdant
challenges use full stats. This requires preparation while keeping the first
world feasible without an unavailable repeatable training loop.

World, monster, node, objective and skill identifiers, evolution rules and save
formats are unchanged. Battles accepted before retuning keep their original
saved opponent stats, team and turn state.

## Guidance ownership and repair

The course's saved `PlatformerQuestGuide` drives both the HUD arrow and
`PlatformerQuestMarker`. The existing objective resolver remains responsible
for choosing the active main target and the onward passage. Hidden objectives
are not exposed by a new navigation system.

The explicit editor command is:

```text
Aevareth.Editor.PlatformerWayfarerGuideAuthoring.RestoreAllCourseGuidance
```

It reads the world catalog and the saved World Map course registry, preflights
all 25 prefab/scene pairs, then repairs their saved presentation references.
It also repairs scene-specific null overrides that would otherwise hide the
restored prefab components. It never runs during import, startup or Play Mode.

The arrow shares the objective card's Safe Controls parent and sits 14 design
units below the full card. Its 130-unit artwork fits a 190-unit turning area.
The source artwork's downward orientation uses a -90-degree offset so left and
right guidance match the target's direction. It does not intercept input.

The world marker uses an authored `?` glyph with the existing course font and
material, or preserves an existing valid sprite. It sits above the target's
bounds and location label. Disabling the guide clears the marker immediately.
The exploration cleanup tool now preserves the objective text, arrow and
marker instead of treating them as retired story content.

## Validation status

Source-only validation covers cumulative allocation, combat growth, campaign
asset tuning, all three starters' required opening battle, fixed EXP sharing,
reload/retry protection, capture/checkpoint behavior and save recovery. The
headless harness uses production gameplay sources and small host adapters;
its dependency repair includes the existing advertising transaction contracts.

Observed source-check results on 2026-12-02:

| Check | Result |
| --- | --- |
| EXP, utility, scaling and opening/Guardian route | 9,242 assertions passed |
| Combat transactions and interactions | 182 and 158 assertions passed |
| Capture, encounter and checkpoint behavior | 10,661 assertions passed |
| Collection and recovery | 66 assertions passed |
| Save recovery | 20 checks and 5 AppRoot lifecycle scenarios passed |
| Advertising reward receipts | 92 assertions, no failed scenarios |
| Skill prototype harness | 132 assertions; 107 production skills unchanged |
| Serialized campaign assets | 24 chapter curves, 956 battles, 698 ordinary wilds and 654 trainer members passed |
| C# 9 syntax | 19 changed source files parsed without syntax errors; no Unity API/type check |

The prepared Guardian simulation uses a healthy, trained level-11 starter with
the following companions, all placed before the Guardian in the saved course:

| Starter | Recruited companions | Pre-Guardian locations |
| --- | --- | --- |
| Leafkit | Bramblekin, level 6 | `gameplay-wild-002` |
| Aquafin | Leafkit, level 7; Barkskip, level 5 | `gameplay-wild-003`, `gameplay-wild-001` |
| Flampio | Leafkit, level 7; Barkskip, level 5 | `gameplay-wild-003`, `gameplay-wild-001` |

The starter leads, earned points are allocated, unlocked skills have full uses,
and the policy uses legal skills, basic strikes and forced replacements. It
spends at most one Greater Vital Draught. The first chest's guaranteed 35 coins
plus the tutorial's 12 coins cover its 45-coin price. Across 64 seeds per
starter, each party wins all 64 samples at the 90% offensive/defensive budget.
These are prepared battle fixtures, not a native first-playthrough or a
guarantee for every skill policy; recovering HP and skill uses is a separate
preparation step.

These fixtures start after successful captures. Capture attempts remain
probabilistic, and two successful recruitments are not guaranteed within the
initial three-Prism supply. The tests do not claim an uninterrupted first
journey with no recovery or resupply.

The saved Home Sleep control is available to an owned companion outside battle
without a world-completion gate. Its existing recovery restores 11.65% of max
HP per minute at level 11 and one missing skill charge per 20 seconds. The
fixtures assume this recovery has finished; they do not include that waiting
time. There is no assumed instant Spring control in the current saved Home.

Do not use the far-side Tuskroot or second chest to justify first-boss readiness:
both are beyond the automatic Guardian trigger. Map prerequisites alone are
insufficient evidence of physical access. The readiness regression uses only
the earlier locations, and the native scene check verifies their placement.

**The saved guidance repair has not yet been executed in Unity.** This change
does not contain generated scene/prefab hierarchy edits. The saved-source
preflight found the required panel, Safe Controls parent and font in all 25
courses, but their guide bindings remain pending until the command is run.
Native compilation, EditMode/PlayMode tests and visual review are also pending.
The implementation workspace had no Unity installation or connected Editor;
the repository's available cloud build lacked Unity activation configuration.

The repository's `AGENTS.md` requires structural scene/prefab changes through
explicit Editor tools, so source parsing or hand-written YAML cannot substitute
for this step. Do not merge this as a completed visual fix before applying and
checking the saved assets.

## Reproduce and finish

Run the source checks from the repository root with .NET 8 and Python:

```bash
dotnet run --project tools/tests/gameplay-domain/GameplayDomain.csproj --no-launch-profile
dotnet run --project tools/tests/save-domain/SaveDomain.csproj --no-launch-profile
dotnet run --project tools/tests/advertising-receipts/AdvertisingReceipts.csproj --no-launch-profile
python tools/tests/validate_gameplay_assets.py
```

Use a full checkout with the existing LFS artwork imported, Unity **6000.5.6f1**,
and a clean, closed Editor. Set `UNITY_EDITOR` to that executable. Each command
uses an isolated test-session token to protect real saves.

```bash
mkdir -p Logs
AEVARETH_TEST_SESSION=objective-guidance-authoring \
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" \
  -executeMethod Aevareth.Editor.PlatformerWayfarerGuideAuthoring.RestoreAllCourseGuidance \
  -logFile Logs/objective-guidance-authoring.log
```

The successful log must report `OBJECTIVE_GUIDANCE_RESTORED worlds=25`. Run
the same command again and require `prefabs_changed=0 scenes_changed=0`.
Review and commit the resulting prefab/scene diffs with their existing GUIDs.

Run the focused native EditMode checks without `-quit`, allowing the test
runner to finish and write its XML:

```bash
AEVARETH_TEST_SESSION=objective-guidance-editmode \
"$UNITY_EDITOR" -batchmode -nographics -projectPath "$PWD" \
  -runTests -testPlatform EditMode \
  -testFilter 'Aevareth.Tests.EditMode.PlatformerQuestGuideAuthoringTests;Aevareth.Tests.EditMode.StarterOpeningCurveTests;Aevareth.Tests.EditMode.StarterBattleBalanceTests;Aevareth.Tests.EditMode.VerdantBeginnerCurveTests;Aevareth.Tests.EditMode.VerdantTrainerBalanceSimulationTests' \
  -testResults Logs/objective-guidance-editmode.xml \
  -logFile Logs/objective-guidance-editmode.log
```

Run the focused PlayMode checks with graphics available:

```bash
AEVARETH_TEST_SESSION=objective-guidance-playmode \
"$UNITY_EDITOR" -batchmode -projectPath "$PWD" \
  -runTests -testPlatform PlayMode \
  -testFilter 'Aevareth.Tests.PlayMode.AdventureFlowTests.SavedVerdantGuidanceTurnsTowardTheObjectiveAndHidesWithPause;Aevareth.Tests.PlayMode.AdventureFlowTests.VerdantGameplayPilotUsesAuthoredActorsAndUnlocksThePhysicalPassage' \
  -testResults Logs/objective-guidance-playmode.xml \
  -logFile Logs/objective-guidance-playmode.log
```

These cover saved bindings, all 25 courses, repeated authoring, cleanup
protection, actual arrow orientation, pause/resume and transitions from guide
to wild, boss and passage. Review Game View captures at 9:16, 9:20 and 9:24 for
card spacing, arrow direction, question-mark legibility and safe-area behavior.
Retain existing retreat and hidden-objective regressions. The known-failure
baseline must only change after corresponding native pass evidence exists.
