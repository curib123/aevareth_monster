# Aevareth: Monster Realm — Test Results

## Exploration validation — 2026-11-19

Validation runs in the main checkout with Unity 6000.5.6f1 and a fresh
`AEVARETH_TEST_SESSION` for each closed batch Editor. Local receipts are in
`Logs/ExplorationValidation-20261119/`. The November 13 full-suite counts are
documented in [Exploration world audit](docs/exploration-audit.md). The
November 16 core selection covered 339 EditMode cases and recorded 338 passes
with one intentional skip.

| Recorded run | Passed | Failed | Skipped | Inconclusive | Receipt |
| --- | ---: | ---: | ---: | ---: | --- |
| Focused PlayMode | 29 | 2 | 0 | 0 | `focused-play.xml` |
| First completed focused EditMode | 367 | 19 | 0 | 0 | `focused-edit-r2.xml` |

The focused PlayMode run passed 20 traversal cases across all ten courses and
the historical chest, creature, passage, far-side gate, quiet story and
Guardian dialogue regressions. The two battle-control cases stopped during
fixture setup because the legacy route entered the meadow before its required
investigations. The live Verdant opening covered 74.4 units of physical
movement, collected an optional cache, and won two battles using the Battle
scene controls. Flampio reached level 5 with 364 XP and the journey ended that
test with 186 coins. A cold reload retained the earned progress.

All 52 focused inventory and binding cases and all 11 trainer pacing cases
passed. The inventory found 1,476 stable IDs and 1,475 physical locations.
Verdant's two route-witness choices share a point. Venomfen's current 169
locations include the two Medicine Landing encounters added after the
November 16 audit. The first-clear road offers one reachable trainer in
Verdant and four in each of the final three worlds. The ten roads offer 3–12
finite roadside habitats. [Exploration location inventory](docs/exploration-inventory.md)

The first graphics-enabled EditMode run was stopped during repeated scene
loads under memory pressure. An early focused retry exposed two fixture
constructor compiler errors, which were corrected. The first unfiltered
PlayMode launch stopped after a script reload while tests were running.
These attempts produced no test XML.

At this initial checkpoint, the frozen, unfiltered EditMode retry was still
running. Full PlayMode and final regression verification were pending.

### Follow-up on `c92fb3a1`

The main checkout was rechecked in Unity 6000.5.6f1 with a fresh scoped session
for each closed batch Editor. Local receipts are in
`Logs/ExplorationContinuation-20261119-173320/`. EditMode was headless and PlayMode
used D3D11.

| Run | Passed | Failed | Skipped | Inconclusive | Receipt |
| --- | ---: | ---: | ---: | ---: | --- |
| Unfiltered EditMode at the checkpoint | 3,081 | 203 | 1 | 8 | `full-edit.xml` |
| Traversal, Verdant opening and pointer battle checks at the checkpoint | 21 | 2 | 0 | 0 | `focused-play.xml` |
| Focused campaign, persistence and artwork regression checks | 85 | 1 | 0 | 0 | `regression-edit.xml` |
| Saved monster placement, captions and portrait camera framing | 36 | 0 | 0 | 0 | `art-edit.xml` |
| Updated trainer and wild Prism pointer tests | 2 | 0 | 0 | 0 | `battle-play.xml` |

The unfiltered run exposed old sprite transforms overriding the refreshed
prefabs in nine saved scenes. The explicit authoring tool now fits the saved
scene before updating its prefab and applies the shared caption clearance.
The first focused rerun found a low Dawnspire Guardian caption, which passed
with the other artwork and framing cases after the clearance fix.

All four representative strategy runs completed all ten worlds. The
Balanced run collected one cache in every world after visiting the authored
arrival waypoint. The state audit passed with the current locked-passage tap
behavior. The twenty physical traversal cases and the live Verdant opening
passed in the initial PlayMode selection. Both pointer battle cases passed
after updating their support-skill and Prism result assertions.

An unfiltered post-fix rerun and device validation remain pending.

## Open beta verification — 2026-11-16

Date: 2026-11-16. Seeded balance validation ran in the disposable validation project; P1 saved-content checks ran against the production checkout in closed batch Editors. Every run used an explicit `AEVARETH_TEST_SESSION`; production saves and preference keys were not used.

## Results matrix

| Check | Result | Evidence |
| --- | --- | --- |
| Corrected seeded balance audit | 13,200 battles; 0 stalls; 0 illegal actions; final catch-up path within five levels after Verdant | `C:\Users\studi\aevareth-sigil-validation\Logs\P1-all-balance\realm-balance-audit.json` |
| Allocation bound contract | 300/300 pass | `RoleBounds` in seeded receipt |
| Authored tactical policy matrix | 360 rows; 0 stalls; 0 illegal actions | `RealmExpansion/realm-loadout-policy-audit.json` |
| Ten-world exploration audit | 10/10; 0 reported findings | `WorldAudit-20261116-r2`, `open-beta-world-audit-r2.log` |
| Focused P1 contracts (`RealmBalanceSimulationTests`, `ExplorationCourseContentTests`) | 28/28 pass | `Logs/p1-contracts-editmode.xml` |
| Saved-course audit set | 45/45 pass across world/state/parallax/presentation/content checks | `Logs/p1-exploration-audit.xml` |
| Core non-rendering EditMode selection | 338 pass, 0 fail, 1 skipped of 339 | `Logs/p1-core-editmode.xml` |
| All-world exploration authoring idempotence | Pass; second fresh-token run preserved all authored assets | `Logs/p1-wild-density-idempotence.log` |
| Existing advertising regression receipt | 278 pass, 7 fail; all 29 ad cases pass | `docs/ADS_TEST_REPORT.md`, `Logs/Ads/finish-editmode.xml` |
| Full EditMode suite | Incomplete; no XML result | `open-beta-editmode-full.log` |
| Android playtest build | Incomplete; no APK or receipt emitted | `open-beta-android-playtest.log` |
| Physical Android/device validation | Not run | No device evidence |

## P1 verification note

The campaign policy is intentionally not “story-only reaches every Guardian.” The shipped route uses optional/replayable encounters and the existing camp catch-up authority; the new regression asserts that later-world parties enter each Guardian within five levels. The first-world opening gap and a human/device progression session remain unverified.

## Full-suite limitation

The all-EditMode batch was launched cleanly in Unity batch mode without `-quit`, as required for the TestRunner to write its result. It spent several minutes opening authored scenes and produced repeated headless RenderTexture/log-capture failures (including camera/render tests and `ExplorationRoadPresentationTests`) but never emitted a result XML. The known Unity and validation processes were then stopped explicitly. This run is recorded as incomplete, not as a failure count or pass.

## Android and ads

The Android module is installed in Unity. A playtest APK build was attempted in the disposable project using the existing explicit `Aevareth.Editor.AndroidPlaytestBuild.Build` entry point. The run reached Android shader/player compilation and then stalled in the IL2CPP/Burst Bee stage without producing an APK or receipt; the known disposable process tree was stopped after the bounded wait. No signed release APK/AAB, device install, physical performance profile, clean-install test, or upgrade-install test is claimed here.

The advertising implementation remains test-only. Existing receipts cover offline mock outcomes, callback idempotency, persistence, disabled production calls, and build safety. No real network advertisement was requested.

