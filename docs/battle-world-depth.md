# Battle World depth composition

`Battle.unity` owns the authored battle plane, the three moving depth planes,
the atmosphere graphics, and the monster, shadow, and HUD sockets.
`MonsterStageSizing` measures the visible body, including for artwork with
uneven padding. `BattleStageLayout` reserves enough room for the largest
form at both contacts and uses a fixed Stage 1 size within each viewport.
Stage 1 targets 0.80× the unscaled fitted silhouette. The shared viewport
fit can reduce that target to leave room for Stage 3. Stage 2 uses 1.3×
the resulting Stage 1 size. The Stage 3 slot is 1.5× the Stage 1 slot.
Each active final form fills the height of its own slot. The top of the
visible artwork reaches the slot's upper edge, and the feet keep their
authored ground contact or hover. The far slot uses the same depth scale
as the fighter.

Width is fitted independently using painted area and body height. A wide
fighter can reach the top of its slot while leaving room for a direct attack.
Wing and tail tips may extend offscreen. Each side's central 90% of
horizontal paint stays in view, and the full height clears the health panels.

To refresh the measurements after an art edit, run
`Aevareth.Editor.MonsterStageSizingAuthoring.BakeBattleFinalFormSizes`
in a scoped batch Editor. The command writes to `MonsterStageSizing.asset`.
Near and far positions apply their own perspective scale. Movement during a
direct attack uses the same perspective, with elevation independent of depth.

The arena takes up the upper 75% of the playable portrait area. The lower
25% holds the command deck with a two-by-two skill grid and the Items,
Switch, and Retreat controls. The deck and the four painting planes share
an edge at the safe-area boundary. The player stands low on the left and the
opponent stands higher on the right. The enemy health plate is in the upper
left, and the player's health plate sits 16 reference pixels above the
deck. Each plate gives the element icon its own column beside the
fighter's name, level, and HP.

## Paintings and depth

Each realm supplies one arena texture through its existing `MapDefinition`.
The full-size battlefield layer stays fixed. The midground samples a feathered
band around the painted horizon, the background samples the upper sky and
distant forms, and the foreground samples the lower outer edges. Each layer
has a separate authored motion range. Source-edge attenuation keeps every
sample inside the painting. The moving layers use the same texture as the
battlefield and only emit geometry for their visible regions. Their combined
painting meshes use at most 436 vertices. The battlefield is a fixed quad, and
the ambient clock samples moving geometry at up to 24 Hz.

The scene's `BattleEnvironmentMotion` stores a painted horizon and ambient
color for each realm. All four planes use the same horizon-aligned cover
crop, which preserves the art's proportions as the portrait viewport changes.
The existing elemental atmosphere follows the battle motion clock and the
reduced-motion setting. Native creature renderers take a small amount of
the realm color while retaining their sprite and skill-driven color.

The 25 realms each have an original portrait painting. Each uses mildly
elevated, three-quarter perspective, with open foreground to frame the
fighters. Verdant Reach has a battle-only painting so the original title
and loading backdrop can serve its existing screens.

## Authoring and verification

Run the following explicit menu methods in a clean batch Editor with a fresh
`AEVARETH_TEST_SESSION` token when applying the Battle World defaults.
The first method binds the paintings, positions the depth planes, and sets
their horizon defaults. The second styles and positions the saved battle HUD.

- `Aevareth.Editor.BattleGroundPerspectiveAuthoring.AuthorDepthPlanes`
- `Aevareth.Editor.BattleGroundPerspectiveAuthoring.AuthorReferenceComposition`

For portrait camera evidence, run
`Aevareth.Editor.BattleGroundPerspectiveAuthoring.CaptureBattleWorlds` with
graphics and `AEVARETH_CATALOG_CAPTURE_DIR` set to a new output folder outside
`Assets`. It captures early and final forms from each world's encounter
roster at both battle depths and writes the exact map, form, and contact
data beside the images.
Use `CaptureFinalFormComparisons` on the same authoring class to render every
active Stage 3 form on both sides in Verdant Reach and four mixed pairs at
the same camera settings.
The native layout tests exercise the entire active Stage 1–3 catalog and
check critical shape and safe-area limits across all worlds.

In the 360 × 640 battle camera, all 174 active final forms filled a
181.1-pixel foreground slot and a 115.9-pixel far slot. Dawnsail's
foreground height grew from 87.0 to 181.1 pixels and Reefspire's from
93.6 to 181.1. The camera comparison also checked four mixed pairs at
540 × 960. The painted widths and foot positions matched the previous
framing in all 178 captures.

The original depth validation on November 27, 2026 produced 50 battle camera
frames across 25 worlds and native visibility checks on both sides for 552 forms across
184 illustrated families. Within that catalog, 522 forms are active. The
largest deviation between the expected 1.50× or 2.25× ratio and the
projected visible body bounds was below 0.000005. The focused suite passed
151 EditMode and 18 PlayMode checks, including all-world texture rebinding,
actual Grass and Tideglass encounters, and restored direct-attack poses.
The workspace had no Android device or emulator for on-device profiling.

Before this size adjustment, the portrait redesign's native sizing test
measured the Stage 1 pair at 543.2 and 347.7 reference pixels, up from
216.0 and 138.2 under the same layout with magnification set to one.
The catalog test also checked all 522 active forms for visibility at both
battle depths.
Unity rendered 52 camera frames across all 25 worlds, including Stage 1
matchups in Verdant Reach and Emberfall Peaks. All five selected PlayMode
checks and both camera checks for the item drawer passed. The headless
EditMode suite passed 121 checks and reproduced eight existing failures.
