# Atlas continent artwork

The World Map scene keeps the Atlas viewport, scroll content, world markers and
screen controls as the existing owners. `World Selection Islands` contains an
`Atlas Continent Artwork` layer beneath the markers. Its sky image and each
continent prefab are non-interactive, so pointer and touch input still reach the
existing Atlas controls.

The sky and ten continent images in
`Assets/_Aevareth_Monster_Realm/Art/Worlds/Atlas/Continents/` were generated for
this Atlas. Each continent is a separate, transparent-edged Sprite; its matching
prefab is in `Prefabs/UI/AtlasContinents/`. Treat the source image and its Unity
`.meta` file as a pair when moving or replacing it, so existing references remain
valid. The images are production artwork, not a source of story or gameplay
data. The sky retains the `ocean.png` asset path to preserve its existing GUID.

## Edit an existing continent

1. Open `Scenes/World Map/World Map.unity` and locate the continent under
   `World Selection Islands/Atlas Continent Artwork`. Its `RectTransform`
   controls position and size in the scroll content. Keep it beneath the world
   markers and within the content bounds.
2. Assign a Sprite to its `Image` in the Inspector or edit its prefab. Use a
   transparent outer boundary and leave the Image's Raycast Target disabled.
   The `AtlasContinent` component references that Image and the corresponding
   `MapDefinition`; its revealed color is Inspector-configurable. Apply prefab
   overrides only when they are intended for every use of that prefab.
3. Preview the scene at portrait sizes and check adjacent islands, markers,
   and both axes of scrolling. When the Atlas opens, story-unlocked maps show
   their artwork and locked maps use a black silhouette; the existing unlock
   reveal animates the same continent. The scene's initial black tint is an
   intentional safe state before progression is bound.

`Tools/Aevareth/Project/Author Modular Atlas Background` installs the initial
layer on the saved World Map scene. Once the layer exists, re-running the tool
does not overwrite its artwork or placements. Add or adjust continents in the
Inspector rather than rebuilding the Atlas.

## Add a future world

Create the world's `MapDefinition` and author a continent prefab with an Image
and `AtlasContinent` component referencing that definition and Image. Add the
prefab beneath `Atlas Continent Artwork`; set its position and size, and enlarge
the existing scroll content's `RectTransform` bounds if necessary. Add and
configure a corresponding existing-style world marker as a direct child of
`World Selection Islands`, then assign it in the `WorldSelectionView` node
array and add the same map to the `WorldMapScreen` maps array. Preserve existing
world IDs, references, and positions while extending these arrays.

The visual is discovered when the Atlas opens; adding it does not itself unlock
or make a course playable. Story prerequisites remain on the map and in
`WorldSession`, and `WorldMapScreen` checks authored platformer course and saved
checkpoint coverage before travel. All ten campaign worlds now have authored
playable courses; entry still requires the predecessor story and guardian.
Test a future world's unlock, marker,
scroll bounds, checkpoint recovery and course entry before making it available.

## Element world batches

The Atlas has 22 entries: the ten campaign worlds, then two additive batches of
empty, unlocked element worlds authored by `PlatformerWorldSceneAuthoring`
(`WorldBatch` definitions in `PlatformerWorldSceneAuthoring.LandDragonicMythic.cs`):

| Batch | Menu tool | Worlds (element) |
| --- | --- | --- |
| Land, Dragonic, Mythic | `Tools/Aevareth/Platformer/Author Land Dragonic Mythic Worlds` | Terra Crown Badlands (Land), Dragonspire Aerie (Dragonic), Mythveil Gardens (Mythic) |
| New elements | `Tools/Aevareth/Platformer/Author New Element Worlds` | Steelcrest Citadel (Metal), Sapphire Spires (Crystal), Cedarheart Grove (Wood), Clearpane Terraces (Glass), Neonvault Sanctum (Tech), Twinfold Confluence, Emberfrost Rift, Stormroot Wilds, Prismtide Lagoon (Hybrid) |

Each batch appends after the previous one without moving earlier markers,
relinks the previous last world's passage to its first world, and is
idempotent when complete. Run it in a closed batch Editor with
`AEVARETH_TEST_SESSION`. Artwork, prompts and measured `layout.json` files are
under `tools/artwork/land-dragonic-mythic/worlds/` and
`tools/artwork/metal-crystal-wood-glass-hybrid-tech/worlds/`. The courses have
no encounters, story or monsters yet; add those to the course and map before
making a world's content available.
