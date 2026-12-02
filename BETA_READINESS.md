# GodMon — Beta readiness, backlog and verification log

**Current verdict: NOT READY / UNVERIFIED.** Evidence reviewed 2026-12-02 against main `c548831848930ed06bf153b95213e60dceb859c4`. This checkpoint records repository evidence, not a newly executed native test or device session.

## Persistent operating loop

Read AGENTS.md and docs/DEVELOPMENT_STANDARDS.md before work; read docs/strict.md before skill changes. Audit → Analyze → Test → Identify → Fix → Optimize → Update Tests & Documentation → Retest → Validate → Repeat. Start each session by reconciling this register against the current commit, CI results and previous receipts. Prioritize P0 data-loss, crashes, progression blockers and missing release evidence, then P1 major gameplay and usability defects, then P2 polish. Inspect only changed systems and their dependencies between full regression milestones. Escalate difficult unresolved root causes for deeper reasoning. Use small coherent commits after relevant checks pass. Preserve IDs, saves, asset GUIDs and editor-first authoring. Do not weaken tests, suppress failures, or broaden scope simply to obtain a green result.

Record each issue's reproduction, expected behavior, owner/path, severity, dependency, fix commit, targeted test and receipt. Mark an issue verified only with applicable evidence. Keep execution scratch notes in ignored docs/gpt-plans/; keep durable findings here and in the existing subsystem documentation. Reconcile TEST_RESULTS.md at each new native run. Re-run full EditMode and PlayMode after major milestones and before release. A known-failure list is a diagnostic baseline, not an acceptance waiver. Separate source checks, native tests, visual inspection, packaged builds, and physical-device evidence.

## Acceptance checklist and prioritized backlog

| ID | Priority | Status | Gate / next action |
| --- | --- | --- | --- |
| BETA-01 | P0 | Open | Obtain clean Unity 6000.5.6f1 batch environment, LFS assets, Android build support and activation; protect saves with unique AEVARETH_TEST_SESSION. |
| BETA-02 | P0 | Open; depends on 01 | Execute PlatformerWayfarerGuideAuthoring.RestoreAllCourseGuidance for all 25 prefab/scene pairs; inspect saved references, objective arrow direction, marker, onward passage and hidden objective behavior. See docs/level-scaling-objective-guidance.md. Run targeted native guidance and route tests; capture visual proof. |
| BETA-03 | P0 | Open; depends on 01–02 | Fresh unfiltered native EditMode and PlayMode baselines; classify November 30 failures by name and current intended behavior; fix production bugs or legitimately stale assertions, rerun targeted tests and full regression. Graphics-dependent tests need graphics-enabled runs. |
| BETA-04 | P0 | Open; depends on 01–03 | Build current candidate isolated Android APK and release candidate with zero errors; retain revision, receipt, hashes and logs. Earlier APK predates production ad follow-up. |
| BETA-05 | P0 | Open; depends on 04 | Real Android clean/upgrade installs, touch, safe area, offline, save migration, backup/import, restart/recovery, SDK test ads and callback safety; do not request live ads in testing. Verify no critical regressions. |
| BETA-06 | P0 | Open; depends on 04 | Paired low/mid-range Android profiling under docs/adventure-android-performance.md, representative heavy routes and 10 battle returns; document p95/p99 frame times, CPU/GPU, memory, GC, loading, thermal state and supported counters. |
| BETA-07 | P1 | Open; depends on 02–04 | Human novice Verdant route for each starter; check probabilistic capture, resupply, sleep/skill recovery, prepared Guardian fairness, objective clarity and first passage. Simulations do not establish fun or pacing. |
| BETA-08 | P1 | Open; depends on 03–04 | Audit 24-world progression and Origin/endless coverage, objectives, enemy scaling, evolution, battle/retreat, skills, reward economy, save/load, UI and accessibility. Fix remaining reproducible beta blockers; preserve current gameplay authority. |
| BETA-09 | P1 | Open; depends on 03–08 | Final independent regression and visual review, reconcile current rules, README if applicable, technical docs, changelog and test records; explicitly retain residual limitations. All applicable tests and builds must pass. |
| BETA-10 | P2 | Open | Evidence-led polish: minimal text, consistent authored UI, familiar controls, feedback, animation and SFX. No speculative refactor or additional mechanics. |

## Verification log — 2026-12-02

| Evidence | Result | Scope |
| --- | --- | --- |
| [Gameplay regression CI](https://github.com/curib123/godmon/actions/runs/46777466183) | All nine validation steps successful | Baseline revision; source-level checks, not native Unity |
| [Monster atlas](https://github.com/curib123/godmon/actions/runs/46777466348), [small UI icons](https://github.com/curib123/godmon/actions/runs/46777466270), [cinematic assets](https://github.com/curib123/godmon/actions/runs/46777466370) | Successful | Baseline revision; asset preflights |
| [November 30 native baseline](docs/known-failing-editmode-20261130.txt) | 3,819 passed, 407 failed, 8 inconclusive of 4,234 | Historical revision 872ecf030; 5 failures noted as graphics-dependent. Current results unknown. |
| [Ads production follow-up](docs/ADS_TEST_REPORT.md) | Reported 91/91 EditMode, 9/9 PlayMode; release/development script compilation succeeded | Focused historical local receipts, not independently rerun; release configuration now enables live delivery, development uses test ads or off. No current packaged APK or physical SDK verification. |
| [Level scaling and guidance](docs/level-scaling-objective-guidance.md) | Source checks and prepared Guardian simulations reported green | Saved guidance authoring command, native tests and visual inspection explicitly pending. |
| Current full Unity suite, APK, physical performance and human playtest | Not performed in this review | No connected Unity Editor/device or fresh native receipts. |

No gameplay or production code was changed by this evidence reconciliation. No fresh Unity tests, APK builds or physical profiling were executed. Do not declare beta-ready based on this checkpoint. At handoff, complete BETA-01 first, then BETA-02 and BETA-03; update this log with commit-scoped receipts and remaining blockers.

---

## Historical record — November 16 audit (superseded as current status)

The original record below is retained for historical traceability. Its ten-world counts, ad mode and older tests are not current release claims.


## Verdict: NOT READY / UNVERIFIED

The project has authored ten-world content and reproducible deterministic evidence, but the strict open-beta gate is not satisfied. A passing subset or a simulation cannot substitute for the missing full-suite, Android, device, performance, and human-playtest evidence.

## Completed evidence

- Ten canonical worlds and ten platformer course scenes were inspected through the read-only world audit; all ten completed with zero reported findings.
- 80 monster definitions and their retained artwork families were preserved. The balance audit now measures the intended 50 Common species without deleting or excluding production assets.
- 13,200 seeded battles, 2,400 capture observations, 300/300 allocation checks, and 360 authored tactical cases were executed in a disposable validation project.
- The campaign policy is now explicit and tested: earned camp catch-up uses the supported five-level offset, bringing later-world parties within five levels of each Guardian before the fight.
- Saved exploration density now scales from 13 total wild nodes in the first two worlds to 17 in the final two, using additive authored bindings and existing native Common families; the focused course/content and audit receipts are green.
- The five level-80 Zephmoth defence/native-mirror stress cases now finish within the 120-round cap after a localized Momentum passive adjustment.
- The selected core EditMode suite passes 338 tests with one intentional skip and no failures; the focused P1 contract receipt passes 28/28 and the saved-course audit set passes 45/45.
- Daily/weekly reward and advertising systems have existing native coverage. Ads remain optional and disabled outside explicit development test mode.
- The three audit-tool defects found in this pass were fixed and committed separately.
- Production `git status` is clean after the code commits; the ignored execution plan remains under `docs/gpt-plans/` as required.

## Release blockers

| Priority | Blocker | Required evidence/action |
| --- | --- | --- |
| P0 | Full native EditMode suite did not produce a result; the selected core slice is green but is not a full-suite substitute | Establish a graphics-enabled/native-safe full-suite run and classify any remaining failures without weakening tests |
| P0 | The isolated Android playtest build stalled in IL2CPP/Burst and emitted no APK/receipt; no real Android install/device run exists | Resolve the build-stage stall, produce an isolated APK/AAB, install on supported portrait Android devices, and verify clean install, upgrade install, save migration, touch, safe area, offline play, and restart recovery |
| P0 | No Android performance evidence | Profile representative low/medium/high devices for CPU, GPU, memory, allocations, loading, audio, particles, and scene transitions |

## Conditions that remain true

- No new Ultimate or Passive skills, monsters, evolutions, currencies, or unrelated mechanics were introduced by this audit pass.
- Existing identifiers, GUIDs, serialized references, and save formats were preserved.
- Platformer courses remain the only adventure travel presentation.
- Live advertisements are not enabled. The open-beta decision must continue to require test mode until remote ad-dashboard and device evidence exists.
- The deterministic campaign policy is not a substitute for human progression evidence; a short human/device route remains unverified and is required before a beta decision.

## Recommendation

Do not declare open beta yet. Use the reports and external validation receipts as the handoff checklist, resolve the P0 gates, make the progression decision with a short human playthrough, and repeat the deterministic audits before preparing a release build.


