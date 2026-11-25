# Godmon — legendary-only visual redesign

Status: **design brief and preliminary concept audit only; no replacement or new legendary artwork has been approved or admitted**. The required Hades sprite reference is stored in Git LFS and must be visually inspected from the actual PNGs before rendering. Do not substitute a generic dark monster or merely recolor Hades.

## Scope and preservation

The rebrand branch has ten existing `MonsterDefinition` assets with `Type: 2`. The expanded design scope covers all 24 campaign world slots: 18 individual elements and six Hybrid worlds. Redesign nine existing legendary families (45 replacement PNGs) and propose one new legendary family for each of the 14 missing world slots (70 new PNGs). Keep Hades (`sphyris`) and his five original forms untouched as the sole final rendering-style reference. The completed design target is 24 legendary families / 120 forms, of which 23 families / 115 forms require new artwork. Origin Realm is the 25th, endless postgame world and has no dedicated legendary family or relic. Preserve every existing family name, ID, element, type, sprite GUID/local ID, acquisition rule, level, stats, skills, relic requirements, saved forms, and story references. Do not change ordinary or guardian monsters. The 14 new families are concepts only: do not create or enable gameplay definitions, encounter pools, or rewards until their artwork, balance, unique IDs, world bindings and native tests are approved. All six fusion families must use the existing Hybrid element and their own world-specific `UltimateRelicId`; do not add enum values or invent fixed pairings for Twinfold.

## Art contract

Inspect Hades stages 1–5 before generation. Match the actual source's linework, surface texture, lighting, material rendering, detail density, edge treatment, eye rendering and overall production style, not Hades's anatomy, demonic decorations or color palette. Every other legendary receives its own elemental color system, creature anatomy, facial features, silhouettes and signature motif.

Render five genuinely distinct poses and anatomies per family. Stage 1 is a small recognizable creature, stage 2 a developed creature, stage 3 an imposing beast, stage 4 a complete nonhuman humanoid divine ruler, stage 5 a visibly transformed ultimate deity with the recognizable features of stage 4. Stage 5 is not just a larger recolor or more decorations. Stage 4/5 must be biologically connected; no disconnected human heads, extra or misplaced limbs, accidental duplicated faces, fused hands or awkward weapon grips. Vary poses while maintaining left-facing three-quarter view, consistent perspective, and proper anatomy and grounding. Keep each complete body, wings, tails, weapons and energy inside its own canvas.

Use genuine RGBA PNG transparency, no background or labels, no smoky white matte, no fake checkerboard, no floor. Prefer individual native-resolution portraits at 1536×2048 or comparable native HD; existing update tooling requires a minimum of 1024 pixels per side and 32 pixels of transparent edge padding. No artificial upscaling to satisfy this minimum. A five-stage horizontal sheet may serve as a concept review only unless the individual cutouts independently meet the native-HD gate.

## Mandatory visual quality gate — before any sprite replacement and before production

**Fail closed.** Every one of the 115 proposed new or replacement sprites must pass individual inspection, all four adjacent-stage comparisons in each of the 23 changed families, a full five-stage lineup review, and a cross-family style review. A beautiful final stage does not excuse a weak earlier stage. No partial family replacement, automatic approval, averaging of scores, or production admission with an unresolved defect. Hades remains an immutable reference, not a replacement candidate.

### Gate A — individual sprite review (115/115)

Inspect the actual native PNG at 100% and enlarged detail, then preview it at the intended game size on both light and dark backgrounds. Check every head, eye, mouth, limb, digit, joint, wing, tail, armor piece, accessory, weapon and energy effect, including partially obscured anatomy.

- **Art quality and creativity:** production-quality, attractive, deliberate composition; unique creature design and memorable silhouette; no generic repeated body template, lazy recoloring, excessive decoration, muddy textures, inconsistent lighting or unfinished details.
- **Anatomical integrity:** believable attachment and articulation of every body part for its species; balanced proportions, proper perspective and weight distribution, functional claws and hands, natural expression and convincing weapon grips. Reject malformed or fused digits, accidental extra or missing limbs, duplicated faces, twisted joints, floating fragments, melted forms, impossible overlaps, contradictory symmetry or other unintended AI artifacts. Intentional fantastical anatomy must be visibly coherent.
- **Pose and orientation:** each stage has its own pose, posture, gesture, expression and body language; every stage faces left at the same three-quarter viewing angle. Never accept a reversed, mirrored-to-the-right, frontal or rear-facing stage. The full silhouette must remain legible and grounded or intentionally hovering in accordance with its creature design.
- **Rendering consistency:** compare against the actual Hades reference for linework, texture, shading, material response, edge quality, detail and lighting. Preserve the new family's own element-specific palette and creature identity; do not copy Hades's silhouette.
- **Production sprite integrity:** native HD, actual RGBA alpha, crisp edges, no white haze or matte, labels, background, clipped anatomy, stray pixels or excessive detached effects. Use the existing pixel-validation and transparent-padding requirements in the art contract; reject fake resolution achieved by upscaling.

### Gate B — evolution continuity and distinction (92/92 transitions)

Review stages 1→2, 2→3, 3→4 and 4→5 side by side for each of the 23 changed families, at comparable display scale and as silhouette-only previews. Every transition must introduce a meaningful, creatively designed anatomical transformation: body structure, proportions, head or facial structure, limb development, appendages and/or silhouette. Pose differences, size increases, a new crown, added armor, aura, or recoloring alone are not evolution.

- **Stage 1 — Basic:** small, clearly identifiable original creature with believable anatomy and a simple silhouette.
- **Stage 2 — Awakened:** an independently designed developed creature, not an enlarged Stage 1; demonstrate a new biological structure or meaningful proportional change.
- **Stage 3 — Ascendant:** a visibly distinct intermediate beast that plausibly bridges the earlier creature and its mature divine form.
- **Stage 4 — Divine:** the complete, mature, natural final evolution. Its nonhuman humanoid structure must arise coherently from earlier anatomy and retain identifiable family motifs.
- **Stage 5 — Transcendent:** an unmistakable ultimate evolution appropriate to the elemental relic requirement. It must substantially transform Stage 4's anatomy, proportions or silhouette and express its element with a new divine design. Do not disguise Stage 4 with larger effects or armor.

All five forms must remain recognizable as one family while being distinguishable even without color, names, scale or visual effects. Reject evolutionary regressions, unrelated species changes without a coherent transition, abrupt human heads on animal bodies, inappropriate power progression, identical poses or indistinguishable adjacent silhouettes.

### Gate C — complete family and roster review

Review all five stages together for each family, then compare all 23 redesigned or new families against each other and the unmodified Hades reference. Verify a clear basic-to-ultimate visual progression, five distinct poses, consistent facing, coherent biological identity, creative differences between families, appropriate elemental palettes and equal production-art quality. The entire family fails if any one stage or transition fails. Do not compromise anatomy or readability in pursuit of complexity.

### Gate D — mandatory re-audit and production sign-off

1. Keep generated candidates outside Assets. Record per-sprite observations, native dimensions, SHA-256, reviewer, decision (PASS/REVISE/REJECT), and the evidence for each of the criteria above; also record the four transition decisions and five-stage lineup decision. Never fabricate or pre-fill approval.
2. If a stage fails, regenerate or redesign that stage, not merely conceal the defect with effects. Reinspect its exact new pixels and both neighboring transitions, then repeat the complete family and roster review. Continue the review/revision cycle until every criterion passes or leave the entire update unadmitted.
3. Before replacing existing sprites, conduct a second complete audit of the exact approved PNGs; confirm their hashes, all 115 stage decisions, 92 transition decisions and 23 family decisions. Reuse the existing reviewed-update workflow and its required review flags. Abort if any receipt is missing, stale, uncertain or failed.
4. Before a production merge or release, repeat the visual audit on the actual imported sprites at native resolution and in Unity battle, exploration, Home, Codex, collection and evolution views. Check facing, scale, grounding, edge transparency, matching idle art or static fallback, stage references and Android readability; run the relevant native tests. Verify all five Hades sprite hashes and its retained definition/metadata are unchanged. Report actual evidence, not assumed passes.
5. Only allow production admission when every visual and technical check passes. Any unverified condition, incorrect stage, visual regression, malformed anatomy or changed protected asset is a release blocker. Keep original sprites and gameplay intact if the gate cannot be satisfied.

This is a mandatory authoring and release requirement; the existing importer does not automatically judge creativity, anatomy or evolutionary quality. Those judgments require actual visual inspection and recorded review evidence.

## Nine existing legendary redesigns

### Flora — Grass

- Family ID: `kodorei`
- Creature direction: legendary woodland fairy / divine fairy empress; an original nonhuman floral fairy, not a mantis, insect warrior, or ordinary human with wings.
- Palette: emerald, yellow-green, warm bark brown, muted gold; restrained ivory floral accents.
- Five-stage progression: tiny bud-born fairy with large leaf ears and a petal wing pair; agile blossom sprite with a more elongated body, articulated hands and veined leaf wings; mature woodland fae with digitigrade feet, a distinct botanical crest and evolved layered wings; regal nonhuman fairy queen with coherent humanoid anatomy, a natural flower crown and broad petal wings; transcendent fairy empress with a substantially transformed botanical silhouette, newly developed canopy-like wings and a living crown of intertwined branches and flowers, not merely a larger queen or an added halo.
- Pose progression: seated on curled leaflike feet, airborne forward glide, grounded protective stance, asymmetric royal gesture, and an elevated commanding pose, respectively. All five face left at a consistent three-quarter angle. Apply the entire mandatory quality gate before sprite admission.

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


## Fourteen additional legendary concepts — all missing campaign slots

These are original in-game interpretations inspired by divine or mythic figures, not claims that historical traditions assign them the game's exact fantasy element. Talos is a mythological automaton, not a historical technology god. The fusion combinations for Aion, Tiamat and Ukko follow the authored world themes; Twinfold remains general Hybrid.

### Gaia — Land

- World: Terra Crown Badlands
- Creature direction: sandstone tortoise / living mountain titan
- Palette: sand gold, ochre, beige, warm stone gray
- Five-stage progression: tiny geode-backed tortoise; agile sand burrower with ridged shell; quadrupedal sandstone citadel beast; nonhuman earth queen with articulated stone limbs and layered shell mantle; transcendent living-mountain sovereign with a newly formed mesa-like back and flowing strata, not simply extra rocks.

### Kukunochi — Wood

- World: Cedarheart Grove
- Creature direction: ancient cedar treant / living forest monarch
- Palette: cedar red-brown, honey amber, moss green, deep olive
- Five-stage progression: walking seed with root feet; sapling creature with bendable branches; powerful articulated timber beast; tall nonhuman cedar monarch with bark musculature and spreading root limbs; ancient living grove ruler with reshaped trunk anatomy and broad intertwined bough silhouette.

### Goibniu — Metal

- World: Steelcrest Citadel
- Creature direction: living steel pangolin / divine smith
- Palette: brushed silver, gunmetal, bronze, restrained warm gold
- Five-stage progression: small plated pangolin; agile segmented steel burrower; heavy quadrupedal living-alloy guardian; upright scaled forge master with coherent articulated metal hands; transcendent alloy colossus with redistributed plates and a distinct interlocking armor anatomy, not mechanical circuitry.

### Tezcatlipoca — Glass

- World: Clearpane Terraces
- Creature direction: obsidian-mirror jaguar / refractive glass sovereign
- Palette: smoky obsidian, transparent teal, pale silver, reflective champagne
- Five-stage progression: tiny mirror-spotted jaguar; elongated glass-pelt hunter; angular refractive panther beast; nonhuman jaguar sovereign with articulated translucent limbs; transcendent mirror avatar with uniquely curved glass anatomy and a refracted double-surface silhouette, no detached reflection mistaken for a limb.

### Asteria — Crystal

- World: Sapphire Spires
- Creature direction: prismatic crystal kirin / star-gem empress
- Palette: sapphire blue, violet, quartz white, silver
- Five-stage progression: small gem-horned foal; graceful crystalline juvenile kirin; tall quadrupedal faceted guardian; nonhuman kirin star sovereign with crystalline joints and a developed horn crest; transcendent prismatic deity with a new crown-to-mane structure and an asymmetric refracting crystal silhouette.

### Talos — Tech

- World: Neonvault Sanctum
- Creature direction: sentient cybernetic beetle / artificial divine construct
- Palette: graphite, neon cyan, electric teal, restrained magenta
- Five-stage progression: small self-propelled circuit beetle; agile segmented scout with integrated sensors; six-limbed biomechanical combat guardian; nonhuman cybernetic titan with clear mechanical joints and two manipulator arms; transcendent adaptive machine sovereign with a genuinely reconfigured body and modular core, not ordinary metal armor.

### Ryujin — Dragonic

- World: Dragonspire Aerie
- Creature direction: eastern horned dragon / dragon emperor
- Palette: deep jade, crimson, bronze, muted gold
- Five-stage progression: small horned dragon hatchling; sinuous juvenile with forelimbs and whiskers; long-bodied mature dragon with fully developed claws; upright draconic emperor with coherent serpentine ancestry; transcendent long-dragon sovereign with evolved spine, articulated crest and flowing scaled mantle, no generic winged Western-dragon recolor.

### Quetzalcoatl — Mythic

- World: Mythveil Gardens
- Creature direction: mythic feathered serpent / creation sovereign
- Palette: opal, rose, jade, turquoise, muted gold
- Five-stage progression: small feather-crested serpent; agile wing-finned mythical serpent; mature plumed beast with newly developed limbs; nonhuman feathered-serpent sovereign with an integrated serpent body; transcendent creation avatar with a dramatically reshaped plumed silhouette and woven celestial markings, distinct from Ryujin and Manasa.

### Aion — Fire + Ice

- World: Emberfrost Rift
- Creature direction: dual-temperature phoenix / cycle sovereign
- Palette: molten orange, scarlet, icy cyan, silver, charcoal
- Five-stage progression: small dual-plumage chick; swift frost-and-ember bird with differentiated feather structures; thermocline phoenix with asymmetrical elemental plumage; nonhuman phoenix sovereign with coherent fire and ice anatomy; transcendent cycle deity with transformed feather architecture and balanced opposing temperatures, never just a split recolor.

### Tiamat — Water + Crystal

- World: Prismtide Lagoon
- Creature direction: prismatic nautilus / ocean-crystal primordial empress
- Palette: deep ocean blue, aquamarine, sapphire, pearlescent silver
- Five-stage progression: tiny spiral-shelled cephalopod; mobile crystalline nautilus with defined arms; imposing reef-like cephalopod guardian; nonhuman shell-crowned ocean empress with integrated tentacle anatomy; transcendent abyssal prism sovereign with a restructured chambered shell and broad radial fins, visually distinct from shark-based Poseidon.

### Ukko — Electric + Wood

- World: Stormroot Wilds
- Creature direction: thunder cedar stag / living storm god
- Palette: amber lightning, cedar brown, moss green, muted charcoal
- Five-stage progression: small root-antlered fawn; swift conductive bark stag; muscular quadrupedal living storm guardian; nonhuman stag-headed thunderwood sovereign with articulated root limbs; transcendent living lightning tree-stag with transformed branching antlers and body conduits, distinct from Raijin and Kukunochi.

### Janus — Hybrid (general confluence)

- World: Twinfold Confluence
- Creature direction: twin-aspect chimera / threshold sovereign
- Palette: balanced teal and amber, ivory, deep slate
- Five-stage progression: small dual-patterned mythical cub; agile asymmetric chimera with coordinated bilateral anatomy; developed two-aspect beast with one coherent body; nonhuman gate sovereign with paired motifs and functional anatomy; transcendent threshold deity with a redesigned balanced silhouette and a dual-material crest. General Hybrid; no unsupported fixed elemental pairing.

### Seshat — Psychic + Crystal

- World: Psionic Crystal Nexus
- Creature direction: crystal-weaving astral spider oracle
- Palette: amethyst, sapphire, lavender, pale silver
- Five-stage progression: small star-marked crystalline spider; agile orb-weaver with faceted legs; large geometric arachnid with distinct joints and luminous markings; nonhuman oracle with a coherent integrated arachnid lower body and articulate upper arms; transcendent crystalline mind-weaver with reorganized crystal limb architecture and a precise floating geometric lattice.

### Hecate — Light + Dark

- World: Eclipse Eternum
- Creature direction: eclipse hound / twilight sovereign
- Palette: ivory, champagne gold, deep violet, charcoal
- Five-stage progression: small two-tone celestial hound pup; agile dusk-and-dawn hound with developed light and shadow coat; powerful lunar guardian beast; nonhuman hound-headed eclipse sovereign with two complementary torches; transcendent twilight deity with a new flowing dual-light anatomy and eclipse crest, preserving clear identity without copying or modifying Hades.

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
2. Render each new family independently. Audit the actual 115 PNGs for identity, anatomy, left facing, stage progression, opacity/transparency, silhouette padding and visual cohesion. Do not manufacture review receipts.
3. Reuse `tools/artwork/monster_updates.py` for the reviewed mapping, image checks and import plan; use the canonical existing Unity admission workflow, not a second importer. Preserve the current mythology names and stage titles in the mapping. Ensure existing family descriptions are retained or narrowly revised to match the final approved creatures rather than the tool's generic autogenerated summary.
4. Retain old art in Git history, keep all `.meta` GUIDs and serialized sprite references, recompute actual visible bounds and update the canonical manifest metadata from the admitted pixels. Refit existing battle and UI sockets using `MonsterStageSizingAuthoring.Author` and review old idle sprites; never leave a mismatched idle sheet active.
5. For the 14 proposed new families, use the existing admission workflow's new-family path only after gameplay authoring, unique identity validation, balance and world-specific relic mapping are reviewed. Keep unimplemented encounters disabled.
6. Test native EditMode and PlayMode, all five forms in battle, Home, Codex, collection and exploration, relic evolution, facing, grounded contact and Android memory/appearance. Compare the five Hades PNGs and their metadata against the original branch. No production merge until visual and native validation passes.

No new or replacement PNG has been admitted, and no native Unity execution or device validation has been completed on this branch. The earlier six-family concept-generation audit remains a historical record of rejected candidates.
