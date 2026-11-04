# Platformer worlds and story ownership

The World Map remains the Atlas and navigation owner. Each available course is
an authored scene referenced by the `WorldMapScreen` course registry, with an
Inspector-assigned map, template and enabled Build Settings scene path. The
course presenter binds to the current World Map owner after loading. Course
scenes own their presentation; they do not create their fixed screen trees at
runtime.

The World Map's authored `StoryDialogueView` presents platformer conversations,
encounter introductions, chest rewards and course notices. A wild encounter
shows the encountered monster's front sprite at its current level; acknowledging
the dialogue starts the existing battle transition. Trainer and guardian prompts
also use the shared panel, following any authored trainer conversation. Cancelling
an encounter leaves its activity unresolved, and unavailable battles can be
retried from the dialogue. A companion that cannot battle can return Home to
recover. Chest rewards remain committed by the existing session before their
dialogue is shown, so dismissing or revisiting the notice cannot grant them again.

All ten worlds have independent course scenes, saved templates, Atlas entries
and enabled Build Settings paths. Each course supports every canonical map
location, including main-story stops, required quests, regional side stories,
guardians, treasures and postgame returns. Unknown future saved checkpoints
remain untouched and return to the Atlas.

| Order | World | Map locations | Main story activities | Modular chapter |
| --- | --- | ---: | ---: | --- |
| 1 | Verdant Reach | 104 | 29 | The Refuge Beneath the Roots |
| 2 | Tideglass Coast | 108 | 32 | The Harbor That Remembers |
| 3 | Emberfall Peaks | 124 | 35 | A Hearth for Every Refuge |
| 4 | Zephyr Heights | 130 | 38 | The Wind Organ's Promise |
| 5 | Stormforge Reach | 133 | 41 | The Current We Share |
| 6 | Frostveil Expanse | 139 | 44 | Shelters of the Long Aurora |
| 7 | Dawnspire Sanctuary | 142 | 47 | The Garden Without Walls |
| 8 | Umbral Hollow | 148 | 50 | Names for the Patient Watch |
| 9 | Venomfen Marsh | 151 | 53 | Medicine in the Living Fen |
| 10 | Astral Reverie | 159 | 56 | The Memory That Holds the Concord |

Verdant retains its existing course, actors, optional raised paths and atmosphere.
Its western regional extension adds the missing map locations, including
`heart-tree`, `root-warden` and `hidden-root` for the Lanterns of Home chain.
Tideglass upgrades its original template in place; its historical
`TideglassPlaceholder.prefab` filename and presenter identity remain stable.
The other eight templates are independent assets. Their ordered story route
extends east, while optional regional locations extend west. Each has continuous
walkable ground, boundary walls, a bounded following camera, optional one-way
raised platforms, location labels and authored actors. Shared player and HUD
prefabs retain the existing movement, touch, safe-area and pause behavior.

The courses reuse existing frontal scenery and sprite assets rather than the
retired top-down exploration artwork. Tideglass uses its coastal background and
terrain; the eight later courses use their corresponding elemental backgrounds
and tinted shared terrain. Venomfen uses the existing grass terrain. These are
shared terrain textures, not eight newly painted terrain sets. Designers can
adjust the saved course scenes and prefabs directly in the Inspector.

Verdant's guardian encounter uses Oakwarden at the node's authored battle
level and fifth form. An authoritative victory awards it at level one once;
collection capacity is checked before battle, and the reward and victory share
the save transaction. A previously completed guardian remains available for an
unclaimed Oakwarden reward. An older checkpointed Tuskroot guardian battle
resumes with its saved opponent and leaves Oakwarden available afterward.

The course also has a hidden Kodorei encounter above the ground path, available
after `wild-ruins` is completed. Kodorei starts at level one; Legendary Prism
capture requires exactly 1 HP. These encounters use the existing battle and
save owners, and registering more monsters does not open unfinished courses.

On 2026-11-03, the graphics-enabled Unity 6000.5.6f1 batch EditMode suite
passed 2,500 tests. Focused PlayMode runs exercised the guardian encounter and
legacy rematch, a Kodorei jump and retreat, a wild battle return, and seven
Codex, party and commerce journeys. Saved bindings and sprite framing were
checked in native EditMode tests. These are Editor test results; a player build,
camera preview of the guardian visual and physical devices were not verified.

The original `RealmAdventureCatalog` remains the shared lookup used by the
existing session and UI. Its `World Stories` references point to one editable
asset per world under `Assets/_Aevareth_Monster_Realm/Data/Adventure/WorldStories`.
Each asset owns its chapter, activities, quests and challenges and records the
stable world ID. Historical catalog ordering is retained; new records not in the
historical order are appended. Story assets contain IDs, not references to other
worlds' environment artwork. A malformed world asset is excluded from the lookup
instead of blocking unrelated worlds; conflicting saved identifiers make the
affected worlds unavailable until their data is corrected.

For a new world, author its map and a separate course scene and template in the
Editor. Add the scene to Build Settings and add its map, template and scene path
to the Atlas owner's course registry. Author a separate world story asset, set
its world ID and reference it from the existing catalog. Set the map's required
world and required completion node, and configure the chapter's main activities
and mandatory quests. Keep story locations and checkpoints in the course aligned
with the map. A placeholder may support its arrival only; do not add a guardian or
completion trigger until its story is authored and tested.

For modern journeys, a world reports complete only after its boss, chapter main
activities and non-optional world quests are complete. The successor checks its
configured predecessor milestone and that story completion. Existing legacy
victories and previously visited worlds remain available without rewriting their
saves. The first earned Atlas reveal is acknowledged in the existing save; an
interrupted or unsuccessfully saved acknowledgement remains pending. A world
passage saves its own story milestone and directs the player to the Atlas rather
than changing worlds automatically. The Home epilogue and postgame also require
the modern campaign's world stories and mandatory quests to be complete.

Scene authoring and migration operations are explicit Editor tools. Preserve the
existing scene, prefab and data GUIDs, use a closed clean batch Editor and a fresh
`AEVARETH_TEST_SESSION` for native validation, and do not rebuild an existing
world merely to add another one.

The explicit `CompleteVerdantWorld` tool extends missing Verdant locations;
`AuthorCampaignWorld` takes one successor ID from `AEVARETH_AUTHOR_WORLD`.
Both require a scoped clean batch Editor. Existing completed campaign templates
are verified and registered without rebuilding their hierarchy. Newly placed
checkpoints are adjusted away from tile joins and all triggers before saving.
The author checks each location's visual, trigger, player, respawn and standable
checkpoint bindings. `PlatformerCampaignPreview.Capture` renders disposable
portrait previews of arrival and a main-story midpoint in every world, under
ignored `Logs/CampaignCompletion/Previews`, without advancing or saving a journey.

The ten-course integration was verified on 2026-11-05: 139 distinct native
EditMode cases (133 saved-course/content cases plus six full campaign authority
cases), 41 distinct PlayMode cases, and 20 portrait camera previews. The final
label pass has separate saved-binding and authoring receipts. See
[storyline verification](storyline-verification.md#ten-course-integration-2026-11-05)
for exact receipt coverage and limits. This does not claim Android device or
release-player validation.
