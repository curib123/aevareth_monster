# Character selection and onboarding

## Scope and evidence

Audit baseline: `8fe3f43f69337043b4ff1cd191f52835dcdf04d8` (21 November 2026).
The work targets Character Creation presentation and keyboard usability. The recommendations below do not change
starter choices, permanent identity rules, rewards, saved checkpoints, or the current direct entry into the first
platformer course.

Evidence is source inspection, including saved Character scene inspection and existing native test definitions.
Unity authoring, compilation, EditMode, PlayMode, rendered previews, and Android device checks have **not** been
executed in this implementation environment. Source references below describe the baseline unless identified as
changes in this work. All asset paths are under `Assets/_Aevareth_Monster_Realm/`.

## Verified journey

| Stage | Current behavior and authority |
| --- | --- |
| Title | Bootstrap always opens Title, including with an existing save. New Game and Load Game are authored controls; initial focus always selects New Game. Load Game opens autosave/file choices. Starting over or importing requires confirmation and preserves a backup. The Gilded loading cover is authored into the Bootstrap scene (`BootstrapCoverAuthoring`), so it is the first frame after the splash and the same cover carries the load into Title instead of a blank screen. |
| Character Creation | Two existing identities, Wanderer and Wayfarer. Name is trimmed to 1–24 characters; age must be 1–120. Save & continue validates and successfully saves before entering Starter Selection. A failed write stays on the current checkpoint. |
| Starter Selection | Leafkit, Aquafin, and Flampio remain available. Browsing is an unsaved draft; Begin together commits the selected starter. Saved character identity/details are already permanent, and Back cannot reopen Character Creation. |
| First world | Introduction/Tutorial checkpoints route to the World scene. `FirstJourneyFlow.EnterFirstWorld` opens the authored course and calls `SkipFirstJourney`, committing Complete. The retained cinematic and old four-page tutorial are deliberately bypassed. Interrupted/failed entry uses existing recovery. |
| Home and return visits | Complete profiles continue from Title to Home. Newly completed journeys retain a pending Home tutorial; it starts when Home is ready. Skip requires confirmation, progress resumes by saved step, and Settings > Help supports replay. Established complete/legacy journeys are not forced through it. |

Sources: [BootstrapController](../Assets/_Aevareth_Monster_Realm/Runtime/Core/BootstrapController.cs), lines 29–32;
[JourneyStartup](../Assets/_Aevareth_Monster_Realm/Runtime/Core/JourneyStartup.cs), 7–16;
[OnboardingScreen](../Assets/_Aevareth_Monster_Realm/Runtime/UI/Onboarding/OnboardingScreen.cs), 40–50, 74–172;
[ChoiceSelectionScreen](../Assets/_Aevareth_Monster_Realm/Runtime/UI/Onboarding/ChoiceSelectionScreen.cs), 113–240, 384–417;
[AppRoot](../Assets/_Aevareth_Monster_Realm/Runtime/Core/AppRoot.cs), 73–132;
[FirstJourneyFlow](../Assets/_Aevareth_Monster_Realm/Runtime/UI/Onboarding/FirstJourneyFlow.cs), 54–99;
[JourneyProfile](../Assets/_Aevareth_Monster_Realm/Runtime/Core/JourneyProfile.cs), 105–122, 199–205;
[HomeTutorialController](../Assets/_Aevareth_Monster_Realm/Runtime/UI/Tutorial/HomeTutorialController.cs), 91–117, 138–164, 219–235.

## Character implementation in this work

The existing `ChoiceSelectionLayout` remains the keyboard owner. Its revised layout keeps an opened form raised while
the IME remains visible after field blur. With unchanged display/safe-area geometry, pointer-down through the release
frame freezes the form even if the IME closes, so Continue does not move under the same tap. Optional `_keyboardHidden`
references hide authored portrait/header decoration while editing and restore each object's previous active state.
Closing the keyboard after the press or disabling the layout restores the exact authored control/font baseline.
The existing Android top-origin coordinate conversion, 42% empty-area fallback, validation, and save authority remain.

`ChoiceSelectionScreen` now advances Name → Age → Continue after a separate submit/key release; only an explicit
Continue confirmation saves. Tab/Shift-Tab follow the controls. Escape dismisses editing before leaving the screen,
retaining committed text. Disabling/re-enabling the same screen retains its unsaved name, age, and character draft.
IME composition and its commit frame cannot advance the form; a subsequent pointer action takes priority over pending
keyboard focus. These drafts are session-local, not new saved checkpoints.

The explicit `CharacterSelectionAuthoring` tool retains both portrait assets and IDs, reuses Victory paper and theme
typography, reduces duplicated scenery/ornaments, and keeps one clear selected treatment. It authors a compact
two-step heading, comfortable Name, Age, and Continue controls, permanent-choice disclosure, and in-game fields
without the duplicate native edit box. Saved scene structure changes only through that explicit tool. Running it and inspecting the saved scene
are required activation steps; source changes alone do not prove the new presentation is active.

The saved Character scene inspection found a 941 × 1672 Gilded reference layout, sibling form controls under Safe Area,
two choice bindings, a full-screen terrace, and retained hidden SELECT/SELECTED labels. These are concrete reuse
points, not grounds for a new onboarding subsystem. Title, Starter Selection, tutorial content, and route changes
remain recommendations below.

## Ranked recommendations

### 1. Finish keyboard interaction and verify it on Android

Keep both fields, their labels, validation feedback, and Continue inside the usable area. Focus changes must not
collapse the form underneath the same tap. Restore authored positions, sizes, fonts, and visibility after dismissal.
Use the existing layout and its tests rather than introducing another keyboard manager.

Baseline `ChoiceSelectionLayout.ApplyKeyboardLayout` already handles safe bounds, minimum control dimensions,
reported Android coordinates, and a 42% empty-area fallback; it restored immediately when either field lost focus
(lines 274–361). This creates a concrete interaction risk while tapping Continue. The current change addresses that
transition; actual IME behavior still needs device evidence.

### 2. Give returning players a clear resume action

With a readable autosave, recommend Continue as the most prominent/focused Title action, accompanied by the existing
character/world summary. Keep New Game accessible with its current confirmation and backup transaction, and retain
file import for players without an autosave. Do not automatically resume or discard the Title screen.

Evidence: `OnboardingScreen.Start` always focuses New Game (40–50), while resuming currently requires Load Game then
Continue Autosave (101–131). This is a presentation recommendation, not part of the Character implementation.

### 3. Explain permanence before the existing confirmation

The authored Character copy reads “Look, name and age are permanent for this journey.” Keep it beside the existing
CTA without adding another confirmation modal. Starter Selection should similarly explain that the
first companion is permanent before Begin together. Character disclosure is included in the authored work; starter
disclosure remains proposed.

The authority already locks character, name/age, and starter at their respective saves
(`AppRoot`, 73–97). Current Character descriptions are flavor text; starter Back is disabled
(`ChoiceSelectionScreen`, 199–218, 466–489). Disclosure should explain those existing rules.

### 4. Teach actions in the course and Home where they occur

Preserve the direct course route. If more guidance is needed, introduce one brief movement/interact cue at its actual
control, then let the player act; teach battle, capture, recovery, and inventory when relevant. Keep the existing
Home guide's confirmed Skip, saved-step resume, and replay behavior. Do not revive the old cinematic/tutorial flow,
prepend a mandatory tour, or reset tutorial flags for established saves.

The retained Home controller already waits for a stable context and resumes interrupted steps. Its replay path uses
session-only progress after the owed tutorial is complete
(`HomeTutorialController`, 109–164, 347–369;
[TutorialProgress](../Assets/_Aevareth_Monster_Realm/Runtime/UI/Tutorial/TutorialProgress.cs), 25–74).

### 5. Reduce starter information density without hiding the choice

Keep monster art, element, selected state, a short play-style/matchup cue, and Begin together prominent. Group actual
starting stats into one compact icon row; put the skill progression details behind one optional detail affordance if
the saved screen is crowded. Keep every choice equally reachable and show recommendation as guidance.

This screen already computes starting-level HP, offence, defence, critical chance, skill icons/names/unlock levels,
first elemental move, and first-world effectiveness from existing definitions
(`ChoiceSelectionScreen.RefreshInsight`, 319–366). Reuse these values. Remove repeated selected-name and swipe
instructions before removing useful mechanics information (314).

## Native validation and known test debt

Use a closed, clean Editor and a fresh test-session token; see [Unity setup](claude-unity-setup.md). The explicit tool
is `Aevareth.Editor.CharacterSelectionAuthoring.ApplyBatch` (menu: Tools > Aevareth > Project > Author Character Selection).
Its batch/test-session guard applies to the menu too. From the project root with its documented Editor installed:

```powershell
$aevarethEditor = 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1-x86_64\Editor\Unity.exe'
$aevarethProject = (Get-Location).Path
New-Item -ItemType Directory -Force Logs/CharacterUi | Out-Null
$env:AEVARETH_TEST_SESSION = 'character-author-' + [guid]::NewGuid().ToString('N')
& $aevarethEditor -batchmode -nographics -quit -projectPath $aevarethProject -executeMethod Aevareth.Editor.CharacterSelectionAuthoring.ApplyBatch -logFile Logs/CharacterUi/author.log
python -I tools/unity/check_unity_log.py Logs/CharacterUi/author.log
$env:AEVARETH_TEST_SESSION = 'character-edit-' + [guid]::NewGuid().ToString('N')
& $aevarethEditor -batchmode -nographics -projectPath $aevarethProject -runTests -testPlatform EditMode -testFilter "Aevareth.Tests.EditMode.CharacterKeyboardLayoutTests;Aevareth.Tests.EditMode.CharacterSelectionPresentationTests" -testResults Logs/CharacterUi/edit.xml -logFile Logs/CharacterUi/edit.log
python -I tools/unity/check_unity_log.py Logs/CharacterUi/edit.log
$env:AEVARETH_TEST_SESSION = 'character-play-' + [guid]::NewGuid().ToString('N')
& $aevarethEditor -batchmode -projectPath $aevarethProject -runTests -testPlatform PlayMode -testFilter "StartupFlowTests[.](Character|NativeTypingPersistsDetailsBeforeStarterSelection|InvalidCharacterDetailsDoNotNavigateOrCreateASave|DoubleConfirmCannotSaveOrTransitionTwice|FailedCharacterSaveCannotAdvanceTheCheckpoint)" -testResults Logs/CharacterUi/play.xml -logFile Logs/CharacterUi/play.log
python -I tools/unity/check_unity_log.py Logs/CharacterUi/play.log
```

Also run the new authored-scene binding/layout tests after the explicit authoring step. Capture normal and
keyboard-open views at 720 × 1280, 1080 × 1920, and 1080 × 2400, including asymmetric safe insets. On actual Android,
check Gboard and Samsung Keyboard where available: Name→Age, numeric keyboard, Continue while typing, Back dismissal,
repeat taps, background/resume, and safe-area changes. Verify the saved values and no duplicate transition.
The [documented regex filter](https://docs.unity3d.com/Packages/com.unity.test-framework@1.4/manual/reference-command-line.html#testfilter)
includes all seven
`Character…` cases in [StartupFlowTests.CharacterKeyboard](../Assets/_Aevareth_Monster_Realm/Tests/PlayMode/StartupFlowTests.CharacterKeyboard.cs),
including the first-release Continue regression. Its keyboard geometry is injected; pointer events use the real EventSystem.

New EditMode cases cover keyboard-close restoration, blur with the IME still visible, a press spanning keyboard close
and release, and restoring decoration that was previously visible or already hidden. Existing suites also cover
Character keyboard geometry/restoration; pointer, touch, keyboard/gamepad selection;
invalid details; failed saves; import/cancel/backup preservation; and Home tutorial skip/resume/replay. These test
definitions are not execution receipts.

**Known baseline mismatch:** `StartupFlowTests.cs` 155–273 and its `SaveStarter` helper at 307 still wait for the
bypassed introduction/tutorial; `StartupFlowTests.Recovery.cs` 57–96 also contains old-route expectations.
`FirstJourneyPersistenceTests` tests retained model APIs, not the active presentation.
`ExplorationContentResetTests.ANewJourneyGoesStraightIntoTheFirstWorld` (86–93) reflects current policy.
Align stale route tests separately; do not restore old gameplay to satisfy them. Add an active-route integration
check for each starter, successful course entry, Complete persistence, interrupted-entry retry, and preserved
ownership. Report failures by name against this distinction.
