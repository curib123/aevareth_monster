# Battle World depth composition

`Battle.unity` owns the authored battle plane, the three moving depth planes,
the atmosphere graphics, and the monster, shadow, and HUD sockets.
`BattleStageLayout` fits one maximum monster size to both ground contacts and
the available combat area. `MonsterStageSizing` applies the same visible-body
scale to every family. The near and far positions then apply their own
perspective scale. Movement during a direct attack uses the same perspective,
with elevation independent of depth.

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

The scene's `BattleEnvironmentMotion` stores a horizon and ambient color for
each realm. Wider viewports preserve the horizon with an aspect-preserving
crop. The same projection converts painted coordinates into combat contacts.
The existing elemental atmosphere follows the battle motion clock and the
reduced-motion setting. Native creature renderers take a small amount of
the realm color while retaining their sprite and skill-driven color.

Eclipse Eternum, Psionic Crystal Nexus, and Aevareth Origin Realm have their
own painted arenas. The artwork uses the existing angular terrain and
storybook style. Its lower two-thirds provide the continuous walkable plane.

## Authoring and verification

Run the following explicit menu methods in a clean batch Editor with a fresh
`AEVARETH_TEST_SESSION` token when adding Battle World content. The first
method preserves existing layer and realm settings on repeat runs. The
second applies the reference combat composition defaults.

- `Aevareth.Editor.BattleGroundPerspectiveAuthoring.AuthorDepthPlanes`
- `Aevareth.Editor.BattleGroundPerspectiveAuthoring.AuthorReferenceComposition`

For portrait camera evidence, run
`Aevareth.Editor.BattleGroundPerspectiveAuthoring.CaptureBattleWorlds` with
graphics and `AEVARETH_CATALOG_CAPTURE_DIR` set to a new output folder outside
`Assets`. It captures early and final stages from both battle depths in
every world and writes the exact map, form, and contact data beside the images.
The native layout tests exercise the entire active Stage 1–3 catalog and
check critical shape and safe-area limits across all worlds.

The November 27, 2026 validation produced 50 battle camera frames across
25 worlds and native visibility checks on both sides for 552 forms across
184 illustrated families. Within that catalog, 522 forms are active. The
largest deviation between the expected 1.50× or 2.25× ratio and the
projected visible body bounds was below 0.000005. The focused suite passed
151 EditMode and 18 PlayMode checks, including all-world texture rebinding,
actual Grass and Tideglass encounters, and restored direct-attack poses.
The workspace had no Android device or emulator for on-device profiling.
