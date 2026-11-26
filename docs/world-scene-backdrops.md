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
| Title logo | `Art/UI/Onboarding/aevareth-title-logo.png`: the transparent 2:1 logo, no cloud or box behind it. Replace the PNG in place to change it; the GUID is the one every logo reference uses |
| Selection backgrounds | `Fullscreen Realm` image at the canvas root of `Character Creation.unity` and `Starter Selection.unity`, authored by `Tools/Aevareth/Project/Author Fullscreen Selection Backgrounds` (`SelectionBackgroundAuthoring`) |

## Content

- Entry 0 is the preserved cover (`onboarding-cover.png`); it already contains its
  heroes and starters, so no NPC or monster is placed over it.
- Nine worlds use their `<world>-far.png` painting; Verdant Reach uses
  `Art/Battle/grass-battle.png`. NPCs are the world's `NpcPortrait`, `TrainerPortrait`
  and two support portraits (Verdant: Lira).
- Only a monster's final active form (stage 3) is shown. Every native monster of the world is
  a candidate, and each time a scene is built one is picked at random, never the one
  shown just before, so each loading differs. The catalog references only those
  sprites, so opening a loading screen does not load every monster form. Sizing uses
  the shared visible-body rectangles and stage multipliers (`docs/monster-sizing.md`),
  stored in the catalog. Change `StageIndexes` or `MonstersPerWorld` in the authoring
  tool to show other forms.
- NPC portraits are cropped at the bottom. The loading screen's parchment plate hides
  that edge, and the title now has the same `Bottom Plate` behind its buttons. Each
  host sinks the portrait behind its plate with the backdrop's `_npcSink` and keeps
  the monster standing on the plate's top edge.
- After a wild battle the iris closes first. While it waits closed, the loading panel
  fades in over the changing scenes (the backdrop stands above the iris in
  `GildedLoading.prefab`); it is hidden again before the iris opens, so the real scene
  is never replaced.

## Character and Starter selection backgrounds

The terrace painting used to sit in the safe-area root and kept its 9:16 shape, so a
taller phone showed it as a boxed panel between dark bars. A fullscreen copy now covers
the whole canvas (`AspectRatioFitter`, envelope mode: it fills and crops the sides
instead of leaving bars); the boxed image and its header rule are hidden, not deleted.
The cards, fields and buttons are unchanged and stay inside the safe area.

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
