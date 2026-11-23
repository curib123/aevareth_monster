# Expanded-world monster concept sheets

Selected full-bodied monster concepts for the twelve added worlds in **Aevareth: Monster Realm**.

This collection contains **12 transparent PNG sheets, 60 family concepts, and 300 evolution designs**. Each sheet has five family rows, ordered top to bottom, with stages 1–5 read left to right. All views are front or front three-quarter.

## Sheets and family rows

| World | Element | Native size | Family rows, top to bottom |
| --- | --- | --- | --- |
| [Terra Crown Badlands](terra-crown-badlands.png) | Land | 1268 × 1241 | 1. Craggnash; 2. Terragait; 3. Dunewisp; 4. Stridrift; 5. Ochremaw |
| [Dragonspire Aerie](dragonspire-aerie.png) | Dragonic | 1261 × 1247 | 1. Vowcarapace; 2. Crestvigil; 3. Oathsovereign; 4. Hexadrift; 5. Crownmaw |
| [Mythveil Gardens](mythveil-gardens.png) | Mythic | 1218 × 1291 | 1. Pearlgrin; 2. Veilstrider; 3. Ivoryveil; 4. Lotuflare; 5. Roseregent |
| [Emberfrost Rift](emberfrost-rift.png) | Fire + Ice | 1254 × 1254 | 1. Brimmaw; 2. Thawstride; 3. Vaporveil; 4. Trifrost; 5. Meltlurker |
| [Steelcrest Citadel](steelcrest-citadel.png) | Metal | 1217 × 1293 | 1. Kraggrin; 2. Velmourn; 3. Slinkforge; 4. Quellox; 5. Gravenulk |
| [Sapphire Spires](sapphire-spires.png) | Crystal | 1254 × 1254 | 1. Asterquill; 2. Tesselmar; 3. Vitravax; 4. Nymerune; 5. Quoradon |
| [Prismtide Lagoon](prismtide-lagoon.png) | Crystal + Water | 1199 × 1312 | 1. Quartztide Bront; 2. Foamstep Triskel; 3. Spirebreast Veilor; 4. Mistveil Oru; 5. Tidebelly Muru |
| [Cedarheart Grove](cedarheart-grove.png) | Wood | 1262 × 1246 | 1. Burlumb; 2. Sapstrider; 3. Cedarjaw; 4. Amberfloat; 5. Cedarcoil Ruun |
| [Stormroot Wilds](stormroot-wilds.png) | Electric + Wood | 1271 × 1237 | 1. Thornvolt Rakk; 2. Coilstep Zumi; 3. Rootlash Skorr; 4. Stormmantle Vesh; 5. Boltcrest Tarn |
| [Clearpane Terraces](clearpane-terraces.png) | Glass | 1268 × 1240 | 1. Glazeling; 2. Veilmaw; 3. Shardbelly; 4. Prismgullet; 5. Clearlume |
| [Neonvault Sanctum](neonvault-sanctum.png) | Tech | 1278 × 1230 | 1. Nexogrit; 2. Pulseryn; 3. Auralisk; 4. Codaveil; 5. Fluxmaw |
| [Twinfold Confluence](twinfold-confluence.png) | Hybrid | 1218 × 1291 | 1. Concorda; 2. Twindrift; 3. Crestrift; 4. Equilume; 5. Bindrift |

The family names above are concept labels. They do not rename registered monsters, define replacement IDs, or imply a mapping to existing runtime families.

## Design direction

The artwork follows the user's supplied polished 2D fantasy evolution references: expressive faces, substantial organic bodies, readable silhouettes, and detailed elemental ornament. The final-stage direction introduces changes in anatomy, stance, crests, mantles, or signature features, with external auras matched to each world.

| World | Palette | Aura |
| --- | --- | --- |
| Terra Crown Badlands | ochre, sandstone, amber, cream, small turquoise accents | Golden sand and mineral energy |
| Dragonspire Aerie | deep jade, bronze, ivory, restrained crimson | Jade and ivory draconic force |
| Mythveil Gardens | pearl, cream, soft aqua, dusty rose, gold | Opal and lotus magic |
| Emberfrost Rift | ember orange, glacier blue, white steam, gold | Fire, frost, and steam |
| Steelcrest Citadel | steel silver, gunmetal, slate blue, small bronze accents | Metallic ribbons |
| Sapphire Spires | sapphire blue, quartz white, pale stone, small prismatic highlights | Blue-white crystal field |
| Prismtide Lagoon | turquoise, sapphire, quartz, pale stone, white foam | Water and crystal energy |
| Cedarheart Grove | cedar red-brown, honey timber, amber, cream, russet | Amber sap and warm wood light |
| Stormroot Wilds | bark brown, golden yellow, deep forest green, storm grey | Golden lightning and root-shaped energy |
| Clearpane Terraces | sea-glass turquoise, clear glass, pale stone, cream, small amber accents | Lens and refraction effects |
| Neonvault Sanctum | gunmetal, neon violet, small amber accents | Circuit patterns and hexagonal energy fields |
| Twinfold Confluence | warm amber, cool blue, crimson, gold, silver, cream | Paired elemental fusion ribbons |

## Production status

These are retained **source concepts**, not accepted import sheets. They are approximately 1.2–1.3K pixels per side, not UHD individual monsters. Cutting a sheet into 25 designs does not produce HD sprites.

The visual five-by-five layout is not a validated equal-cell atlas. Some aura particles reach the canvas edges. Preserve each original PNG; create separately reviewed, correctly padded individual renders before runtime use. This collection provides no crop rectangles, back-view art, or 16-frame idle animations.

The existing monster admission workflow in `tools/artwork/monster_batches.py` and its manifest remains authoritative. These files are outside `accepted/`, `prepared/`, and `Assets/`, and are not automatically imported or connected to MonsterDefinition assets.

## Provenance and verification

[provenance.json](provenance.json) records the original generated filenames, world and element assignments, family row order, actual native dimensions, byte sizes, alpha range, SHA-256 checksums, and Git blob hashes.

The PNG bytes are preserved from the selected full-bodied set reviewed in the ChatGPT design session. Earlier exploratory and abstract variants are not part of this selected collection.

The directory-local `.gitattributes` stores only these twelve source PNGs directly in Git, consistent with the repository's existing explicit image exceptions. All existing artwork's LFS configuration remains intact. Each PNG is smaller than 3.4 MB; the twelve total 37,845,100 bytes.

Verification for this source-art addition covers PNG decoding, dimensions, transparency, row/family counts in the provenance record, local hashes, and matching uploaded Git blob hashes. It does not assert Unity import, EditMode, PlayMode, camera, or device validation.

