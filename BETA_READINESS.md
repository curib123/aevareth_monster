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
| Source preflights | Four Python/JVM validation commands passed. Sprite audit unit tests passed 9/9. Android import checks passed for 300 atlas sprites and 319 UI sprites | Six other host commands require .NET 8 packs unavailable in the installed .NET 10 SDK. Windows Application Control also denied an attempted host fixture launch |
| Focused EditMode and PlayMode runs | 2026-12-02, EditMode: saved-course art against battle form (24 worlds), Eclipse route balance, Guardian coin schedule, Guardian walking budget, course residency. PlayMode: the final-course flow and the portal swap pass | Targeted, not a suite. Five other multi-world PlayMode tests fail on checkpoint, camera and landing positions, with identical numbers when this session's changes are reverted |
| Android build | Historical release-package `e4c017d60`: 804,871,757 bytes, 32 scenes, ARM64 IL2CPP, portrait, SDK 26–36, debug certificate. SDK inspection verified signature and 16 KiB ZIP alignment. Earlier isolated playtest packages measured 555 MB on 2026-11-11 and 768 MB on 2026-11-30. [Unity setup](docs/claude-unity-setup.md) | Historical content and distinct build settings. Candidate APK validation remains open |
| Android size | ASTC 5×5 monster atlas pass, see [APK size](docs/android-apk-size.md) | Theoretical atlas saving, not a measured package size |
| Balance | Seeded simulations: the Verdant opening ([starter balance](docs/starter-balance.md)) and the Eclipse Eternum route ([gameplay balance](docs/gameplay-balance.md)) | A bot with no items, not human play |
| Advertising | The saved Android release config enables live ads with Unity Ads. Mock and SDK test setup are documented in [Unity Ads integration](docs/UNITY_ADS_SETUP.md) | Device delivery, dashboard behavior and ad fill are deferred |

The baseline includes three opt-in portal capture skips. One skill dry-run setup observed malformed temporary helper metadata when
candidate source edits landed near the end of the baseline. The helper metadata was corrected before the repair run. The baseline
log records no assembly reload after the test phase began. The dry-run case needs a fresh receipt.

## Release blockers

| Priority | Blocker | Required evidence or action |
| --- | --- | --- |
| P0 | 380 EditMode baseline non-passes and known multi-world PlayMode failures | Resolve current behavior regressions and reconcile stale contracts from the exploration reset, skill curation and balance changes. Re-run full native regression on the candidate |
| P0 | Current candidate APK | Build the isolated package and inspect the manifest, SDKs, permissions, architecture, CRC, signing and alignment with Android SDK build tools. Record bytes and compare like-for-like packages |
| P1 | No human playthrough | Play the opening and one full world on a device. The opening's EXP depends on successful recruitment, party choice, stat allocation and recovery, see [starter balance](docs/starter-balance.md) |
| P1 | Exploration pacing debt | Course widths, route lengths and populations do not rise evenly across the 24 chapters. Decide the direction in the [exploration pacing audit](docs/exploration-pacing-audit.md) |

## Deferred physical Android validation

- Validate clean install, upgrade and migration, startup, touch and portrait safe areas, offline play, interruptions and resume,
  backup export and import, and restart recovery with the isolated package.
- Check native ads and save-picker behavior, actual frame and transition times, memory, thermal behavior, and long-session
  stability. The existing profile targets are p95 ≤33.3 ms on the low-end 30 Hz scenario, ≤16.7 ms on the mid-range 60 Hz
  scenario, and transition p95 within 10% of the matched baseline. [Android device profiles](docs/adventure-android-performance.md)
- Collect human opening and full-world pacing evidence, including the first clear and recovery from defeat.

This session uses Unity Editor, production-formula simulations and Android packaging tools. Device installation, discovery,
runtime validation and profiler captures are deferred. The two-course residency limit bounds loaded course instances.
