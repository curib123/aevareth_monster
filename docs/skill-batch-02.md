# Skill batch 02 — eight additional authored battle presentations

The canonical combat definitions, damage, elemental multipliers, usage budgets,
status counters, capture rules, and save IDs do not change.

## Skills

| Skill | Kind | Authored sequence |
| --- | --- | --- |
| Bramble Feast | Direct / drain | Three accelerating thorn crosscuts, returning recovery pulse |
| Earthguard | Buff | Interlocked stone crowns and rising nature energy |
| Cleansing Grove | Shield / cleanse | Converging purification petals and overhead protective sigil |
| Eroding Roots | Debuff + damage | Crawling filament, paired constriction seals |
| Worldroot Rupture | Ultimate ranged | Energy seed, expanding multi-stage forest eruption |
| Aqua Slash | Direct | Three intersecting water crescents, trailing spray |
| Tide Focus | Buff | Three asynchronous tidal harmonics, persistent overhead ripples |
| Aqua Wall | Shield | Rising wall sheets, compact floating protective crest |

## HD sprite redraw — 2048 by 2048, 16 frames per skill

The polished asset package `Aevareth_Skill_Batch_02_HD_Polished_2048.zip`
contains eight transparent RGBA sprite sheets. Each has 4 columns and 4
rows of **512-by-512 frames** (2048-by-2048 overall); names and 16-frame
sequence order match the earlier 1280-by-1280 atlases.

This pack redraws Bramble Feast, Earthguard, Cleansing Grove, Eroding
Roots (cursed magenta), Worldroot Rupture, and Aqua Slash; it enhances
the original Tide Focus and Aqua Wall sheets with sharper highlights,
particles, and bloom. The last four frames visibly dissipate and the
effect clips retain transparency without colored background panels.

After pulling main, use
**Tools > Aevareth > Skills > Import Batch 02 Animation ZIP** and choose
the new HD ZIP. The importer accepts either 1280 or 2048 dimensions.
The shared Unity sprite slicer now resizes the saved rectangles from
320 to 512 pixels on upgrade while **reusing existing sprite GUIDs**.
Do not manually delete or regenerate PNG .meta files.

Android ASTC_6x6 is used by the existing importer. Review sprite
compression, mobile memory, pixel scaling, and frame animation timing
in the Unity Editor after installation; GitHub source checks are not
equivalent to an on-device visual test.

## Cinematic polish (source-controlled, safe to apply repeatedly)

The 8 Batch 02 skills now receive a distinct, non-gameplay polish pass
during **Import Batch 02 Animation ZIP**. Each 16-frame atlas uses short
overlapping phase windows and eased opacity/scale for transitions:
gathering, charging, activation/contact, then fading fragments.
There is no extra full-screen background or duplicate icon layer.
Direct skills keep their gathering art with the caster before contact;
ranged delivery follows the projectile; debuffs target the enemy.

Impact animation is paired with small, clamped CPU particle bursts and
contact-only camera recoil. The Worldroot Rupture ultimate receives the
largest (but still bounded) reaction, while buffs and shields use quieter
camera motion. Particle maxima are 40 per skill across all three emitters.

Persistent buff/debuff/shield artwork stays just above the visible
monster head, with a 12-unit gap. On a qualifying hit, its animated
loop briefly yields to a dedicated two-frame reaction, preventing
overlapping shields/auras; the fade uses the remaining two frames.
These effects **do not create gameplay hits** and do not change
hit-based status durations or per-skill cast uses.

If the 8 prefabs are **already imported**, apply the same idempotent
polish once with **Tools > Aevareth > Skills > Polish Next Eight Skill
Animations**. Repeated commands skip prefabs already labeled
`aevareth-skill-batch-02-cinematic-polish-v1`, preserving Inspector
tuning. This action refuses to run when atlas bindings are incomplete.
For new imports, the same polish runs automatically during initial
authoring, so there is no second required step.

The native EditMode suite `SecondBatchSkillAssetTests` now includes
checks for overlapping phases, non-blank frame bindings, restrained
camera shake/zoom, overhead status placement, and Android particle caps.
This is source evidence only until tests are executed in Unity.

## Import all eight animated PNGs from one ZIP

Download `Aevareth_Skill_Batch_02_16Frame_Atlases.zip` from the ChatGPT
conversation containing the sprite creation output. This ZIP contains
eight transparent 1280 x 1280 RGBA PNGs, each cut into four columns and
four rows (16 equal 320 x 320 frames). Individual names match the
canonical skill IDs.

Pull the current `main` branch, open Unity 6 with no unsaved scenes,
and use the **single Tools command**:

**Tools > Aevareth > Skills > Import Batch 02 Animation ZIP**

Choose the downloaded ZIP. The importer validates all eight files,
preserves existing sprite .meta GUIDs, imports the PNGs, slices 16
frames for each skill, and authors/upgrades the original eight canonical
skill prefabs. This also creates five small, unique synthesized WAV
cues per skill in `Audio/Skills/SecondBatch/`. The first eight fully
authored skills are untouched.

Each four-track skill cast uses frames 0–3 for buildup, 4–7 for energy
growth, 8–11 for activation or impact, and 12–15 for fade. Buff,
debuff, and shield skills also loop frames 8–11 above the monster's
visible head and react/exit using frames 12–15. Combat status
durations remain based on qualifying hits; visual particles do not
count as gameplay hits.

The lower-level **Author Next Eight Skill Cinematics** command is
still available but requires the atlases to have been imported first.

The importer uses ASTC 6x6 compression for Android and preserves
the game's fixed portrait layout. No import hooks, Play Mode entry
logic, normal save files, or game-balance definitions are modified.

For the temporary three-monster test game data, use **Tools > Aevareth >
Testing > Install Next Eight Skill Cheat Data (Test Session Only)**.
The existing **Install Eight Skill Cheat Data (Test Session Only)** command
also loads Batch 02 by default. For the original eight instead, select
**Install Original Eight Skill Cheat Data (Test Session Only)**.

Start the Unity Editor with `AEVARETH_TEST_SESSION=skill_showcase`.
The new test party is Level 100 with four equipped moves per monster:

- Leafkit: Bramble Feast, Earthguard, Cleansing Grove, Eroding Roots
- Barkskip: Worldroot Rupture, Vine Lash, Grove Focus, Root Aegis
- Aquafin: Aqua Slash, Tide Focus, Aqua Wall, Pressure Needle

That covers all eight Batch 02 skills while retaining four original skills
for quick comparisons. It unlocks the ten test atlas entrances without marking
any campaign objectives complete and writes only to the isolated test session.

Use **Tools > Aevareth > Testing > Install Next Eight Skill Cheat Data
(Test Session Only)** in an isolated test session and run the
`SecondBatchSkillAssetTests` EditMode suite before checking battle
animations, FPS, and skill status lifetimes on Android.

The committed importer source alone is not proof that native Unity
compilation, prefab generation, EditMode, PlayMode, or Android-device
tests have passed. The image assets are supplied separately as a ZIP
because binary sprites aren't included in this GitHub source commit.
