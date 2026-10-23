# RPG Home hub, 2026-10-23

Home now opens on a painted terrace with the saved active companion, its current evolution, level, element and HP, the player's profile and coins, and the current campaign objective. Continue Adventure is the primary action. The shared dock provides Home, Companions, Adventure, Sanctuary and Codex; settings stays in the header.

Sanctuary retains the existing farm, assignment, withdrawal and free HP/move recovery. A defeated companion or one with no usable equipped moves opens Sanctuary immediately. Changing tabs only changes presentation; progression remains owned by WorldSession. Collection, Codex, settings and farm modals disable the shared controls immediately and restore focus on close. Reduced motion also applies to the Home companion.

The authored Home scene replaces the previous composition completely. Builders may create the older scaffolding temporarily to reuse existing bound views, then remove its old surfaces before saving. The Home scene GUID, every monster asset and associated data, world IDs, enum values and save schemas remain preserved. All work was authored and exercised in the disposable CodexValidation/AevarethExplorationValidated project; the active main scene and real player saves were untouched.

## Implementation and art

`HomeHubScreen` owns presentation, safe-area geometry and tab selection. HomeScreen keeps navigation and modal ownership, and SanctuaryScreen keeps farm transactions. `HomeHubSceneBuilder.BuildAndRender` is the focused explicit authoring entry point. It requires `AEVARETH_PREVIEW_DIR` outside Assets and must run in an isolated project.

The original terrace is in `Assets/_Aevareth_Monster_Realm/Art/UI/Home/realm-terrace.png`. It was generated with the built-in image_gen tool. The [art record and exact final prompt](art/rpg-home-hub.md) document its origin. Native uGUI and canonical monster sprites supply the interface and companion.

## Validation

Evidence is retained locally under `Logs/HomeHub/2026-10-23/`.

- Full EditMode: 1,074 total, 1,071 passed, three existing failures. All six new Home scene/geometry tests passed. The prior duplicate settings overlay failure now passes with explicit Editor lifecycle cleanup.
- Four Home renders (portrait, tall, tablet and wide) and two Sanctuary renders were produced by Unity; all four Home hosts and Sanctuary portrait were visually inspected.
- Full initial Editor PlayMode: 125 total, 117 passed, eight failures. This exposed the synchronous dock/modal input defect and one farm-to-Adventure test that still addressed the hidden Home CTA. Both were corrected. Two optional screenshot failures came from requesting native screenshot output in batch Editor mode. The camera capture case yields WaitForEndOfFrame, unsupported by that runner; a separate rune resource-name mismatch remains outside this change.
- Focused final native-input rerun: 8/8 passed, zero failures/skips, 256.9 seconds. This covers both new hub flows, farm modal Escape, native spring recovery and label fit, exhausted-skill retreat/recovery, the story's optional branches, and battle growth through collection into the next encounter. Optional player capture output was not requested from the batch Editor runner.
- Fresh source and scene review found no actionable issues after the modal synchronization fix. Protected-content verification is recorded in the final evidence receipt.

The three remaining EditMode failures are ScreenSpaceCameraSafeAreaFollowsItsRenderTargetAcrossPortraitAndWideResizes, SelectedLearnedMoveHighlightsItsCardAndSaveFailureRetainsTheChoiceForRetry, and TrainingRuneArtworkDoesNotLoadBattleEffectsOrAudioIntoHomeAndMap. Their messages match the recorded baseline. No tests were disabled or assertions weakened.

Physical Android installation, touch input, lifecycle behavior and performance require a device. Editor and artifact verification do not establish device results.
