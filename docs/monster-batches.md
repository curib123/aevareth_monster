# Canonical monster artwork batches

`tools/artwork/monster_batches.py` audits the existing Unity catalog and prepares
complete-family artwork batches outside `Assets`. It never changes production
monster definitions, original PNGs, metadata, progression rules, scenes or prefabs.
The explicit Unity Editor migration owns those changes after artwork acceptance.

The current authoritative catalog contains **80 families and 400 forms**, with
five forms in every family: 50 Common, ten Rare, ten Legendary and ten Ancient
Guardian families. Both `Art/Monsters/manifest.json` and all 80 saved definitions
agree. The tool supports three-, four- and five-stage families without inventing
missing stages. Ancient Guardians retain their existing stage-five gameplay lock.
An illustrative mixed-stage request does not override the actual catalog.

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
Home, Codex and saved card templates share that canonical sprite. All 400 forms
remain configured, including the existing Ancient Guardian gameplay locks.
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
