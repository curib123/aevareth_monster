# Starter selection presentation

## Scope and evidence

Source and saved-scene audit baseline: `3f59ffed3529b3b274020b213f1805125d90252d`, 21 November 2026.
This change covers Starter Selection presentation and an optional inspection state. Leafkit, Aquafin and Flampio,
their art, stats, skills, recommendation, carousel behavior, permanent-choice rules and save authorities are retained.

The original implementation was prepared without a Unity Editor or Android device;
its initial evidence was C# syntax and source-contract inspection.

The 2026-11-30 portrait-size and card-width updates compiled in Unity 6000.5.6f1.
The card-width update passed all 11 focused EditMode checks for starter bindings,
artwork size, browsing, arrows, details and phone/tablet layouts. Eighteen native
camera previews cover all three choices
in browse/details states at 540 × 960, 540 × 1200 and 660 × 880. All nine details
frames are pixel-identical to the captures before narrowing the cards. Capture
preserved the source hashes. PlayMode and device validation were not run for these updates.

The later arrow-removal update passed 11 focused EditMode and three PlayMode
checks, including native pointer swipes through all three choices, keyboard
selection/confirmation and Details reopening. Eighteen camera previews show that
only the side-arrow areas changed in browse mode; all nine Details frames are
pixel-identical to the preceding captures. The saved scene retains every object
and reference; both arrow objects are inactive and their Inspector visibility is
off. Android device validation was not run for this update.

## Findings and design decisions

| Verified baseline | Revised presentation |
| --- | --- |
| The card already names the monster and element, while a two-line hint repeats both and says selected. | Keep the existing card and selected treatment; the hint becomes only `1 / 3`. |
| The recommendation ribbon is repeated in the matchup sentence. | Keep one readable recommendation ribbon. The matchup sentence explains the actual incoming elemental relationship. |
| A 600-unit carousel shares the main view with a 298-unit panel containing stats, four skill names/levels, two explanatory sentences and a heading. | Give the existing carousel 910 reference units. Open the existing information panel only through Details. |
| The skill names use size20 and their levels size18 in the dense panel. | Use readable rows with the existing rune, name and actual unlock level in a larger inspection area. |
| “OPENING MOVES” lists progression entries, including future unlocks. | Label the section `Skills · unlock level`; do not imply every listed move is available immediately. |
| The starter is permanent after confirmation, but that consequence is not stated beside the action. | Add one short permanence notice before Begin together. |

The inactive `_detailTitle` and `_detailDescription` in the original saved scene are not counted as visible clutter.
The current card's `Show(..., 1, ...)` parameter selects a portrait form and does not display a level label; it is not
a visible level-one bug. Actual detail stats use `ChoiceSelectionScreen.StartingLevel` and `MonsterStats.For`.

### Browse state

The main view retains the terrace, elemental card, monster artwork, name, element, selection marker, recommendation,
and swipe behavior. The left/right arrow controls are hidden in the saved scene,
and the carousel respects its Inspector-authored arrow visibility when refreshing.
A short `2 / 2` heading identifies the second setup step. Details, the counter,
permanence notice, validation area and Begin together have distinct bands below the artwork. No new artwork is required.

The three saved starter cards use an Inspector-authored `1.5` portrait magnification.
Their visible artwork is 1.5× the original size, with the same feet and proportions.
The Inspector-authored card width is `0.68` of the carousel viewport, 15% narrower
than the earlier `0.80` width. Card height and the artwork's height-limited fit stay
unchanged. This tuning applies to the starter carousel; the details portrait uses
its existing authored slot.

### Details state

The existing Starter Insight Panel replaces the browsing area within the same screen. Its content is the current
monster portrait, name and element, actual starting level, four starting stats, four skill rows, first-world matchup
and first own-element skill. A clearly visible Close details action is the only primary action in this state.
The panel uses the existing Victory paper, fonts and restrained gold outline/rules.

The full carousel is hidden while inspecting, including its arrows, so its own late update cannot reactivate a
background navigation control. Begin together and the main Details affordance are also unavailable. Public selection
and confirmation entry points reject input while details is open. Closing restores the previous browsing visibility,
keeps the same draft, recenters that choice and returns focus to Details. Escape and controller Cancel close inspection.
Disabling/re-enabling the screen restores a valid closed state. Character keyboard handling remains in its existing branch.

## Ownership

All asset paths start at `Assets/_Aevareth_Monster_Realm/`.

| Owner | Responsibility |
| --- | --- |
| `Runtime/UI/Onboarding/ChoiceSelectionScreen.cs` | Existing data binding plus presentation-only details visibility, input guards, focus and cancellation. |
| `Runtime/UI/Onboarding/ChoiceSelectionLayout.cs` and `Runtime/UI/Shared/GildedLayout.cs` | Existing responsive placement. No additional layout manager. |
| `Runtime/UI/Companions/CompanionCarousel.cs` and `MonsterCardPanel` | Existing browsing, art fitting, element and selection presentation. |
| `Editor/Scenes/StarterInsightAuthoring.cs` | Explicit, narrow saved-scene migration, binding validation, idempotence and previews of both states. |
| `Scenes/Starter Selection/Starter Selection.unity` | Saved hierarchy and references produced by the explicit native migration. Never rebuilt at runtime. |

`AppRoot.SelectStarter` remains an in-memory draft operation. `SaveStarterSelection` remains the transaction that
commits the chosen starter. Inspection does not call either transaction. The existing failed-save retry, loading guard,
saved/draft precedence and route into the first world remain authoritative.

## Native activation

Use a closed, clean Editor with the repository's documented Unity version and a fresh `AEVARETH_TEST_SESSION`.
The existing menu is **Tools > Aevareth > Onboarding > Author Starter Stats, Skills and Recommendation**.
Its batch/test-session guard also applies to menu invocation. The narrow batch entry is
`Aevareth.Editor.StarterInsightAuthoring.ApplyBatch`.

For the saved arrow visibility alone, use **Tools > Aevareth > Onboarding > Hide
Starter Carousel Arrows**, or the guarded batch entry
`Aevareth.Editor.StarterInsightAuthoring.HideCarouselArrows`.

From the project root in the native Unity environment:

```powershell
$aevarethEditor = 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1-x86_64\Editor\Unity.exe'
$aevarethProject = (Get-Location).Path
New-Item -ItemType Directory -Force Logs/StarterUi | Out-Null
$env:AEVARETH_TEST_SESSION = 'starter-author-' + [guid]::NewGuid().ToString('N')
& $aevarethEditor -batchmode -nographics -quit -projectPath $aevarethProject -executeMethod Aevareth.Editor.StarterInsightAuthoring.ApplyBatch -logFile Logs/StarterUi/author.log
python -I tools/unity/check_unity_log.py Logs/StarterUi/author.log
```

Review and commit the generated Starter Selection scene. The migration must retain the three original choices,
definitions, portrait assets, recommendation, next-scene path and save bindings. Rerunning it should validate the result
without adding duplicate objects or resetting tuned font sizes and placements. Do not run the broader Realm scene
rebuild to activate this isolated change.

## Focused verification

Run the authored-scene tests after the explicit migration; they intentionally fail if the old dense scene is still saved.

```powershell
$env:AEVARETH_TEST_SESSION = 'starter-edit-' + [guid]::NewGuid().ToString('N')
& $aevarethEditor -batchmode -nographics -projectPath $aevarethProject -runTests -testPlatform EditMode -testFilter "Aevareth.Tests.EditMode.StarterInsightTests;Aevareth.Tests.EditMode.StarterCarouselArrowTests;Aevareth.Tests.EditMode.StarterSelectionPresentationTests;Aevareth.Tests.EditMode.CelestialHomeStarterTests;Aevareth.Tests.EditMode.CharacterKeyboardLayoutTests;Aevareth.Tests.EditMode.CharacterSelectionPresentationTests" -testResults Logs/StarterUi/edit.xml -logFile Logs/StarterUi/edit.log
python -I tools/unity/check_unity_log.py Logs/StarterUi/edit.log
$env:AEVARETH_TEST_SESSION = 'starter-play-' + [guid]::NewGuid().ToString('N')
& $aevarethEditor -batchmode -projectPath $aevarethProject -runTests -testPlatform PlayMode -testFilter "StartupFlowTests[.](StarterDetails|StarterSwipes|RealmStarterHorizontal|Character|FailedStarterSavePreservesTheSavedCharacterAndAllowsRetry|BackAndTitleContinue)" -testResults Logs/StarterUi/play.xml -logFile Logs/StarterUi/play.log
python -I tools/unity/check_unity_log.py Logs/StarterUi/play.log
```

The focused gates cover all three starters' real data, saved scene bindings, responsive control bounds, migration
idempotence, opening/closing inspection, preserved draft/save bytes, blocked background actions, refreshed information
after changing choice, focus restoration and existing carousel input. The Character tests protect the shared screen
owner's recent keyboard work. Confirm the command-line filter selects the intended named tests in the XML receipt.

The broader StartupFlow fixture includes historical Introduction/Tutorial expectations. Do not change the active
direct course route to satisfy those old tests; report any failures by name against the known baseline.

Render all three choices in both browse and details states at **540 × 960, 540 × 1200 and 660 × 880**:

```powershell
$env:AEVARETH_TEST_SESSION = 'starter-preview-' + [guid]::NewGuid().ToString('N')
$env:AEVARETH_PREVIEW_DIR = Join-Path $aevarethProject 'Logs/StarterUi/Previews'
& $aevarethEditor -batchmode -quit -projectPath $aevarethProject -executeMethod Aevareth.Editor.StarterInsightAuthoring.RenderPreviews -logFile Logs/StarterUi/preview.log
python -I tools/unity/check_unity_log.py Logs/StarterUi/preview.log
```

Preview rendering needs a graphics-capable native environment. Inspect text fit, art size, the recommendation ribbon,
card centering, arrow targets, skill rows and clear separation of the manual actions. On Android, check narrow and tall
screens, safe insets, touch swipe/chevrons, repeated Details/Close taps, system Back, focus after resume and one explicit
Begin together. Verify the saved starter and first-world entry. Generated previews and native results are evidence
only after those steps have actually run.
