# Exploration world sizes and edges

On 2026-11-20, after the [exploration content reset](exploration-reset.md), the ten platformer courses were cut to sizes that fit an
empty world waiting for new story content. Verdant Reach is the smallest, and each later world is 24 units wider. The ground, terrain,
camera bounds and walls were all resized to match. The camera was not just zoomed.

## Sizes

`ExplorationWorldBounds.Width(i) = 160 + 24i` world units, where `i` runs from 0 to 9 in campaign order.
`PlatformerCoursePacing.DefaultWidth` uses the same curve. A quarter of each span lies west of the entry (`Entry Spawn`), and the
rest lies east of it. The walkable stretch is 4.4 units shorter than the span, because each wall stands 2.2 units inside its edge.
Crossing times assume the chibi's 3 units/s walk and 3.6 units/s run.

| World | Old width | New span (x) | Width | Walk / run wall to wall |
| --- | ---: | --- | ---: | --- |
| Verdant Reach | 360 | −42 … 118 | 160 | 52 s / 43 s |
| Tideglass Coast | 488 | −48 … 136 | 184 | 60 s / 50 s |
| Emberfall Peaks | 608 | −54 … 154 | 208 | 68 s / 57 s |
| Zephyr Heights | 720 | −60 … 172 | 232 | 76 s / 63 s |
| Stormforge Reach | 824 | −66 … 190 | 256 | 84 s / 70 s |
| Frostveil Expanse | 920 | −72 … 208 | 280 | 92 s / 77 s |
| Dawnspire Sanctuary | 1008 | −78 … 226 | 304 | 100 s / 83 s |
| Umbral Hollow | 1088 | −84 … 244 | 328 | 108 s / 90 s |
| Venomfen Marsh | 1160 | −90 … 262 | 352 | 116 s / 97 s |
| Astral Reverie | 1224 | −96 … 280 | 376 | 124 s / 103 s |

Each span still has room for many future characters, encounters and events. The old full Verdant story needed about 161 units of
travel.

## Edges

- **Walls.** `Course Boundaries/West Boundary` and `East Boundary` are solid 0.4-unit colliders, 54 to 58 units tall. They run from
  below the camera's floor to 40 units above its ceiling. Before this change Verdant's walls were 4 units tall and stood beside 4.3-unit
  shelves, and the successors' walls were 12 units tall.
- **Natural edge.** `West Cliff` and `East Cliff` are 6 units tall, drawn from each world's own art, with the east one mirrored. The
  nine successors use their kit `Terrain` block: coral, basalt, cloudstone, gantry rock, ice, sunstone, root, fen or crystal cliff.
  Verdant uses its mossy root stump (`hollow-witness.png`). The player stands in front of the cliff, and the wall sits at its foot.
- **Camera.** `PlatformerCamera._bounds` spans exactly the span, so the view stops at the cliff and never shows past it. Height is
  unchanged.
- **Ground.** The floor is continuous between the walls. Ground tiles that cross an edge are kept whole, so at most one tile
  (up to 9.5 units) reaches past an edge, out of view behind the cliff. Everything lying wholly outside a span was deleted.
  A structure narrower than 30 units that crosses an edge, such as a shelf with its steps, stays whole, so no half-shelves remain.

## Passages

Passages moved inside the span, together with their triggers, checkpoints, visuals and passage landmarks. Return passages stand
9 units inside the west edge, and world passages 9 units inside the east edge. Tideglass's pair keeps its spacing. Where a raised
shelf stood on that spot, the passage moved 2.5 units inward at a time until the ground was clear. Every passage still lands on its
destination's `arrival`, and saved positions remain only at entries and passages.

## What changed in the assets

`Tools/Aevareth/Platformer/Resize Exploration Worlds` (`ExplorationWorldBounds.Apply`) is explicit and idempotent. It never runs on
import, and a second run changes nothing. Run it in a closed batch Editor with `AEVARETH_TEST_SESSION`. It resizes the nine
successor course prefabs directly. Verdant's course is completed by its scene, so the scene is resized first. Its edits on
prefab-owned objects (passage, landmark, walls, cliffs, camera bounds, width) are then applied to `VerdantCourse.prefab`, so the
prefab alone stays coherent. The prefab-owned objects outside the span are deleted from that prefab by child path. The result
removed 1,424 objects:

| Asset | File size | GameObjects | Nested instances |
| --- | --- | --- | --- |
| VerdantCourse.prefab + Verdant scene | 862 + 364 KB → 504 + 219 KB | 177 + 142 → 135 + 82 | 160 → 63 |
| Nine successor prefabs | 3.4–5.7 MB → 1.3–2.4 MB | 1,049–1,819 → 367–724 | 97–154 → 22–45 |

No art, map, data or catalog file changed. GUIDs, identifiers and save formats are unchanged. The deleted terrain, shelves and
scenery remain in Git history at `bc5be8ac`.

## Verification (2026-11-20)

- EditMode `ExplorationWorldBoundsTests`, 11 cases, all passed. They check the size curve, then for each saved scene: camera bounds and
  width, wall position, height and solidity, cliffs, unbroken ground between the walls, all triggers and the spawn between the walls,
  and nothing lying wholly outside the span.
- PlayMode `ExplorationWorldBoundsTests`, 10 cases, all passed. Each loads the real course scene and drives the chibi's motor
  (running, with a jump every half second) into both walls for 5 seconds each. The chibi reached each wall, never crossed it, never
  fell, and the camera stayed within the bounds.
- Existing tests that counted objects beyond the new spans were updated: Verdant ledge treads 20 → 16, Verdant waymarks 9 → 5,
  Frostveil altars 17 → 8. Two Verdant traversal tests that required the old eastern platforms and the 289-unit western
  extension were replaced by one that checks the resized walls, ground, bounds and passage.
- 30 native camera previews at 540×960 (both edges and the eastern passage in every world) were inspected. They are written to the
  ignored `Logs/WorldBounds/Edges/`. They are Editor camera renders, not device captures. No Android device was used.
