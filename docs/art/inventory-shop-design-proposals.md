# Inventory, Shop and elemental design proposal provenance

Generated 25 October 2026 using the built-in image-generation tool, not the fallback CLI. These are approval references, not imported runtime assets. Original creature art is canonical and remains unchanged; generated creature depictions in mockups are composition references only. Current native Home, starter, battle and Codex images and captured skill UI supplied style/content grounding. Land supplied the common composition for the other nine backgrounds. All twenty final files and prompts follow. Revisions corrected unsupported products, duplicate crystal display, incorrect passive text and Leafkit identity. No approved asset has been overwritten.

## Inventory and item detail

- File: `docs/ui/inventory-shop-review-2026-10-25/01-inventory.png`
- Size: (941, 1672)
- SHA-256: `cbc4d00e0ad5166280a8ecebe86546f3e00bae546401f17eeb7bb21e10ff340c`

Prompt:

```text
Revise this proposed Inventory UI only. Keep header, parchment/brass/teal styling, title, open Vital Draught detail sheet, all typography, close X and Home/Adventure/Codex navigation. Remove ALL unconfigured extra products: blue bottle, berries, scroll, crystal and feather. Inventory has exactly FOUR illustrated item types, arranged as a generous 2-column x 2-row grid: Vital Draught red bottle x3, Capture Sigil gold charm x2, Empower Tonic green bottle x1, Weakening Vial purple bottle x1. No extra grid slots or placeholder products. Keep the selected red potion sheet saying 'Restore 25% max HP', 'Owned: 3', 'Choose monster'. Single fullscreen portrait 1080x1920 app-only proposal. No unsupported items, no extra currency. Empty breathing room is intentional.
```

## Shop items and confirmation

- File: `docs/ui/inventory-shop-review-2026-10-25/02-shop-items.png`
- Size: (941, 1672)
- SHA-256: `7cbbe991ff58b8d85d4d5ebcdc6066c5172bcfd1bf90ca85fa3c829f9fc522fb`

Prompt:

```text
Create a PROPOSED Shop and purchase-confirmation UI for the existing Aevareth Unity game. Single 1080x1920 portrait mobile game screen, no device chrome. Attached image is the visual target for header, parchment/antique-brass/ink-teal typography and reusable item art; preserve those components exactly. Single coin wallet with em dash, avatar, bag, settings; bottom Home/Adventure/Codex dock. Title 'Shop', small 'PROPOSED' marker. Local tabs 'Items' selected and 'Monsters', small bag/Inventory action. Shop contains ONLY four proposed goods: red Vital Draught20 coins, gold Capture Sigil40 coins, green Empower Tonic30 coins, purple Weakening Vial30 coins. Two-column generous artwork-led grid, short names, clear coin-icon prices. Show reusable open purchase confirmation bottom sheet for Vital Draught: red bottle, 'Vital Draught', 'Restore 25% max HP', quantity selector minus / 1 / plus, total20 gold coin icon, teal 'Buy' action, small X. Prices are proposed, not current game data. No real money, no gems, no packs/ads/timers/sales/new products. Native Unity modular sliced panels, no unnecessary decoration/paragraphs. Match the existing reference's exact style and button/navigation positions.
```

## Shop monsters

- File: `docs/ui/inventory-shop-review-2026-10-25/03-shop-monsters.png`
- Size: (941, 1672)
- SHA-256: `e7e9ff2bd9893ffafe389129317fd3d61ffd549b1a852666c7fbc866c8255f47`

Prompt:

```text
PROPOSED Aevareth Monster Realm Shop MONSTERS tab, one portrait1080x1920 game UI, no bezel. Match attached Shop screenshot's exact shared parchment/brass/ink-teal header, one coin/em-dash wallet, Items/Monsters segmented control and Home/Adventure/Codex dock. Match attached original Starter art for Aquafin and Leafkit; never invent/repaint different monster identities. Monsters tab selected. Spacious two-column catalog with Aquafin blue aquatic puppy artwork and Leafkit green leaf fox artwork. Aquafin card 'Aquafin', water droplet icon, 'Lv.1', proposed coin price250. Leafkit card marked 'Owned' with disabled purchase, no duplicates. Large selected Aquafin product detail region: large same blue puppy, 'Aquafin', 'Water â€¢ Lv.1', a small already-met 'Habitat unlocked' check indicator,250 coin price and teal 'Confirm purchase' action. A small heading above catalog says 'Proposed prices'. This is an illustrative progressed save, not a fresh balance. Proposed rule only previously-seen species in unlocked habitats, one owned specimen per species; this is not an existing shop. No random eggs, rarity/gacha, crystals, real money, evolved products, discounts or timers. Plenty of whitespace, modest art-focused modular UI, brief text only.
```

## Battle items

- File: `docs/ui/inventory-shop-review-2026-10-25/04-battle-items.png`
- Size: (941, 1672)
- SHA-256: `081ba0a7d6d16492b65ed8e199ea949f4aa908497af551a7ac0e36bc85314626`

Prompt:

```text
Create one PROPOSED battle item access UI for Aevareth Monster Realm, 1080x1920 portrait app content. Reference1 is actual implemented battle: preserve its existing forest arena, Leafkit enemy front art, Flampio player back art, health bars and four skill actions. Reference2 provides approved-direction proposed potion/charm icons and parchment/brass/ink-teal components. NO exploration dock or currency/shop on battle; preserve battle context. Add one compact bag/Items action beside retained free Capture and Retreat controls, with generous touch targets. Show the bag opened as a reusable parchment lower drawer, dim inactive underlying skill controls. Drawer has title 'Items', small 'PROPOSED', close X; a single row of exactly four large item icons with quantity badges: red Vital Draught3, gold Capture Sigil2, green Empower Tonic1, purple Weakening Vial1. Purple vial selected. Concise details 'Weakening Vial', 'Enemy offence âˆ’25% â€¢ 3 turns', 'Uses your turn', teal 'Use on enemy' action. Existing enemy is clear target, no ambiguous targeting reticle. Enemy/player names and HP remain visible in the exposed upper arena. No new battle system, no mana, no extra skills, no decorative gibberish, no realtime action gauges. Calm modular sheet, short useful text, match current Gilded Sigil style precisely. All items and their availability here are proposed, not implemented.
```

## Avatar identity

- File: `docs/ui/inventory-shop-review-2026-10-25/05-avatar-identity.png`
- Size: (941, 1672)
- SHA-256: `f87cf0e9d4b3d097ac261f90d408662a6529ef348f5a293bcc42e5478bfa4acc`

Prompt:

```text
Correct ONLY the top header of this Avatar proposal and preserve the rest exactly. Replace copied two-wallet header with the exact SINGLE-coin header from reference2: adventurer left, one wide coin balance em dash, bag, gear. REMOVE blue crystal icon/counter entirely. Do not change the identity sheet, character artwork, first-bond Leafkit, background, labels, close X or bottom dock. Add only a small read-only 'Age â€”' under 'Saved adventurer' to reserve existing saved-age information without inventing personal data. Preserve pixel proportions, portrait1080x1920 composition, ivory/brass/ink style. No edit/reset functions. This is a proposed identity UI. Everything except header and small saved-age line is invariant.
```

## Home monster growth

- File: `docs/ui/inventory-shop-review-2026-10-25/06-monster-growth.png`
- Size: (941, 1672)
- SHA-256: `27a65c9e144cfd74441a6763d0178fd08a88833f1a90a79d0eb3f3e3256dfef3`

Prompt:

```text
Precise correction of this proposed Growth UI. KEEP ALL UI geometry, Leafkit artwork, existing stat values/disabled plus controls, header, tabs, evolution track, dock and overall ivory/brass style unchanged. ONLY replace the incorrect passive sentence below Renewal with exact truthful text: 'Each damaging hit restores 15% max HP, up to 30 HP.' Render that text clearly in one or two short lines; do NOT invent entering-battle healing or25%. The attached second image is the separately generated LAND background: use it only behind the upper Leafkit portrait, keeping the canonical green creature unobscured; preserve every other UI component. Portrait1080x1920 proposed reference. No other text or rule changes.
```

## Monster skills

- File: `docs/ui/inventory-shop-review-2026-10-25/07-monster-skills.png`
- Size: (941, 1672)
- SHA-256: `6bff266d752f0c1dfb3a9ac9151530551613a1641bf3550cd79c55ee09affa88`

Prompt:

```text
Proposed Aevareth Home monster details SKILLS tab, single1080x1920 portrait app image. Match reference1 growth proposal's exact single-wallet header, Leafkit forest portrait section, thin brass borders/ivory/ink-teal palette, Growth/Skills tabs and three-tab dock. Reference2 is a CURRENT native training screenshot for ACTUAL CONTENT ONLY, replace its old dark visual style. Skills selected. Shrink monster portrait to a compact upper banner leaving readable content. Four saved equipped slots in2x2 compact cards: 'Leaf Dart', 'Vine Lash', 'Earthguard', 'Root Aegis', use existing nature-rune icon language, don't invent replacement moves. Then a modest 'Skills' heading and small expandable search/filter icons (this is training, NOT Codex). Scrollable spacious art-led skill list with exact content: Leaf Dart â€” '125% offence', '25/25', no cooldown; Vine Lash â€” '200% offence', '15/15', no cooldown; Grove Focus â€” '+30% offence â€¢ 3 turns', '10/10', '3-turn cooldown', one 'Learn' button as available but not yet learned. Large rune art on left, name/effect/uses and status on right, no repeated equipped paragraphs. Never introduce mana, skill purchases, rarity, level-up mechanics or new effects. Keep reference rules, native skill use counts and equipment semantics. Small PROPOSED marker. X close; readable type and generous touch targets; reference1 style exact, no legacy blue panels.
```

## Settings

- File: `docs/ui/inventory-shop-review-2026-10-25/08-settings.png`
- Size: (941, 1672)
- SHA-256: `62603e119ebefa412d046507399965941f697cce8035c9c5dbd51f87ac4229d0`

Prompt:

```text
Aevareth Monster Realm proposed SETTINGS redesign, single1080x1920 portrait UI. Match attached inventory visual system precisely: ivory parchment, ink-teal labels, thin antique-brass sigil corner edges, teal primary button, restrained serif headings; consistent single-coin header and Home/Adventure/Codex dock faintly visible behind dim modal. One centered generous modal fits entirely inside screen safe bounds, no clipping. Heading 'Settings', small 'PROPOSED', clear close X top right. Preserve only ACTUAL settings: recognizable speaker icon plus 'Mute all sound' toggle; 'UI volume' horizontal slider with value100%; motion icon plus 'Reduce motion' toggle; flash icon plus 'Reduce flashes' toggle. Useful concise labels essential, no long explanations. Below a simple 'How to play' book action and 'Title screen' doorway action. No graphics quality, language, account login, cloud saves, logout, audio/music mixers, delete/reset save, legal menus, or invented functions. Do not include saved-player summary here because new avatar sheet handles identity. Native uGUI-feasible reusable rows/toggles and modal, large touch targets, clean generous spacing, no heavy stacked-card clutter. Proposed new styling of existing functions only.
```

## Starter selection

- File: `docs/ui/inventory-shop-review-2026-10-25/09-starter-selection.png`
- Size: (940, 1672)
- SHA-256: `e27bd05350d54a06464aa30a23f1dbd93fee584b08460924bf785bbb078b4b6c`

Prompt:

```text
Proposed revised Aevareth STARTER selection, one fullscreen1080x1920 portrait native game screen. Use attached actual starter screenshot as the exact source of all three canonical monster illustrations and existing Gilded Sigil ivory/brass/ink-teal look. Keep the simple three stacked wide monster selection cards: Leafkit Land, Aquafin Water, Flampio Fire, illustrated creatures prominent, concise names/element symbols, selected Leafkit gold check. Heading 'Your first bond', restrained separator. REMOVE the visible top-left back arrow entirely; no replacement X/exit/back/control anywhere. Character was already saved permanently, this step cannot edit it. Keep small step02/02 indicator if useful. One large bottom primary button 'Begin together'. No currency/header/home dock here because onboarding is unfinished; no extra starter options, rarity/stat previews, lock costs or invented mechanics. Remove repetitive element words when symbol and concise label suffice. Lovely readable spacing, reference artwork and thin angular frames, quieter background behind text. Small PROPOSED marker. Preserve actual one-time starter selection rules; all bottom content fits safe portrait area. No phone body/chrome.
```

## Codex

- File: `docs/ui/inventory-shop-review-2026-10-25/10-codex.png`
- Size: (941, 1672)
- SHA-256: `4702e892a4137848a368f5d9a6d13781cdab93d0f1e3d66abd956263f99ca66a`

Prompt:

```text
Correct only the known Leafkit card artwork and its Land icon in this proposed Codex screen. Everything else remains invariant: header, single em-dash coin wallet, grid, silhouettes, '???', count, no search/filter/back, dock and typography. Reference2 actual game Home contains the CANONICAL LEAFKIT: bright GREEN body, cream face/chest, large green leaf ears and layered leaf tail. Replace the incorrect tan/brown baby fox in top-left Codex card with that same green Leafkit design. Also replace its invented small emerald diamond icon with the actual Land MOUNTAIN sigil visible on reference2's nameplate. Do NOT recolor or redesign the original creature. Preserve all other unknown black silhouettes and layout. Single portrait1080x1920 proposed UI, no extra icons/content. Exact artwork identity matters.
```

## Land

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/01-land.png`
- Size: (1536, 1024)
- SHA-256: `9951b88271d690a63b4a8fa8342e70a6dc53b92e32c65051a35fbc71c818c6a2`

Prompt:

```text
Generate reusable LAND elemental background artwork ONLY for Aevareth Monster Realm monster-details top section. Landscape1536x1024. Attached existing game Home is STYLE REFERENCE ONLY: luminous hand-painted anime fantasy watercolor, ivory stone, emerald foliage, antique gold sigil accents. Do NOT reproduce UI, monsters, people or text. Build a quiet emerald woodland sanctuary, soft canopy and distant misty trees at edges, a simple ivory circular stone platform with faint gold geometric sigil in lower central area, warm dappled morning light. Keep middle50percent low-detail, light and empty for later compositing a large existing monster sprite. Detail/peripheral greenery mostly at left/right, no branches across center. Composition adaptable to a wide header crop, safe center. Cohesive premium painterly game background, serene, simple hierarchy, not photorealistic. Full bleed rectangular art, no frame, labels, typography, characters, emblem overlay or controls. This is Land, represented by existing Grass enum0, not a new element. Match the current game's established watercolor setting.
```

## Water

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/02-water.png`
- Size: (1536, 1024)
- SHA-256: `3ae4ab2484251fda67d4542fc58b05cdb077f5cbeb701957bc199aad17e6f53d`

Prompt:

```text
Create WATER elemental background ONLY for Aevareth monster-details hero area, landscape1536x1024. The attached Land background is the exact reusable series template: same camera/perspective, central ivory circular platform with delicate gold sigil, platform occupying lower third, quiet empty middle50percent for a future monster sprite, watercolor anime fantasy rendering and simple depth. Change environment to a serene turquoise coastal sanctuary: crystal-clear lagoons, pale seaside ruins and shell-like ivory architecture near edges, distant waterfalls and soft sea mist, aqua-blue light, restrained gold. Keep stage dry and flat, sky/light centralnegative-space, avoid busy objects behind creature. No forest canopy as main motif. Cohesive same art director and stroke style, not photorealistic. Full-bleed rectangle, no characters/monsters, no text, borders, UI, symbols floating over center, watermarks or specimen. Must be a separately reusable standalone image, not a contact sheet.
```

## Fire

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/03-fire.png`
- Size: (1536, 1024)
- SHA-256: `3141ea75262562aadc9ddfaec4779df04b390bb52e25fcb396951f27ad16e6da`

Prompt:

```text
Generate FIRE elemental monster-details background for Aevareth, landscape1536x1024. Use attached Land image as exact series layout and art-quality reference: same camera, ivory circular platform with fine gold sigil lower-third, empty quiet center for later canonical monster sprite. Transform setting into an elegant volcanic sanctuary: dark basalt cliffs at peripheral sides, distant warm lava cascades, amber/coral sky and soft luminous ember haze; ivory/gold ruin columns at edges link current game identity. Warm orange/copper accent, atmospheric painterly anime fantasy watercolor, not realistic photograph. Keep central platform safe, intact and empty, no lava crossing it, low contrast behind monster area. No plants as main element, no overwhelming explosions. No creature, person, UI, text, labels, border, central floating insignia or watermark. Single reusable standalone background, same perspective/series as reference, full-bleed rectangle.
```

## Air

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/04-air.png`
- Size: (1536, 1024)
- SHA-256: `3da56e5ebc6ae15930cd84addad528a1f9817e984bcb17f614a684b0379181e7`

Prompt:

```text
Create AIR elemental background ONLY for Aevareth monster-details top section, landscape1536x1024. Attached Land is the exact series camera/composition/material/render reference. Same ivory circular sigil platform in lower third and clear empty central50percent for compositing a monster. Environment changes to a high floating-island sanctuary: pale ivory wind-worn columns at sides, distant slender bridges and wind-organ arches amid soft billowing clouds, sky blue and muted mint/gold palette, airy sunbeams, subtle swirling cloud wisps along outer edges. Gentle anime fantasy watercolor, elegant current game art direction, readable silhouettes, no gaudy energy. Same perspective and platform scale as reference. No creature/person, no text, no UI, no frame, no labels, no floating huge symbol. Full bleed single reusable standalone landscape artwork.
```

## Electric

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/05-electric.png`
- Size: (1536, 1024)
- SHA-256: `8b32c3fc1f1b1148463cdd9e2572c116b87350e7839a5fbd0d00e5193e18e271`

Prompt:

```text
Generate ELECTRIC elemental background ONLY, Aevareth monster-detail series,1536x1024 landscape. Use attached Land composition exactly: same central empty ivory circular gold-sigil platform occupying lower third, same camera and peripheral columns, painterly anime watercolor materials. Transform surroundings to a storm-forged highland sanctuary: antique brass conduits and elegant ivory towers along side cliffs, distant dark-indigo thunderclouds with sparse thin gold lightning far from center; amethyst/slate sky and warm electric-gold glow. Keep stage bright ivory and central50percent uncluttered for compositing a large creature; subtle atmospheric haze, no flash or lightning striking stage. Distinct from Fire and Air while same game/art-series language. No monsters, characters, UI, typography, border, big central bolt icon or watermark. One separately reusable image, full bleed, no collage.
```

## Ice

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/06-ice.png`
- Size: (1536, 1024)
- SHA-256: `48aa08d0a996abf208285a8dd82b39bf865231e7fd102f8a8fa5cd82247ed32b`

Prompt:

```text
ICE elemental background ONLY for Aevareth details view, landscape1536x1024. Follow attached Land series composition/camera exactly: large empty ivory round stone platform with fine pale-gold sigil, lower third; quiet clear central area where monster sprite will later be placed, same scale. Setting is a frostveil sanctuary: snow-laden ivory columns at outer edges, translucent pale-blue ice cliffs and frozen waterfalls in distance, subtle frost crystals at corners, silver/ice-cyan and pale lavender winter atmosphere, gentle diffused daylight. Same luminous hand-painted anime fantasy watercolor, refined brass accents, soft low-detail central haze. No forest greenery, blizzard obscuring view, characters, monsters, labels, UI, frame, logos, watermark or large central snowflake. Full-bleed standalone reusable background, uncluttered stage matching prior series.
```

## Light

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/07-light.png`
- Size: (1536, 1024)
- SHA-256: `3d05f3a5543e42360210ebeb9e411cc3d40d63168b21790049b8181b4c792c8e`

Prompt:

```text
LIGHT elemental monster-details background ONLY, Aevareth series, landscape1536x1024. Match attached Land's exact camera, empty circular ivory/gold-sigil platform lower third, peripheral column positions, quiet central50percent and hand-painted anime watercolor finish. Replace surrounding setting with a dawn-lit sacred ivory sanctuary: distant slender sunlit spires, delicate gold architectural trim, pearl-white blossom trees at outer edges, champagne dawn haze and soft shafts of warm light. Airy radiant cream/pale-gold palette with subtle peach, premium gentle fantasy, no blinding high contrast. Platform and central area empty for a monster composite. Distinct from ordinary Land through luminous sacred architecture and gold dawn atmosphere. No creature, person, angel, wings, UI, text, frame, big central sun icon or watermark. Full-bleed separate reusable image.
```

## Dark

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/08-dark.png`
- Size: (1536, 1024)
- SHA-256: `2fd0199925eb16ea93a532490494ac99d9ee8f1906c0bdbb20fc35dc77d648c8`

Prompt:

```text
Create DARK elemental background ONLY for Aevareth monster-details,1536x1024 landscape. Attached Land is composition/template reference: exact same camera and central empty circular ivory/gold sigil platform lower third, peripheral weathered columns, monster will be composited in center later. Reimagine setting as a serene moonlit umbral sanctuary: indigo-violet forest edges, dusky ruined spires and bridges in background, subtle lavender mist, sparse bioluminescent pale blossoms and warm antique-gold accents. Cool moonlight must illuminate stage softly enough to read a dark monster silhouette; not pitch-black or horror. Quiet lower-detail central50percent, atmospheric painterly anime fantasy watercolor matching existing game. No monster/person, no bats/skulls/eyes, no UI, text, border, logos, floating central moon icon or watermark. One full-bleed independently reusable background, same series.
```

## Poison

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/09-poison.png`
- Size: (1536, 1024)
- SHA-256: `4a8c82a0374e3b2f784e5f8990f3df3d29da423e8d8216c37d3920340b2281ac`

Prompt:

```text
POISON elemental monster-details background ONLY for Aevareth, landscape1536x1024. Use attached Land template for same camera, ivory circular fine-gold-sigil platform lower third, quiet empty central50percent and peripheral ruin columns. Setting becomes a magical venomfen wetland sanctuary: gnarled mossy edge trees, distant misty waterways and weathered arches, peripheral soft purple mushrooms and luminous chartreuse moss, muted plum/sage/acid-green accent lighting. Elegant painterly anime fantasy watercolor, mysterious botanical atmosphere, same gentle game art direction. Central stage remains clean, dry, pale ivory and empty so any monster sprite reads well; haze stays mostly behind/around edges. No toxic goo on platform, monsters, animals, people, skulls, labels, text, UI, borders, central emblem or watermark. Standalone full-bleed reusable image, not a collage.
```

## Psychic

- File: `docs/ui/inventory-shop-review-2026-10-25/elements/10-psychic.png`
- Size: (1536, 1024)
- SHA-256: `9b0dd5b3395fc168f41a06a14f9763068637f77fa1d32d42b791f5aeb3cb6fb7`

Prompt:

```text
Generate PSYCHIC elemental reusable monster-details background ONLY, landscape1536x1024 for Aevareth Monster Realm. Attached Land defines exact series camera, round empty ivory platform with thin gold sigil lower third, peripheral columns and fantasy watercolor anime quality. Reimagine environment as an astral reverie sanctuary: distant floating pale-stone terraces and observatory spires, softly suspended geometric crystal fragments at far edges, mauve/rose/lilac twilight and delicate faraway stars, gentle dreamlike spatial bends in architecture. The central50percent must stay calm, empty and softly illuminated for placing an existing creature sprite; stage remains ivory and planar. Same elegant painterly game world, restrained antique-gold accents, not neon science fiction or abstract kaleidoscope. No monster, person, eye emblem, giant central crystal, text, UI, border, watermark or contact sheet. One separate full-bleed landscape background, consistent scale/perspective with all nine sibling elements.
```


## Approved production admission, 25 October 2026

The four item illustrations were generated separately with OpenAI image_gen from
the approved Inventory reference, preserving their red/gold/green/purple identities
on true RGBA transparency. They contain no labels, cards, currency amounts or
interactive controls. The ten approved elemental backgrounds are exact byte copies
of the reviewed images, with new production metadata rather than changes to the
canonical monster library. Native text, state, original creature sprites and UI
frames remain independent layers.

The [production manifest](commerce-production-assets.json) records all 14 admitted
PNG hashes, dimensions, source paths and four item-generation prompts. The explicit
catalog builder imports them as single sprites, without mipmaps or texture
compression, using bilinear filtering and maximum size2048. No new canonical
monster artwork, evolution, comparison sheet or metadata is generated or replaced.
