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

## Editor scene loads on the earlier packaged revision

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

## December 3 Verdant sprite atlas build

`GodMon-beta-20261203-verdant-atlas.apk` was built from `d1e74676f73c028ce93ac853fe4696befa98bb88`. It is
738,159,974 bytes, down 25,157,237 bytes (3.3%) from the previous 763,317,211-byte package. The 805,224,235-byte
comparison build was 67,064,261 bytes larger (8.3%). The new package retains all 32 scenes and passed the archive,
signing, manifest, campaign payload and 16 KiB alignment checks. SHA-256 is `cfd83a25f818d7ba7ae09c57b821625ffd5674d02101be5b90aaabd0d240b051`.

An initial per-texture override experiment packaged all nine selected sheets as RGBA32. The ZIP was only 1,440 bytes
smaller, so the experiment was backed out. The replacement atlas binds the existing 11 frames from those nine sheets.
The original texture files, sprite IDs and source settings are intact. In the actual new APK, two ASTC 4×4 pages
with mipmaps occupy 33,554,496 texture bytes. The nine older RGBA32 sheets occupied 75,494,224 texture bytes.
APK bytes include packed scene payloads and compression of archive entries, so the 41,939,728 texture-byte reduction
differs from the archive reduction.

Matching all 11 frames in the two APKs at their packed positions gave a minimum opaque-mask overlap of 99.88%
at alpha 128. The largest per-frame mean RGB difference was 2.87/255 on black and 3.09/255 on white. The comparison
inspects the decoded base image and presence of the mip chains. Device sampling, motion and thermal effects need physical evidence.
The raw package and campaign proof is under `Logs/BetaReadiness-20261202/apk-verdant-atlas-verification/`.
The decoded frame evidence is under `Logs/GodMonQuality/VerdantAtlasApkComparison/`.

An independent scan for repeated whole ZIP entries with at least 4 KiB of unpacked content found 48,810 compressed
bytes across repeated Unity chunks and protobuf schemas in the earlier package. The data supports prioritizing texture
packing over removing those examples. Unity's build log attributes 92.0% of the earlier unpacked user assets to textures.

The same-revision unfiltered Windows Editor PlayMode log recorded 1,183 loads across 32 scenes.
World Map (235 loads) took 4.13 s median and 5.74 s p95. Battle (311) took 0.83 s median and
3.96 s p95. Home (119) took 1.61 s median and 2.38 s p95. Unity's largest logged adjacent-to-unload
memory figure was 2.28 GB across 903 samples. The running suites follow different case paths. The host timing table
`Logs/BetaReadiness-20261202/improvement-verdant-atlas-scene-loads.csv` supports comparisons of logged Editor operations.

## Home terrace packing prototype

`GodMon-beta-20261203-terrace-packing.apk` is 712,452,784 bytes. The comparable Verdant atlas package is
25,707,190 bytes larger (3.5%). The new package is 50,864,427 bytes smaller (6.7%) than the 763,317,211-byte package
at the start of this optimization pass. The isolated ARM64 archive passed CRC, manifest, signing, campaign payload,
and 16 KiB alignment verification. SHA-256 is `d9a96f3504884e8d2e88692b952ab76803e4b9aec486c56c2ed6582e8e836b0c`.
The prototype receipt records the source diff over `a14298bef` and both new atlas asset hashes. Release qualification is pending.

All 19 Home backgrounds moved from standalone RGB24 textures to three ASTC 4×4 pages whose encoded size totals
41,943,040 bytes, down from 89,681,064. The decoded sprites retain their 941 × 1672 dimensions, render data keys,
pivots, pixels per unit and single mip level. The largest per-background mean absolute RGB difference is 1.05/255
and the largest channel difference at the 99th percentile is 9/255. All 19 before-and-after pairs were visually reviewed.
Fourteen native EditMode cases passed for the saved atlas bindings and Home background swaps.
The pack places multiple backgrounds on each page, so the disk reduction alone cannot establish lower live memory usage.

The native case receipt is `Logs/BetaReadiness-20261202/improvement-no-auto-ads-terraces-cache-edit.xml`.
Package provenance and checks are under `Logs/BetaReadiness-20261202/apk-terrace-packing-verification/`.
The decoded comparison and review sheets are under `Logs/GodMonQuality/TerracePackingComparison/`.

## December 5 isolated package comparison

The offline-verified package from `d14f11d57` is 716,669,375 bytes (683.47 MiB).
The earlier isolated `873c038e` build was 805,288,127 bytes (767.98 MiB).
Both include the same 32 enabled scenes and 50 generated monster atlas pages.
The archive is 88,618,752 bytes smaller (11.0%) across those revisions.

The two detailed Unity receipts report 505.31 MiB of monster atlas textures with
ASTC 5×5 in the earlier build and 350.57 MiB with ASTC 6×6 in the latest.
Other generated textures grew by 72.00 MiB. The listed additions are the two
Verdant Encounter pages (32.00 MiB with mipmaps) and three Home Element Terraces
pages (40.00 MiB) at ASTC 4×4. They represent generated atlas pages alongside
changes to standalone dependencies across the revisions. The packed APK delta
therefore incorporates more than the monster atlas compression change.

The receipts are in `Logs/BetaContinuation-20261203/android-continuation/` and
`Logs/BetaContinuation-20261203/audit-apk-clean-1205/`. Physical visual fidelity,
loading, memory, frame timing and thermals remain deferred.


## December 5 stat-item candidate

`GodMon-beta-20261205-5a2fcf995.apk` is 716,668,735 bytes on disk, 640 bytes below the earlier
`d14f11d57` package. Both receipts list all 32 enabled scenes and identical byte
totals for generated monster atlas textures and for the other generated textures.
The size change accompanies the HUD-only stat item change on `5a2fcf995`.
Offline build evidence is in `Logs/BetaContinuation-20261203/audit-android-stat-items-1205/`.

Four targeted Direct3D 11 batches logged first Battle scene operations between 23.84
and 115.84 seconds, with a median of 55.47 seconds. Eight subsequent operations in the
same batches took 0.60 to 5.36 seconds, with a median of 2.09 seconds. Those samples
describe the Windows Editor test host. The batch scenarios and cache states vary.
See `Logs/BetaContinuation-20261203/audit-native-battle-loads-1205.csv`.

## December 6 verified candidate

The isolated `GodMon-beta-2cbfa423a.apk` built on clean `2cbfa423a0bf6878b78e7d8743f35b618e4b1262` after both unfiltered native
suites and the source and hosted checks passed. It is 716,645,871 bytes (683.45 MiB), 88,642,256 bytes
smaller (11.0%) than the 805,288,127-byte comparison package and 22,864 bytes smaller than
the previous stat-item package. The package includes all 32 enabled scenes. Archive SHA-256 is
`2e9ee2115e471eb5d2322a2936deb807cac1816c5204cd1badc620d80b5dc996`.

The first packaging attempt failed in the Windows Android NDK linker with exception `0xC0000006` while the
volume had less than 1 GB available. The second attempt passed native linking and ran out of space during Gradle release lint.
Lossless NTFS compression of generated Gradle and Unity cache files recovered headroom. The final scoped build used the same
source and release lint.
Another attempt built a valid archive and recorded an Editor Burst JIT loader error (Windows code `4551`).
The final retry temporarily disabled the Editor-only Burst preference, retained Android Burst ahead-of-time
compilation and restored the prior preference after the batch. The evidence index includes all attempt directories.
The successful build and offline receipts are in `GodMonBetaStabilization/full-2cbfa423a-android-clean/`.

The Unity BuildReport recorded zero errors and zero warnings in 405.17 seconds. The Editor log warned that the
volume was below 1 GB during packaging. Gradle 9.1 reported use of features deprecated for Gradle 10 and completed
release lint and assembly. The APK passed the independent offline integrity and payload checks.

### Windows Editor scene loads

The final PlayMode suite logged 1,420 loads across the 32 configured scenes and the Editor's temporary scene.
The highest reported Unity memory reading adjacent to one of 1,095 unload samples was 2.37 GB.

| Scene | Samples | Median | p95 | Slowest |
| --- | ---: | ---: | ---: | ---: |
| Battle | 478 | 0.39 s | 2.86 s | 21.42 s |
| World Map | 240 | 3.54 s | 4.46 s | 54.43 s |
| Home | 136 | 1.10 s | 1.38 s | 3.05 s |

The preceding full baseline measured Battle p95 at 3.14 s, World Map at 8.84 s, and Home at 2.94 s.
The suite paths and cold-load conditions differed across both runs. Device startup, touch responsiveness, frame timing,
native memory and thermal behavior require physical Android. [Readiness checklist](../BETA_READINESS.md#release-checklist)
