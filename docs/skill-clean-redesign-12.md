# Aevareth — 12 clean/minimal skill sprite redrafts (two rounds)

The user-supplied reference animations are **protected and unchanged**:
Leaf Dart, Pressure Needle, Grove Focus, and Seed Lance. Only the other
12 authored skills are included. The result is divided into two packages,
six independent transparent 16-frame sprite atlases in each.

## Animation design

Every PNG uses a 4 x 4 atlas with 512 x 512 cells (2048 x 2048 total),
straight RGBA transparency, no baked UI, no white background, no pale
glowing plate, no outer white fog, and minimal elemental VFX. The
progression is gathering (frames 1–4), charge/movement (5–8),
activation/impact (9–12), and recovery/dissipation (13–16).
The combat rules, skill usage counts, native damage and persistent
hit-based status timers are untouched.

**Round 1:**
- Vine Lash — vine buildup, direct lash, impact, recoil
- Root Aegis — interlocked leaf shield, steady icon, hit reaction, fade
- Thornbind — restraining thorn wreath, tighter bind, release
- Verdant Surge — focused leaves and a flying green surge, impact
- Bramble Feast — snapping bramble bud and drain finish
- Earthguard — forming protective earthen/nature crown

**Round 2:**
- Cleansing Grove — lotus-like cleansing shield, protective pulse
- Eroding Roots — purple cursed root bind/debuff
- Worldroot Rupture — ground seal, rooted eruption, impact aftermath
- Aqua Slash — crescent wave attack and spray
- Tide Focus — calm water-ring buff and focus crest
- Aqua Wall — protective water dome, bubble hold and fade

## Unity import workflow

Pull latest `main` before importing. For Round 1, select
**Tools > Aevareth > Skills > Import Clean Original Four Animation ZIP**
and choose `Aevareth_Clean_Skill_Redesign_Round_1_6_Atlases.zip`.
It updates only Vine Lash, Root Aegis, Thornbind and Verdant Surge, using
their existing atlas filenames and Unity sprite GUIDs. It deliberately
does **not** alter the four protected reference skills.

For the other eight skills, choose
**Tools > Aevareth > Skills > Import Batch 02 Animation ZIP**
and select `Aevareth_Clean_Skill_Batch_02_Unity_Importer_8.zip`.
This combined Batch 02 ZIP contains Bramble Feast and Earthguard from
Round 1 plus all six skills from Round 2. It is necessary because the
existing Batch 02 authoring validates all eight canonical names.
The separate Round 2 ZIP is provided for review and archival purposes.

All sprites remain Editor-authored and the existing prefab GUIDs are
preserved; Android compression is ASTC 6x6. Run Unity EditMode tests
(`SecondBatchSkillAssetTests`) and PlayMode battles in the isolated
three-monster skill showcase. No native Unity or Android-device
render validation can be inferred from passing GitHub preflights.
