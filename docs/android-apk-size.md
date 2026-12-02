# Android APK size reduction — monster atlas pass

## Scope and evidence

The game previously used **ASTC 4×4** on all four Android monster atlases
(`Art/Atlases/Monsters/batch-001..004.spriteatlas`), each with 100 serialized
sprite packables and an Android maximum atlas page size of 4096.

This pass changes **only the Android override** to **ASTC 5×5**. Both formats
are ASTC; there is no additional device-compatibility assumption beyond the
project's existing use of ASTC. All 400 source PNGs, sprite identifiers,
prefab/scene references, atlas memberships, metadata GUIDs, mipmaps,
padding, page-size limits and non-Android settings remain unchanged.

ASTC 4×4 stores 128 bits per 16 pixels (8 bits/pixel); ASTC 5×5 stores
128 bits per 25 pixels (5.12 bits/pixel). For equally sized, fully populated
texture pages this is a **theoretical 36% reduction in monster atlas GPU
texture bytes**, **not** a prediction of total APK reduction. Actual packed
pages, ZIP behavior, duplicated standalone textures, Unity headers, and
other assets all affect the final APK. ASTC 5×5 also trades some fine-detail
fidelity for density. Inspect outlines, transparent edges and monster faces
in Battle, Home and Codex at native portrait resolution before retaining.

Do **not** shrink original PNGs, remove evolution stages, disable story/world
scenes, or delete resources to achieve a target size without dependency
evidence. Backgrounds and SFX were intentionally left unchanged.

## Measure before/after with existing build receipts

The existing `Aevareth.Editor.AndroidPlaytestBuild.Build` can produce a
scoped Android APK and detailed JSON receipt. Use the same Unity version,
device target, signing mode, quality tier and build options for both builds.
The build entry point requires a clean batch-mode Unity session, a fresh
`AEVARETH_TEST_SESSION` token, `AEVARETH_PLAYTEST_APK` and
`AEVARETH_PLAYTEST_RECEIPT` paths outside `Assets`.

If a baseline receipt was already captured for the old commit, compare it
with a new receipt after importing these atlas changes:

```sh
python tools/artwork/compare_android_build_receipts.py before.json after.json
```

This reports APK disk bytes, detailed generated monster texture bytes and
packed monster asset bytes. If only the final APK size is available, measure
that directly and do **not** infer how much was saved by monster atlases.

## Follow-up gate

1. Run native Unity compilation and the existing EditMode/PlayMode suite.
2. Build an APK and compare actual byte sizes, using identical build settings.
3. Visually inspect monster transparency, silhouette, small details and battle
   animations; compare representative early and evolved sprites.
4. If the visual trade-off is unacceptable, restore Android format 48
   (ASTC 4×4); no art or gameplay data needs restoration.
5. If the APK remains too large, use the detailed receipt to distinguish
   generated atlas pages from standalone monster textures, UI, world
   backgrounds, audio and engine/code before changing another category.

The GitHub Actions source check confirms serialized atlas settings only.
It does **not** compile Unity, pack the atlases, build an APK or measure FPS.

## December 2–3 isolated builds

The four ARM64 IL2CPP playtest packages from Unity 6000.5.6f1 occupied 805,206,643, 805,206,639, 805,206,399 and
805,224,235 bytes on disk. All four detailed receipts report 505.31 MiB of generated monster atlas textures,
507.51 MiB of packed monster-related assets and 2.67 MiB of other generated textures. Textures account for 92.8%
of uncompressed user assets in the opening build. The category totals come from Unity, while the APK size comes from the ZIP file.
These builds share the current Android import settings and show the storage impact of the gameplay refresh.
They provide no measured comparison with the prior ASTC 4×4 configuration.

The latest package adds the distant Wild retreat fix and 29 optional sites in Eclipse. Its archive is 17,836 bytes
larger than the prior isolated package. The packaged Eclipse scene grew from 483,012 to 665,428 uncompressed bytes.
The build and verification receipts for `GodMon-beta-20261203-retreat` are in `Logs/BetaReadiness-20261202/` alongside
the three earlier receipts. The project has no current numeric APK size target.
