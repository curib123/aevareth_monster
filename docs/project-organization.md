# Project organization and revisions

Use `Assets/_Aevareth_Monster_Realm` for first-party game assets. Extend an
existing owner before adding a new implementation. Folder placement does not
change the existing C# namespaces, assemblies, gameplay authority or saved IDs.

## Where files belong

| Location | Responsibility |
| --- | --- |
| `Runtime/Core` | App lifecycle, bootstrap, character profile and startup persistence |
| `Runtime/Adventure/Session` | The existing WorldSession and all its partial files; gameplay commands |
| `Runtime/Adventure/Persistence` | WorldProgress and its partial files; serialized progress records |
| `Runtime/Adventure/Combat` | Battle state, skills, encounters, combat rules and balance |
| `Runtime/Adventure/Monsters` | Monster definitions, stats, growth, skill learning and Codex indexing |
| `Runtime/Adventure/World` | Map definitions, elements, guidance and postgame rules |
| `Runtime/Adventure/Story` | Adventure content, catalog and campaign journal |
| `Runtime/Adventure/Commerce` | Item and commerce definitions and prism rules |
| `Runtime/UI/<concern>` | Presenters, layout and state-dependent graphics for Battle, Skills, Commerce, Companions, Exploration, Platformer, Home, Onboarding, Progression and WorldMap |
| `Runtime/UI/Shared`, `Theme`, `Audio` | Reused presentation components, visual policy and presentation audio |
| `Runtime/UI/Shaders` | Existing UI text shader variants, includes and their vendor license |
| `Art`, `Animations` | Imported artwork and authored animation assets |
| `Data/Adventure` | Authored monster, map and skill data |
| `Prefabs` | Authored reusable hierarchies and templates, grouped by owner |
| `Resources/Aevareth` | Assets deliberately loaded through existing Resources keys |
| `Scenes/<screen>` | Saved screen composition and serialized bindings |
| `Editor/<concern>` | Explicit authoring tools, shared construction helpers, preview tools, audits, builds and import settings |
| `Editor/Organization` | Explicit folder migration and the retirement register |
| `Tests/EditMode`, `Tests/PlayMode` | Native tests in their existing execution-mode assemblies |
| `Tests/Fixtures` | Test-only authored assets, outside shipping Resources |
| `tools` | Offline production scripts; never gameplay or Unity Editor code |
| `docs` | Durable project documentation |

Keep partial class files together. A presenter calls the existing gameplay
owner; it does not acquire a second copy of combat, inventory, rewards,
progression or saving. Home and Codex share the existing monster detail owner.
Fixed UI belongs in saved scenes/prefabs, with references exposed in the
Inspector. Variable lists use authored templates.

Keep Resources keys, scene paths, GUIDs and serialized identifiers stable. Move
assets with `AssetDatabase.MoveAsset` from an explicit Editor tool and include
all `.meta` files. Do not move first-party code across assembly boundaries as
part of folder cleanup. Vendor files retain their licenses and attribution.

## Revision lifecycle

1. Revise the canonical file in place when its owner and identity stay the same.
   Git records the old revision. Do not add parallel `New`, `Final`, `V2`,
   `Revised`, backup or redesign copies of the same implementation.
2. If a redesign needs a replacement, update its callers and serialized
   bindings, then check both the replacement and compatibility behavior.
3. Retain an old file only for a stated compatibility or reproduction need.
   Add an entry to `Editor/Organization/folder-organization.json` with its
   asset path, original GUID, replacement path, reason and retention condition.
   Apply the Unity asset label `aevareth-obsolete` through the explicit tool.
   The label means superseded for new work; it does not authorize deletion.
4. Keep active shared helpers active even when an older orchestration that
   uses them has been replaced. Do not infer retirement from a name, age,
   an unused-code search alone, or a `Legacy` save compatibility branch.
5. Before deleting a retired asset, verify code/path references, saved
   scene/prefab dependencies, Resources loads and test consumers. Remove its
   retirement entry and metadata in the same verified change.

Search obsolete assets in Unity with `l:aevareth-obsolete`. The register is the
source of replacement and retention information. Existing artist labels are
preserved. Never use GameObject tags for asset retirement, or mark an active
component `[Obsolete]` merely because the UI was restyled.

## Explicit retirement tool

`Tools/Aevareth/Project/Organize Folders` runs
`Aevareth.Editor.ProjectFolderOrganizer.Organize`. The completed folder
migration is recorded in Git; its one-time routing lists have been removed.
The tool now verifies every retained asset's GUID, replacement, reason and
retention condition before applying `aevareth-obsolete`, preserving all other
asset labels. It refuses Play Mode and dirty loaded scenes. It does not move
assets or run on import, startup or Play Mode entry.

Use the ownership guide above when placing future files. Make future structural
moves through explicit Editor tools using `AssetDatabase.MoveAsset`, then check
GUIDs and saved bindings. MAIN-checkout native tests require an explicit
`AEVARETH_TEST_SESSION` token containing letters, digits, hyphens or underscores.
`JourneySavePaths` caches Editor-only documents under `Temp/AevarethTests/<token>`
and scoped preference keys; production defaults remain unchanged. Use a fresh
token per native run, with the interactive Editor closed. Do not copy projects
or change production identity to run tests. Authoring builders retain their own
guards and must not run as
part of read-only binding checks. Commit each coherent change after its checks
pass. Plans and execution notes go in ignored `docs/gpt-plans/`.

## Verification, 2026-10-30

Unity 6000.5.6f1 validation used the disposable
`C:/AevarethFolderValidation-20261030` project and the validation save identity
above. The 79 selected baseline EditMode cases passed before migration; all
89 selected cases passed afterward, with no failures or skips. Added coverage
checks GUID/content/label preservation, whole-plan conflict rejection, missing
sources, path traversal, dirty-scene protection, exact folder casing and repeat
invocation.

All 261 moved script bodies retain their original bytes. The main-checkout
receipt checks 3,040 original tracked inputs: 3,038 are byte-identical and two
metadata files carry the intended retirement labels. Existing GUIDs and all
11,170 saved scene/prefab script references are preserved. Scenes, prefabs,
content, save formats, packages and production settings were not rewritten.
The main Unity import and refreshed IDE solution compiled successfully; the IDE
build reports zero errors and 26 warnings in unchanged existing sources.

Raw logs, hashes and native test XML are local under `Logs/FolderOrganization/`.
This is source-preservation, batch Editor compilation and selected EditMode
evidence. PlayMode, camera previews, player builds and physical devices were
not tested for this folder-only change.
