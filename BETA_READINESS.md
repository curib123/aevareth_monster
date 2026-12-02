# Aevareth: Monster Realm — Open Beta Readiness

Updated 2026-12-02 for the current 25-map build: 24 campaign chapters plus the endless Origin Realm, each with its own saved
platformer course (25 prefab and scene pairs). `AUDIT.md`, `BALANCE.md` and `TEST_RESULTS.md` are dated records of the earlier
ten-world audits (16 to 20 November) and no longer describe the build.

## NOT READY FOR PHYSICAL ANDROID BETA TESTING

Physical device validation is deferred. The device-independent gate requires complete passing native regression, measured
campaign and Origin progression, a manual gameplay pass where supported, and an offline-verified APK from the same candidate.
The evidence below records the revision and environment for each check.

## What the build holds

- 25 maps: chapters 1 to 24 (boss levels 12 to 100) and the endless Origin Realm. Platformer courses are the only adventure
  travel presentation.
- 218 monster definitions, 44 of them retired and retained for save and checkpoint compatibility.
- Campaign levels, coins, populations and objective curve are data in `GameBalance`: see
  [gameplay balance](docs/gameplay-balance.md), [economy balance](docs/economy-balance.md) and
  [world progression](docs/world-progression.md). The 2026-12-02 exploration audit is recorded in
  [exploration pacing audit](docs/exploration-pacing-audit.md).

## Evidence on file

| Area | Evidence | Limit |
| --- | --- | --- |
| Full EditMode baseline | Unity 6000.5.6f1 graphics batch at `d4b3b63c7`: 4,544 cases, 4,164 passed, 372 failed, 5 inconclusive, 3 skipped. The test phase took 2,041 s. 356 non-passes match the [November 30 list](docs/known-failing-editmode-20261130.txt) and 24 are absent from it | The receipt predates candidate fixes. Local evidence in `Logs/BetaReadiness-20261202/edit-baseline.xml` and `edit-baseline-summary.json` |
| Full candidate EditMode | Unity 6000.5.6f1 graphics batch, 4,561 cases in 2,836 s. 4,305 passed, 251 failed, five inconclusive and zero skipped. All 256 non-passes were already listed in November. 103 exact baseline failures and three skipped portal cases now pass | The full candidate is still red. 32 old test names are absent and 49 are new or renamed. Native XML and case comparison are in `Logs/BetaReadiness-20261202/candidate-full-edit-A-F.xml` and `candidate-full-edit-comparison.json` |
| Source preflights | Six of ten source validation commands passed using the .NET 8 SDK bundled with Unity. Gameplay passed the actual-source checks and skill prototypes passed 132 assertions. Seventeen SFX and four world-music checks passed. Sprite audit unit tests passed 9/9. Android import checks passed for 300 atlas sprites and 319 UI sprites | Windows Application Control denied the save, advertising, advertising-receipt and save-picker host executables at launch (4551) |
| Focused EditMode | 311/312 in the first candidate batch. Asset references 2/2, all course bindings 132/132, save journal 21/21, companion progression 52/52. Guarded follow-ups passed the loading and trainer assertions (24/24), accepted old Guardian saves and calibration (9/9), and the authored Psionic map (37/37). Portal rendering produced 33 frames. The latest outcomes across seven focused receipts are 496 passing distinct names. These include 96 baseline failures and three baseline skips now passing under their original names | Full candidate regression remains open |
| Focused PlayMode | Guarded runs passed title Continue after a failed save, the 25-map Origin Atlas loop, camera checks, Convergence entry and Home continuation. Four packaged-source cases passed for onboarding, the authored Verdant pilot, unsupported checkpoint preservation, and final-course passage through the retuned Psionic Guardian into Origin. The corrected fifth case passed separately and verified the Terra Crown unlock, reload and guided arrival | Full current PlayMode and a continuous journey through all chapters remain open |
| Android build | Candidate `3704f2b3d`: `build/Android/GodMon-beta-20261202.apk`, 32 scenes, ARM64 IL2CPP, portrait, SDK min 26 and target 36, debug certificate. Build phase took 773 s with zero errors and five warnings. Archive CRC, 16 KiB alignment, signature, manifest permissions, and DEX definitions for Unity Ads and the private save picker passed | Build-only APK. Physical startup, delivery, picker behavior and device performance remain deferred |
| Android size | Candidate 805,206,643 bytes. Earlier release package `e4c017d60`: 804,871,757 bytes. The 334,886-byte difference compares different package identities and source revisions. [APK size](docs/android-apk-size.md) | Unity reported textures as 92.8% of uncompressed user assets, including 529,859,432 bytes in 50 generated monster textures. This is separate from the APK archive size. The project has no current numeric package-size cap |
| Balance | 2,232 seeded campaign battles with zero stalls and 36 Origin Champion trials. The Psionic retune gave the prepared level-95 native party 39/64 and 45/64 wins against the two required trainers and 35/64 against the Guardian. The mixed-element party won all 64 per fight. [Combat and Origin figures](docs/gameplay-balance.md) · [Saved course figure](docs/exploration-pacing-audit.md) | Other roster and preparation bands still show outliers. Continuous campaign play, human progression and measured spending remain open |
| Advertising | The saved Android release config enables live ads with Unity Ads. Mock and SDK test setup are documented in [Unity Ads integration](docs/UNITY_ADS_SETUP.md) | Device delivery, dashboard behavior and ad fill are deferred |

The baseline includes three opt-in portal capture skips. One skill dry-run setup observed malformed temporary helper metadata when
candidate source edits landed near the end of the baseline. The helper metadata was corrected before the repair run. The baseline
log records no assembly reload after the test phase began. The dry-run case passed in the guarded follow-up.

The initial Unity batches invoked the Android module's automatic ADB server stop at shutdown. The guarded batches disable
both Android External Tools cleanup preferences before launch and restore their original values on exit. The guarded EditMode
and PlayMode receipts and the current Android build record no device-tool log activity. No phone or emulator was connected,
installed to, or launched.
[Batch setup](docs/claude-unity-setup.md)

Candidate APK SHA-256 is `10bd794f4517115ca4689f9117b7667e7e025d0b1d4434f4b219149605bbf373`.
In `Logs/BetaReadiness-20261202/`, the `GodMon-beta-20261202` log, launch and exit records, JSON build receipt and
`apk-current-verification/` record build provenance and offline checks. The isolated package is `com.aevareth.monster.adventure.test`.
The build restored all tracked project and package settings and removed its generated test resources.

The cleanup removed 621 dead prefab override rows from nine saved courses, reducing their serialized size by 116,512 bytes.
Native bindings passed and a deletion-only comparison preserved every other row. The 74 cases that reuse the read-only Atlas
paths took 67.08 s in the full baseline and 17.97 s in the focused run. Editor load differed between those runs.
Four independent host checks measured 6.16 s serial versus 2.64 s with three workers, taking the median of three runs per mode.

In the graphics-enabled Origin Atlas PlayMode route, 25 arrivals measured 2.72 s median and 3.38 s p95. Unity allocated memory
at those samples ranged from 1.69 to 1.86 GB. This measures an Editor journey with preloaded campaign receipts on the host.

## Implemented fixes

| Severity | Change | Verified behavior |
| --- | --- | --- |
| Major | Commit journal recovery and title Continue | A recoverable storage failure preserves the previous save, ordinary action rejections leave Continue available, and a committed journal can be cleaned up without rolling back progress |
| Major | Legacy evolution replay and accepted Guardian fights | A saved evolution reveal survives migration. An accepted solo Guardian battle retains its team and pays once after reopening. New battles use the authored team |
| Major | Psionic Crystal Nexus difficulty | Lowered the two mandatory trainer stat budgets and strengthened the Guardian. Two prepared party profiles can win each required fight in seeded tests |
| Major | Isolated Android ad mode | Adventure, full-cheat, skill-test and advertising-test package IDs use test delivery, respecting the applicable network-test setting |
| Minor | Recovery framing and course fixtures | Home recovery uses the shared portrait bounds. Native tests cover both camera approaches, fullscreen loading, inventory inspection, and all authored courses |

## Release blockers

| Priority | Blocker | Required evidence or action |
| --- | --- | --- |
| P0 | Device-independent regression | Current full EditMode reports 251 failures and five inconclusive cases. Reconcile and rerun the remaining legacy contracts. Complete candidate-wide PlayMode and the four host checks blocked by Windows Application Control |
| P1 | Continuous progression and manual pacing | Verify the opening without guaranteed recruitment, then measure a continuous journey with practical party and resource choices. The prepared Editor runs cover the opening and endgame with controlled saves. Human pacing and physical controls are deferred. [Starter balance](docs/starter-balance.md) |
| P1 | Late course capacity | Chapters 18 to 24 are collectively 99 optional sites below their default targets. Eclipse accounts for 29. Verify expanded terrain coverage and route/checkpoint compatibility before authoring new sites. [Exploration pacing audit](docs/exploration-pacing-audit.md) |

## Deferred physical Android validation

- Validate clean install, upgrade and migration, startup, touch and portrait safe areas, offline play, interruptions and resume,
  backup export and import, and restart recovery with the isolated package.
- Check native ads and save-picker behavior, actual frame and transition times, memory, thermal behavior, and long-session
  stability. The existing profile targets are p95 ≤33.3 ms on the low-end 30 Hz scenario, ≤16.7 ms on the mid-range 60 Hz
  scenario, and transition p95 within 10% of the matched baseline. [Android device profiles](docs/adventure-android-performance.md)
- Collect human opening and full-world pacing evidence, including the first clear and recovery from defeat.

This session uses Unity Editor, production-formula simulations and Android packaging tools. Device installation, discovery,
runtime validation and profiler captures are deferred. The two-course residency limit bounds loaded course instances.
