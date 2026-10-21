# Project rules

- Preserve all monster production content. `Assets/_Aevareth_Monster_Realm/Art/Monsters` is the canonical library: every family, evolution stage, front/back sprite, comparison sheet, manifest, and `.meta` file is intentional content, including assets not yet referenced at runtime.
- Asset cleanup must exclude monster content and its associated data, prefabs, codex, and documentation. Preserve original GUIDs when restoring or moving assets.
- The latest user request expands the game to ten elemental worlds: Land (the existing Grass enum/save value), Water, Fire, Air, Electric, Ice, Light, Dark, Poison, and Psychic. This supersedes the previous two-world/retired-Fire preference. Preserve existing world IDs, enum numeric values, saves, and all monster assets while extending them.
- Read `Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md` before substantial Unity work. Use explicit builders in an isolated validation project; do not overwrite an unsaved active scene or use the player's saves for testing.
