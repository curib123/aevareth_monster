# Battle World depth composition

The saved `Battle.unity` `BattleStageLayout` owns the 2.5D composition (reference
composition mode). Tune it in the Inspector, or re-apply the defaults with
*Tools > Aevareth > Battle > Apply Reference Composition Defaults*
(`BattleGroundPerspectiveAuthoring.AuthorReferenceComposition`), which rewrites only
that component's block.

| Value | Setting |
| --- | --- |
| Player ground contact | 30% across, 10% up the battlefield (unchanged; sits just above the player health panel) |
| Enemy ground contact | 79% across, **70%** up (was 64%) - farther into the arena |
| Near silhouette | 1.2x the original framing (unchanged) |
| Far silhouette | **0.58x** the original framing (was 0.66x) |

The near fighter is already bounded by the available screen width (the soft limit in
`FitReferenceFighter`), so a larger near scale is not realised on screen. The extra
depth therefore comes from the opponent standing farther back and smaller. Horizontal
contacts are unchanged so neither monster is pushed against a screen edge.

Evidence: `BattleGroundPerspectiveAuthoring.CaptureBattleDepthCandidates` renders the saved
scene and candidate tunings (read-only, closed graphics batch Editor with
`AEVARETH_TEST_SESSION`). Candidate format:
`label=playerX,playerY,enemyX,enemyY,nearScale,farScale`.

`ReferenceBattleHudTests` checks every canonical family and form on every world for
fixed contacts, no edge clipping and the opponent staying below its health panel.
The near/far visible-size ratio ceiling is 3.4 (it was 1.6; the previous ceiling was
already exceeded by large-bodied families on `main`).
