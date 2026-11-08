## Single-ZIP import for both rounds (recommended)

Download the verified package
`Aevareth_12_Clean_Skills_One_Click_Unity_Import.zip`. The root of the ZIP
contains **exactly 12 PNGs**, each 2048×2048 (4×4 cells of 512×512).
The six Round 1 PNGs are byte-for-byte preserved from the earlier Round 1
archive; all six Round 2 PNGs are present, too.

After pulling main in Unity 6, select:

**Tools > Aevareth > Skills > Import All 12 Clean Skill Animations**

Choose that one ZIP. The importer validates all 12 image dimensions, original
reference skill dependencies, and existing canonical prefabs before writing
the files. It preserves PNG meta files and reuses sprite subasset IDs when
reslicing, with Android ASTC 6×6. It applies the original four non-reference
art replacements, authors the eight Batch 02 prefabs, and applies the latest
cinematic polish in one Editor operation. Running the command does **not**
modify normal player saves or combat definitions.

The same operation also installs the original four reference-skill
**contact-frame playback repair** without replacing their PNGs:

- **Leaf Dart, Pressure Needle, Seed Lance:** buildup/delivery artwork remains
  on the caster or moving projectile; original atlas frames 9–16 become a
  dedicated contact-and-fade overlay **on the enemy monster**.
- **Grove Focus:** its original leaf and pollen buildup remains unchanged;
  frames 9–16 play as buff activation **above the casting monster**, not the
  enemy. Persistent buff status remains hit-based.

At the actual contact marker, the first impact image is already visible.
Frame playback uses the skill's real local contact clock (not a fixed .53
canonical timestamp), progressing through all 8 contact/recovery images
before fading. The old overlapping target contact track is suppressed to
avoid duplicate visual layers. Existing runtime particle impacts are
decorative only; they do not create extra gameplay hits.

The separate repair command,
**Tools > Aevareth > Skills > Repair Original Four Contact Animations**,
is available for someone who wants only to correct those four impact
overlays and leave the 12 redesigned sprite sheets as they are.

### Verification required in Unity

Run EditMode tests `AllTwelveSkillImportTests` and
`SecondBatchSkillAssetTests`, then native PlayMode battles in the isolated
three-monster showcase. Check projectile contacts on both player-to-enemy
and enemy-to-player, support activation placement, sprite sorting, and
Android device framerate. GitHub source checks and ZIP validation cannot
establish that native tests or actual on-device combat rendering passed.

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
