# Visible elemental-world boundaries

The starting edge uses existing game artwork beside the chibi's real first
spawn. The ending edge uses each world's existing forward passage. This is a
narrow presentation and collision update to the cleared courses described in
[exploration-reset.md](exploration-reset.md); it does not rebuild campaign
content.

## Layout and behavior

- Keep the west wall and `First Respawn` in their authored positions. The start
  artwork sits against the inward wall face and on the ground. Verdant reuses
  its retained thorn-vine blocker; the nine other worlds reuse their own
  elemental kit's `Terrain` sprite. Scaling is uniform.
- Use the existing forward passage artwork and interaction. Tideglass's forward
  exit is `sigil-passage`; the other worlds use `world-passage`. Astral's existing
  return to Verdant remains unchanged.
- Move the existing east wall just beyond the passage, its trigger and every
  retained entry/checkpoint's player footprint. Tideglass's landing is to the
  right of its exit trigger and must remain usable. Existing terrain is retained.
- Bind the start and end artwork to `PlatformerCamera`. Near a boundary, the
  camera shifts horizontally enough to include that artwork, then blends back
  to normal following as the chibi leaves. The existing lens, vertical follow
  and narrow-screen minimum horizontal span remain in charge. Cameras without
  these optional references retain their previous behavior.
- Keep player movement, jumping, portal targets, portal tapping, fall checkpoints,
  navigation and saved node IDs under their existing runtime owners. No story,
  encounter, reward or discovery components are attached to the new artwork.

The prior saved scenes placed the wall faces outside the camera's horizontal
limits. They also retained walkable space beyond the forward exits: about 31
world units in Verdant and 310 in Astral. The new bounds and stop positions are
derived from each loaded course's actual geometry, including Verdant's scene
overrides, rather than copied from those audited coordinates.

## Apply in Unity

`PlatformerWorldSceneAuthoring.AuthorCampaignBoundaries` is an explicit, narrow
operation. It requires a closed, clean batch Editor and a fresh
`AEVARETH_TEST_SESSION` token. It updates the ten canonical course prefabs and
their saved scene instances, without invoking campaign builders or the content
reset tool. It does not run on import, startup or Play Mode entry.

Use the installed Unity version and project path from
[claude-unity-setup.md](claude-unity-setup.md):

```bash
mkdir -p "$P/Logs/Boundaries"
AEVARETH_TEST_SESSION=boundaries-author-20261121 "$U" \
  -batchmode -nographics -quit -projectPath "$P" \
  -executeMethod Aevareth.Editor.PlatformerWorldSceneAuthoring.AuthorCampaignBoundaries \
  -logFile "$P/Logs/Boundaries/author.log"
```

Review and commit the resulting prefab and scene changes after the native
checks below. Inspect both the prefab and the effective scene for Verdant;
its saved scene has its own shortened course geometry. Keep existing sprite
GUIDs and portal references.

## Native visual checks

The existing `PlatformerCampaignPreview.Capture` accepts two additional location
labels. `boundary-start` restores the actual arrival entry (`First Respawn`),
while `boundary-end` restores the forward passage checkpoint. Both require
saved artwork bindings and reject a capture when that artwork is outside the
camera. The receipt includes the label, player and camera positions, and sprite
asset identity.

```bash
AEVARETH_TEST_SESSION=boundaries-preview-20261121 \
AEVARETH_PREVIEW_LOCATIONS=boundary-start,boundary-end \
AEVARETH_PREVIEW_SIZE=540x960 \
AEVARETH_PREVIEW_OUTPUT=Logs/Boundaries/540x960 \
"$U" -batchmode -quit -projectPath "$P" \
  -executeMethod Aevareth.Editor.PlatformerCampaignPreview.Capture \
  -logFile "$P/Logs/Boundaries/preview-540x960.log"
```

Capture all ten worlds at 540×960, 540×1200, 540×1440 and 768×1024, using a
fresh test-session token and distinct output directory for each run. A render
requires graphics support; do not use `-nographics` for camera previews. Review
the images for ground seating, consistent art scale, chibi visibility and HUD
overlap. A viewport-bounds assertion alone does not establish that HUD controls
leave the artwork unobstructed.

Run `PlatformerBoundaryPresentationTests` and `ExplorationContentResetTests` in
EditMode, then `PlatformerBoundaryFramingTests` in PlayMode. For example:

```bash
AEVARETH_TEST_SESSION=boundaries-edit-20261121 "$U" \
  -batchmode -nographics -projectPath "$P" -runTests -testPlatform EditMode \
  -testFilter 'PlatformerBoundaryPresentationTests;ExplorationContentResetTests' \
  -testResults "$P/Logs/Boundaries/editmode.xml" \
  -logFile "$P/Logs/Boundaries/editmode.log"

AEVARETH_TEST_SESSION=boundaries-play-20261121 "$U" \
  -batchmode -nographics -projectPath "$P" -runTests -testPlatform PlayMode \
  -testFilter PlatformerBoundaryFramingTests \
  -testResults "$P/Logs/Boundaries/playmode.xml" \
  -logFile "$P/Logs/Boundaries/playmode.log"
```

During interactive Play Mode, walk and jump into both stops, approach the exit from any
nearby raised terrain, tap each forward and backward passage, return through
Tideglass's right-side landing, and check fall respawns. Confirm that opening
Home and returning to the course preserves the existing navigation behavior.

## Verification status — 2026-11-21 source change

| Check | Result |
| --- | --- |
| Saved geometry audit | Inspected ten canonical prefabs and ten effective scenes; identified actual first entries, forward passages and retained landings |
| C# syntax and whitespace | Five changed/new C# files parse; scoped whitespace check passes |
| New script metadata | Three new scripts have metadata with unique GUIDs in the inspected source snapshot |
| Existing camera behavior | Original lens, vertical constraint, snap and smoothing method bodies are unchanged |
| Added native coverage | Thirty parameterized EditMode cases and three PlayMode framing tests; not executed here |
| Native authoring and saved asset migration | Pending; the source change does not automatically alter scenes on import |
| Unity compilation, native tests, rendered captures and Android | Pending; no native Editor or device was available in the implementation environment |

Record native authoring, compilation, test results, camera images and Android
device behavior separately when those runs are performed. Source parsing and
saved YAML inspection are not native execution or visual approval.
