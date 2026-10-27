# First journey onboarding

Delivered 25 October 2026 for Aevareth: Monster Realm, on the existing Gilded
Sigil presentation. This flow supersedes the older title-first fresh startup.

## Player flow

New saves launch directly into Character Selection. Saving the adventurer commits
the identity before Starter Selection opens. Saving the starter commits that
first bond before the existing World Map scene loads. Its loading overlay uses
the exact onboarding background sprite, a horizontal progress bar tied to Unity's
async operation, a moving highlight and a short completion fade.

After loading settles, ?The lantern road? presents a stationary illustrated
prologue using the existing parchment, teal, gold and fantasy artwork. The full
34-word introduction is readable immediately. Continue is available immediately;
otherwise it advances after at most eight active seconds. Reduced Motion uses
the same stationary composition. Focus loss, application pause and an inactive
owner suspend the clock. Existing audio preferences remain authoritative.

Character Selection lifts the name, age and Save & Continue controls above the
visible software keyboard and restores the original layout when it closes.
Reported keyboard geometry is used first; Android's empty-area fallback requires
a visible keyboard and a focused identity field. Hardware keyboard focus alone
does not move the form. Starter Selection provides minimal native left/right
chevrons with generous transparent touch targets, bounded to the first/last card.
They change only the unsaved draft; Begin Together retains confirmation authority.

On successful story completion, the player enters Verdant Reach's existing
exploration field automatically. Lira introduces the first bond, trail travel,
encounters, Home recovery and the Codex in four saved dialogue pages. The last
button releases normal gameplay. This tutorial does not complete quests, grant
rewards, move battle state or alter the world's existing story events.

Returning established saves resume their saved exploration through the existing
world-session return mechanism. Completed choices, the introduction and the
tutorial do not replay. The title remains reachable through Settings. The saved
avatar opens read-only identity information rather than reopening selection.

## Checkpoints and recovery

`JourneyProfile` schema 3 adds `onboardingStage` and `tutorialPage` to the existing
profile file. Stages are CharacterSelection (0), StarterSelection (1),
Introduction (2), Tutorial (3) and Complete (4). Only a successful profile write
advances the saved checkpoint. The existing atomic replacement and recovery
backup mechanism is retained. Unsupported or unreadable profiles are preserved
and cannot be overwritten by the onboarding UI.

Restarting before a confirmation discards only the unsaved draft. Restarting
after saving the adventurer opens Starter Selection; after saving the starter it
replays the unfinished introduction. Restarting during the tutorial restores its
last saved page; after its final commit it resumes normal gameplay. A failed
selection save leaves that choice screen available. World initialization, story
completion and tutorial write failures expose a retry without repeating saved
selections. Stale and same-frame duplicate acknowledgements cannot skip a page.

Legacy schema 1/2 saves with both choices are treated as completed onboarding in
memory, preserving their original bytes until a later explicit profile save.
Partial legacy saves continue from the missing stage. A legacy saved adventurer
without details can repair those details while retaining its original identity.
The existing world/collection ownership API deduplicates the starter and captured
species; onboarding does not insert another collection record.

## Components and authoring

`JourneyStartup` centralizes existing scene paths and saved routing. `AppRoot`
owns immutable committed profiles. `FirstJourneyFlow` gates map input while the
independent overlay is active and restores the previous gate values/focus on
completion or destruction. The story, projected text, starfield and tutorial are
separate reusable components. The two Resources prefabs remain editable Unity UI.

`FirstJourneySceneBuilder.BuildAndRender` explicitly authors only
`GildedLoading.prefab` and `FirstJourneyExperience.prefab` in the disposable
CodexValidation/AevarethExplorationValidated project. It refuses modified loaded
scenes, restores the validation scene setup and never runs on asset import. The
Gilded builder delegates loading authoring to this shared builder. Existing scene
files and all seven build indices remain unchanged.

Story copy adapts the existing Concord, lantern-road, Lira and Mira lore. All
illustrations, fonts, parchment and button art are existing project content; the
former starfield and perspective text remain preserved but inactive; the current
prologue uses stationary native uGUI and existing illustrations. No new paid or generated
art, video package or gameplay dependency is introduced. The ten elemental worlds
and Land's existing Grass enum/save identity are preserved.

## Historical native previews (25 October)

These are Unity-rendered states, not image mockups. Tutorial authoring previews
use the existing exploration painting as a fixture; runtime overlays the actual
existing field.

- [Loading](ui/first-journey-2026-10-25/01-loading.png)
- [Opening title](ui/first-journey-2026-10-25/02-opening-title.png)
- [Perspective story](ui/first-journey-2026-10-25/03-opening-crawl.png)
- [Reduced Motion story](ui/first-journey-2026-10-25/04-opening-reduced-motion.png)
- [Welcome tutorial](ui/first-journey-2026-10-25/05-tutorial-welcome.png)
- [Final tutorial](ui/first-journey-2026-10-25/06-tutorial-finish.png)

## Historical validation (25 October)

- Focused profile, persistence and authored-presentation checks: 70/70 passed.
- Full EditMode: 1,247/1,258 passed, zero skips. The remaining 11
  `ReferenceBattleHudTests` failures exactly match the committed Sigil baseline;
  no new EditMode failure was introduced.
- Thirty-two unique onboarding journeys pass across the final native runs,
  including the full default cinematic, native pointer/keyboard/gamepad/touch,
  permanent selections, every saved stage, page restart, duplicate callbacks,
  reduced motion, loading animation, loading-boundary durability and write-error
  recovery. Loading interruption is checked by reading the committed file before
  the first loading frame and reconstructing the app from those exact bytes;
  these are native in-process restart fixtures, not OS process-kill tests.
- The 28-case gameplay regression batch passed 24 cases, including the corrected
  double-confirm fixture and 23 existing gameplay journeys. Four older tests
  expect a black map backdrop or the removed Companions launchers. All four were
  rerun against unchanged committed `1e58ba1` code in the disposable project and
  failed with identical messages. Current Home-artwork training, collection,
  Codex, recovery, navigation, battle, progression, audio and reduced-motion VFX
  checks passed. No new native gameplay regression remains in this tested set.
- Explicit resource authoring exited 0. Latest source compiled in Unity without
  C# errors. All original metadata, canonical monster content, gameplay data,
  packages, project settings, scenes and build indices are preserved. Main
  application uses a bounded 51-file manifest with backups and hash verification.

Exact XML/logs and the application receipt are under
`Logs/FirstJourney/2026-10-25/`: `edit-feature-green`, `edit-full`,
`play-onboarding-2`, `play-regression`, `play-baseline`, `play-loading-boundary`,
`play-review-green`, `delivery-manifest.json` and `verification.json`. The full
onboarding batch initially passed 30/31; its one failure counted all pre-existing
backup files as new saves. The assertion now compares against its initial backup
snapshot and passes in `play-regression`, without a product change. Earlier red
tests, the interrupted first native batch and corrected recovery/render failures
are retained as evidence and are not counted as passes.

All authoring and native tests use the disposable validation project and its save
identity, never the player's saves or the main Editor's scene. Portrait previews
cover 1080x1920 and 1080x2400; tablet and wide previews cover 1536x2048 and
1920x1080, six states each. Source review has no outstanding finding after two
native recovery regressions were reproduced and corrected.

The main Editor's post-copy compilation, a release player build and physical
device testing remain unverified. Responsive renders establish layout behavior,
not hardware-specific performance or platform filesystem guarantees.

## Onboarding presentation refresh, 27 October 2026

The original eight-second stationary prologue and immediate Continue replace the
former long perspective crawl. Existing uGUI Text, profile/world schemas, saved
identity/first bond, loading resource and tutorial behavior remain unchanged.
The intro-only builder edits the existing prefab: its original metadata/GUID,
flow binding bytes and all 47 tutorial objects are preserved. No scene was rebuilt.

The name/age form now avoids the software keyboard, keeps readable field text and
restores its exact placement/font settings after closure, blur or disable. Minimal
starter chevrons use native geometry, independent of decorative font coverage,
with 48-logical-pixel targets at 360-wide portrait. Bounds and loading state gate
the controls. Clicking changes the draft and scroll focus; it never confirms or
writes a profile.

Current native previews: [prologue](ui/onboarding-refresh-2026-10-27/introduction.png),
[keyboard obstruction simulation](ui/onboarding-refresh-2026-10-27/keyboard-simulation.png),
[starter arrows](ui/onboarding-refresh-2026-10-27/starter-arrows.png).
The dark keyboard region is an injected layout fixture, not an OS keyboard capture.

Validation in the disposable project: 109/109 focused EditMode checks and 16/16
native onboarding cases passed with zero failures/skips/inconclusive cases.
After the final chevron geometry change, its native click/draft/save-boundary case
passed again (1/1, Unity exit 0); this is included in the 16 distinct cases.
The native cases cover actual typing, pointer/touch confirmation, draft-only arrow
navigation, permanent selections, short automatic/Continue entry, pause/resume,
restart, failed-save retry, reduced motion and tutorial persistence/duplicate events.
The final 20 arrow frames and 40 introduction/character frames form the accepted
60-frame matrix across 360x640, 720x1280, 1080x1920, 1080x2340 and 1080x2400.
Earlier text-glyph arrow captures were rejected because the hints were not visible;
mesh existence alone was insufficient. The final native-geometry captures are
visually checked. All 1,436 protected inputs, including 1,278 canonical monster
files, are unchanged. Exact evidence is under `Logs/OnboardingRefresh/2026-10-27/`:
`gameplay.xml`, `accepted-gameplay.xml`, `accepted/`, `final/`, `intro-resource-preservation.json`,
`intro-application.json` and `protected-verification.json`.

No player saves or active main scene were used for validation. No new APK/release
build, physical Android keyboard test or main Editor post-copy compilation is
claimed by this refresh. The existing release APK predates these presentation changes.
