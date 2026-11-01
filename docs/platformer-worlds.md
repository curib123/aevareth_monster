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

Verdant Reach's scene contains the existing course prefab instance, its
scene-authored story presentation and atmosphere. Tideglass Coast has an
independent placeholder scene that supports only its arrival checkpoint and
contains no story triggers or completion path. The remaining eight worlds have
authored story data, but no platformer course yet; they remain unavailable for
entry. Unsupported saved checkpoints are retained and shown on the Atlas.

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
