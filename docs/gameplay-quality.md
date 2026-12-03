# GodMon gameplay quality and verification

## December 3 evidence and outstanding coverage

The starting source revision is `9b1d2093a`. Evidence below names older receipts where applicable. The available historical audits describe the measured methods and results. The original independent 20-category ratings and scoring rubric are unavailable in the checkout, so comparable numeric ratings are unverified. “Partial” means that a specific automated or authored-content result exists and that wider claims remain open.

| Category | Evidence and outstanding coverage |
| --- | --- |
| World Exploration | Partial. All 25 authored courses have a published inventory. Native tests check the approach and continuation for all 19 alternate caches and complete the Stormforge cache branch. Distinct new objectives across every world remain open. |
| Campaign Progression | Partial. Each starter cleared all 24 chapters on both seed-7 routes. The hunt guidance and four trainer adjustments reduced defeats from 20 to 12. Leafkit seed 43 and Aquafin seed 109 also cleared on the hunt-first route. More cache-first seeds remain open. |
| Monster Collection and Evolution | Partial. Native tests verify evolved capture stats, growth from saved forms and the Divine capture guarantee across save/reload. The Prism drawer now shows the live preparation needed for that guarantee. Family-specific growth benefits and capture costs across a full journey remain open. |
| Combat and Skills | Partial. The earlier 107-skill audit covers saved references and phase audio. Compare distinct player builds with legal equipment against the current encounter rules. |
| UI/UX | Partial. Saved course bindings and focused Home, Battle, and Shop flows have native receipts. Objective labels in all 25 courses are larger, bolder and darker. A live Victory test verifies that stats follow the form displayed during evolution. A complete current accessibility and presentation pass is open. |
| Save Integrity | Partial. The source suite passed all 22 save-storage cases. Native EditMode and focused PlayMode cover recovery, checkpoint restoration and duplicate reward prevention. The full PlayMode result includes outstanding course and UI cases. |
| Economy and Rewards | Partial. Campaign and Origin receipts track actual coins, medicine, and recovery. Measure affordability and spending at additional seeds and deeper Origin tiers. |
| Endless Progression | Partial. An earlier campaign save reached depth seven through seven consecutive gates. Current probes reached depth 52 in separate fights. The prepared depth-21 chain lost at depth 22 with and without medicine. |
| Performance and Optimization | Partial. The provisional APK is 763,317,211 bytes and includes 50 ASTC 6×6 monster atlas pages. Across 1,202 host Editor scene loads, World Map had the highest median at 2.22 seconds and Battle peaked at 12.11 seconds. Android runtime performance remains open. |
| Regression Testing | Partial. The final unfiltered EditMode run passed all 4,580 cases. Unfiltered PlayMode had 705 passes, 194 failures and 363 documented skips. The source suite passed five of ten checks. Windows Application Control blocked the other five from running. |
| Fun and Enjoyment | Unverified. Requires human playtesting. |
| Player Engagement and Retention | Unverified. Requires observed player behavior over time. |
| Compelling Gameplay Loops | Partial. Automated sessions exercise battles, capture, growth, recruitment, and progression transactions. Observe whether players understand the choices and willingly repeat the loop. |
| Game Theory and Strategic Decision-Making | Partial. Earlier native and mixed parties both cleared the sampled Venomfen fight, with substantial differences in turn count. Dominant strategies and counterplay across the current campaign and Origin remain open. |
| Risk and Reward | Partial. Published capture and medicine systems consume finite items and turns. Measure their actual costs and benefits alongside walking, switching, and resting. |
| Difficulty and Gameplay Balance | Partial. Seed-7 defeat counts improved from 10, 4 and 6 to 7, 5 and 0 for Leafkit, Aquafin and Flampio. A native Twinfold party went from zero wins to three in three trials. More seeds and alternative parties remain open. |
| Replayability and Content Variety | Partial. Campaign route alternatives, six Origin challenges, and regional objectives exist. Their effect on repeated play remains unverified. |
| Player Motivation and Satisfaction | Unverified. Requires human playtesting. |
| Progression and Achievement Systems | Partial. Authored objectives, Codex milestones, and Origin milestone payouts have existing coverage. Wider strategic and exploration mastery goals are open. |
| Long-Term Gameplay Sustainability | Unverified. Consecutive advanced Origin progression, long-run economy, and sustained player interest require evidence. |

## Open issues and beta gates

| Priority | Evidence needed |
| --- | --- |
| P0 | Resolve the 96 open PlayMode failures in the latest unfiltered run. The saved Tideglass arrival resumes 246.73 course units from its checkpoint. The remaining cases include course geometry, save and navigation flows, and fixtures targeting retired content. |
| P0 | Produce the final APK after all mandatory native gates pass. The provisional package passed the offline checks at the revision whose full PlayMode suite reported failures. |
| P1 | Extend the matched cache-first and hunt-first measurement beyond seed 7. Inspect party preparation in Clearpane, where four of Leafkit's five seed-43 defeats occurred. |
| P1 | Extend the player-observable Origin policy to complete campaign journeys and more role builds. The original bot used concealed intent in its defensive estimate. The matched 72-probe Origin repeat used displayed damage and shield absorption and preserved or improved wins at each sampled depth. |
| P1 | Verify consecutive Origin gates into middle and advanced depths with earned resources. Sample multiple viable parties and compare positive and negative coin flow. |
| P1 | Inspect all authored courses and critical screen flows for objective readability, navigation, recovery and save continuity. Capture representative portrait views. |
| P2 | Expand outcome-based collection, exploration, and combat mastery rewards through the existing progression and reward owners. |

## Verification log

| Receipt | Revision | Result |
| --- | --- | --- |
| `Logs/BetaReadiness-20261202/improvement-baseline-source.log` | `9b1d2093a` | 4/10 source checks passed. The Java picker, skill catalog, campaign assets and asset preflights passed. Windows Application Control blocked execution of six .NET assemblies. The asset check covered 24 chapter curves, 1,037 battles, 754 ordinary Wilds and 754 trainer members. |
| `Logs/BetaReadiness-20261202/improvement-trail-source.log` | `74778412e` | Both selected source checks passed, including 13 preflight regressions and an authored hunt-or-cache check across 19 worlds. |
| `Logs/BetaReadiness-20261202/improvement-baseline-all-edit.xml` | `9b1d2093a` | Full Direct3D 11 EditMode. 4,550 passed, 19 failed, three optional portal captures skipped. All three seed-7 campaigns cleared. |
| `Logs/BetaReadiness-20261202/improvement-focused-edit.xml` | Hunt-first candidate | 97/99 passed. All three campaign reruns cleared, recording 17 defeats against the baseline's 20. The remaining focused failures exposed a synthetic Divine fixture and weak native-party trainer results at Twinfold. |
| `Logs/BetaReadiness-20261202/improvement-followup-edit.xml` | Revisions through `75f6153d7` with the Recovery Kit artwork staged | 213/213 passed, including coverage of the 19 baseline failures, 33 portal frames, the prepared Divine capture transaction, and all three seed-7 campaign clears. The four trainer adjustments brought the three journeys' defeat total to 12. |
| `Logs/BetaReadiness-20261202/improvement-focused-play.xml` | Revisions through `75f6153d7` with the Recovery Kit artwork and final-course fixture staged | 5/5 passed. The native pointer created a character, Verdant opened the next chapter, the final courses opened and resumed Origin, HP recovery preserved finite skill uses, and the Field Recovery Kit targeted and restored the selected companion. The portrait kit capture is in `Logs/GodMonQuality/RecoveryKit/`. |
| `Logs/BetaReadiness-20261202/improvement-origin-observable-edit.xml` | `04aeb9bdf` plus Origin preview and simulation changes | 14/14 passed. The new policy repeated 72 Origin battles without reading concealed intent. The tests also compared the challenge preview with the challenge the battle accepted. |
| `Logs/BetaReadiness-20261202/improvement-final-source.log` | `f02c7f1e0` | 5/10 passed. This includes 22 save-storage scenarios and the four Python/JVM checks. Windows Application Control blocked five .NET test assemblies with `0x800711C7`. |
| `Logs/BetaReadiness-20261202/improvement-final-all-edit.xml` | `f02c7f1e0` | 4,580/4,580 passed, including all three opt-in portal captures. All 19 failures from the starting baseline have passing checks. The old equal-form-stats case was replaced by a form-specific comparison with the same checkpoint, skill and deterministic replay checks. All three committed balance figures reproduced byte for byte. |
| `Logs/BetaReadiness-20261202/improvement-final-all-play.xml` | `f02c7f1e0` | 705 passed, 194 failed, 363 camera or graphical-fixture skips. The guarded Editor closed with exit code 2 and no logged device-tool activity. |
| `Logs/BetaReadiness-20261202/apk-improvement-verification/verified-apk.json` | `f02c7f1e0` | Provisional ARM64 APK with all 32 scenes. Offline archive, signing, manifest, authored campaign payload and alignment checks passed. 763,317,211 bytes. |
| `Logs/BetaReadiness-20261202/improvement-play-fixture-repair-retry.xml` | Includes the changes in `d834cafe5` and `7e4bcfdcd` | The live Victory evolution and current 107-rune tests passed. Eleven other selected fixture cases failed in this run and were investigated separately. |
| `Logs/BetaReadiness-20261202/improvement-live-abyssal-orb.xml` | Equivalent change committed in `68bf62842` | Both live Abyssal Orb checks passed with an active caster and the published 12-use limit. |
| `Logs/BetaReadiness-20261202/improvement-current-battle-camera.xml` | Equivalent changes committed in `7ad1dd932` and `8b21de7f9` | 12/12 passed. Ten exercise saved arena grounding. Two exercise visible contact particles for all 107 skills, from both battle sides. |
| `Logs/BetaReadiness-20261202/improvement-current-support-indicators.xml` | Equivalent change committed in `8312fe05d` | 16/16 passed. Tests check the resolved battle for live effects and require expired, resisted or spent effects to clear their indicators. |
| `Logs/BetaReadiness-20261202/improvement-authored-direct-contact.xml` | Equivalent change committed in `e26b14598` | All 13 cases from the baseline travel group passed when measured at impact against the saved curve and body clearance. Four separately named cases stopped before casting because their fixture could no longer equip the skill. |
| `Logs/BetaReadiness-20261202/improvement-named-skill-contact.xml` | Equivalent change committed in `1ef65dd8f` | 9/9 passed with active casters, legal unlock levels, and exact published skill uses, including the four cases previously blocked at equipment setup. |
| `Logs/BetaReadiness-20261202/improvement-divine-prism-preview.xml` | Equivalent change committed in `6f8d3ce30` | 37/37 passed. The saved Battle item drawer displays exact odds, matching element, remaining misses or the HP threshold as applicable. Tests check text fit, existing odds, legacy saves and single-Prism transactions. |
| `Logs/BetaReadiness-20261202/improvement-course-objective-edit.xml` and `improvement-course-objective-play.xml` | Equivalent change committed in `5aae19f3d` | 10/10 EditMode and 1/1 PlayMode passed. Verified the bindings in saved course prefabs and scenes and measured every required objective title at the new minimum font size. Captured the live Verdant HUD and Pause at three portrait sizes in `Logs/WayfarerPreview/`. |
| `Logs/BetaReadiness-20261202/improvement-additional-campaign-seeds.xml` | Test cases committed in `f2f08e5a2` | 2/2 passed. Leafkit seed 43 and Aquafin seed 109 both cleared all 24 chapters. They recorded five and zero defeats, respectively. |
| `Logs/BetaReadiness-20261202/edit-retreat-full.xml` | `1bbcfa47b` | Historical full Direct3D 11 EditMode run. 4,483 passed and 78 failed. |
| `Logs/BetaReadiness-20261202/apk-retreat-verification/verified-apk.json` | `d264847ae` | Historical isolated ARM64 APK, 805,224,235 bytes. Archive integrity, signing, and 16 KiB alignment passed. |

See [beta readiness](../BETA_READINESS.md), [gameplay measurements](gameplay-balance.md), [exploration pacing](exploration-pacing-audit.md), and [exploration inventory](exploration-inventory.md) for earlier methods and data. Human playtesting and physical-device testing are separate release gates.

## Unfiltered Verdant atlas verification

| Receipt in `Logs/BetaReadiness-20261202/` | Result on `d1e74676f` |
| --- | --- |
| `improvement-verdant-atlas-all-edit.xml` | Unfiltered Direct3D 11 EditMode. 4,583 passed, 1 failed, 0 skipped and 0 inconclusive. |
| `improvement-verdant-atlas-all-play.xml` and `improvement-verdant-atlas-play-comparison.json` | 794 passed, 96 failed and 363 opt-in cases skipped. 88 named former failures recovered, one broader two-sided camera case replaced ten older particle batches, all 705 earlier passing cases passed again. |
| `improvement-verdant-atlas-play-triage.tsv` | All 96 residual failures with their messages and first project frame. Confirmed saved Tideglass checkpoint defect, first-arrival camera reveal timing, shared Codex dismissal timing, and stale battle, exploration and UI fixtures are tracked separately. |
| `improvement-verdant-atlas-source-unity-sdk.log` and `improvement-verdant-atlas-source-linux-rerun.log` | All ten source checks passed across the four Windows Python/JVM and six Ubuntu .NET 8 runners. The guarded Linux container compiled production sources from the same read-only checkout. All 22 save-storage checks passed. |
| `apk-verdant-atlas-verification/` | Same-revision provisional APK, 738,159,974 bytes. Archive, signature, manifest, authored campaign payload and alignment checks passed. |

## Earlier full PlayMode triage

The failure message, source stack and current authoring data identify the following groups. Each case appears in only one row.

| Cases | Evidence |
| ---: | --- |
| 40 | A cinematic fixture requested a retired monster as the player, and the session selected the active starter. |
| 25 | Legacy prerequisite and checkpoint setup stopped before reaching the assertion the test was designed to exercise. |
| 11 | Ten particle visibility batches expected 120 skills. The rune fixture expected 82. The current library contains 107 published skills. |
| 13 | Direct-skill travel fell below the fixture's 150-unit threshold. Measure the authored contact point and scene scale before adjusting motion or acceptance criteria. |
| 10 | A support indicator was missing after the turn. Check status application, expiration and the visible recipient separately. |
| 95 | Other failures still need reproduction. They include saved course landings, companion detail and input, progression, and skill support and presentation. |

The 363 skips comprise 239 optional world skill captures, 119 optional live cast captures, and five optional preview or graphical-player cases.
The two unfiltered suites and the provisional package all used revision `f02c7f1e0` in isolated validation scopes. The targeted follow-up commits postdate that package. The newer unfiltered rerun above measures the result at the Verdant atlas revision.
