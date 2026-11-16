# Aevareth: Monster Realm — Test Results

Date: 2026-11-16. All native Unity validation was run in the disposable validation project with an explicit `AEVARETH_TEST_SESSION`; production saves and preference keys were not used.

## Results matrix

| Check | Result | Evidence |
| --- | --- | --- |
| Corrected seeded balance audit | Pass with 5 reported stress stalls | `RealmExpansion/realm-balance-audit.json` |
| Allocation bound contract | 300/300 pass | `RoleBounds` in seeded receipt |
| Authored tactical policy matrix | 360 rows; 0 stalls; 0 illegal actions | `RealmExpansion/realm-loadout-policy-audit.json` |
| Ten-world exploration audit | 10/10; 0 reported findings | `WorldAudit-20261116-r2`, `open-beta-world-audit-r2.log` |
| Focused `RealmBalanceSimulationTests` | 4 pass, 2 fail | `focused-editmode-r2.xml` |
| Core non-rendering EditMode selection | 302 pass, 34 fail, 1 skipped of 337 | `open-beta-core-editmode.xml` |
| Existing advertising regression receipt | 278 pass, 7 fail; all 29 ad cases pass | `docs/ADS_TEST_REPORT.md`, `Logs/Ads/finish-editmode.xml` |
| Full EditMode suite | Incomplete; no XML result | `open-beta-editmode-full.log` |
| Android playtest build | Incomplete; no APK or receipt emitted | `open-beta-android-playtest.log` |
| Physical Android/device validation | Not run | No device evidence |

## Focused balance-test failures

`RealmBalanceSimulationTests` ran six cases. Four passed. Two existing fixture contracts failed:

- `SeededBotUsesAnActualLegalFinishingSkill`: expected one recorded move, actual two.
- `StallingFightStopsAtCapWithoutInventingOrRefillingMoveUses`: expected 15–60 uses spent, actual 5.

The corrected seeded audit itself used the current legal skill/equipment path and reported zero illegal actions. The fixtures need review; they were not changed merely to make the run green.

## Core selection failures

The 337-case regex selection intentionally covered world, combat, skills, rewards, ads, saves, progression, and content. Its 34 failures include:

- incomplete-skill progression fixture rejection;
- an evolution-art path expectation mismatch;
- habitat tests still expecting only the three original habitats although authored roaming-wild nodes now exist;
- a monster texture memory test expecting 800 where the current receipt reports 400;
- save and level-up fixture counts based on older contracts;
- the two balance fixture failures above;
- several skill execution expected-value/status assertions, including smoke screen, vortex snare, static interference, permafrost seal, hollow curse, lucid focus, and multi-hit totals;
- an authored skill-polish prompt expectation for `grass-bramblequake-stomp`.

These are actionable regression/contract-review items, not passes. No production skill or save identifier was altered to silence them.

## Full-suite limitation

The all-EditMode batch was launched cleanly in Unity batch mode without `-quit`, as required for the TestRunner to write its result. It spent several minutes opening authored scenes and produced repeated headless RenderTexture/log-capture failures (including camera/render tests and `ExplorationRoadPresentationTests`) but never emitted a result XML. The known Unity and validation processes were then stopped explicitly. This run is recorded as incomplete, not as a failure count or pass.

## Android and ads

The Android module is installed in Unity. A playtest APK build was attempted in the disposable project using the existing explicit `Aevareth.Editor.AndroidPlaytestBuild.Build` entry point. The run reached Android shader/player compilation and then stalled in the IL2CPP/Burst Bee stage without producing an APK or receipt; the known disposable process tree was stopped after the bounded wait. No signed release APK/AAB, device install, physical performance profile, clean-install test, or upgrade-install test is claimed here.

The advertising implementation remains test-only. Existing receipts cover offline mock outcomes, callback idempotency, persistence, disabled production calls, and build safety. No real network advertisement was requested.

