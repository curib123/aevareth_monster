# Canonical monster artwork batches

`tools/artwork/monster_batches.py` audits the existing Unity catalog and prepares
complete-family artwork batches outside `Assets`. It never changes production
monster definitions, original PNGs, metadata, progression rules, scenes or prefabs.
The explicit Unity Editor migration owns those changes after artwork acceptance.

The original batch inventory contains **80 families and 400 forms**, with
five forms in every family: 50 Common, ten Rare, ten Legendary and ten Ancient
Guardian families. At admission, `Art/Monsters/manifest.json` and the 80 saved
definitions agreed. The original batch manifest preserves that admission record.
Its source-sheet commands below describe the historical migration. The live
`Art/Monsters/manifest.json` records retained families and produced art. The game
uses stages 1–3.

`PurgeRemovedRosterSprites` is the explicit Editor action for the 34 removed
families. It clears saved sprite references before deleting retired Unity sprite
files. The saved definitions keep their IDs for save compatibility and the
original batch manifest keeps the source mapping in Git history.

## Inventory and reference sheets

Run from the project root with Python 3.10 or later and Pillow installed:

```powershell
python tools/artwork/monster_batches.py audit
python tools/artwork/monster_batches.py references --batch batch-001 --masters
python tools/artwork/monster_batches.py references --batch batch-001
```

The inventory is `tools/artwork/monster-batches/manifest.json`. It records each
family's actual stage count, definition GUID and hash, gameplay-field hash, and
each front/back PNG's path, GUID, local sprite ID, imported rectangle, byte count,
dimensions and SHA-256 hashes for both image and metadata. It also records the
canonical manifest and shared gameplay-source hashes. A mismatch, duplicate ID,
wrong stage mapping, missing imported sprite or unregistered produced PNG fails
the audit. No original art is deleted to make the audit pass.

Schema version 3 requires exactly four master batches, each containing twenty
consecutive families from the audited alphabetic catalog. The current catalog
therefore has one hundred valid sprites per master. Each master groups a family's
stages together in a ten-column, ten-row grid. The default native cell size is
768 by 1024, producing 7680 by 10240 final masters. Shorter families leave unused
cells transparent; no additional evolution is created.

Generate a complete master directly when the provider supports its required
resolution. Otherwise use the permitted lossless tiled route: native two-sprite
1536 by 1024 source tiles feed the same four final masters. Source tile pairings
rotate across families. Every tile and master is rejected if undersized; results
are never enlarged to pass. `Cell.rect` identifies the native tile crop and
`Cell.masterRect` identifies its final position without changing pixel dimensions.
Final master PNGs live outside runtime Assets at
`tools/artwork/monster-batches/masters/master-01.png` through `master-04.png`.

The `references` command writes reference images and exact per-sheet prompts.
Add `--sheet-id master-01-tile-001` to prepare only one native source reference.
Use `--masters` to prepare complete twenty-family reference images and prompts.
Reference sheets use the actual imported sprite rectangle associated with the
saved Unity local ID. This matters for older multi-sprite imports containing
small additional islands. References are fitted inside padded cells while
preserving anatomy and alpha. They are production references, not redesigned
artwork or evidence of completed migration.

## Generation, inspection and review

Generate the requested complete batch using its reference sheet and exact cell
map. Preserve the original identities, forms and elemental features; use a
consistent three-quarter combat pose facing left and actual transparent alpha.
No effect, shadow, text, border or neighboring sprite should cross a cell edge.
Keep the exact generation prompt with each attempt.

```powershell
python tools/artwork/monster_batches.py inspect --batch batch-001 --sheet-id master-01-tile-001 --sheet C:/art/source-sheet.png --prompt-file tools/artwork/monster-batches/prompts/master-01-tile-001.txt
```

Inspection checks exact dimensions, the complete stage map, real alpha,
at least 32 pixels of padding for every retained pixel with alpha greater than
eight, visible coverage, duplicate pixel content and unwanted
artwork in unassigned cells. It preserves the returned sheet, optional prompt,
hashes and QA receipt under `tools/artwork/monster-batches/attempts/`. Rejected
attempts return a nonzero exit code and never create accepted sprites. Add
`--visual-rejection "reason"` to record an observed anatomy, angle, facing or
mapping failure.

For a fully separated native sprite that only needs padding, lossless packing
can center its existing pixels:

```powershell
python tools/artwork/monster_batches.py normalize-packing --batch batch-001 --sheet-id master-01-tile-001 --sheet C:/art/source-sheet.png
```

This operation never resizes or redraws artwork. After the existing alpha-zero
through eight noise cleanup, every body must already have at least one clear
pixel separating it from its source cell boundary and fit at native resolution
with the required padding. Boundary contact, overlap, missing content and bodies
too large to fit are rejected. The original PNG, source and normalized hashes,
integer offsets, body hashes and pixel-identity checks are retained in
`tools/artwork/monster-batches/packing/`. Normalized sheets must still pass the
unchanged automated checks and visual review before acceptance.

Automated pixel checks cannot reliably establish monster identity, correct
anatomy, three-quarter perspective, or facing direction. Review every valid cell
against its own original reference before accepting it. Passing alpha checks is
not visual approval.

```powershell
python tools/artwork/monster_batches.py accept --batch batch-001 --sheet-id master-01-tile-001 --sheet C:/art/source-sheet.png --reviewer "reviewer name" --review-note "Specific observations covering every cell" --identity-reviewed --facing-reviewed --mapping-reviewed
```

Acceptance rechecks the original source snapshot and all sheet quality rules,
then copies the approved source and slices cell pixels under
`tools/artwork/monster-batches/accepted/`. It records the review and individual
sprite hashes. Significant silhouette bounds use alpha greater than 16. Provider
noise with alpha from zero through eight becomes fully transparent in extracted
sprites; all other pixel colors and alpha values are preserved. The raw generated
sheet remains unchanged. Original Unity PNGs are untouched. Failed revisions do
not replace an earlier accepted sheet. Regenerate failed sheets within their
complete-family batch and review them again. For a directly generated complete
master, use its batch ID as `--sheet-id`, for example `batch-001`. Unused pending
native tiles are not required for a directly reviewed master.

For tiled production, a batch remains `partial` until every source tile is
reviewed and its final master is assembled:

```powershell
python tools/artwork/monster_batches.py assemble --batch batch-001
```

Assembly copies tile cells without interpolation, preserves raw RGBA pixels,
checks the complete master, and slices final sprites from that master. Previous
master revisions are retained outside the four final production paths. Tile
reviews are recorded in the assembled master's review.

Run acceptance commands serially, even when generation runs concurrently. An
exclusive manifest lock prevents competing mutations from overwriting receipts.
Inspect the lock's recorded process ID before recovering from a crashed command.

## Unity migration handoff

After every batch passes acceptance:

```powershell
python tools/artwork/monster_batches.py prepare-import
```

This command refuses pending batches, absent visual reviews, changed originals,
missing stages, altered accepted images or invalid sheets. It writes a prepared
canonical manifest outside `Assets`, preserving family/stage names, ordering,
progression and unknown metadata fields while changing the art mapping to the
shared canonical sprite. Its path and hash are added to the batch inventory.
The prepared production status remains awaiting Unity validation.
Preparation also checks tile-to-master pixels for the lossless route and
master-to-extracted-sprite pixels for both routes. It stamps
`verifiedMasterSha256` only after these checks pass; Unity admission requires
that stamp and the unchanged master hash.

The guarded Editor migration must validate these receipts, preserve original
artwork and metadata outside shipping Assets, retain existing canonical GUIDs
and sprite local IDs, update all saved front/back dependencies and derived
presentation bounds, and author runtime atlases. Back-reference cleanup must
include Home, World Map and Battle scenes, shared monster-card prefabs,
`CommerceUiTheme`, `MonsterStageSizing`, and every monster definition.

Only native Unity validation establishes import correctness, saved bindings,
rendering and gameplay behavior. APK reduction requires actual comparable builds;
source PNG byte totals are not APK-size measurements. Reference sheets, attempted
generation and passing offline fixtures are not evidence that the catalog has
been migrated.

The admitted catalog uses each existing `stage_N/front.png` identity for both
battle sides. Player facing uses the authored renderer's `flipX`; definitions,
Home, Codex and saved card templates share that canonical sprite. The later
[roster removal](guardian-companion-rewards.md) purged the targeted Guardian and
Legendary sprites from production and the artwork archives.
Four shipping atlases live in `Art/Atlases/Monsters`, with 100 canonical forms
per atlas and ASTC 4x4 Android settings.

Original images, metadata, definitions and preimport presentation assets are
retained in `tools/artwork/monster-batches/archive/20261106-051905-0493858/`.
Its import receipt identifies the successful migration. Archive-local Git
attributes retain exact bytes, and images retain the repository's Git LFS
storage. Do not normalize archive whitespace or metadata. After admission,
verify the original inventory against this archive; shipping `Assets` now
intentionally contains replacement pixels and canonical references.

Android receipts distinguish `apkFileBytes` (the actual APK on disk) from
`bytes` (`BuildReport.summary.totalSize`). `packedMonsterBytes` sums every
physical packed entry attributed to either the monster-art or monster-atlas
root, including sprite and atlas metadata. It does not deduplicate copies
across packed files. `unclassifiedTexture2DBytes` and its entry list disclose
textures whose source could not be resolved, including by GUID; they are not
automatically attributed to monsters.

## Offline regression checks

```powershell
python -m unittest discover -s tools/artwork -p test_monster_batches.py -v
```

Fixtures cover mixed stage counts, exact stage mapping, wrong and duplicated
references, undersized and clipped outputs, opaque backgrounds, duplicate art,
phantom stages, required visual review, changed originals, tampered accepted
sprites, exactly four twenty-family masters, lossless assembly, direct master
admission, byte-exact extraction, metadata preservation and path safety. Fixture
review markers certify only the synthetic test images.

## November 26 roster review

Reviewed the 400 existing forms in five-stage family rows. The dominant style uses
painted fantasy creatures, clear jewel-toned elemental accents, and readable
three-quarter silhouettes facing left. The review compared anatomy, silhouette,
angle, and continuity with the neighboring stages. It retained 382 forms and
replaced the following 18.

| Family | Stage | Correction |
| --- | --- | --- |
| Oakwarden, Emberwarden, Dawnwarden, Duskwarden | 5 | Carried the established face, armor, and color into a mature grounded pose. |
| Abysswarden | 5 | Restored the armored land turtle's planted feet and blue-gold coral shell. |
| Galewarden | 5 | Restored the turquoise griffin's standing posture and wing attachment. |
| Stormwarden, Glacierwarden | 5 | Matched the earlier four-foot poses and armor while retaining the ram and bear silhouettes. |
| Thornwarden, Mindwarden | 5 | Clarified the poison drake's limbs and tail and the psychic owl's talons and folded plumage. |
| Mistfoal | 1, 2, 4, 5 | Reduced excess legs to four with visible shoulder and hip connections. |
| Lunabun | 2 | Replaced four ear shapes with one pair that bridges the first and third forms. |
| Tideclaw | 1, 2 | Kept the eyes on the face and turned the remaining raised ornaments into blue gems. |
| Galesaker | 5 | Kept the final falcon bipedal, consistent with the preceding four forms. |

The replacement art was generated with the built-in image tool, reviewed on light
and dark backgrounds, and fitted to the existing 768 × 1024 transparent sprite
canvas. The exact original images and metadata, generated source images, and
prompts are in `tools/artwork/monster-batches/archive/20261126-style-audit/`.
The reviewed-family importer refreshes packed monster atlases so stored sprite
references display the current pixels in the Battle camera.

The 15 empty world pools received one Common family each, bringing the catalog to
95 families and 475 forms. The existing world concept sheets supplied the pixels.
Each of their five forms was isolated and placed on the canonical canvas at its
original resolution. The authoring tool registered the families in the saved
catalogs, presentation bounds and expansion atlas, and filled each map's
`EncounterPool`. The pool feeds Atlas habitat information and Wayfarer draws when
the world is unlocked. This pass adds no course encounter points.

| World | Common family | Element | Primary learnset |
| --- | --- | --- | --- |
| Terra Crown Badlands | Shalecrest | Land | Land |
| Cedarheart Grove | Cedarhare | Wood | Grass |
| Steelcrest Citadel | Rivetsnout | Metal | Electric |
| Clearpane Terraces | Prismotter | Glass | Light |
| Sapphire Spires | Sapphirlynx | Crystal | Ice |
| Neonvault Sanctum | Voltsable | Tech | Electric |
| Dragonspire Aerie | Garnetdrake | Dragonic | Dragonic |
| Mythveil Gardens | Bloomhart | Mythic | Mythic |
| Emberfrost Rift | Rimeflare | Hybrid | Fire |
| Prismtide Lagoon | Finflare | Hybrid | Water |
| Stormroot Wilds | Thunderbough | Hybrid | Electric |
| Twinfold Confluence | Steamwhisk | Hybrid | Water |
| Psionic Crystal Nexus | Nexusfennec | Hybrid | Psychic |
| Eclipse Eternum | Umbrahale | Hybrid | Dark |
| Aevareth Origin Realm | Confluxgryph | Hybrid | Air |

Hybrid families use their world's existing ultimate-evolution relic. Origin Realm
uses the Eclipse Eternum Seal, the relic from the chapter that unlocks Origin.

Validation in Unity 6000.5.6f1 passed 82 focused EditMode cases, including original
sprite IDs, saved catalogs, evolution sizing, and Wayfarer eligibility. Two
PlayMode cases passed for the 95-entry Codex list and its reopen behavior. The
Windows batch Battle camera rendered all 475 forms on both sides and captured 38
additional portrait frames. All 18 revised sprites matched the approved artwork
in the camera renders after atlas repacking. The offline artwork suite passed 37
cases. Evidence is under `Logs/MonsterAudit20261126/`.

## Verdant Reach Grass roster

The uploaded Enchanted Forest Monster Evolution Roster supplies the first three
forms of Fawnleaf, Flutterleaf, Sproutscale, Mosskip, and Vineslink, from top to
bottom. Each form uses the existing 768 × 1024 canvas and visible ground
contact. Fawnleaf's second form is mirrored to match the canonical left-facing
battle sprites.

The five families retain their saved IDs, encounter assignments, and fourth and
fifth forms. The original sheet, replaced sprites and their metadata, and the
source cell mapping are in
`tools/artwork/monster-batches/archive/20261127-verdant-grid/`.

## Terra Crown Badlands Land roster

The uploaded 7680 × 4320 sheet supplies the three active stages of Dunebloom,
Siltwhisk, Duskjackal, Ambercrest and Sandcoil, from left to right. The fifteen
cells share one scale and the canonical 768 × 1024 canvas, with their feet or
coils on the same baseline. The original sheet, slice receipt, and the previous
Shalecrest artwork and metadata are in
`tools/artwork/monster-batches/archive/20261127-land-grid/`.

Dunebloom keeps the `shalecrest` identity, ownership records, and existing
campaign boss assignment. Each of the five species has its own repeatable wild
habitat in the existing Terra Crown course. The habitats use the same active
stage cap and capture rules as the other wild encounters.

## Clearpane Terraces Glass roster

The uploaded Crystal Evolution Families sheet supplies three stages each for
Glasswing, Sharddrake, Prismtail, Gleamgecko and Coilglass, from top to bottom.
The slices use a common scale and baseline on the canonical 768 × 1024 canvas.
The original sheet, slice receipt, and previous Prismotter artwork and metadata
are in `tools/artwork/monster-batches/archive/20261127-glass-grid/`.

Prismtail uses the existing `prismotter` ID for ownership and the Clearpane
campaign challenge. All five species have repeatable wild encounters in the
Clearpane course.

## Cedarheart Grove Wood roster

The uploaded Woodland Elemental Evolution Sheet supplies three stages each for
Barkhart, Boughowl, Grovetort, Mossleap, and Cedarfox, from top to bottom.
The silhouettes use a common scale and baseline on the canonical 768 × 1024
canvas. The source sheet, slice receipt, and previous Cedarhare artwork and
metadata are in `tools/artwork/monster-batches/archive/20261127-wood-grid/`.

Cedarfox uses the existing `cedarhare` ID for ownership and the Cedarheart
campaign challenge. All five species have repeatable wild encounters in the
Cedarheart course.

## Sapphire Spires Crystal roster

The uploaded Crystal Creature Evolution Sprite Sheet supplies three active stages
each for Sapphirhare, Geodepaw, Facetwing, Quartzdrake, and Opalume. The source
sheet, slice receipt, and prior Sapphirlynx artwork and metadata are retained in
`tools/artwork/monster-batches/archive/20261127-crystal-grid/`.

Sapphirhare retains the `sapphirlynx` ID for ownership and the Sapphire Spires
campaign challenge. Each species has a repeatable wild habitat in the course.

## Neonvault Sanctum Tech roster

The uploaded Tech World Creature Evolution Chart supplies three active stages
each for Circuitbun, Voltsable, Neonraptor, Pulsefin, and Bytebell. The sprite
slices retain the chart's artwork on a transparent canvas. The source chart,
slice receipt, and prior Voltsable artwork and metadata are in
`tools/artwork/monster-batches/archive/20261127-tech-grid/`.

Voltsable retains the `voltsable` ID for existing owners and the Neonvault
campaign challenge. Each species has a repeatable wild habitat in the course.

## Dragonspire Aerie Dragonic roster

The uploaded Emerald Dragon Evolution Compendium supplies three active stages
each for Emeraldrake, Cloudcoil, Verdantwing, Jadeplate, and Veildrake. The source
sheet, slice receipt, and prior Garnetdrake artwork and metadata are in
`tools/artwork/monster-batches/archive/20261127-dragonic-grid/`.

Emeraldrake retains the `garnetdrake` ID for existing owners and the Dragonspire
campaign challenge. Each species has a repeatable wild habitat in the course.

## Mythveil Gardens roster

The uploaded Mythveil Gardens_ Celestial Creature Evolutions sheet provides the families
Petalpixie, Auroracorn, Halogryph, Blossomvixen, Bloomhart.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-mythveil-grid/`.
Each family has a repeatable wild encounter. Bloomhart
keeps its saved ID and campaign challenge. The first three forms are playable.

## Steelcrest Citadel roster

The uploaded Steelcrest Mythic Mecha Roster sheet provides the families
Cogwyrm, Bronzetalon, Hammerclad, Rivetsnout, Anviljack.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-steelcrest-grid/`.
Each family has a repeatable wild encounter. Rivetsnout
keeps its saved ID and campaign challenge. The first three forms are playable.

## Emberfrost Rift roster

The uploaded Frostfire Evolution Codex sheet provides the families
Rimeflare, Frostmane, Torchfrost, Rimecoil, Snowbrand.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-emberfrost-grid/`.
Each family has a repeatable wild encounter. Rimeflare
keeps its saved ID and campaign challenge. The first three forms are playable.

## Prismtide Lagoon roster

The uploaded Prismatic Lagoon Creature Compendium sheet provides the families
Prismwyrm, Shrineback, Coralaria, Tidepelt, Finflare, Inkspire.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-prismtide-grid/`.
Each family has a repeatable wild encounter. Finflare
keeps its saved ID and campaign challenge. The first three forms are playable.
Prismwyrm's fourth supplied form is preserved in the canonical catalog.

## Stormroot Wilds roster

The uploaded Electric Forest Evolution Compendium sheet provides the families
Thunderbough, Voltgrove, Sparkbloom, Flashplume, Rootshock.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-stormroot-grid/`.
Each family has a repeatable wild encounter. Thunderbough
keeps its saved ID and campaign challenge. The first three forms are playable.

## Twinfold Confluence roster

The uploaded Twingfold Confluence Evolution Grid sheet provides the families
Dualtalon, Equinohart, Steamwhisk, Duodawn, Tidegem.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-twinfold-grid/`.
Each family has a repeatable wild encounter. Steamwhisk
keeps its saved ID and campaign challenge. The first three forms are playable.

## Psionic Crystal Nexus roster

The uploaded Psionic Crystal Nexus Evolution Sheet sheet provides the families
Psionhart, Nexusfennec, Mindstone, Prismcrest, Thoughtcoil.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-nexus-grid/`.
Each family has a repeatable wild encounter. Nexusfennec
keeps its saved ID and campaign challenge. The first three forms are playable.

## Eclipse Eternum roster

The uploaded Eclipse Eternum Monster Evolution Sheet sheet provides the families
Eclipsedrake, Umbrahale, Duskphinx, Novarook, Mooncoil.
The source, slice receipt, and previous original-family artwork are in
`tools/artwork/monster-batches/archive/20261127-eclipse-grid/`.
Each family has a repeatable wild encounter. Umbrahale
keeps its saved ID and campaign challenge. The first three forms are playable.

## Divine roster

The ten Divine evolution sheets supply 52 families and 156 forms. The Divine
tab in the Home and Atlas Monster Codex opens all three forms for inspection.
The existing Codex tab keeps the Wild roster. Divine families are outside the
Wild encounter pools and the default shop offers.

Each Stage 1 and Stage 2 sprite is sourced from its uploaded sheet. ImageGen
removed the floating circular sigils from 50 Stage 3 forms. The remaining two
Stage 3 forms had no floating sigil and use their uploaded art. The original
sheets preserve every source form. Both sets of sheets, the edit prompts, and
the row-to-sprite receipt are in `tools/artwork/monster-batches/archive/20261127-divine/`.
