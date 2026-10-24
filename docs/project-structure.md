# Project structure and ownership

All first-party game content lives under `Assets/_Aevareth_Monster_Realm`. UI artwork, sounds, prefabs, and runtime theme assets use the existing Art, Audio, Prefabs, and Resources folders. There is no separate `_Aevareth` or `Content` root. Original asset GUIDs are retained; generators keep the original path identity for UUID5 calculations, while builders and current manifests use the current locations. Historical migration inventories remain unchanged and resolve their former destinations through the compatibility mapping.

## Ownership

| Path | Responsibility and placement rule |
| --- | --- |
| `Assets/_Aevareth_Monster_Realm/Runtime/Core` | Persistent AppRoot, startup, character profile, and profile store; namespace `Aevareth.Core` |
| `Assets/_Aevareth_Monster_Realm/Runtime/Adventure` | Combat, worlds, travel, growth, skills, Codex indexing, progress, and save transactions; namespace `Aevareth.Adventure` |
| `Assets/_Aevareth_Monster_Realm/Runtime/UI` | Native uGUI screens, input, camera, graphics, animation, and presenters; namespace `Aevareth.UI` |
| `Assets/_Aevareth_Monster_Realm/Runtime/UI/Theme` | Shared generated-kit bindings and reusable presentation components |
| `Assets/_Aevareth_Monster_Realm/Editor` | Explicit scene/content builders, editor previews, UI authoring, and release build entry points |
| `Assets/_Aevareth_Monster_Realm/Tests/EditMode` | Domain, persistence, data, layout, asset, and editor-authoring tests |
| `Assets/_Aevareth_Monster_Realm/Tests/PlayMode` | Native gameplay, lifecycle, input, scene navigation, and presentation tests |
| `Assets/_Aevareth_Monster_Realm/Art` | Produced monster, world, character, UI-embedded, battle, and effect artwork; versioned alternatives are intentional |
| `Assets/_Aevareth_Monster_Realm/Data` | Authored monster/world definitions and gameplay data; preserve stable IDs |
| `Assets/_Aevareth_Monster_Realm/Scenes` | Existing startup/gameplay scenes and retained legacy Codex content |
| `Assets/_Aevareth_Monster_Realm/Prefabs` | Existing gameplay, skill-presentation, and UI prefabs |
| `Assets/_Aevareth_Monster_Realm/Resources` | Deliberate runtime lookups, including skill runes; preserve lookup keys |
| `Assets/_Aevareth_Monster_Realm/Animations`, `Audio` | Production animation and sound content |
| `Assets/_Aevareth_Monster_Realm/Docs` | Established persistent Unity project context |
| `Assets/_Aevareth_Monster_Realm/Art/UI/Generated` | Generated UI sprites, icons, SVG sources, and contact sheets |
| `Assets/_Aevareth_Monster_Realm/Audio/UI` | Generated UI sound cues |
| `Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components` | Reusable UI component templates |
| `Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI` | Runtime UI theme; retain the `Aevareth/UI/AevarethUiTheme` lookup key |
| `Assets/Settings` | Existing Unity rendering and input assets |
| `Packages`, `ProjectSettings` | Shared Unity/package configuration; retain the local pinned MCP archive and lock |
| `docs/ui` | UI design, inventory, manifest, migration, implementation, and QA documents |
| `docs/archive/development-history` | Preserved historical game/monster designs and execution records; never active task instructions |
| `docs/gpt-plans` | Ignored local GPT/AI Markdown plans and temporary instructions; keep only relevant active work |
| `tools/ui-art` | Editable procedural UI sources, generators, manifests, and historical receipts |
| `tools/tests` | Standard-library tests for repository tools; never imported into Unity |

## Assembly boundaries

```mermaid
flowchart LR
    Editor[Aevareth.Editor] --> Runtime[Aevareth.Runtime]
    EditTests[Aevareth.EditModeTests] --> Editor
    EditTests --> Runtime
    PlayTests[Aevareth.PlayModeTests] --> Runtime
```

`Aevareth.Runtime` intentionally contains Core, Adventure, and UI together. Those folders describe responsibilities; they are not separate assemblies. Keep runtime free of editor/test references. `Aevareth.Editor` and EditMode tests are Editor-only. Both test assemblies retain `TestAssemblies` and disable automatic references. Keep scripts in Runtime or Editor and do not introduce a new assembly as incidental folder cleanup.

AppRoot owns persistent profile/world services. Presenters use existing authoritative domain transactions; visual feedback does not award rewards or write progression independently. Follow existing namespaces and `_camelCase` serialized private fields. Keep partial class files together with their existing owners.

## Startup and content identities

Enabled build scenes remain in this order:

1. Bootstrap
2. Onboarding
3. Character Creation
4. Starter Selection
5. Home
6. World Map
7. Battle

Bootstrap creates AppRoot and starts Onboarding. Character Creation and Starter Selection precede World Map; Home is the farm/sanctuary. The intentional legacy Monster Codex scene remains preserved outside this enabled list. Adding folders must not change scene GUIDs, indices, or resource names.

The ten worlds use Land, Water, Fire, Air, Electric, Ice, Light, Dark, Poison, and Psychic. Land displays the existing Grass enum/save value. Preserve all existing enum numbers, species/world/skill IDs, and schema-10 compatibility.

## Preservation and validation

Every family, produced evolution, front/back sprite, comparison sheet, manifest, and `.meta` in `Art/Monsters` is canonical production content, including currently unreferenced files. Cleanup excludes this library and its associated definitions, prefabs, Codex, and documentation. Never infer deletion permission from reference counts or age/version suffixes.

Preserve `.meta` files and original GUIDs with their assets. UI assets and their metadata move together into the matching Art, Audio, Prefabs, and Resources folders; existing game scenes, monster assets, and data retain their paths. Empty former container metadata is archived outside Assets only after checking for inbound GUID references. Keep generated directories (`Library`, `Temp`, `obj`, `Logs`, `Builds`, `UserSettings`) out of source history. Existing generated solution/editor integration files are left alone.

Run `python tools/project_structure.py` for a read-only audit of required folders, all asset/folder metadata, duplicate GUIDs, the four assembly boundaries, pinned local package availability, and enabled scene order/GUIDs. The command exits nonzero on problems and can print JSON with `--json`; `--root` targets a disposable fixture or isolated copy. It never repairs or removes files, launches Unity, or accesses saves.

Run Unity builders/tests/builds only in an isolated validation project with a disposable identity, following [project context](../Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md). Source inspection and repository checks do not establish Unity compilation, rendering, or device acceptance. See [tooling](../tools/README.md) for commands and [UI QA](ui/UI_QA_TEST_REPORT.md) for existing native acceptance gaps.

## Structure setup verification, 2026-10-23

The structure audit passes with 2,264 metadata files, four assemblies, seven enabled scenes, and zero errors. All 20 repository-tool tests pass, including nested-assembly/assembly-reference rejection, cross-root GUID collisions, configuration errors, a read-only run from another directory, and the relocated document generator. The existing 12 UI prefab static validations and migration safety self-test pass. The safety self-test's fixture now writes its inventoried LF metadata bytes explicitly so it also passes on Windows; production migration comparisons are unchanged.

SHA-256 comparison against the incoming workspace confirms all **4,204 files under Assets, Packages, and ProjectSettings are unchanged**, including all **1,278 canonical monster files** and the pre-existing Android build-source edit. All seven relocated UI documents retain their content; only two relative link targets were repaired. Independent review's nested-assembly finding was reproduced and corrected. Twelve documentation files were checked for broken local links, with none found.

The separate legacy UI migration audit remains blocked by existing inventory comparisons: 14 protected binary hashes compare hydrated LFS files against Git pointer-blob hashes, and the existing `generation-provenance.json` entry for `ornate-frame.png` does not match its historical exception hash. The first binary mismatch was traced directly to the HEAD LFS pointer. There are zero missing snapshot files, zero unknown legacy GUID references, and zero remaining mapped Sprite references. The immutable inventory, original content, and migration protection rules were retained; no migration apply/retire action ran.

Local hash baselines, comparison receipt, and legacy-audit details are under ignored `Logs/ProjectStructure/2026-10-23`. Unity compilation, scene authoring, builds, native gameplay and device acceptance were outside this repository-only setup. The active editor and actual player saves were not used.

## Single-root consolidation, 2026-10-23

This earlier intermediate layout was superseded by the asset-type organization below.

The user's follow-up supersedes the earlier two-root arrangement. The complete
`Assets/_Aevareth/Content` subtree and its original metadata now live under
`Assets/_Aevareth_Monster_Realm/Content`; the UI kit is in `Content/UI`.
All 505 moved files are byte-identical to their incoming versions. The empty former
root and its original metadata are archived outside `Assets` in local evidence.
The Project window now has one Aevareth root. All 1,278 canonical monster files,
existing game scenes, data, prefabs, runtime source, resource keys, original
surviving GUIDs, and the incoming Android build-source edit remain unchanged.

Eight Editor builders and the startup-builder test use the merged paths. Current
UI manifests and generators use those paths too. `tools/ui-art/ui_paths.py` retains
the original UUID5 identity input so regeneration cannot change established sprite,
audio, prefab, or theme GUIDs. The immutable migration map resolves all 136 original
replacement identities to the new location. The structure checker rejects a
reintroduced `Assets/_Aevareth` root. The integration audit verifies moved content
against original bytes or LFS SHA-256 identities, including after Git stages a rename.

Verification passed: **33 tooling tests**, all **12 prefab checks**, the complete
**505-file relocation audit**, and the structure audit (**2,263 metadata files,
four assemblies, seven scenes, zero errors**). Independent review's staged-rename
gap was reproduced and fixed. Current documentation links resolve.

The merged project compiled and ran all **1,068 Unity EditMode tests** in a
disposable validation identity: **1,064 passed, four failed, zero skipped**. A
control reconstructed all **4,173 pre-merge asset/source inputs byte for byte**
and ran the same full suite; it produced the exact same four failures and messages.
No new test failures were introduced. Existing failures concern Home settings
overlay count, screen-space camera aspect, selected learned-move color, and the
training rune-artwork assertion. Those UI issues were not changed by this merge.

Evidence and preserved inputs are under `Logs/RootConsolidation/2026-10-23`,
including both Unity XML results and `unity-comparison.json`. The main Editor's
Bootstrap scene and actual player saves were untouched. No new player build or
physical-device acceptance is claimed.

## Asset-type organization, 2026-10-23

The UI kit now shares the existing asset-type folders: `Art/UI/Generated` for
artwork and sources, `Audio/UI` for cues, `Prefabs/UI/Components` for templates,
and `Resources/Aevareth/UI` for its theme. The complete `Content` container and
empty theme ancestors are gone from Assets. The older empty `Art/UI/Fantasy`
and `Art/UI/Skills` folders are also retired. Their unreferenced folder metadata
is preserved in ignored local evidence.

All 501 relocated files retain their bytes and GUIDs. All 1,278 monster-library
files and existing scenes, gameplay data, runtime code, authored prefabs, package
settings, and the incoming Android build-source edit remain unchanged. The theme
Resources key stays `Aevareth/UI/AevarethUiTheme`. Builders, generators, manifests,
and current documentation use the asset-type locations; regeneration retains the
original UUID5 identities. The structure audit rejects either former project root.

Preservation receipts, static validation, and isolated Unity test evidence are
under `Logs/AssetOrganization/2026-10-23`. There are no empty folders in Assets.

Validation passes: 35 tooling tests, 12 prefab checks, all 501 relocation comparisons,
and the structure audit with 2,257 metadata files, four assemblies, seven enabled
scenes, and zero errors. Isolated Unity compilation and the full EditMode suite
complete with 1,064 passed and the same four existing failures as the pre-move
run; failure messages match exactly. No new failures were introduced. Optional
Python artwork/syntax checks were unavailable because NumPy/tree-sitter are not
installed in the default Python environment. No player build or device test ran.
