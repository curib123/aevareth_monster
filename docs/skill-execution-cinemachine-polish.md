# Aevareth: Monster Realm — 16-skill execution polish

This commit **does not replace or modify any existing animation PNG**.
All existing 16-frame original/reference sprites and the two clean
12-skill redraw rounds remain preserved. Only battle runtime choreography,
SFX mixing, visual-only particle timings, and optional Editor-authored
Cinemachine virtual rigs are revised.

## Unity Tools workflow

1. Pull latest `main`.
2. Install the 12 clean animation atlases through
   **Tools > Aevareth > Skills > Import All 12 Clean Skill Animations**
   if not already imported. This also repairs the four reference-skill
   hit sprite playback.
3. In an idle Unity Editor, run
   **Tools > Aevareth > Skills > Polish 16 Skill Executions and Cinemachine**.
4. Open the three-monster isolated Battle World test session, swap between
   monsters, then run the EditMode suites
   `SkillExecutionCinemachineTests`, `AllTwelveSkillImportTests`,
   and `SecondBatchSkillAssetTests`.

The authoring command edits the canonical skill **prefabs** only and
labels each processed prefab `aevareth-skill-execution-cinemachine-v1`.
Reruns skip already processed assets, preserving later Inspector edits.
It preflights all 16 skills before writing the first prefab, never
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
