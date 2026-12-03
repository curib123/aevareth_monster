# Android APK size and monster atlas measurements

## Scope and evidence

The four original Android monster atlases used ASTC 4×4 before moving to ASTC 5×5.
The current source defines ASTC 6×6 for all nine Android monster atlases in
`Art/Atlases/Monsters` and for newly authored atlases. The current settings are covered
by the Android source preflight and native asset tests.

The compression update changes the Android override. The original art, forms,
sprite IDs, scene and prefab references, atlas memberships, metadata GUIDs, mipmaps,
padding, page-size limits and other platform settings are retained.

ASTC 4×4 stores 8 bits per pixel, ASTC 5×5 stores 5.12 and ASTC 6×6 stores about
3.56. At equal page dimensions, 6×6 needs about 31% fewer texture bytes than 5×5.
The packaged size also depends on page dimensions, ZIP compression, standalone
textures and all other assets. Small details and transparent edges need an Android
portrait check in Battle, Home and Codex.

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

The four earlier ARM64 IL2CPP playtest packages from Unity 6000.5.6f1 occupied 805,206,643, 805,206,639, 805,206,399 and
805,224,235 bytes on disk. The last receipt identifies 50 generated ASTC 5×5 atlas pages. All four report 505.31 MiB of generated monster atlas textures,
507.51 MiB of packed monster-related assets and 2.67 MiB of other generated textures. Textures account for 92.8%
of uncompressed user assets in the opening build. The category totals come from Unity, while the APK size comes from the ZIP file.
These builds share the same earlier import settings and show the storage impact of the gameplay refresh.
The later ASTC 6×6 source settings require a new package for a measured comparison.

The latest package adds the distant Wild retreat fix and 29 optional sites in Eclipse. Its archive is 17,836 bytes
larger than the prior isolated package. The packaged Eclipse scene grew from 483,012 to 665,428 uncompressed bytes.
The build and verification receipts for `GodMon-beta-20261203-retreat` are in `Logs/BetaReadiness-20261202/` alongside
the three earlier receipts. The project has no current numeric APK size target.
