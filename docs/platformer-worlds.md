# Platformer worlds and story ownership

The World Map remains the Atlas and navigation owner. All 25 worlds have an
independent saved course scene, template, Inspector-assigned map and enabled
Build Settings path in the `WorldMapScreen` course registry. Each course binds
to that owner after loading and supports every canonical map location. Unknown
saved checkpoints remain untouched and return to the Atlas.

The final three courses, chapter milestones and Origin's repeatable convergence
gate are described in [world progression](world-progression.md). The earlier
story and encounter inventories below describe retained content; the current
[exploration reset](exploration-reset.md) remains active.

Saved scenes and prefabs own fixed environments, platforms, artwork, particles,
parallax tiles, character sockets, HUD and controls. Runtime presenters bind
state and callbacks, move the camera and scenery, and show authored content.
`WorldSession` and `WorldProgress` retain combat, rewards, travel and persistence
authority. No top-down exploration presentation is reopened.

The shared `StoryDialogueView` presents conversations, encounter introductions,
treasure rewards and course notices. A wild introduction uses the monster's
front sprite at its current level. Acknowledging it starts the existing battle
transition. Cancelling leaves the activity unresolved; unavailable battles can
be retried. Treasure rewards commit before their dialogue appears, so dismissing
or revisiting a notice cannot grant them again.

## Worlds, scale and exploration

The [generated exploration inventory](exploration-inventory.md) lists the
campaign's saved location and encounter counts. A district is a named stretch of
an existing continuous course. The common default camera width in Unity units is
`360 + 132*i - 4*i*i`, where `i` runs from 0 to 9 in campaign order. The route
budget is `180 + 20i`. Authors can tune either value on the saved
`PlatformerAdventureView`. Optional branches use the remaining space.
Checkpoint travel sums the horizontal distance between required checkpoints,
including the shrine and passage. Motor travel measures the two-dimensional
path a player body followed to those same interactions with normal collision.
The motor can interact inside a trigger before reaching its center. Both
columns exclude optional excursions, combat time and conversation time.

| World | Width | Checkpoint travel | Motor travel | Districts | Local jobs | Extra story investigations |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Verdant Reach | 360 | 161 | 159.3 | 3 | 1 | 0 |
| Tideglass Coast | 488 | 183.3 | 195.1 | 3 | 1 | 0 |
| Emberfall Peaks | 608 | 196.8 | 207.1 | 3 | 1 | 0 |
| Zephyr Heights | 720 | 214.7 | 222.2 | 4 | 2 | 0 |
| Stormforge Reach | 824 | 232.6 | 244.8 | 4 | 2 | 1 |
| Frostveil Expanse | 920 | 254.1 | 268.3 | 4 | 2 | 1 |
| Dawnspire Sanctuary | 1008 | 273.2 | 284.8 | 5 | 3 | 1 |
| Umbral Hollow | 1088 | 286.2 | 298.2 | 5 | 3 | 1 |
| Venomfen Marsh | 1160 | 309.5 | 327.2 | 5 | 3 | 2 |
| Astral Reverie | 1224 | 322 | 339.2 | 6 | 4 | 2 |

The former refuge map IDs remain in saved journeys. Optional
residents, trainers and treasure occupy raised alcoves. Ascent shapes vary by world: tide-pool steps, basalt chimneys, cloudstone
aeries, conductive gantries, glacier shelves, sunstone terraces, moonroot
balconies, fungal causeways and constellation paths. Checkpoints have standable
support, and one-way ascent/return ledges preserve the normal platformer motor.

Verdant retains its existing course, story, artwork, actors, environments,
optional paths and atmosphere. Its previously authored western extension keeps
`heart-tree`, `root-warden` and `hidden-root` for Lanterns of Home. Tideglass's
historical `TideglassPlaceholder.prefab` filename and presenter identity remain
stable. Successor main-story routes extend east and regional optional paths
extend west, with boundary walls and bounded cameras. Shared player and HUD
prefabs retain movement, touch, portrait safe-area and pause behavior.

Each world has four treasure boxes and eight to twelve authored roaming Common
habitats alongside its other encounters. Each ordinary individual's
species is stable between approaches. Defeat or capture retires that individual
in the same save transaction as the battle result. Older completed stops keep
their completion even when the original outcome is unknown. One signed practice
reserve per world offers more native encounters on an in-range tap. Two separate
wildlife slots belong to Venomfen's medicine landing job. Accepting, abandoning
and resuming the job affects only those slots. The saved `Exploration Adventure`
branches use regional platform artwork, supported shelves and low obstacles.
Verdant Reach keeps the whole first-clear route, its four treasure boxes and
Titania's hidden refuge on one horizontal road. The old canopy walks and
climbing vines remain scenery. Four later optional wildlife habitats,
`roaming-wild-5` through `roaming-wild-8`, have active one-way steps leading
to supported shelf checkpoints. All four can be passed on the road.
`VerdantLinearCourseTests` checks the main route and these four approaches.
The compact layout is saved in the Verdant scene. The earlier Make Verdant
Reach Linear tool recognizes the compact layout and preserves its placements.

Regular Verdant arrivals now use the village checkpoint at x=-2.5; explicit
passage arrivals retain the western boundary entry. The first hunt's two wild
encounters sit nearby at x=5.5 and x=11.5. Including the first encounter's return
checkpoint, their normal walking distance is 15.4 units (about 5.1 seconds at the
shared walk speed), down from 227.85 units (about 76 seconds) from the old initial
spawn. Their actors and checkpoints move with the triggers;
encounter IDs, species, levels, rewards and objective requirements stay the same.
`VerdantCourseAuthoring.ShortenOpeningWalk` applies this narrow scene edit in a
closed batch Editor with a fresh test-session token.

The 2026-11-30 opening update passed 67 focused EditMode and two PlayMode checks,
including the walking budget, actor alignment, spawn choice, movement lessons,
separate passage arrival and unchanged save bytes during restoration. Three native
camera previews cover arrival and both opening encounters. Device testing was not run.

Verdant's saved scene owns its additive discoveries and character overrides;
the nine successor prefabs own theirs. The base Verdant prefab alone is not
the complete saved Verdant story course.

The shared player walks at 3 units/second, runs at 1.2 times walking speed and
jumps at 8.3 units/second. Inspector tuning exposes acceleration (32), braking
(48), coyote time (0.1 seconds), jump buffering (0.12 seconds) and maximum fall
speed (12). Disabled input clears buffered jumps; modal/focus interruption
requires held keyboard inputs to be released. Existing animator parameters,
checkpoints and fall recovery remain authoritative.

## Trainers, boxes and concise dialogue

The authored trainer locations contain four singles, 14 pairs, 30 triples and
76 four-member teams. Existing explicit rosters remain; progression-scaled native
Common reserves fill previously implicit teams. Battle party authority deploys
the next opponent and awards victory only after the full team falls. Legacy
single-opponent battle checkpoints still resume their original saved battle.

`PlatformerCoursePacingTests` measures trainer availability along the main
route. Optional trainers in the table become actionable before the Guardian
as the player advances the main story. Taking optional prerequisites can
open further one-time battles. The road column counts encounters along the
required route, where trainers and wildlife share the available space.

| World | Trainer nodes | Mandatory trainers | Optional trainers unlocked on first clear | Repeatable postgame trainers | Trainers on the first-clear road | Finite habitats on the first-clear road |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Verdant Reach | 14 | 0 | 2 | 4 | 1 | 3 |
| Tideglass Coast | 13 | 1 | 2 | 4 | 2 | 4 |
| Emberfall Peaks | 12 | 1 | 2 | 4 | 2 | 5 |
| Zephyr Heights | 12 | 1 | 2 | 4 | 2 | 6 |
| Stormforge Reach | 12 | 1 | 2 | 4 | 2 | 7 |
| Frostveil Expanse | 12 | 1 | 2 | 4 | 2 | 8 |
| Dawnspire Sanctuary | 12 | 1 | 2 | 4 | 3 | 9 |
| Umbral Hollow | 12 | 1 | 3 | 4 | 4 | 10 |
| Venomfen Marsh | 12 | 1 | 3 | 4 | 4 | 11 |
| Astral Reverie | 13 | 1 | 3 | 5 | 4 | 12 |

Each world uses one Trainer-trigger node for a story conversation. Verdant's
first mandatory encounter is wildlife. Across the ten courses, the longest
stretch between usable attractions on the required route is 18.9–24.4 units
per world. Road encounters become more varied through new habitats and
trainer tactics as required motor travel grows from 159.3 to 339.2 units.

Each world's four boxes reference its editable `TreasureRewardTable` under
`Data/Adventure/Treasure/`. Inclusive coin ranges progress from 35–65 to 80–119;
the first six worlds roll one item and the last four roll two. Weighted entries
use existing healing items and the world's elemental Prism, with quantities,
weights and coin limits exposed in the Inspector. The saved journey seed and
world/node identity give stable rolls across retries and reloads. Existing
completion and commerce claims commit coins, inventory, overflow and story
bonuses atomically. Already collected legacy boxes cannot claim again.

Every box now requires a deliberate short tap on its artwork within interaction
range. Walking into it, holding to move, swiping or touching a HUD control grants
nothing. Each world owns its elemental closed/opening/open artwork, idle motion,
glow, particles and synchronized sound. Saved chest artwork/animation and the shared `StoryDialogueView` show the
committed reward with icons and one acknowledgement. Larger story-bonus receipts
retain their complete text. The open chest remains visible and its trigger
becomes inactive. Routine template dialogue was shortened in 480 conversations
(7,743 words removed); custom conversations, story response evidence and Journal
records remain intact.

## Elemental artwork and characters

Each successor owns original fantasy anime environment, platform, terrain,
landmark, decoration and character artwork under
`Art/Worlds/Platformer/<World>/`. Coastal pearl and coral, volcanic basalt,
floating cloudstone, storm machinery, aurora ice, sunlit sanctuary stone,
moonlit hollow roots, luminous fen fungi and astral constellations have separate
art assets. They replace the former shared tinted terrain presentation.

Each successor has three saved parallax depths with distinct artwork: far,
middle and foreground. Three mirrored tiles per depth repeat horizontally.
The serialized horizontal camera-motion factors are 0.86, 0.58 and 0.25; vertical
response and framing are tuned separately. `PlatformerParallax` moves and wraps
the saved tiles smoothly. Transparent middle/foreground artwork leaves the far
sky visible. Verdant's existing scenery configuration is preserved.

Bottom edges. The Middle and Foreground strips are cut flat along their bottom
edge, so on tall phones (the camera's minimum horizontal span enlarges the view
on narrow screens) or when the camera drops, a hard line showed above empty space.
Seven original worlds (Tideglass, Emberfall, Zephyr, Stormforge, Frostveil, Umbral,
Astral) and all twelve additional worlds give each Middle and Foreground tile a
`Bottom Blend` child, built by
`tools/artwork/build_parallax_bottom_blends.py` from the tile's own bottom rows
(mirrored and progressively blurred, so the seam is invisible). A Middle blend
continues the world's own water, smoke, cloud or haze as an opaque mass behind the
terrain. The original Foreground blends fade to nothing. The twelve new courses
have deeper, solid Foreground bases below the original art, extending past the
lowest screen edge so their scenery no longer floats above visible sky. These
extensions do not change the terrain's walkable surfaces or the original art.
Dawnspire Sanctuary and Venomfen Marsh stand objects on a transparent bottom and
need none. `PlatformerParallax` mirrors a blend with its tile when it wraps. The
original environment sheets, tiles, factors and scrolling are unchanged; author the
children with `Tools/Aevareth/Project/Author Parallax Bottom Blends` (idempotent).
`ParallaxBottomBlendTests` and `ParallaxBottomsAreFinishedOnEveryAndroidPortraitAspectAndCameraHeight`
check the children, the seam pixels and coverage at 9:16 to 9:22.5 with the camera at
arrival and at its lowest. Camera previews were rendered at 540 wide in a graphics batch
Editor; no physical device was used. Generate only selected worlds with
`python tools/artwork/build_parallax_bottom_blends.py --worlds <world-id> ...`.
The original courses retain their previously documented Far-layer shortfall of
about 0.05 world units at the extreme 9:24 aspect.
`ParallaxBottomRuntimeTests` additionally checks the twelve new worlds at five
portrait aspects through 9:24, at arrival/lowest/highest camera positions and
through long travel, wrapping and reversal. Opposite-color camera clears with
only the Foreground visible verify that its base covers the lower screen edge.
The 2026-11-23 closed-batch checks passed 25 EditMode cases and two PlayMode
sweeps, including 720 new-world camera poses and 24 captured views. Repeating
generation and explicit authoring preserved all asset bytes. No Android device
was used.

The twelve additional courses have eight saved floating-platform trails each,
adding 46 one-way ledges per world. Four ascent, terrace and descent arrangements
rotate across regions, with broad landings and open ground beneath. Each region's
existing platform artwork keeps its proportions, and its measured painted tread
is aligned with its collider. The added ledges use the existing jump controls;
their first and last landings are low enough to enter from either direction.
Passages, checkpoints, the original low steps and the ground are preserved.

`Tools/Aevareth/Platformer/Author Additional World Floating Platforms`
(`PlatformerWorldSceneAuthoring.AuthorAdditionalFloatingPlatforms`) adds these
trails to the twelve saved course prefabs in a closed, clean batch Editor with
`AEVARETH_TEST_SESSION`. Existing trail groups are preserved on rerun; their
positions, widths, artwork and one-way collision settings remain Inspector-owned.
`AdditionalFloatingPlatformTests` checks saved bindings, painted treads and
passage clearance. `AdditionalFloatingPlatformRuntimeTests` uses the saved player
motor and isolated native Physics2D simulation to jump every landing in both
directions, return safely to ground and walk under each trail.
The 2026-11-23 checks passed 37 EditMode cases and the native PlayMode physics
sweep: 1,104 successful landing checks across 552 new platforms, plus 96 ground
approaches and 36 camera captures. Repeat authoring preserved every asset byte.
These are closed-batch native simulation and camera results; Android touch input
and physical-device performance were not tested.

Each successor has six regional identities: keeper, primary trainer, scholar,
witness, sentinel and secondary trainer. Each has a distinct chibi course sprite
and matching detailed dialogue portrait. Map speakers, world-story activities
and scoped dialogue entries agree on identity. Shared Lira appearances retain
their original artwork. Narrative events, choices, outcomes and quest IDs stay
under their existing owners; localized name substitutions update display text.

Generated PNG sources are retained unchanged. Named sprite regions and import
metadata remain editable, and `tools/artwork/world-art-manifest.json` records
provenance and source hashes. Android imports use ASTC 6x6, maximum texture size
2048, bilinear filtering, disabled mipmaps and non-readable textures. Three saved
atmosphere systems per successor have at most 12 particles each, with elemental
color and motion settings. These bounded assets and settings do not establish
measured Android frame rate, memory use or physical-device performance.

Selected residents walk short grounded patrols. Their interaction triggers
travel with them and their checkpoint anchors stay on the safe landing. Residents
pause for nearby players, open activities and reduced motion. Regional flight
slots animate four-frame sprites at different depths. All 22 saved courses have
ambient flying wildlife. The original ten flocks are preserved; the twelve
additional worlds use two regional bird/insect slots from the existing wildlife
and elemental flight atlases, available without story gates. Crossing flights
bound their parallax drift during long walks, reversals and jumps, then leave the
camera view before hiding for the next pass. Reduced motion hides flights, and
pause holds their timing. Retained orbit/landing slots with missing scenery
anchors use the crossing path. Flights, movement and scenery read progress
without writing to the journey file.

`Tools/Aevareth/Platformer/Author Missing Ambient Flights`
(`PlatformerWorldSceneAuthoring.AuthorMissingAmbientFlights`) adds only missing
flocks to the saved course prefabs in a closed, clean batch Editor with an
explicit `AEVARETH_TEST_SESSION`. Existing flocks, including Verdant's scene-owned
flock, are skipped. Artwork, animation strips, bodies, camera/course bindings and
flight timing remain editable in the Inspector.

2026-11-23 validation: all 22 saved-course binding cases passed. A native
PlayMode sweep checked both flight directions, long horizontal/vertical camera
movement, 9:16 and 9:24 views, wing frames, offscreen exits, pause and reduced
motion, and rendered 22 camera images with visible flight pixels. The broader
serialized-reference audit still reports the same 621 unresolved references as
the pre-change baseline. No Android device validation was performed.

## Boss encounters and progression

| World | Campaign boss opponent |
| --- | --- |
| Verdant Reach | Tuskroot |
| Tideglass Coast | Tideclaw |
| Emberfall Peaks | Pyrekit |
| Zephyr Heights | Zephmoth |
| Stormforge Reach | Voltalet |
| Frostveil Expanse | Snowlet |
| Dawnspire Sanctuary | Prismwyr |
| Umbral Hollow | Vesperbat |
| Venomfen Marsh | Venslug |
| Astral Reverie | Somni |

The existing `guardian` milestones use their saved node IDs and levels. Each of
these ten worlds keeps its original five active species. The other fifteen
worlds, including Aevareth Origin Realm, keep their existing single-species
pools. Additional boss challenges use a monster from the same pool. The
[roster removal](guardian-companion-rewards.md) covers Guardian and Legendary
families and their former capture or reward paths. Separate optional postgame
capture objectives still use existing native species.

Modern world completion requires its Guardian, chapter main activities and all
mandatory world quests. The successor checks its predecessor's Guardian and
story completion. Emberfall also retains the restored beacon, Lanterns
homecoming and Home-rest gates. Existing legacy victories and visited worlds
remain available without save-format changes. A nearby mouse or touch tap
activates a passage. Travel commits the milestone and both courses' landings
together before opening the destination course. The Home epilogue and postgame
require the full modern campaign. Unlock-notice acknowledgement retains its
existing retry semantics.

## Editor workflow and evidence

`RealmAdventureCatalog` remains the shared lookup. One editable `RealmWorldStory`
asset per world under `Data/Adventure/WorldStories` owns chapters, activities,
quests and challenges. Malformed or conflicting world records are excluded
without rewriting saved IDs or invalidating unrelated worlds.

Author one world at a time in a closed, clean Unity 6000.5.6f1 batch Editor with
fresh `AEVARETH_TEST_SESSION` and selected `AEVARETH_AUTHOR_WORLD` values.
`PlatformerWorldArtImport.ImportSelectedWorld` imports original atlases;
`PlatformerWorldSceneAuthoring.UpgradeWorldPresentation` updates the selected
saved course and encounter/dialogue bindings. `UpgradeAndCaptureWorld` combines
import, authoring and preview. `AuthorCampaignWorld` registers course scenes;
it does not rebuild an already completed hierarchy. Preserve asset GUIDs,
serialized identities, unsaved scenes and real player saves throughout.

`Aevareth.Editor.CampaignWorldAuthoring.Apply` updates selected existing courses
in campaign order. Set `AEVARETH_AUTHOR_WORLD` to a world ID, a comma-separated
selection, or `all`, and supply a fresh `AEVARETH_TEST_SESSION` in a closed batch
Editor. It applies pacing, wildlife, local activities, restoration and encounter
budgets, then reopens the saved course to check every map location binding.
Verdant stores its additions in the saved scene. Successors store theirs on the
existing course prefabs.

`PrepareExplorationPresentation` tunes the saved player/course motors and adds
the reward sockets to the existing dialogue prefab. `AuthorSelectedExploration`
adds a selected world's boxes, habitats, routes and Legendary presentation.
`RefineCampaignExploration` validates all ten and narrowly corrects the known
old raised-trigger height and undersized clue text. Existing authored extensions are preserved on rerun;
these tools never rebuild them on import, startup or Play Mode entry.

`PlatformerCampaignPreview.Capture` renders disposable 540x960 saved-scene/HUD
previews, including requested NPC, trainer, Guardian and secret locations, under
ignored `Logs/CampaignCompletion/Previews/<world>/`. It uses authored visibility
without progressing a journey. Native test receipts are under ignored
`Logs/WorldArtUpgrade/`; failed diagnostic receipts are not passing evidence.

Historical coverage: the 2026-11-03 graphics-enabled batch EditMode suite passed
2,500 cases. The 2026-11-05 ten-course integration passed 139 distinct EditMode
and 41 distinct PlayMode cases, plus 20 arrival/midpoint previews, before these
bespoke successor environments. See [storyline verification](storyline-verification.md#ten-course-integration-2026-11-05).

Historical elemental-upgrade checks, before the exploration extension
(Unity 6000.5.6f1, 2026-11-05):

- Verdant's preserved baseline passed 47/47 EditMode cases. Its course, scene,
  artwork, map and story remain unchanged from commit `155a77ab`. All 2,083
  protected monster artwork/metadata hashes match that baseline.
- Each successor passed four selected-world PlayMode checks after its final
  artwork revision: 36 successful test executions across nine worlds. They
  exercise real movement, pause, scrolling, supported ascents to a discovery
  and the hidden refuge, and fall/checkpoint recovery.
- The final focused EditMode batch passed 188/188, with no failures or skips:
  45 elemental-presentation cases, 25 saved course-binding cases, 92 campaign,
  reward, discovery, unlock and compatibility cases, and 26 existing audio cases.
  Receipt: `final-campaign-presentation.xml`.
- The final live integration passed 2/2 PlayMode cases: all ten Atlas courses
  load and resume their saved checkpoints, and a late Tideglass wild victory
  returns to the live course position with the new scenery depths covered.
  Receipt: `final-live-integration.xml`.
- Project-wide saved references and missing-script checks passed 2/2 in a
  separate batch using `-nographics`. Receipt: `final-project-references.xml`.
- The nine successor receipts contain 76 saved-scene portrait camera previews
  at 540x960. These are camera previews, not human-playthrough evidence.

Selected per-world receipts use these final tags: Tideglass `final` (plus
`encounters-v1`); Emberfall EditMode `final` and PlayMode `reachable-v2`;
Zephyr `transparent-v3`; Stormforge `border-final`; Frostveil `aligned-v3`;
Dawnspire `clear-v2`; Umbral `final`; Venomfen `contact-v4`; Astral `final`.
Earlier failed diagnostic receipts are superseded, not counted as passes.

The attempted full EditMode suite did not finish or produce an XML receipt.
D3D12 exhausted the local graphics-memory budget while the project-wide
reference test was loading assets. The focused graphics-enabled checks and
separate nonvisual reference run above passed; this is not a full-suite pass.

Authority journeys supply battle victories and verify progression/persistence;
selected PlayMode cases exercise actual input, physics, battles and returns.
These checks do not certify a full human campaign, measured 30-hour pacing,
exhaustive combat balance, Android/APK builds or physical-device performance.

## Exploration extension verification — 2026-11-05

Unity 6000.5.6f1 ran in closed batch Editors with fresh `AEVARETH_TEST_SESSION`
tokens. Receipts are under ignored `Logs/ExplorationOverhaul/`:

- `final-edit.xml`: 222 passed, zero failed. Includes saved content/bindings,
  trainer parties and legacy checkpoints, rewards and overflow, Legendary
  discovery/capture/defeat/rollback, story evidence and both campaign routes.
  Each route reloaded 1,806 committed steps and completed all ten Guardians,
  425 main activities and the Home epilogue. These authority journeys supply
  battle victories; they are progression/persistence evidence.
- `movement-play2.xml`: 21 passed. Real authored motor physics reached every
  one of the 1,414 saved checkpoints, all 40 boxes and ten canonical refuges
  without position writes or respawns during traversal. The harness drives
  isolated physics scenes and checks physical trigger overlap; it does not
  claim a human campaign or combat at every destination. Movement, buffered
  jumping, ledge forgiveness, touch, modal/focus release, pause and reveal audio
  controls also passed.
- `final-integration.xml`: 18 passed, zero failed, one skipped. Exercises all
  ten course loads/resumes, live trainer replacement, wild capture and collection
  reload, battle return, physical chest claim/reload and shared dialogue UI.
  Backdrop screen-orientation capture is explicitly skipped by its batch-mode
  guard and still requires a graphical player.
- Six `PlatformerAvatarTests` passed in `movement-play.xml`, including both
  playable characters, grounded NPC animation and persisted chest appearance.
  That initial diagnostic batch had five other failures; those were corrected
  and superseded by `movement-play2.xml`, not counted as passes.
- `final-references.xml`: both project-wide saved-reference and missing-script
  checks passed in a separate nonvisual Editor. Original serialized record IDs
  are retained across all ten prefabs and Verdant's scene. All 23 pre-existing
  modified/untracked files were preserved separately from these commits.
- Thirty saved-scene portrait previews (wild habitat, box and refuge in every
  world) were inspected at 540×960. Small clue text found in the first preview
  pass was enlarged through the guarded author. `clue-bindings.xml` repeats
  saved content/binding checks after this visual adjustment; `clue-previews.log`
  and `Logs/CampaignCompletion/Previews/receipt.json` identify the final images.

The trainer diagnostic additionally ran 744 seeded fights (solo and native
four-member parties across 124 trainer locations) without stalls. This supports
mechanical completion, not exhaustive combat balance or measured campaign pacing.
These historical checks cover the Editor build. The November 18 verification
below includes the subsequent Android package.

## Monster presentation

All courses now use the shared visible-body evolution policy described in
[monster-sizing.md](monster-sizing.md). Explicit authoring fits the 108 saved
monster sockets, clears their captions, and frames large encounters at their
actual checkpoints across portrait ratios. The camera and distant scenery
adjustments preserve terrain, interaction triggers, saved checkpoints and the
platformer motor. The sizing guide records its separate native validation.

## Falling Star story props (2026-11-13, removed)

Removed with the story on 2026-11-23; the exploration reset had already cleared the containers.

Each course now also holds a `Falling Star Story` container beside the existing scenery: a question-mark marker and
`PlatformerStoryProp`s. Props read saved story steps and show authored stages (art, solid colliders, tints); a blocked path in
Verdant Reach (dark vines) and Frostveil Expanse (ice wall) is a real collider, taller than the route planner's platform limit. Story
points no longer move the player: a place that story state keeps closed is inert and silent. See
[main-story.md](main-story.md).

## Exploration audit (2026-11-13)

A passage stays drawn after it is used, a fought creature never stays standing, plain waypoints and finished conversations save
quietly (no notice dialogue), a Guardian speaks its authored words before the battle prompt, and a solid story barrier lets a player
on its far side walk back through. See [exploration-audit.md](exploration-audit.md).

## Initial November 18 campaign verification

Unity 6000.5.6f1 ran the campaign checks in closed batch Editor sessions with
isolated journey files and preference keys. Across the initial and focused
reruns, 300 distinct current EditMode cases and 45 current PlayMode cases passed.
The receipts are in the local `Logs/AdventureExpansion/` directory.

- `campaign-state.xml` covers the mandatory journey, reloads after each step,
  optional interactions, older saves and the Home epilogue. `campaign-final-edit.xml`
  also checks the ten sets of discovery bindings, local payments and returning
  residents' greetings. All 1,474 pre-expansion location IDs remain present.
- `physical-courses.xml` covers a restored-world revisit. The normal motor
  physically reached the checkpoints for all 1,476 location IDs, including 40 treasure boxes and 10
  Legendary refuges, over 241,235 physics ticks. An independent PlayMode run
  opened the discoveries through their actual interactions and reloaded the
  rewards. The boardwalk, retreat, Atlas, Journal and next-world tests exercised
  the saved screens.
- In 1,748 of 1,792 neutral Verdant trials, the ordinary creature fell in two
  successful actions. All three starters won 32 of 32 seeded Oakwarden battles
  after spending the points earned on the mandatory route. Without allocating
  those points, Leafkit won 32, Aquafin 28 and Flampio 31. All nine successors
  passed their habitat trials. See [starter balance](starter-balance.md).
- The 114-actor Verdant course retained its renderer arrays through 128 stationary
  and walking samples. Repeated hierarchy queries in the comparison produced 256
  distinct arrays. The Editor's per-thread byte counter could not measure the
  calibration allocation, so this comparison reports array identity.
- The camera rendered 20 regional images at 540 × 960 and three boardwalk repair
  states at 540 × 1440. The local contact sheets are
  `Previews/campaign-camera-sheet.jpg` and `Previews/boardwalk-camera-sheet.jpg`
  beneath the receipts directory.

The signed ARM64 Android playtest contains 17 enabled scenes and targets API 36
with a minimum of API 26. Its receipt is
`build/AndroidPlaytest/Aevareth-adventure-20261118-cd5e7ae3.json`. The APK is
657,137,472 bytes, 1.21 MiB larger than the 655,871,557-byte starting build at
`ad561aed`. Android's signing tool verified the package. ADB reported no attached
device, so on-device frame timings, memory, thermal behavior and touch feel
remain unmeasured.

## Regional exploration update

Verdant's direct story road offers three finite wild encounters. Each successor
adds one, reaching twelve in Astral. One-time activity coins come from a
single reward owner. The celebration's regional Prism supply grows with the
number of districts. Finishing Astral's celebration brings a mandatory-only
solo companion to the level cap after the Guardian battle.

Early relief and Guardian restoration have separate saved stages. The shelter
can vent smoke while Emberfall's distant kilns are still dark. The wind organ,
restored clinic intake and completed Orrery each use their own artwork and
motion. Optional workers and repaired structures also read the saved local
job. The regional questions, characters and jobs are listed in the
[Falling Star chapter guide](main-story.md).

The regular adventure playtest uses the separate Android package
`com.aevareth.monster.adventure.test`. The device guide covers the two-phone
comparison and the first-time Verdant playthrough. [Android device verification](adventure-android-performance.md)

Unity PlayMode checks exercised the ten Guardians, revisited the 22 local
jobs after reloading, and followed the same saved journey through all nine
Atlas handoffs. Four portrait aspect ratios and eight motion poses per
region produced 320 comparisons against diagnostic camera backgrounds.
The route planner reused its search memory across 12,288 searches on the
desktop host. The measured allocation fell from 3,342,336 bytes to zero.
The allocation probe measures the planner alone.

The local verification report in `Logs/AdventureCompletion/verification-report.html`
lists each requirement, world and test receipt. It distinguishes authored
content and Unity checks from human pacing and physical Android measurements.

## Ground contact audit (2026-11-19)

A read-only Unity inspection of the ten saved course scenes recorded 2,730
terrain and platform boxes and 1,488 actor renderer entries. The audit compared
the painted walking surfaces with their colliders and inspected camera views
at the affected crossings and elevations.

- Verdant Reach seats five waymarkers on decorative shelves and aligns all
  20 walkable discovery treads with their colliders. Four more waymarkers sit
  on those raised treads.
- Tideglass Coast aligns the planks below the coral. Stormforge Reach aligns
  the stone below the railings. The existing artwork manifest records both
  calibrations for future authoring.
- Frostveil Expanse seats 17 snow altars on the road. The Verdant witness and
  Tideglass's Rowan now use their existing ground anchors after the sprite
  replacements. Resident sprite swaps preserve their ground contact.
- The chibi's grounded animation and footstep effects now require a real
  supporting contact. The motor still uses its existing ground lookahead for
  jump buffering, coyote time, automatic jumps and slides.

The saved scene and prefab comparison verified vertical artwork offsets in
four authored assets. It also verified the original serialized objects,
colliders, triggers and checkpoints. The scoped Unity PlayMode runs reached
all 1,476 location IDs through 766 jumps and 241,435 physics ticks, including
40 treasure stops and ten Legendary refuges. Ten additional first-clear cases
checked mandatory roads and returns from optional elevations.

| Check | Passed | Local receipt |
| --- | ---: | --- |
| Saved scene, binding, support and framing checks | 99 | `saved-bindings-final.xml` |
| Chibi movement, terrain, ladders and story gates | 18 | `movement-final.xml` |
| Saved course traversal with rendered contact evidence | 20 | `traversal-grounded.xml` |

The receipts are under `Logs/ExplorationGrounding-20261119-185042/`.
`PlayModeGrounded/` contains 100 native PNGs at 540×960 and 540×1200. Each
world has standing, walking and running poses at arrival and settled frames
near its Guardian and Legendary refuge. `ContactSheets/` includes close-ups
and `grounding-poses.tsv`, which records the sprite, speed and supporting
collider for each frame. `Residents/` and `Scenery/` hold the affected
locations' before-and-after camera previews. The portrait renders use the
Unity desktop Editor at Android aspect ratios. Physical Android hardware was
outside this audit.

## Contact triggers for encounters, 2026-11-30

Wild monsters, trainers, guardians and canon (story) NPCs now start when the player walks into them; the tap is gone for
those. Only chests, passages, Legendary reveals, the practice-reserve sign and non-canon NPCs still need a deliberate tap in
range. The rule lives in one place, `MapNodeDefinition.RequiresTap` (`Treasure`, or `Npc` without `IsStory`).

- **Runtime:** unchanged. `PlatformerStoryPoint` already activates any point whose `RequiresTap` is false from
  `OnTriggerEnter2D/Stay2D`; the trigger box is 1.4 by 2.2 units, so the player has to touch the monster or trainer. After a
  battle the player returns to the checkpoint beside the trigger and retriggers only after leaving and re-entering it
  (`SuppressReturnUntilExit`). `ContainsTap` rejects non-tap points, so leftover `_tapTargets` entries and `_tapArtwork`
  bindings are inert and were kept.
- **Saved data:** 776 `_tapToInteract` flags were turned off in the 25 platformer scenes and 24 course prefabs (601 wild,
  150 trainer, 25 guardian). 105 stay on (104 chests, 1 non-canon NPC). Only those flag lines changed.
- **Authoring:** the guardian (`Campaign`), gameplay population (`Population`) and habitat (`LandDragonicMythic`) authoring
  now write `_tapToInteract = node.RequiresTap`, so a rebuild keeps the rule.
- **Tests:** `AutomaticEncounterTriggerTests` checks the rule and that every saved story point in every course agrees with
  its node (8 + 49 cases, all pass). PlayMode `WildHabitatStartsItsEncounterWhenThePlayerWalksIntoItWithoutATap` and
  `GuardianChallengeOpensWhenThePlayerTouchesItsAuthoredTrigger` walk the real player into the trigger (standing near does
  nothing; touching starts the encounter) and pass in a graphics batch Editor. Their saves carry
  `campaign-legacy-access:terra-crown-badlands`, because Terra is locked until Verdant's boss is beaten. Assertions that
  expected a tap (`MonsterFamilyUpdateTests`, `PlatformerWorldSceneBindingTests`, the Verdant pilot walk helper) now expect
  contact.
- **Not verified:** touch feel on a device. A monster or trainer standing on the main route now starts its fight when
  touched; spacing and jump clearance were not retuned.
