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

## Provisional ASTC 6×6 package

`GodMon-beta-20261203-quality.apk` was built from `f02c7f1e0` and verified offline. It is 763,317,211 bytes on disk,
down 41,907,024 bytes (5.2%) from the earlier comparable ARM64 isolated package. The detailed Unity receipts show 50
atlas pages in each build. They moved from ASTC 5×5 to ASTC 6×6 and from 505.31 to 350.57 MiB of generated atlas data.
Other generated textures in those receipts stayed at 2.67 MiB. The older package used the same scene count and signing mode.

The new archive passed CRC, signing, manifest, campaign payload and 16 KiB alignment checks. PlayMode failures on
the corresponding revision keep this package provisional. `apk-improvement-verification/` under `Logs/BetaReadiness-20261202/`
contains the provenance and verification output. Runtime load, memory and visual fidelity on Android still need device evidence.

One matched `element-expansion-05` page was decoded directly from each APK. At 4,096 × 4,096 pixels, its encoded texture
fell from 10,758,400 to 7,463,824 bytes. At an alpha cutoff of 128, the opaque-pixel overlap was 99.48%. The mean
absolute channel difference was 6.63 out of 255 on white and 7.18 on black. This checks one packed page and leaves
in-game readability, filtered edges and the other 49 pages open. [UnityPy texture extraction](https://github.com/K0lb3/UnityPy)

## Editor scene loads on the packaged revision

The unfiltered Direct3D 11 PlayMode log recorded 1,202 completed scene loads across 32 scenes on the same source revision
as the provisional package. Times are logged scene load operations in the Windows Editor. The runs include repeated fixture
loads and different gameplay paths. These figures do not measure the time from a player's tap or Android storage performance.

| Scene | Loads | Median | 95th percentile | Slowest |
| --- | ---: | ---: | ---: | ---: |
| World Map | 248 | 2.22 s | 6.36 s | 12.06 s |
| Battle | 305 | 0.87 s | 4.36 s | 12.11 s |
| Home | 118 | 1.85 s | 2.43 s | 2.89 s |

The largest memory figure adjacent to a Unity unload was 2.24 GB across 909 samples. The log does not provide a process-wide
peak or a breakdown of simultaneous texture, allocation and GPU memory. The source timing table is
`Logs/BetaReadiness-20261202/improvement-final-all-play-scene-loads.csv`.
