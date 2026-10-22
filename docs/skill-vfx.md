# Native elemental skill presentation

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
