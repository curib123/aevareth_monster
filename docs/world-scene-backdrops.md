# World scene backdrops (title and loading screens)

The title (Onboarding) and loading screens show a fullscreen scene that keeps
changing: the current cover first on the title, then one scene per world, each
with that world's guide or trainer portrait and a random native monster at a
random evolution stage. A shuffled bag shows every scene once before any repeat.

| Piece | Where |
| --- | --- |
| Scene list | `Resources/Aevareth/UI/WorldSceneCatalog.asset` (`WorldSceneCatalog`) |
| Presenter | `WorldSceneBackdrop` (`Runtime/UI/Onboarding`), prefab `Prefabs/UI/WorldSceneBackdrop.prefab` |
| Hosts | `Onboarding.unity` (child of the canvas, outside Safe Area) and `GildedLoading.prefab` (inside `Loading Backdrop`, so the battle iris hides it) |
| Authoring | `Tools/Aevareth/Project/Author World Scene Backdrops` (`WorldSceneBackdropAuthoring`, also `-executeMethod ...ApplyBatch`) |
| Title logo | `Art/UI/Onboarding/aevareth-title-logo.png`, made by `tools/ui-art/extract_title_logo.py` from the untouched title artwork |

## Content

- Entry 0 is the preserved cover (`onboarding-cover.png`); it already contains its
  heroes and starters, so no NPC or monster is placed over it.
- Nine worlds use their `<world>-far.png` painting; Verdant Reach uses
  `Art/Battle/grass-battle.png`. NPCs are the world's `NpcPortrait`, `TrainerPortrait`
  and two support portraits (Verdant: Lira).
- Each world shows two native monsters at stages 1, 3 and 5. The catalog references
  only those sprites, so opening a loading screen does not load every monster form.
  Raise `MonstersPerWorld` or `StageIndexes` in the authoring tool to show more, at
  the cost of memory when the screen opens. Sizing uses the shared visible-body
  rectangles and stage multipliers (`docs/monster-sizing.md`), stored in the catalog.

## Replacing or adding a scene

Assign a new `Background` (portrait, any size; it covers the screen) in the catalog
entry, or add an entry. Re-running the authoring tool rebuilds the catalog from the
existing art and never adds a second backdrop to a host. The original title, loading
and cover artwork is hidden or kept in the rotation, never deleted.

## Behaviour

- Fullscreen: the painting fills the whole canvas, not the safe area. A built-in
  overscan is larger than the slow pan, so no edge is ever uncovered.
- Reduced motion removes the push-in, pan, breathing and sway and shortens the fade;
  scenes still change.
- Tunables on the prefab instance: seconds per scene, fade, drift, NPC and monster
  size, and where they stand. The character band is set per host.

Native checks: `WorldSceneBackdropTests` (EditMode: catalog, prefab, both hosts) and
`WorldSceneBackdropPlayTests` (PlayMode: rotation, characters, coverage, reduced motion).
Camera previews were rendered at 540x960 in a graphics batch Editor; no physical device
was used.
