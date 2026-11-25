# Godmon — legendary-only visual redesign

Status: **design brief only; no replacement artwork has been generated or admitted**. The required Hades sprite reference is stored in Git LFS and must be visually inspected from the actual PNGs before rendering. Do not substitute a generic dark monster or merely recolor Hades.

## Scope and preservation

The rebrand branch has ten `MonsterDefinition` assets with `Type: 2`, one for each of the original elements. Redesign the following nine existing legendary families, five stages per family (45 PNGs). Preserve every current family name, ID, element, type, sprite GUID/local ID, acquisition rule, level, stats, skills, relic requirements, saved forms, and story references. Do not change ordinary or guardian monsters; no new families in unpopulated worlds. The dark legendary Hades (`sphyris`) is entirely excluded from the redesign and serves as the sole final rendering-style reference.

## Art contract

Inspect Hades stages 1–5 before generation. Match the actual source's linework, surface texture, lighting, material rendering, detail density, edge treatment, eye rendering and overall production style, not Hades's anatomy, demonic decorations or color palette. Every other legendary receives its own elemental color system, creature anatomy, facial features, silhouettes and signature motif.

Render five genuinely distinct poses and anatomies per family. Stage 1 is a small recognizable creature, stage 2 a developed creature, stage 3 an imposing beast, stage 4 a complete nonhuman humanoid divine ruler, stage 5 a visibly transformed ultimate deity with the recognizable features of stage 4. Stage 5 is not just a larger recolor or more decorations. Stage 4/5 must be biologically connected; no disconnected human heads, extra or misplaced limbs, accidental duplicated faces, fused hands or awkward weapon grips. Vary poses while maintaining left-facing three-quarter view, consistent perspective, and proper anatomy and grounding. Keep each complete body, wings, tails, weapons and energy inside its own canvas.

Use genuine RGBA PNG transparency, no background or labels, no smoky white matte, no fake checkerboard, no floor. Prefer individual native-resolution portraits at 1536×2048 or comparable native HD; existing update tooling requires a minimum of 1024 pixels per side and 32 pixels of transparent edge padding. No artificial upscaling to satisfy this minimum. A five-stage horizontal sheet may serve as a concept review only unless the individual cutouts independently meet the native-HD gate.

## Nine designs

### Flora — Grass

- Family ID: `kodorei`
- Creature direction: living orchid mantis / flowering dryad
- Palette: emerald, yellow-green, warm bark brown, muted gold
- Five-stage progression: tiny orchid-mantis sprite; sleek petal-armored woodland insect; upright floral beast with articulated branch limbs; mature nonhuman dryad sovereign with petal crest and rooted blade arms; divine flowering empress with a newly formed canopy silhouette and controlled seed-light ribbons.

### Poseidon — Water

- Family ID: `selendra`
- Creature direction: deep-sea shark / ocean leviathan
- Palette: deep blue, cyan, blue-violet, silver, sea gold
- Five-stage progression: small sharklike hatchling; swift finned reef hunter; armored amphibious leviathan with forelimbs; shark-headed ocean sovereign with digitigrade legs and coral trident; abyssal sea emperor with evolved crown, distinct tidal fins and ocean energy.

### Zhurong — Fire

- Family ID: `fengyra`
- Creature direction: volcanic salamander / flame sovereign
- Palette: scarlet, orange, molten gold, charcoal
- Five-stage progression: ember salamander hatchling; long-limbed volcanic crawler; powerful basalt fire drake with raised stance; reptilian humanoid flame ruler with furnace chest and molten crest; transcendent volcanic sovereign with newly shaped obsidian anatomy, branching magma armor and fire halo.

### Vayu — Air

- Family ID: `garuvia`
- Creature direction: falcon / celestial wind spirit
- Palette: sky blue, pearl white, silver, pale teal, soft gold
- Five-stage progression: small wind falcon chick; agile long-tailed falcon; four-limbed raptor beast with separate wings; avian humanoid wind monarch with functional wings and taloned feet; transcendent sky sovereign with aerodynamic crown, distinctive layered feather silhouette and ribbons of air.

### Raijin — Electric

- Family ID: `raijun`
- Creature direction: storm tiger / thunder oni beast
- Palette: electric yellow, amber gold, graphite, silver
- Five-stage progression: small tiger cub with lightning brow; agile striped storm predator; powerful thunder beast with conductive mane; tiger-faced humanoid thunder oni with clawed arms, grounded stance and a few floating thunder drums; transcendent thunder ruler with transformed crown and body plates, drum halo and restrained lightning.

### Kuraokami — Ice

- Family ID: `skadyr`
- Creature direction: snow serpent / frost dragon
- Palette: icy cyan, white, silver, pale violet
- Five-stage progression: tiny frost serpent with finlike crest; long-bodied snow serpent with ice scales; four-limbed arctic dragon with distinctive ice frills; nonhuman dragon-headed frost sovereign with upright scaled torso; transcendent frost ruler with new glacier crown and crystal mantle, controlled snow energy.

### Amaterasu — Light

- Family ID: `simuriel`
- Creature direction: sacred white fox / solar spirit
- Palette: ivory, champagne, radiant gold, cream, silver
- Five-stage progression: small sacred fox cub; lithe gold-marked fox; radiant long-legged celestial fox beast; fox-faced nonhuman solar sovereign with ray-shaped tail fan; transcendent sun goddess avatar with a transformed sun-disc silhouette and luminous gold armor.

### Manasa — Poison

- Family ID: `naginara`
- Creature direction: cobra / venom naga
- Palette: deep purple, toxic green, charcoal, amethyst, muted silver
- Five-stage progression: tiny jeweled cobra hatchling; elongated hooded venom serpent; multi-crested serpent beast with emerging forelimbs; upright naga sovereign with anatomically integrated humanoid upper torso and serpentine tail; transcendent serpent goddess with a distinct royal hood silhouette, evolved venom glands and restrained green energy.

### Athena — Psychic

- Family ID: `quetzelle`
- Creature direction: owl-sphinx / astral oracle
- Palette: lavender, violet, pale pink, silver, muted gold
- Five-stage progression: small owl-like sphinx cub; agile winged owl-beast; majestic owl-faced sphinx with separate wings and forelimbs; nonhuman owl-headed oracle warrior with an astral shield; transcendent psychic sovereign with transformed orbital crown and feather anatomy, levitating thought crystals.


## Hades — protected reference

The canonical sprite files are `Assets/_Aevareth_Monster_Realm/Art/Monsters/sphyris/stage_N/front.png` (N=1 through 5). The current manifest records the following SHA-256 values; verify them against the actual LFS payloads in a local checkout before and after admission.

- Stage 1: `3cf9f06c5f46e051be5d08175d5044cde8fe75384ae27103a01afe90cf052ca2`
- Stage 2: `2bbe1a669b9419f167042fe94022a5be3de243c7cd23833738ae88770e9bae3c`
- Stage 3: `fa46fba7635909e5bfbd4b88d98220e4db5b53c500192c483dcb44a445d830fd`
- Stage 4: `a3191b32eb7c143c7114a582d9376fe2e4ee99fb3d16f9767815c9d0abd2a7b0`
- Stage 5: `9f539c165582f151da95038bc3007728d7488e0cfd760166dade2a7abfe65c31`

Never write to Hades's definition, PNGs, metadata, idle art or manifest record.

## Admission and verification

1. Pull LFS objects in a clean checkout of this branch. Obtain the real five-stage Hades reference and inspect it against light and dark backgrounds.
2. Render each new family independently. Audit the actual 45 PNGs for identity, anatomy, left facing, stage progression, opacity/transparency, silhouette padding and visual cohesion. Do not manufacture review receipts.
3. Reuse `tools/artwork/monster_updates.py` for the reviewed mapping, image checks and import plan; use the canonical existing Unity admission workflow, not a second importer. Preserve the current mythology names and stage titles in the mapping. Ensure existing family descriptions are retained or narrowly revised to match the final approved creatures rather than the tool's generic autogenerated summary.
4. Retain old art in Git history, keep all `.meta` GUIDs and serialized sprite references, recompute actual visible bounds and update the canonical manifest metadata from the admitted pixels. Refit existing battle and UI sockets using `MonsterStageSizingAuthoring.Author` and review old idle sprites; never leave a mismatched idle sheet active.
5. Test native EditMode and PlayMode, all five forms in battle, Home, Codex, collection and exploration, relic evolution, facing, grounded contact and Android memory/appearance. Compare the five Hades PNGs and their metadata against the original branch. No production merge until visual and native validation passes.

No PNG replacement, import, native Unity execution, or device validation has been completed by this design-only branch.
