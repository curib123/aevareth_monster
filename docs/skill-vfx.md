# Native elemental skill presentation

## Presentation polish, 2026-10-27

The current skill presentation extends all 120 existing prefabs in place. Each
prefab owns its elemental phase recipe, four editable animation envelopes,
cinematic profile, skill artwork cut-in and five individual sound references.
The four native phases now have independently selected formations, elemental
contours and tactical silhouettes, including piercing, drain, stance, cleanse,
sunder and shield-breaking variants. The existing canonical release/contact
bridge and each prefab's authored duration/markers remain unchanged.

`SkillCinematicProfile` controls preparation/recovery easing, zoom, pan, tilt,
impact response and cut-in composition. `SkillCinematicCutIn` supplies a bounded
stage ribbon with the actual caster's transient sprite and skill artwork/name;
it clears before contact, never captures input and never moves the HUD. Setting
its profile opacity to zero disables that optional ribbon. Profiles support
deterministic scrubbing, mirrored casters and reduced motion/flash. Runtime
camera/actor poses and owned audio are restored on cancellation, disable, target
loss and pooled reuse. The cast clock starts at admission; preceding scene-load
work cannot prepay the charge/release/contact sequence. Impact holds consume only
their actual local interval and never alter global time.

The 60 skills with real persistent mechanics include a dormant
`SkillStatusPresentation` design. `SkillStatusController` owns at most fourteen
reused markers (shield plus six statuses for each fighter). It observes completed
combat snapshots and shows actual remaining turns and absorbable shield HP.
It does not run status timers, spend move uses or infer persistence for instant
drain healing/cleansing. Completed-turn admission avoids revealing the future
enemy action from the atomic battle state during the player's cinematic.

All 600 existing V2 WAV paths/GUIDs retain distinct charge, release, contact,
block and recovery cues. Refined textures use integrated frequency sweeps,
filtered noise, role-specific transients and short finite dark reflections.
Three reused voices duck preparation/release around contact, keeping impact
independent through recovery. The original 100 cues and current music remain
intact. The shared single-pass shader adds an editable shaded edge for readable
effects against bright arenas; no lights, render passes or particles were added
for that contrast treatment.

Open **Tools > Aevareth > Skill Prefab Studio**, then select a skill prefab to
play/scrub its VFX, cut-in and authored camera framing. Optional caster/receiver
sprite fields accept any compatible monster. Reverse direction, block and
reduced-motion controls support isolated inspection. Sound references can be
selected for Unity Inspector audition; the window does not play a mixed battle
soundtrack. It uses a disposable preview scene and never starts combat, opens
the active scene or reads/writes player saves. Refresh the preview after editing.

Explicit authoring in the disposable validation identity:

```text
Aevareth.Editor.NativeSkillVfxSceneBuilder.BuildVfxOnly
Aevareth.Editor.NativeSkillSoundBuilder.BuildAndBind
Aevareth.Editor.SkillCinematicAuthoring.UpgradeExistingPrefabs
Aevareth.Editor.SkillStatusAuthoring.UpgradeExistingPrefabs
```

The broad elemental builder calls those stages while retaining existing prefab
objects and tuning. Visual-only authoring never regenerates audio. Repeated
authoring preserves current recipe curves, cinematic typography/layout, status
accents, particle modules, material settings and animation assets. Particle and
ribbon ceilings remain 192 and two per cast; the cinematic mesh is bounded to
512 vertices. Only presentation code consumes these effects; combat rules,
monster compatibility, saves and world identifiers remain authoritative.

Validation evidence is under `Logs/SkillPolish/2026-10-27/`: **1,621/1,621 broad
EditMode tests**, **280/280 final focused EditMode checks** after the clock fix,
and **18/18 final native PlayMode checks**, all zero failures/skips. The clock fix
has a regression using a real preceding slow frame. All 120 skills were sampled
after warm-up: peak 112 live particles, zero managed bytes per repeated native
sample, median 127.635 microseconds and maximum 274.31 microseconds on the Editor
host. Those CPU measurements exclude uGUI/GPU and complete-frame costs.

Four-phase captures cover all 120 production prefabs (480 frames, twenty sheets),
with additional real combat-state status renders and an independent Studio
render/scene-isolation check. The Studio camera explicitly uses Game camera type
so uGUI cut-ins/portraits render in its disposable preview scene. Independent
review inspected all twenty sheets for invalid rendering, stage bounds and HUD
placement. Basic effects intentionally remain smaller than finishers; pale effects
can be subtle against similarly colored paintings.

The guarded application preserves 4,323 original inputs, including all 1,278
canonical monster files. All original prefab objects/GUIDs and mechanic/timing
metadata, original cue/meta files, Data, scenes, world IDs, packages and main
settings remain intact. Source and applied assets match the validated candidate.
Tests/builders used the disposable validation identity; actual player saves were
not used. No new release/APK build or physical-device FPS/thermal/speaker test is
claimed. Desktop tests and PCM measurements do not establish subjective sound
quality on a phone.

## Previous native delivery, 2026-10-23

The 2026-10-23 redesign upgrades all 120 existing skill prefabs in place across
Land, Water, Fire, Air, Electric, Ice, Light, Dark, Poison and Psychic. Each move
has a named presentation recipe, layered native particles, delivery ribbons,
ground reactions, an animated rune, five individual sound textures and
role-sensitive battle-stage choreography. The original monster production
library, skill identities, prefab GUIDs/local objects, rule properties, damage,
progression, saves, scenes and gameplay authority are preserved.

Direct moves wind up, travel and strike with contact-timed claw crescents;
ranged moves carry textured projectiles and trails, with narrower piercing
variants. Buffs rise around the caster, shields form faceted perimeters, debuffs
bind the receiver, and draining attacks return motes. Finishers use elemental
formations: roots, tidal crests, flame plumes, spiral wind, forked lightning,
ice columns, radiant spokes, imploding darkness, miasma and psychic orbits.

`BattleSkillPresentation` maps each prefab's authored preparation, release,
contact and recovery markers onto the retained canonical timeline. Hit visuals,
sound and battle feedback share contact. Direct target slashes begin at .53;
approach effects remain distinct. Existing local impact holds never change
`Time.timeScale`. Camera pushes, small tilts, pans, windup, recoil and local color
accents operate on the battle stage and fighter art; the portrait HUD stays fixed.

`SkillVfxLayer` samples four Particle Systems, two Trail Renderers, one ground
Line Renderer and a shared Animator clip. A procedural texture atlas, ribbon
texture, three shared materials and the small unlit URP-compatible
`Aevareth/Elemental Cast` shader avoid new rendering-package dependencies.
This painted uGUI battle does not need new VFX Graph or Cinemachine packages.
Lighting uses localized particle/color accents rather than realtime lights.

Each skill adds original charge, release, impact, block and recovery PCM textures
in `Audio/Skills/V2`: 600 unique mono cues at 22.05 kHz, with fades and bounded
headroom. All 100 original cues remain intact. Three reused AudioSources allow
phase overlap without one phase changing another's pitch. Mute, interruption,
disable and reset stop every owned voice. Reduced motion removes camera/actor
movement, delivery ribbons and animated rune rotation/scale while retaining
readable quiet particles and feedback.

Only one cast is active; the existing cache holds at most twelve skill instances.
Each instance has a maximum 192-particle budget, two fourteen-point ribbons and
a forty-eight-point ground ring. Native sampling reuses its buffers and shared
materials. No collisions, realtime lights, shadow casting or gameplay RNG are
used. Reset, replacement, target loss and scene teardown clear native state and
restore presentation poses.

Local desktop measurements sampled every skill after warm-up: peak 112 live
particles, zero managed allocations over 100 repeated native samples per skill,
median 144.18 microseconds per sample and maximum 405.85 microseconds in the
Editor playback run. The Windows player measured a median 95.65 microseconds and
maximum 127.73 microseconds, also with zero warm managed allocations. These measurements exclude retained uGUI mesh rebuilding
and GPU frame cost. They do not establish phone FPS, thermal behavior, cold-load
memory or actual-speaker sound quality; physical mobile validation remains open.

Authoring is explicit and guarded by the isolated
`CodexValidation/AevarethExplorationValidated` identity:

```text
Aevareth.Editor.NativeSkillVfxSceneBuilder.BuildAndRender
```

This upgrades existing prefab contents without recreating original objects,
generates the shared assets and individual sounds, and captures four phases of
every skill. The full elemental asset builder also invokes this upgrade;
`RefreshRuleMetadata` continues to retain presentation tuning. Never author in
the player's open project or use actual player saves for validation.

Evidence is under `Logs/SkillVfx/2026-10-23/`: per-ID before/after audits, native
and lifecycle regression results, exact preservation checks, four-phase frames
for all 120 moves, ten twelve-skill impact sheets, a searchable local gallery,
and ten-element offline camera timeline samples with a phase-aligned cue audition.
The movie is a sampled presentation preview, not a recorded battle/audio session.
Static captures approximate the rune accent; the playable preview uses its
actual Animator clip. The independent review's contact-timing correction was
verified RED→GREEN, followed by a 992/992 EditMode pass with no failures/skips.
The full standalone Windows suite passed 120/120 with no failures/skips. The non-development seven-scene Windows x86_64 build passed with zero errors and the existing 485 packaged shader warnings, with no new warning families or project-shader warnings.

Unity MCP was requested and probed. Its local endpoint refused connections,
and Windows Application Control blocked the installed server launcher. That
restriction was respected. All authoring, renders and tests used the isolated
Unity Editor CLI; no MCP execution is claimed.

[Playable Windows ZIP](../Builds/Windows/Aevareth-Skill-VFX-2026-10-23.zip) · [Review gallery](../Logs/SkillVfx/2026-10-23/FinalPreviews/skill-gallery.html) · [Camera and sound preview](../Logs/SkillVfx/2026-10-23/FinalPreviews/ten-elements.mp4).
