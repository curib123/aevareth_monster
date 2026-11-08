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
