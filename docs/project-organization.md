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
| `Runtime/Adventure/Story` | Adventure content, catalog, campaign journal and the plain-language story chronicle (`docs/story-journal.md`) |
| `Runtime/Adventure/Commerce` | Item and commerce definitions and prism rules |
| `Runtime/Adventure/Rewards` | Daily/weekly reward table, saved claim state and the tamper-resistant game clock (see `docs/daily-weekly-rewards.md`) |
| `Runtime/UI/<concern>` | Presenters, layout and state-dependent graphics for Battle, Skills, Commerce, Companions, Exploration, Platformer, Home, Onboarding, Progression, Rewards, Tutorial and WorldMap |
| `Runtime/UI/Shared`, `Theme`, `Audio` | Reused presentation components, visual policy and presentation audio |
| `Runtime/UI/Shaders` | Existing UI text shader variants, includes and their vendor license; first-party UI shaders by concern (`Sleep`: the recovery reveal, see `docs/sleep-recovery-visuals.md`) |
| `Art`, `Animations` | Imported artwork and authored animation assets |
| `Data/Adventure` | Authored monster, map and skill data |
| `Data/Tutorial` | Authored tutorial sequences and lesson wording (see `docs/home-tutorial.md`, `docs/battle-lessons.md`) |
| `Prefabs` | Authored reusable hierarchies and templates, grouped by owner |
| `Resources/Aevareth` | Assets deliberately loaded through existing Resources keys |
| `Scenes/<screen>` | Saved screen composition and serialized bindings |
| `Editor/<concern>` | Explicit authoring tools, shared construction helpers, preview tools, audits, builds and import settings |
| `Editor/Organization` | Explicit retirement labels and the retained-asset register |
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

Produced monster artwork is retained even when a form has not yet been configured.
Add its stages to `Art/Monsters/manifest.json` and the existing MonsterDefinition
front/back arrays; extend the saved presentation bounds for those sprites.
Do not delete or mark monster forms obsolete because the current manifest stops
earlier. Monster artwork requires an explicit user request for its removal.

The canonical manifest registers 80 families: 50 Common and ten each of Rare,
Legendary and Ancient Guardian. Their definitions and authored forms share the
existing catalogs and skill-learning rules. Preserve sprite GUIDs, local IDs,
stage metadata and monster IDs when extending them, and add framing bounds to
the existing saved presentation owners.

The active game roster contains 63 families: 50 Common, ten Rare, and the
legendaries Titania (kodorei), Lucifer (sphyris) and Poseidon (selendra).
The other seven legendaries and all ten
Ancient Guardians retain their definitions, artwork and saved progression for
compatibility, but are absent from screen catalogs and encounters. Campaign
bosses use their original Common species; removed hidden encounters retain
their node IDs with no trigger or monster pool.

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

## Prior folder-only verification, 2026-10-30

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

## Whole-project cleanup, 2026-10-30

The subsequent cleanup worked directly in the main checkout. All 486 original
C# files were reviewed by responsibility, together with serialized references,
Resources loaders, manifests, authoring callers, packages and folder metadata.

The canonical game retains seven build scenes, 50 monster families and all 450
configured monster sprites. Fifty images beyond the manifest's final evolution
stages (79.09 MiB), an empty Codex scene and an unconsumed progression-prefab
byproduct were removed through explicit Editor operations after dependency and
content checks. The scene-owned progression sequence and shared Home/Codex
details remain. Completed migration machinery, an unused inference build policy,
its feature-specific tests and the unused Multiplayer Center package were retired.

Missing referenced art, audio, fonts, shaders and sprite import records were
recovered from Git history with their original GUIDs and verified payloads.
Dynamic audio catalogs and Resources dependencies are included in this check.
The native reference test now checks local object IDs, imported subasset IDs and
missing scripts, so a texture GUID alone cannot conceal a broken sprite slice.

Runtime changes reuse authored commerce rows and the saved detail sheet, avoid
unchanged health-hierarchy toggles, retain Inspector typography, and reuse local
skill calculations. Combat health scoring uses wide intermediates to avoid
overflow. Existing domain owners, content identifiers and save formats remain.
Home's saved settings-action ownership was repaired in its existing header.

Both save owners share a small atomic file-replacement helper. Only identified
transient Windows lock errors retry, for at most five attempts and 300 ms of
total waits. Normal saves add no wait. Serialization and backup creation occur
once; permanent failures retain the existing rollback and error behavior.

The same 2,000-read skill workload measured 578/970 ms at levels 1/80 before
local calculation reuse and 328/440 ms afterward. Editor load and scripting
backend differed between runs; these are workload measurements, not device FPS
or allocation certification. Repeated native UI flows avoided 48 product-row
clones and three target-row clones; eight unchanged health refreshes caused no
health-root activation toggles.

Raw native XML, logs, checksums and camera renders are local under
`Logs/ProjectRefactor/`. Validation documents and preferences use fresh
`AEVARETH_TEST_SESSION` tokens; production identity is unchanged.

### Verification before the monster-stage restoration

Unity 6000.5.6f1 ran directly in this checkout with fresh scoped test documents
and preference keys. No new worktree or project copy was created.

| Check | Result |
| --- | --- |
| Full native EditMode suite | 1,776 passed; zero failures or skips |
| Full native PlayMode suite | 263 passed; zero failures or skips |
| Reward appearance follow-up | Six platformer cases passed, including a new replay regression; all 264 distinct current PlayMode cases have passing latest results |
| Final saved bindings and player prefab checks | Four passed; zero failures or skips |
| Strict Windows x64 player build | Succeeded; zero errors and warnings; all seven existing build scenes |
| Refreshed IDE solution | Builds with zero errors and 26 existing JSON/serialized-field warnings |

The reward follow-up corrected a two-line state-name contract: runtime playback
and explicit authoring now use the saved `RewardAppear` state. The existing
controller, animation, prefab and GUIDs were preserved. It was verified red
before the fix and green afterward, including actual animation rewind, opacity,
scale, text binding, close/reopen behavior and absence of missing-state warnings.
The final player was rebuilt after that correction.

The Windows validation executable is
`build/WholeProjectValidation/AevarethMonsterRealm.exe`. Lossless LZ4HC packaging
reduced this build from 3,422,028,011 to 1,292,506,909 bytes. This changes the
validation artifact's packaging, not artwork quality or import settings.

Final scans report zero unresolved GUID references, duplicate GUIDs, malformed
GUID metadata or missing importable metadata. Native checks also resolve local
object IDs and imported sprite subassets and find no missing scene/prefab
scripts. All 450 canonical monster sprites remain. Every retained original
metadata file is unchanged; 476 original data, animation, skill-prefab, rendering
and project-setting inputs match their SHA-256 snapshots. Two Unity build-time
settings normalizations were restored through the explicit cleanup operation.

Thirty-three native 540x960 platformer camera renders were produced; representative
character, course, jump and reward-panel views were visually inspected. These
are camera renders and batch Editor runtime tests. Physical devices, subjective
audio audition, Android/WebGL packaging and device performance were not verified.
The Windows executable was built but not launched against real player saves.

The one-time repair/build helper and its metadata were removed after validation.
No repair hook runs during import, startup or Play Mode entry.

### Monster-stage restoration

The earlier removal of 50 produced monster images has been reversed. All 50
PNGs, their 50 original import metadata files and 25 original folder metadata
files are restored byte-for-byte. These are valid produced forms, not obsolete
assets. The canonical manifest and 16 existing MonsterDefinition assets now
configure the 25 additional stages: every one of the 50 families has five forms,
with 250 stages and 500 front/back sprites in total.

Existing identifiers, base stats, experience thresholds, save formats and
previous sprite references are preserved. Existing progression rules determine
which restored forms an existing companion has earned. No parallel monster
system or runtime screen construction was added.

Saved Home, World Map, Battle and Starter Selection presentations, both shared
monster-card prefabs and the existing commerce theme include the added sprite
bounds. These seven presentation files contain additions only; their existing
layout, styling, object identities and cached bounds are unchanged. Native
framing validation found no sprite crops requiring changes.

The focused native EditMode suite passes all 144 cases, covering the production
catalog, growth, Codex, sanctuary, shared presentation bounds, saved references
and imported sprite subassets. Three focused native PlayMode journeys also pass:
the restored final form appears in Home, every one of the 25 restored stages
previews its original front and back artwork, browsing preserves both save
documents, and the existing Home/training and Codex journeys remain valid.
Static reference scans report zero missing or duplicate GUIDs; metadata checks
report zero malformed GUIDs or orphan metadata files.

The Windows rebuild could not start after the interactive Editor acquired the
project lock. At the user's direction, the Editor remains open and this change
finishes with the passing native tests. The executable above predates this
restoration and does not validate the added forms. A requested screenshot did
not complete in batch mode; its geometry record is not visual evidence.
Restoration checksums and raw validation evidence are retained locally in
`Logs/MonsterStageRestore/`. The temporary recovery tool has been removed.

### Platformer-only adventure

Atlas selection previously entered AdventureFieldView; the platformer was a
separate Walk action. WorldMapScreen now routes Atlas entry, Home continuation,
first-world onboarding and battle returns to the existing authored platformer.
Atlas entry checks course/checkpoint availability before starting travel or
writing progress. Unfinished worlds remain visible with entry disabled, as
requested. Unsupported saved checkpoints remain saved; they open the Atlas
with an availability message instead of being moved to a different location.

The old top-down screen trees, inset location map, field controllers, marker
template, style asset and their dedicated builders are removed. The course's
former Locations control is now Home. Existing Journal guidance names a walking
destination and cannot reopen the removed field. Tutorial pages 1 and 2 explain
walking, jumping and Journal directions; their existing keys, portraits and
speakers remain. Other story dialogue and all monster/world data are unchanged.

Shared Atlas trail graphics, route geometry and avatar components remain active
dependencies. Runtime/UI/Exploration retains the existing story, tutorial,
activity and Journal owners. MapSceneBuilder binds data into the saved World Map
scene; it no longer reconstructs a top-down hierarchy. The explicit migration is
`Tools/Aevareth/Project/Remove Top Down Adventure Presentation` and has no import,
startup or Play Mode hook.

The explicit Unity Editor operation removed 864 legacy serialized objects.
Eleven incidental RectTransform normalizations were reversed; all retained
object values are preserved except the four records whose old references needed
removal. The course prefab changes only the Home binding, object name and label.
The dialogue catalog changes only the two tutorial instruction texts.

Native idle-Editor compilation and saved-scene inspection passed in Unity
6000.5.6f1: zero missing scripts or retired components, all ten worlds retained,
Verdant entry available, nine Atlas trails retained, and Home/Worlds/Journal
references and tutorial text valid. Static scans find zero unresolved or
duplicate GUIDs. Source builds of the migrated EditMode/Editor and PlayMode
assemblies also pass. Seventy tests exclusively asserting the removed top-down
presentation were retired; 42 existing tests were migrated, with direct Atlas,
unsupported-world, battle-return and lifecycle regression coverage retained or
added.

The earlier native suite counts above predate this retirement. Native EditMode
and PlayMode suites have not yet been rerun for this change: the interactive
Editor remains open, and temporary closure for the clean scoped batch run is
awaiting user confirmation. No new player build or device verification is
claimed. Raw source, reference and idle-Editor evidence is local under
`Logs/PlatformerOnly/`; the temporary inspection tool was removed after use.

## Shared header, 2026-11-11

The Home header is the one app-header design. `CelestialHeader.ReferencePlacement` (flush with the top edge,
941 x 152 in the 941 x 1672 reference frame) and `CelestialHeader.SharedWalletBand` (the Coin and Crystal wallets
fill .22 to .83 of the header height) are used by Home, its Codex and, since this change, the Atlas and its Codex.
The Atlas header is no longer inset by 24 units; its map area starts directly below it. Screens that have no
Home quick-action stack keep the Inventory bag in the header, as they need the control. Re-apply the Atlas with
`Tools/Aevareth/Project/Align Atlas Header With Home` (idempotent). `SharedHeaderTests` checks every header's
wallet band and layout placement in the Home and World Map scenes.
