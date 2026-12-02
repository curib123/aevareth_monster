# Visible elemental-world boundaries

Both ends of each registered exploration course use a matched pair of
blockers. The pair reuses the course's existing terrain artwork, including
Verdant's dense green foliage and the terrain inherited by the Convergence worlds.

## Layout and behavior

- Fit the same sprite uniformly inside a 7.2-unit width and an 8.4-unit height.
  Verdant's broader foliage uses up to 8.2 units of width.
  The east copy mirrors the west. Each visible base sits at its local ground
  height, and each wall's horizontal span follows the visible artwork.
- Keep the west wall's inner face at the existing entry. Seat the east
  blocker beyond the forward passage, its trigger and the saved landing
  footprints. The solid walls extend above reachable camera terrain and jumps.
- The existing portal remains the travel interaction. The forward portal is
  `sigil-passage` in Tideglass, `convergence-gate` in Origin, and
  `world-passage` in the other worlds.
- Bind both blockers to `PlatformerCamera`. The horizontal camera limits sit at
  the sprite centers, showing the course-facing half at each stop. The camera
  blends back to normal following along the course.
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
operation. Run it in a closed, clean batch Editor with a fresh
`AEVARETH_TEST_SESSION` token. It reads the registered course list from the
Atlas and updates the saved prefabs and scene overrides. Set
`AEVARETH_AUTHOR_WORLD` to a single registered world ID for a scoped update.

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
labels. `boundary-start` uses the saved arrival entry (`First Respawn`).
`boundary-end` starts from the forward passage checkpoint and frames the east
stop from the walkable side. The capture checks that the viewport edge crosses
the sprite's center. The receipt records player and camera positions and the
sprite asset identity.

```bash
AEVARETH_TEST_SESSION=boundaries-preview-20261121 \
AEVARETH_PREVIEW_LOCATIONS=boundary-start,boundary-end \
AEVARETH_PREVIEW_SIZE=540x960 \
AEVARETH_PREVIEW_OUTPUT=Logs/Boundaries/540x960 \
"$U" -batchmode -quit -projectPath "$P" \
  -executeMethod Aevareth.Editor.PlatformerCampaignPreview.Capture \
  -logFile "$P/Logs/Boundaries/preview-540x960.log"
```

Set `AEVARETH_AUTHOR_WORLD` to a comma-separated list of registered world IDs
to select the courses for visual review. Use a fresh test-session token and
distinct output directory for each run. Camera rendering requires graphics
support. Review the images for ground seating, matched scale, player visibility
and HUD overlap. The EditMode framing checks cover 540×960, 540×1200, 540×1440
and 768×1024.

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

## Verification

- Unity batch authoring updated 25 course prefabs and nine scene overrides.
- All 75 boundary EditMode cases and three PlayMode framing cases passed.
  The EditMode cases cover matched art and wall geometry, walkable approaches
  to existing passages, portrait framing and repeatable prefab authoring.
- The graphics-enabled preview rendered both stops on every course at
  540×960. The 50 captures were reviewed as pairs.
- The broader run also reproduced the two exploration reset failures listed
  in [the known EditMode baseline](known-failing-editmode-20261130.txt).
