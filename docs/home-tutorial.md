# Home tutorial

Lira guides the first Home visit after onboarding. The shared dialogue introduces each feature, then the Wayfarer
arrow points at its real control. The controller reads the result from the screen or the saved journey.

```
Dialogue -> tap to continue -> arrow appears -> player taps the real button -> real feature opens -> next beat
```

## Lessons

| Step | Teaches | Arrow target(s) | Completes when |
| --- | --- | --- | --- |
| `welcome` | The Home screen | none | dialogue acknowledged |
| `rest` | Voluntary sleep, automatic sleep on fainting, and automatic wake at full HP | Home Sleep Toggle when available | sleep starts or the action is unavailable |
| `wake` (conditional) | Wake a voluntary sleeper early | Home Sleep Toggle when available | companion is awake or needs full recovery |
| `codex` | Wild, Divine, Captured / Equipped, and shared monster details | Codex dock button, visible entry, details Back, Codex Home | player visits the Codex and returns Home |
| `inventory` | Item quantities, Prism Orbs and capture | Home bag, a visible Prism row, details close, commerce Home | player visits Inventory and returns Home |
| `shop` | Product details, currencies and purchase confirmation | header Shop, a visible product, details close, commerce Home | player visits Shop and returns Home |
| `continue` | Daily and weekly rewards, Draw categories and odds, course continuation and Atlas | Rewards, Draw, Draw Details, Continue Adventure | real transition to the World Map starts |

The `wake` step is skipped when the companion is awake. The Home sequence omits prompts when the relevant control
is unavailable. `FallbackSeconds` sets the delay for a required target to display its fallback copy and advance.
The Rewards and Draw lessons use browse and close controls. Claims and purchases remain player choices. A player
can leave for Adventure during guidance and finish the tutorial on a later Home visit.

## Companion management

The party lesson starts on Home when a journey owes the lesson and owns at least two companions. It guides the
player into the Codex's Captured / Equipped tab, verifies the party after Equip and verifies a changed lead after
the player selects a ready reserve card. An existing party of two or more satisfies Equip. Dialogue explains the
Unequip and replacement flow, element coverage, recovery and the separate permanent release action.

The two training tips are independent of the party size. The Skills tab can offer its tip when the open owned
monster has an unlocked, unequipped skill. The Stats tab can offer its tip when the monster has unspent stat points.
Players can read or dismiss either tip while keeping their Skill Memory Tomes and stat points. The existing
progression presentation shows newly earned points, skill unlocks and evolution.

## Architecture

All runtime code is in `Runtime/UI/Tutorial`, namespace `Aevareth.UI`.

| Piece | Role |
| --- | --- |
| `HomeTutorialSequence` (ScriptableObject, `Data/Tutorial/HomeTutorialSequence.asset`) | Authored `Say` dialogue and `Point` beats with target IDs, expected outcomes, optional flags and fallback lines. This asset also holds the speaker, portrait and skip copy. |
| `TutorialTarget` and `TutorialTargetRegistry` | Authored buttons use stable IDs. The registry checks active state, interactability and scroll clipping. Pooled rows use dynamic resolvers. |
| `TutorialArrowPresenter` (`Prefabs/Tutorial/TutorialWayfarerArrow.prefab`) | One reusable arrow. Follows the live `RectTransform` through any canvas mode/scaler/safe area, flips below targets near the top edge, never blocks raycasts. |
| `TutorialSwipePresenter` (`Prefabs/Tutorial/TutorialSwipeGesture.prefab`) | The swipe demonstration for the Verdant slide lesson (see [beginner experience](godmon-beginner-experience.md)): a fingertip sweeps between two anchors with a comet trail and a direction arrow. Same artwork, sorting layer and input rules as the Wayfarer arrow. |
| `TutorialDialogueAdapter` | Opens the existing `StoryDialogueView` (Lira, typewriter, tap to continue) and adds the Skip action. |
| `HomeTutorialController` | Watches the player's real clicks and checks Codex, commerce, recovery or navigation state before advancing. |
| `MonsterManagementTutorialController` | Uses the same dialogue, arrow and target registry. Reads the owned tab, equipped companions, lead and shared detail views. |
| `TutorialProgress` | Wraps persistence: real runs commit through `AppRoot`; a replay is session-only. |
| `HomeTutorialLauncher` | One-shot hand-off from Settings > Help to the controller. |

Home guidance takes priority over companion management. The controllers release button listeners and target
resolvers when their scene closes. `HomeScreen` raises `NavigationStarted(path)` after the load begins, and
`CommerceHost` supplies the active page or modal state. The arrow follows the live target while visible.

## Skip, resume and replay

* **Skip** uses the shared confirmation dialog for Home and party management. Confirming saves the skip. Declining
  returns to the current dialogue. Android Back and Escape open the same confirmation. The training tips can be
  dismissed directly.
* **Resume** starts at the first unfinished step while the app keeps running (a scene reload mid-lesson). A guide is shown once, so
  a lesson left half-way when the app closes is retired as skipped at the next launch (`AppRoot.Awake` calls
  `JourneyProfile.RetireStartedLessons`); a lesson that never started is still owed. The party lesson guides the player back to the relevant Codex
  tab after a scene reload.
* **Replay Home Tutorial** is under Settings > Help. The action opens Home first when needed. It resumes a pending
  tour or starts a session-only replay. Normal gameplay controls, such as the player's own Sleep tap, still work.
* **Replay Opening** plays the authored cinematic on the shared Help screen and returns to Help after playback or Skip.

## Persistence

Home and party management use their existing save statuses and completed-step counters in `journey-profile.json`.
The seven original step positions remain in order. The `continue` slot contains the additional Rewards and Draw
beats, so a saved step index still identifies the right lesson. Already completed or skipped tours retain their
states. The Home tutorial saves completion as the transition to the World Map begins.

The independent training tips use the stable `home-skill-loadout` and `home-stat-allocation` IDs in the existing
world presentation receipts. The saved acknowledgements travel with `.aevsave` exports along with the world file.

## Authoring

`Tools/Aevareth/Tutorial/Upgrade Home Guidance` refreshes the legacy sequences once and binds the current
serialized Home, Rewards and Draw controls. The batch entry is
`Aevareth.Editor.HomeTutorialAuthoring.UpgradeGuidanceBatch`. `Author Home Tutorial` remains the explicit tool for
authoring the shared arrow, story skip action and Help tutorial replay. Both tools require clean loaded scenes.

Edit the dialogue, conditions and target IDs in `HomeTutorialSequence.asset` and `MonsterManagementTutorialSequence.asset`.
Preserve the seven positional steps of each existing sequence. The `ContextualSteps` entries can be reordered by
keeping their IDs stable. Tune the highlight in `TutorialWayfarerArrow.prefab`. After a screen redesign, check that
the real button still has the intended `TutorialTarget`, then verify the saved scene and the navigation in PlayMode.

Home targets include `home.sleep`, `home.codex`, `home.bag`, `home.shop`, `home.rewards`, `rewards.close`, `home.draw`,
`draw.details`, `draw.detailsBack`, `draw.close`, `home.continue` and `home.atlas`. The shared Codex and commerce
targets are `codex.home`, `codex.detailBack`, `codex.ownedTab`, `commerce.closeDetail`, `commerce.dockHome` and
`commerce.close`. Dynamic targets include `codex.entry`, `inventory.prism`, `shop.product`, `codex.partyAction`
and `home.reserve`.

## Accessibility and audio

* Reduced Motion: no bob, no glow pulse, no scale-in; the arrow is fully visible and static.
* Reduced Flash: no opacity blinking (stable alpha). Neither setting hides the arrow.
* Cues reuse `NonSkillSfxPlayer` (and therefore mute/volume): `sfx_tutorial_arrow`, `sfx_tutorial_target`,
  `sfx_tutorial_step`, `sfx_tutorial_complete` (about 230 KB of 48 kHz mono WAV in total). Dialogue advance
  reuses `sfx_world_dialogue_advance`.

## Verification

Use a clean batch Editor and an explicit `AEVARETH_TEST_SESSION` token. `HomeTutorialPersistenceTests` and
`HomeTutorialAuthoringTests` check the save and saved asset contracts. The Home tutorial PlayMode cases drive the
real controls, including the Rewards calendar, Draw odds, owned party navigation, Stats tip and Help replays.
`TutorialArrowPlacementTests` checks placement and accessibility behavior across canvas modes and layouts.

The November 28 beginner verification passed all 18 focused Home EditMode cases and all 10 selected Home
PlayMode cases. The native camera test produced seven portrait captures. It confirmed both Help replay buttons
fit side by side. The Rewards beat prefers the left side of its target to keep the adjacent Inventory and Sleep
icons clear. The shared presenter uses vertical placement when the safe area cannot fit the arrow on the left.

Set `AEVARETH_TUTORIAL_CAPTURE_DIR` when running `HomeTutorialCameraPreviewsAreRecordedWhenRequested` to capture
1080 × 1920 camera previews. Run responsive and physical Android checks separately for device evidence.
