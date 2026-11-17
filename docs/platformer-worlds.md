# Platformer worlds and story ownership

The World Map remains the Atlas and navigation owner. All ten worlds have an
independent saved course scene, template, Inspector-assigned map and enabled
Build Settings path in the `WorldMapScreen` course registry. Each course binds
to that owner after loading and supports every canonical map location. Unknown
saved checkpoints remain untouched and return to the Atlas.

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

The campaign contains 1,414 map locations and retains 785 activities, 95 quests,
51 challenges and 425 main activities. Each successor adds one optional canonical
Legendary location. Existing quest, activity, monster, world and location IDs
remain stable. Width means the saved following-camera bounds in Unity units;
these course widths already increased through the campaign and are preserved.

| Order | World | Locations | Main activities | Course width | Raised discoveries |
| --- | --- | ---: | ---: | ---: | ---: |
| 1 | Verdant Reach | 110 | 29 | 578.1 | None (linear road) |
| 2 | Tideglass Coast | 114 | 32 | 880 | 8 |
| 3 | Emberfall Peaks | 132 | 35 | 1008 | 12 |
| 4 | Zephyr Heights | 138 | 38 | 1056 | 14 |
| 5 | Stormforge Reach | 141 | 41 | 1080 | 16 |
| 6 | Frostveil Expanse | 147 | 44 | 1128 | 18 |
| 7 | Dawnspire Sanctuary | 150 | 47 | 1152 | 20 |
| 8 | Umbral Hollow | 156 | 50 | 1200 | 22 |
| 9 | Venomfen Marsh | 159 | 53 | 1224 | 24 |
| 10 | Astral Reverie | 167 | 56 | 1288 | 26 |

Raised-discovery counts exclude each successor's additional hidden Legendary
refuge. Existing optional NPC, trainer and treasure interactions occupy these
alcoves. Ascent shapes vary by world: tide-pool steps, basalt chimneys, cloudstone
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

The exploration extension adds 27 boxes and 60 visible native Common habitats
to the retained treasure locations. Each world has four boxes and a width-scaled
set of four to eight new replayable habitats: one near arrival and the remainder
on optional raised branches. Existing wild encounters remain. Saved `Exploration Adventure` branches use each world's
platform artwork, short ascents, supported shelves and low route obstacles.
Verdant Reach is one linear, horizontal road. Its floating platforms, vines and
raised walks remain as scenery only: their colliders, platform effectors and
climb volumes are disabled, so nothing can be stood on or climbed. Every story
stop, checkpoint, treasure box, wild habitat and the hidden Kodorei trigger sits
on the ground road, and the quest medallion points straight at the next location.
`VerdantLinearCourseAuthoring` (Tools > Aevareth > Platformer > Make Verdant Reach
Linear) applies this explicitly and idempotently; `VerdantLinearCourseTests`
verifies it.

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

The 124 trainer locations contain four singles, 14 pairs, 30 triples and 76
four-member teams. Existing explicit rosters remain; progression-scaled native
Common reserves fill previously implicit teams. Battle party authority deploys
the next opponent and awards victory only after the full team falls. Legacy
single-opponent battle checkpoints still resume their original saved battle.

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
Seven worlds (Tideglass, Emberfall, Zephyr, Stormforge, Frostveil, Umbral, Astral)
now give each Middle and Foreground tile a `Bottom Blend` child, built by
`tools/artwork/build_parallax_bottom_blends.py` from the tile's own bottom rows
(mirrored and progressively blurred, so the seam is invisible). A Middle blend
continues the world's own water, smoke, cloud or haze as an opaque mass behind the
terrain; a Foreground blend fades to nothing so it never covers a platform.
Dawnspire Sanctuary and Venomfen Marsh stand objects on a transparent bottom and
need none. `PlatformerParallax` mirrors a blend with its tile when it wraps. The
original environment sheets, tiles, factors and scrolling are unchanged; author the
children with `Tools/Aevareth/Project/Author Parallax Bottom Blends` (idempotent).
`ParallaxBottomBlendTests` and `ParallaxBottomsAreFinishedOnEveryAndroidPortraitAspectAndCameraHeight`
check the children, the seam pixels and coverage at 9:16 to 9:22.5 with the camera at
arrival and at its lowest. Camera previews were rendered at 540 wide in a graphics batch
Editor; no physical device was used. The Far painting still ends about 0.05 world units
short of the view's lower edge at an extreme 9:24 aspect; that is unchanged.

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

## Guardians, hidden Legendaries and progression

| World | Final Ancient Guardian | Hidden Legendary |
| --- | --- | --- |
| Verdant Reach | Oakwarden | Kodorei |
| Tideglass Coast | Abysswarden | Selendra |
| Emberfall Peaks | Emberwarden | Fengyra |
| Zephyr Heights | Galewarden | Garuvia |
| Stormforge Reach | Stormwarden | Raijun |
| Frostveil Expanse | Glacierwarden | Skadyr |
| Dawnspire Sanctuary | Dawnwarden | Simuriel |
| Umbral Hollow | Duskwarden | Sphyris |
| Venomfen Marsh | Thornwarden | Naginara |
| Astral Reverie | Mindwarden | Quetzelle |

Canonical Ancient Guardians occupy the existing final `guardian` node at its
authored battle level and permanent fifth form. Authoritative victory awards
the Guardian once at level one. Collection capacity is checked before battle;
the reward and victory share the existing save transaction. A completed node
remains available for an unclaimed canonical Guardian reward. Known original
species in older checkpointed Guardian battles resume as saved without rewriting
the checkpoint; completing that battle leaves the canonical reward available.

Each hidden Legendary is optional and requires the existing `wild-ruins`
milestone. Successor refuges require elevated exploration; Verdant's Kodorei
refuge is found by walking the ground road. Legendary encounter and acquisition levels remain one.
Prism capture requires exactly 1 HP; Ancient Guardians cannot be Prism-captured.
Existing postgame native-species investigations remain separate and unchanged.

Every canonical refuge owns an elemental hiding object with intermittent
concealed eyes, blinking, ambient motion and occasional stronger trembling.
A deliberate nearby tap starts strong shaking, brighter eyes and an elemental
particle/audio reveal before the existing encounter presentation. Proximity
never starts an encounter. Discovery commits before presentation. Losing or retreating allows another attempt; defeat or
capture permanently closes the encounter. Existing ownership and retained
experience also prevent reacquisition after release. Discovery, defeat and
capture use existing story-flag storage without changing the save format.
See [elemental discoveries](elemental-discoveries.md) for authored owners,
explicit tools, animation tuning and validation evidence.
Capture resistance is 3 for new encounters; interrupted saved battles retain
their saved combat parameters. The exactly-1-HP requirement, native Prism,
level-one acquisition, Ancient rewards and Rare Shop rules remain intact.

Modern world completion requires its Guardian, chapter main activities and all
mandatory world quests. The successor checks its predecessor's Guardian and
story completion. Emberfall also retains the restored beacon, Lanterns
homecoming and Home-rest gates. Existing legacy victories and visited worlds
remain available without save-format changes. Passages record their milestone
and return to the Atlas. The Home epilogue and postgame require the full modern
campaign. Unlock-notice acknowledgement retains its existing retry semantics.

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
There is no Android build, physical-device, subjective audio audition or full
human-playthrough claim for this extension.

## Monster presentation

All courses now use the shared visible-body evolution policy described in
[monster-sizing.md](monster-sizing.md). Explicit authoring fits the 108 saved
monster sockets, clears their captions, and frames large encounters at their
actual checkpoints across portrait ratios. The camera and distant scenery
adjustments preserve terrain, interaction triggers, saved checkpoints and the
platformer motor. The sizing guide records its separate native validation.

## Falling Star story props (2026-11-13)

Each course now also holds a `Falling Star Story` container beside the existing scenery: a question-mark marker and
`PlatformerStoryProp`s. Props read saved story steps and show authored stages (art, solid colliders, tints); a blocked path in
Verdant Reach (dark vines) and Frostveil Expanse (ice wall) is a real collider, taller than the route planner's platform limit. Story
points no longer move the player: a place that story state keeps closed is inert and silent. See
[falling-star-story.md](falling-star-story.md).

## Exploration audit (2026-11-13)

A passage stays drawn after it is used, a fought creature never stays standing, plain waypoints and finished conversations save
quietly (no notice dialogue), a Guardian speaks its authored words before the battle prompt, and a solid story barrier lets a player
on its far side walk back through. See [exploration-audit.md](exploration-audit.md).
