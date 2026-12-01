# GodMon beginner experience

GodMon — The Awakening of the Divine follows one premise. The gods created Aevareth and their power took living form in Divine monsters. As elemental passages awaken, a new adventurer and their first companion discover the realms through exploration, collection, and battles. The campaign ends at Eclipse Eternum. Origin Realm connects the realms for Endless Adventure.

## Production flow

Character and starter selection continue to use the saved journey profile. A new journey plays five opening shots over 20 seconds. The fourth shot uses the chosen adventurer and starter. Elapsed playback and Skip use the same save checkpoint. An interrupted opening restarts from the first shot. A successful opening save can resume world entry without replaying the film.

Verdant Reach teaches movement on the course, through the actual motor and controls. The Trail Guide explains wild encounters, treasure, objectives, and navigation. The battle and capture lessons observe the real battle UI, legal skill use and capture attempts. A victory or capture can count toward the world's existing objectives. The chest presenter reads committed rewards. The boss invitation, unlock reveal, and optional Atlas guidance retain the existing route and travel authority.

Home teaches its own screens. Party guidance waits for a usable roster. Skill and stat guidance wait for their real availability. The player can browse items, rewards and draw odds without spending or claiming anything. The companion detail shared by Home and Codex remains the place to inspect learned skills, stats and evolution.

First arrivals use a short title card and a move of the authored course camera. A pending receipt is queued with successful first travel and acknowledged when playback finishes or the player skips. Previously visited worlds stay quiet. The campaign ending is presented from the earned Origin Realm unlock after the campaign gates are met. The ending and the existing unlock presentation have separate receipts.

## Authoring

- Edit the ordered shots in `Data/Adventure/JourneyOpening.asset` and `Data/Adventure/CampaignEnding.asset`. Each shot holds its duration, art layers, heading, caption, motion, and sound cue. Music uses existing game audio IDs.
- The shared `FirstJourneyExperience` prefab owns the opening, ending, world arrival and recovery controls. Apply **Tools → Aevareth → Project → Author Journey Cinematics** in a clean Editor to rebuild this prefab and bind the opening replay in Settings. Existing shot assets retain their Inspector values.
- In the World Map scene, expand the desired `WorldMapScreen` course entry to set arrival duration, camera offset, or cue. The world name, chapter, elemental icon and local environment come from the existing map and course.
- Apply **Tools → Aevareth → Platformer → Author Verdant Beginner Guidance** to update the Verdant movement bindings. Tune the lesson prompts and targets on the saved `VerdantCourse` prefab. Keep saved receipt IDs stable.
- Then apply **Tools → Aevareth → Platformer → Author Verdant Slide Gesture** (closed batch Editor with `AEVARETH_TEST_SESSION`). The slide lesson stops pointing the tap arrow, which points down, and demonstrates the swipe instead: a fingertip lands on `Slide Start`, sweeps to `Slide End` with a comet trail, and an arrow beyond the end shows the way. Move the two anchors on the saved `VerdantCourse` prefab to change the path (keep them level: the game slides on a horizontal drag), and tune timing, trail length and arrow reach on `TutorialSwipePresenter`. Reduced motion shows one still picture. **Tools → Aevareth → Project → Capture Slide Gesture** renders the loop on the saved HUD (graphics on, `AEVARETH_PREVIEW_DIR` outside `Assets`).
- Use the existing battle tutorial script, Home and management sequences, and Story Dialogue Catalog to edit the remaining lessons. See [Home tutorial](home-tutorial.md) and [World progression](world-progression.md) for their owners and activation conditions.

Settings → How to Play → Replay Opening starts the opening using the current saved character and starter. Replay Home Tutorial uses the separate Home rehearsal. Playback uses the existing mute and volume settings. Reduced motion holds camera and artwork positions, while reduced flashes remove the darker transition pulses.

## Validation

Run the native EditMode and PlayMode suites in a closed batch Editor with an explicit `AEVARETH_TEST_SESSION`. Run `FirstJourneySceneBuilder.AuthorCinematics` with graphics and set `AEVARETH_PREVIEW_DIR` to an output folder outside Assets to capture the opening, ending and recovery at portrait, tall phone, tablet, and wide sizes.

The November 28 verification passed 155 of 157 EditMode cases. The two baseline failures are the
retired Concord tower count in the music test and obsolete prefab overrides across nine course
scenes. Native PlayMode passed all 91 applicable cases from the first selection after targeted
reruns, plus five arrow placement cases. An optional onboarding capture case was skipped.

The native cases exercised the Verdant course through its unlocked passage, the final campaign
battles and Origin Realm, and Atlas travel through all 25 worlds followed by a return to the saved
campaign checkpoint. Raw results and captures are under `Logs/GodMonBeginner/`. Physical Android
play, device performance and subjective audio mixing remain unverified.
