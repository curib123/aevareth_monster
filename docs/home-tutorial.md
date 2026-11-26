# Home tutorial

An interactive beginner tutorial that starts on the first Home visit after onboarding. Lira (the existing
guide portrait) speaks through the existing sequential dialogue; a blinking Wayfarer arrow then points at the
*real* control, and the lesson advances only when the player actually uses it.

```
Dialogue -> tap to continue -> arrow appears -> player taps the real button -> real feature opens -> next beat
```

## Lessons

| Step | Teaches | Arrow target(s) | Completes when |
| --- | --- | --- | --- |
| `welcome` | The Home screen | none | dialogue acknowledged |
| `rest` | Voluntary sleep, automatic sleep on fainting, and automatic wake at full HP | Home Sleep Toggle when available | sleep starts or the action is unavailable |
| `wake` (conditional) | Wake a voluntary sleeper early | Home Sleep Toggle when available | companion is awake or needs full recovery |
| `codex` | All Monsters, Captured/Equipped, overview, stats/skills, evolution forms | Codex dock button, an on-screen Codex entry, detail Back, Codex dock Home | Codex opened, detail opened, back to Home |
| `inventory` | Item list, Prism Orbs and capture | Home bag (top of the Home quick-action stack, above Rewards), the Prism row, close/dock Home | inventory opened, back to Home |
| `shop` | Items, coins, companions from unlocked worlds and purchase confirmation | header shop, a shop monster row, close/dock Home | shop opened, back to Home |
| `continue` | Verdant Reach adventure | Continue Adventure | real transition to the World Map starts |

The `wake` step is skipped when the companion is already awake. Sleep and Wake highlights are skipped when
full HP or fainting makes the action unavailable. Optional highlights (a Codex entry, the Prism
row, a shop monster) are skipped when nothing suitable is on screen. A required target that stays unavailable
for `FallbackSeconds` produces an authored fallback line and the lesson moves on, so the player is never stuck.
No lesson buys, grants, spends, captures, damages or heals anything. Sleep and Wake are the player's own taps.

## Architecture

All runtime code is in `Runtime/UI/Tutorial`, namespace `Aevareth.UI`.

| Piece | Role |
| --- | --- |
| `HomeTutorialSequence` (ScriptableObject, `Data/Tutorial/HomeTutorialSequence.asset`) | Authored steps. A step is ordered *beats*: `Say` (dialogue pages) or `Point` (target ids, expected context/outcome, optional, fallback line). Also the speaker, portrait and skip copy. |
| `TutorialTarget` + `TutorialTargetRegistry` | `TutorialTarget` tags an existing authored button with a stable id. The registry resolves ids to the first target that is active, interactable and on screen (not clipped by a scroll mask). Pooled rows (`codex.entry`, `inventory.prism`, `shop.monster`) use dynamic resolvers. |
| `TutorialArrowPresenter` (`Prefabs/Tutorial/TutorialWayfarerArrow.prefab`) | One reusable arrow. Follows the live `RectTransform` through any canvas mode/scaler/safe area, flips below targets near the top edge, never blocks raycasts. |
| `TutorialDialogueAdapter` | Opens the existing `StoryDialogueView` (Lira, typewriter, tap to continue) and adds the Skip action. |
| `HomeTutorialController` | The only state machine. Reads game state, watches the highlighted button's `onClick`, verifies the real outcome (Codex open, commerce page, sleep state, scene navigation), persists. Never clicks for the player. |
| `TutorialProgress` | Wraps persistence: real runs commit through `AppRoot`; a replay is session-only. |
| `HomeTutorialLauncher` | One-shot hand-off from Settings > Help to the controller. |

Only one controller can be active (`HomeTutorialController` disables a duplicate). Subscriptions to the Home
navigation event, the button being watched and the registry resolvers are removed on disable. The controller
polls at 10 Hz only while a beat is guiding; the arrow itself tracks every frame while visible.

`StoryDialogueView` gained an optional skip action (`ShowSkipAction`/`HideSkipAction`, hidden unless a caller
asks), `HomeScreen` raises `NavigationStarted(path)` once a scene load has really begun, `CommerceHost` exposes
`PageName` and the replay entry point, and `SharedSettingsView` binds the new Help button.

## Skip, resume and replay

* **Skip**: the dialogue shows a subtle *Skip tutorial* action. It opens the existing `SaveDialog` as a Yes/No
  confirmation (warm parchment veil, not black). Nothing is saved until Yes; No re-opens the same dialogue. Android
  Back/Escape in a tutorial dialogue asks the same question.
* **Resume**: every finished step autosaves, so a restart resumes at the first unfinished step (the lesson's
  talk, then its first guided tap). If the player leaves a lesson's screen, the lesson returns to its first tap.
* **Replay**: Settings > Help > *Replay Home Tutorial*. On Home it starts immediately; elsewhere it returns Home
  first. A replay never writes the journey, world, inventory or currency. If the real tutorial is still owed,
  Replay resumes that one instead.

## Persistence

Progress lives in the journey profile (`journey-profile.json`, schema **4**; schema **5** adds the battle, capture and item
lessons described in `docs/battle-lessons.md`), so it travels with autosave,
New Game, Load Game and `.aevsave` exports with no new save path, no PlayerPrefs and no format change to
`WorldProgress`. New fields: `homeTutorialStatus` (`NotOffered`, `Pending`, `Completed`, `Skipped`) and
`homeTutorialStep` (completed steps).

* A journey created by this version starts `Pending`; the tutorial is offered once onboarding is `Complete`.
* Profiles loaded from versions 1-3 that were already complete become `NotOffered`; they get Replay only.
  A v3 profile still mid-onboarding becomes `Pending`.
* A profile constructed already complete (fixtures, cheat builds) is `NotOffered`.
* Completion is written when the transition to the World Map has started (the Home scene is about to unload).
* Version 4 files are rejected by older builds with the existing "newer version" handling; v1-v3 files load.

## Authoring

`Tools/Aevareth/Tutorial/Author Home Tutorial` (batch: `Aevareth.Editor.HomeTutorialAuthoring.AuthorAllBatch`)
is explicit, idempotent and additive. It sets the art import settings, builds the arrow prefab, creates the
sequence, adds the skip action to `StoryDialogue.prefab`, tutorial targets and the Replay button to
`CommerceShell.prefab`, and the controller, skip dialog, arrow instance and targets to `Home.unity`. It never
runs on import, startup or Play Mode and refuses unsaved scenes. Edit dialogue and target ids in the sequence
asset; edit the arrow's art, glow and motion tuning in its prefab.

Targets: `home.sleep`, `home.codex`, `home.bag`, `home.shop`, `home.continue`, `codex.detailBack`, `codex.home`,
`commerce.dockHome`, `commerce.close`, `commerce.closeDetail`; dynamic: `codex.entry`, `inventory.prism`,
`shop.monster`.

## Accessibility and audio

* Reduced Motion: no bob, no glow pulse, no scale-in; the arrow is fully visible and static.
* Reduced Flash: no opacity blinking (stable alpha). Neither setting hides the arrow.
* Cues reuse `NonSkillSfxPlayer` (and therefore mute/volume): `sfx_tutorial_arrow`, `sfx_tutorial_target`,
  `sfx_tutorial_step`, `sfx_tutorial_complete` (about 230 KB of 48 kHz mono WAV in total). Dialogue advance
  reuses `sfx_world_dialogue_advance`.

## Verification

Run in clean batch Editors (Unity 6000.5.6f1, `AEVARETH_TEST_SESSION` tokens, no interactive Editor).

* **EditMode**: `HomeTutorialPersistenceTests` (status machine, store round trip, legacy migration, `.aevsave`
  export/import) and `HomeTutorialAuthoringTests` (saved scene/prefab/sequence bindings, passive arrow prefab, cue
  catalog). The full suite was run on the branch and on `main`: the same 189 failures and 6 inconclusive tests
  exist on `main` (battle, skill and monster data); the only difference was the dialogue-prefab contract test,
  which now allows the hidden skip button.
* **PlayMode** (`AdventureFlowTests.HomeTutorial`, `TutorialArrowPlacementTests`): the whole tutorial with real
  pointer input (welcome, rest, wake, Codex, Inventory, Shop, Continue Adventure to the World Map, completion
  saved, no coins or items changed), skip confirmation (No keeps it, Yes persists), resume at a saved step,
  no duplicate controllers/arrows, older saves not forced, Replay from Settings > Help on Home and from the World
  Map leaving the save byte-identical, blink rate and Reduced Motion/Flash behaviour, placement across overlay and
  camera canvases, three scalers and five screen positions, retargeting and fade-out. With the existing
  Startup/Commerce/Shop/Inventory/Dialogue/Settings/HomeHub suites 95 of 99 passed; the 3 failures
  (`KeyboardReachesAtlasSettingsAndCourseJournalWithoutJourneyWrites`,
  `PointerVisitsRestDialogueAndWildEncounterThenReturnsToTheSameMap`,
  `WildEncounterShowsItsFrontSpriteInDialogueBeforeBattle`) fail identically on `main`.
* **Camera previews** (opt-in `HomeTutorialCameraPreviewsAreRecordedWhenRequested`, set
  `AEVARETH_TUTORIAL_CAPTURE_DIR`): 1080x1920 renders of the welcome dialogue, the arrow on Sleep, Codex, the
  Inventory bag (now at the top of the right-hand quick-action stack, so its arrow points up from below and overlaps Rewards) and Continue Adventure, Settings > Help with Replay, and the skip confirmation.
  These are camera evidence, not device evidence.
* **Not verified**: a physical Android device, notches and other portrait resolutions beyond the synthetic
  scaler cases, touch latency, and screen-reader behaviour. The Replay entry from other screens was exercised
  from the World Map only.
