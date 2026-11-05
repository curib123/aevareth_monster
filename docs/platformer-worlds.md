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

The campaign contains 1,347 map locations and retains 785 activities, 95 quests,
51 challenges and 425 main activities. Each successor adds one optional canonical
Legendary location. Existing quest, activity, monster, world and location IDs
remain stable. Width means the saved following-camera bounds in Unity units;
these course widths already increased through the campaign and are preserved.

| Order | World | Locations | Main activities | Course width | Raised discoveries |
| --- | --- | ---: | ---: | ---: | ---: |
| 1 | Verdant Reach | 104 | 29 | 578.1 | Existing paths retained |
| 2 | Tideglass Coast | 109 | 32 | 880 | 4 |
| 3 | Emberfall Peaks | 125 | 35 | 1008 | 6 |
| 4 | Zephyr Heights | 131 | 38 | 1056 | 8 |
| 5 | Stormforge Reach | 134 | 41 | 1080 | 10 |
| 6 | Frostveil Expanse | 140 | 44 | 1128 | 12 |
| 7 | Dawnspire Sanctuary | 143 | 47 | 1152 | 14 |
| 8 | Umbral Hollow | 149 | 50 | 1200 | 16 |
| 9 | Venomfen Marsh | 152 | 53 | 1224 | 18 |
| 10 | Astral Reverie | 160 | 56 | 1288 | 20 |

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
milestone. Successor refuges require elevated exploration; Verdant retains its
existing Kodorei canopy. Legendary encounter and acquisition levels remain one.
Prism capture requires exactly 1 HP; Ancient Guardians cannot be Prism-captured.
Existing postgame native-species investigations remain separate and unchanged.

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

`PlatformerCampaignPreview.Capture` renders disposable 540x960 saved-scene/HUD
previews, including requested NPC, trainer, Guardian and secret locations, under
ignored `Logs/CampaignCompletion/Previews/<world>/`. It uses authored visibility
without progressing a journey. Native test receipts are under ignored
`Logs/WorldArtUpgrade/`; failed diagnostic receipts are not passing evidence.

Historical coverage: the 2026-11-03 graphics-enabled batch EditMode suite passed
2,500 cases. The 2026-11-05 ten-course integration passed 139 distinct EditMode
and 41 distinct PlayMode cases, plus 20 arrival/midpoint previews, before these
bespoke successor environments. See [storyline verification](storyline-verification.md#ten-course-integration-2026-11-05).

Final elemental-upgrade checks (Unity 6000.5.6f1, 2026-11-05):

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
