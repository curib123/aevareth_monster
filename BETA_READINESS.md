# Aevareth: Monster Realm — Open Beta Readiness

Updated 2026-12-02 for the current 25-map build: 24 campaign chapters plus the endless Origin Realm, each with its own saved
platformer course (25 prefab and scene pairs). `AUDIT.md`, `BALANCE.md` and `TEST_RESULTS.md` are dated records of the earlier
ten-world audits (16 to 20 November) and no longer describe the build.

## Verdict: NOT READY / UNVERIFIED

The strict open-beta gate is not satisfied. The evidence on file comes from batch Editors, seeded simulations and camera
captures. Device installs, performance profiling, a triaged full test suite and a human playthrough are still missing, and no
passing subset or simulation can stand in for them.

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
| Full EditMode suite | 2026-11-30, main `872ecf030`: 4,234 tests, 3,819 passed, 407 failed, 8 inconclusive. The failing names are listed in [known-failing-editmode-20261130.txt](docs/known-failing-editmode-20261130.txt) | Not re-run in full since. Later focused runs compare failures by name against that list |
| Focused EditMode and PlayMode runs | 2026-12-02, EditMode: saved-course art against battle form (24 worlds), Eclipse route balance, Guardian coin schedule, Guardian walking budget, course residency. PlayMode: the final-course flow and the portal swap pass | Targeted, not a suite. Five other multi-world PlayMode tests fail on checkpoint, camera and landing positions, with identical numbers when this session's changes are reverted |
| Android build | `AndroidPlaytestBuild.Build` succeeded: a 555 MB APK on 2026-11-11 and a 768 MB APK on 2026-11-30 (about 30 minutes), see [Unity setup](docs/claude-unity-setup.md) | A build is not an install. No device ran it |
| Android size | ASTC 5×5 monster atlas pass, see [APK size](docs/android-apk-size.md) | Theoretical atlas saving, not a measured package size |
| Balance | Seeded simulations: the Verdant opening ([starter balance](docs/starter-balance.md)) and the Eclipse Eternum route ([gameplay balance](docs/gameplay-balance.md)) | A bot with no items, not human play |
| Advertising | Carried forward from the 2026-11-16 audit: optional, disabled outside explicit development test mode | Not re-checked in this update |

## Release blockers

| Priority | Blocker | Required evidence or action |
| --- | --- | --- |
| P0 | 407 known failing EditMode tests (the 2026-11-20 exploration content reset, skill catalog curation, balance drift and five graphics-only cases) and five failing multi-world PlayMode tests | Run the full suite again in a graphics-enabled batch Editor, then fix each failure or retire its test with evidence. Never weaken a test to pass |
| P0 | No Android device evidence | Install the isolated build on supported portrait phones and check clean install, upgrade, save migration, touch, safe area, offline play and restart recovery |
| P0 | No Android performance evidence | Profile low, medium and high devices for CPU, GPU, memory, allocations, loading, audio, particles and scene transitions. Course memory is now capped at two resident courses, which no profile has measured |
| P1 | No human playthrough | Play the opening and one full world on a device. The opening's EXP depends on successful recruitment, party choice, stat allocation and recovery, see [starter balance](docs/starter-balance.md) |
| P1 | Exploration pacing debt | Course widths, route lengths and populations do not rise evenly across the 24 chapters. Decide the direction in the [exploration pacing audit](docs/exploration-pacing-audit.md) |

## Conditions that remain true

- Identifiers, GUIDs, serialized references and save formats are preserved unless a change is explicitly requested.
- Live advertisements stay off. The beta decision must keep requiring test mode until remote ad-dashboard and device evidence exists.
- The deterministic simulations are not human progression evidence. A short human route on a device remains required.

## Recommendation

Do not declare open beta. Resolve the P0 gates, decide the pacing direction, make the progression decision from a short human
playthrough, and repeat the deterministic audits before preparing a release build.
