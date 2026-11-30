# Aevareth: Monster Realm — eight-skill execution polish

This commit **does not replace or modify any existing animation PNG**.
All eight original skill sprite atlases remain preserved. Only battle runtime choreography,
SFX mixing, visual-only particle timings, and optional Editor-authored
Cinemachine virtual rigs are revised.

## Unity Tools workflow

1. Pull latest `main`.
2. In an idle Unity Editor, run
   **Tools > Aevareth > Skills > Polish Eight Skill Executions and Cinemachine**.
3. Open the three-monster isolated Battle World test session, swap between
   monsters, then run the EditMode suites
   `SkillExecutionCinemachineTests` and `MonsterSkillShowcaseCheatTests`.

The authoring command edits the canonical skill **prefabs** only and
labels each processed prefab `aevareth-skill-execution-cinemachine-v1`.
Reruns skip already processed assets, preserving later Inspector edits.
It preflights all eight skills before writing the first prefab, never
regenerates their sprite sheets, never touches the combat/save IDs,
and never changes cast-count or hit-counter values.

## Presentation improvements

- **Monster anticipation:** a subtle squeeze/release follows the existing
  per-monster casting curves; original leaps, projectiles and direct dashes
  are preserved. Recoil now remains legible through the impact frame
  sequence rather than being prematurely multiplied by a short kick.
- **Cinemachine 3.1.7:** each authored prefab gains a manually sampled
  orthographic CinemachineCamera child; it is disabled for normal Brain
  selection, avoiding takeover of the regular exploration/battle Camera.
  The existing SkillAuthoredSequence samples its state and blends it with
  distinct skill-specific authored zoom, pan and tilt curves on the
  screen-space arena. The portrait HUD does not move.
- **Camera timing:** soft preparation anticipation, rising focus as the
  skill releases, maximum framed contact, deterministic short shake,
  and eased return to idle. Support skills are quieter than attacks.
  The camera remains bounded to preserve foreground monster visibility.
  **Superseded 2026-11-30:** an impact belongs to the struck monster alone. The shared arena (and with it both monsters)
  no longer zooms, pans or tilts for a hit, so the authored camera curves are no longer applied to the arena in battle
  (`BattleCinematicPlayer` restores the arena every frame; the data stays on the prefabs). The target's own reaction and
  shake are unchanged. A single-strike Direct attacker holds its contact pose for `ImpactReactionTime` (.17 of the cast)
  while the target reacts, then fits its return into the time left; Multi-Hit attackers keep their resolved strike
  timing. Measured in a live Editor (`AdventureFlowTests.OnlyTheStruckMonsterMovesDuringAnImpact`): before, the arena
  panned 10 to 52 px, zoomed up to 11% and the attacker shifted up to 105 px during the hit window; now 0 and 0.
- **VFX:** use existing artists' sprite frames, with small, clamped
  CPU particle accents and contact-gated impact bursts. Particle visuals
  never create a gameplay hit or consume a status counter.
- **SFX:** preserve original imported audio clips, add restrained
  role/element pitch accents and phase gain/ducking so charge and release
  do not mask the hit transient. Mute, world volume, reduced motion,
  and Android audio headroom are retained.
- **Cleanup:** the existing battle reset path restores arena/actor
  positions, rotations, scales and color when a cast completes or
  is cancelled. No new persistent gameplay side-effects.

## Native validation still required

The committed source can be checked by GitHub preflight workflows, but
those checks do **not** compile Unity, materialize the authored prefab
changes, play native EditMode/PlayMode tests or verify an Android device.
The Cinemachine rig is a manually evaluated virtual input to the UI
arena; no second rendering Camera is created. Preview and tune every
skill's CameraRig and animation curves in the Unity Inspector.
