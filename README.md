# Aevareth Monster Realm

A portrait Unity monster adventure spanning ten connected elemental worlds: Land, Water, Fire, Air, Electric, Ice, Light, Dark, Poison, and Psychic.

Open this repository in **Unity 6000.5.6f1** through Unity Hub. The project uses URP, native uGUI, and the Input System. Enable Git LFS and restore its objects before importing production art or building. Open `Assets/_Aevareth_Monster_Realm/Scenes/Bootstrap/Bootstrap.unity` to follow the normal startup flow.

## Project layout

```text
Assets/
  _Aevareth_Monster_Realm/   Game code, scenes, data, art, audio, prefabs, tests
    Runtime/               Core, Adventure, UI; Aevareth.Runtime
    Editor/                Explicit builders and build entry points; Aevareth.Editor
    Tests/                 Separate EditMode and PlayMode test assemblies
    Art/UI/Generated/      Generated UI textures, icons, and source artwork
    Audio/UI/              Generated interface sound cues
    Prefabs/UI/Components/ Reusable UI component templates
    Resources/Aevareth/UI/ Runtime UI theme; stable Resources lookup key
    Art/Monsters/          Canonical production library; preserve every file and GUID
    Docs/                  UnityProjectContext.md
  Settings/                Unity rendering/input configuration assets
Packages/                  Pinned package manifest, lock, and local MCP archive
ProjectSettings/           Shared Unity configuration and ordered build scenes
docs/                      Architecture, feature delivery, art provenance, UI records
  archive/development-history/ Preserved historical game design and execution records
  gpt-plans/               Current local GPT/AI plans only; ignored by Git
tools/                     Repository validation, UI generation, Android build runner
Builds/                    Local build artifacts; ignored
Logs/                      Local validation evidence and backups; ignored
```

All first-party game code and content live in `_Aevareth_Monster_Realm`. UI assets share the existing Art, Audio, Prefabs, and Resources folders according to file type. See the [structure and ownership guide](docs/project-structure.md) for placement rules and assembly boundaries.

## Start here

- Read [project rules](AGENTS.md) and [Unity project context](Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md) before substantial Unity work.
- Use the [documentation index](docs/README.md) for architecture, feature records, and release instructions.
- Use the [tooling guide](tools/README.md) for validation and asset-generation commands.

From the repository root, with Python 3.10 or newer (the full tooling suite also requires PyYAML for battle-scene fixtures):

```powershell
python tools/project_structure.py
python -m unittest discover -s tools/tests -v
```

The structure audit requires no Unity Editor or third-party Python packages. These checks cover repository structure, metadata, assemblies, package paths, startup-scene identities, and tooling fixtures; they do not compile the game.

Run Unity tests, explicit scene builders, and builds in an **isolated validation project** with a disposable save identity. Keep the active editor scene and actual player saves untouched. Preserve the canonical monster library even when individual assets are not currently referenced. Land continues to use the legacy `Grass` enum/save value.

All future GPT/AI Markdown plans and temporary execution instructions belong only in ignored `docs/gpt-plans/`. Replace obsolete plans there when work changes; preserve other active work. Durable documentation remains tracked. See [project rules](AGENTS.md#gptai-planning-files) and the [maintenance record](docs/project-cleanup.md).
