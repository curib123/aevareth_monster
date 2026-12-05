# GodMon gameplay quality and verification

## Evidence and outstanding coverage

The current verified source revision is `2cbfa423a`. Historical rows retain their original revisions. The available historical audits describe the measured methods and results. The original independent 20-category ratings and scoring rubric are unavailable in the checkout, so comparable numeric ratings are unverified. “Partial” means that a specific automated or authored-content result exists and that wider claims remain open.

| Category | Evidence and outstanding coverage |
| --- | --- |
| World Exploration | Partial. The verified PlayMode visited all 25 courses through the Atlas, landed and returned, restored independent checkpoints and chest claims in ten worlds, and exercised native mouse and touch passage input. Direct interaction with every distinct world objective remains open. |
| Campaign Progression | Verified across the measured routes. All 12 saved-campaign cases passed. All three starters cleared 24 chapters and reopened through three Origin gates, and their three independent seed-7 cache runs each collected 19 main caches. Broader cache-first seeds and play pacing remain open. |
| Monster Collection and Evolution | Partial. Save/reload tests cover evolved captures and the Divine guarantee. Three families gain distinct HP, defence, or critical chance bonuses per form, with old accepted battle stats preserved. The Prism drawer displays the preparation needed for its guarantee. Broader family and collection coverage remains open. |
| Combat and Skills | Partial. The published roster audit covers 174 active families, 522 gameplay forms, 125 published skills, and 818 cue bindings. A native study compares eight allocations with matched skills in 1,056 battles. Bounded training bonuses raised Defence from 47 to 56 wins and Critical from 45 to 54 at 75% readiness. Offence remained the fastest and won most often. |
| UI/UX | Partial. All 25 courses have stronger objective typography. Shared Growth previews specialized Defence and Critical gains before spending. Focused Home, Battle, Codex, and Shop checks cover save-safe navigation and canonical artwork. A complete accessibility and presentation pass remains open. |
| Save Integrity | Verified through 23 source storage cases and the full native suite. The compact atomic save staging resolved long-path migration, interrupted transactions preserve progress, and repeat claims pay once in the tested flows. Real mobile upgrades and storage picker behavior remain open. |
| Economy and Rewards | Partial. Three seed-7 full cache routes each consumed 13 healing items, spent 8,550–11,520 coins in shops and ended with 6,323–9,157 coins. Prepared five-gate Origin parties earned 625–715 coins and spent 360 on medicine. Broader long-run income and spending remain open. |
| Endless Progression | Verified for the measured paths. Aquafin seed 109 cleared and reopened at all 53 Origin gates, earning 6,265 coins with 3,861 simulated recovery seconds and zero healing items. All three starter parties opened the first three gates. Further long routes with other parties and seeds remain open. |
| Performance and Optimization | Partial. The latest PlayMode logged 1,420 scene loads. Battle was 0.39 s at median and 2.86 s at p95. The verified package weighs 683.45 MiB, 11.0% below the earlier comparable 32-scene package. Physical frame pacing, memory and startup remain open. |
| Regression Testing | Passed. Both unfiltered native suites recorded zero failures and zero inconclusive results. EditMode passed 4,735 and skipped three optional captures. PlayMode passed 1,072 and skipped 418 optional captures. All ten source and five hosted checks passed, and the matching APK passed offline verification. |
| Fun and Enjoyment | Unverified. Requires human playtesting. |
| Player Engagement and Retention | Unverified. Requires observed player behavior over time. |
| Compelling Gameplay Loops | Partial. Automated sessions exercise battles, capture, growth, recruitment, and progression transactions. The shipped ad configuration lets gameplay transitions proceed without automatic interstitials. Observe whether players understand the choices and willingly repeat the loop. |
| Game Theory and Strategic Decision-Making | Partial. The matched campaign sample favoured Offence overall. With half health and charges, Defence, Balanced and Hybrid each won the same Eclipse Guardian trial where Offence lost. Prepared supports gave the same four-element Origin party five consecutive wins in each of three starts where its default equipment lost immediately. |
| Risk and Reward | Partial. The tested Origin switch policy lost earlier after spending turns on switches. In a matched five-gate chain, spending 150 earned coins on a Skill Memory Tome saved one draught and three turns at the next gate. Capture protection carries accepted failed Prism attempts until success. |
| Difficulty and Gameplay Balance | Partial. Seed-7 defeats changed from 10, 4 and 6 to 7, 5 and 0 for Leafkit, Aquafin and Flampio. A native Twinfold party went from zero wins to three in three trials. The matched Clearpane retune produced zero defeats on both full additional journeys. |
| Replayability and Content Variety | Partial. There are 19 alternate routes, six Origin challenges, and regional objectives. Five late-world optional formation trials quantified the effects of reserve elements without replacing current authored rosters. Repeated human play remains unverified. |
| Player Motivation and Satisfaction | Unverified. Requires human playtesting. |
| Progression and Achievement Systems | Partial. Clearpane rewards a Glissel capture and sparring win in either order. Origin Champion Mastery records wins under all six conditions and pays two kits on the sixth distinct win. Both rewards have native persistence and Journal checks. |
| Long-Term Gameplay Sustainability | Partial. Multiple prepared Origin parties funded their medicine through consecutive Champion payouts. Longer chains, the long-run economy, and sustained player interest require evidence. |

## Open issues and beta gates

| Priority | Evidence needed |
| --- | --- |
| Public beta gate | Qualify the isolated APK on physical Android for install, update, migration, touch, safe areas, save picker, ads, offline play, audio, frame pacing and memory. |
| Public beta gate | Observe players through onboarding, campaign difficulty, a range of team strategies and Origin pacing. |
| P1 | Extend matched cache-first and hunt-first routes beyond seed 7 and use more party and training allocations. |
| P1 | Extend the player-observable Origin policy through more complete campaign and endurance runs. The matched 72-probe repeat preserved or improved wins at every sampled depth using displayed damage and shield absorption. |
| P1 | Exercise each distinct course objective directly, especially the late trainers, wild encounters and repeat-claim paths. The Atlas arrival, landing and return route passed across all 25 courses. |
| P1 | Measure the longer economy with more seeds and rotating Origin regional activities between Champion fights. |
| P2 | Revisit outcome-based collection, exploration, and combat mastery rewards through the existing progression and reward owners after stabilization. |

The [readiness report](../BETA_READINESS.md#december-6-verified-candidate) records the passing Android and automation gates.

## Verification log

| Receipt | Revision | Result |
| --- | --- | --- |
| `GodMonBetaStabilization/full-2cbfa423a-edit/results.xml` | `2cbfa423a` | Unfiltered Direct3D 11 EditMode. 4,735 passed, 0 failed, 3 optional portal skips. Also verified published fixtures, saved bindings and injected Android build rollback. |
| `GodMonBetaStabilization/full-2cbfa423a-play/results.xml` | `2cbfa423a` | Unfiltered Direct3D 11 PlayMode. 1,072 passed, 0 failed, 418 optional capture skips. All 21 previously failing PlayMode cases passed. |
| `GodMonBetaStabilization/full-2cbfa423a-android-clean/verification/` | `2cbfa423a` | Same-revision ARM64 package passed archive, signing, SDK, manifest, packed scene, native library and test-ad verification. |
| `Logs/BetaReadiness-20261202/improvement-baseline-source.log` | `9b1d2093a` | 4/10 source checks passed. The Java picker, skill catalog, campaign assets and asset preflights passed. Windows Application Control blocked execution of six .NET assemblies. The asset check covered 24 chapter curves, 1,037 battles, 754 ordinary Wilds and 754 trainer members. |
| `Logs/BetaReadiness-20261202/improvement-trail-source.log` | `74778412e` | Both selected source checks passed, including 13 preflight regressions and an authored hunt-or-cache check across 19 worlds. |
| `Logs/BetaReadiness-20261202/improvement-baseline-all-edit.xml` | `9b1d2093a` | Full Direct3D 11 EditMode. 4,550 passed, 19 failed, three optional portal captures skipped. All three seed-7 campaigns cleared. |
| `Logs/BetaReadiness-20261202/improvement-focused-edit.xml` | Hunt-first candidate | 97/99 passed. All three campaign reruns cleared, recording 17 defeats against the baseline's 20. The remaining focused failures exposed a synthetic Divine fixture and weak native-party trainer results at Twinfold. |
| `Logs/BetaReadiness-20261202/improvement-followup-edit.xml` | Revisions through `75f6153d7` with the Recovery Kit artwork staged | 213/213 passed, including coverage of the 19 baseline failures, 33 portal frames, the prepared Divine capture transaction, and all three seed-7 campaign clears. The four trainer adjustments brought the three journeys' defeat total to 12. |
| `Logs/BetaReadiness-20261202/improvement-mastery-all-edit.xml` | `429187b15` | Unfiltered Direct3D 11 EditMode. 4,608 passed, one stale growth-food expectation failed, and three optional portal captures skipped. Both injected Android build failure rollback cases passed. |
| `Logs/BetaReadiness-20261202/improvement-growth-food-form-check.xml` | Equivalent to `88fc122d1` | 14/14 passed. The corrected case checks exact family HP gains, saved growth results, consumption and duplicate protection at the level cap. |
| `Logs/BetaReadiness-20261202/improvement-defence-specialization-edit.xml` | Equivalent to the defence change in `51abee9dc` | 24/24 passed. The batch includes 1,056 native training simulations, legacy battle stat preservation, three five-win Origin chains and two loss-free 24-chapter campaign journeys. |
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

## Follow-up on the exact package results

- The authored arrival repair in `bd8143577` passed all six focused native PlayMode cases. Tideglass resumed at its saved
  checkpoint. The earlier run landed 246.73 course units away. The same run covered ten independently loaded courses, real
  mouse and touch passages, interruption, Home continuation, and unsupported checkpoints.
- The unfiltered Android rollback assertion recorded one IOException. The full Android build-test class passed all 16
  focused cases on `e63a07088` and repeated the pass in the 31-case Clearpane validation. The full run still has an open
  intermittent result. The rollback assertion now includes the underlying exception and stack trace if it recurs.
- The Clearpane change in `f120d13b8` passed all 31 focused native cases and the 1,037-battle asset preflight. Leafkit seed 43
  went from five defeats to zero. Aquafin seed 109 stayed at zero. Both cleared all 24 campaign chapters. [Measured journeys](gameplay-balance.md#native-clearpane-follow-up)
- The Clearpane Journal displays the optional Glissel-and-sparring goal and its Field Recovery Kit. Both completion
  orders earned the kit and achievement once without completing the chapter. Live Journal navigation preserved both save files.
- All 107 saved skill casts reused the sampled buffers and stayed within the 192 CPU-particle limit, reaching a maximum of
  41 in the measured PlayMode samples. The host's managed allocation counter failed its positive control. The run
  verifies buffer identity and particle cleanup. Trainer preview and all three combat tutorial checks also passed in
  focused PlayMode.
- At revision `891cc8f3f`, all ten source checks passed across Windows and Ubuntu. The focused Origin mastery test and
  its ten matched party trials passed. The saved Journal and accepted shield checks passed in PlayMode.
- The current Home fixture verifies that a blocked recovery save leaves the injury visible and can be retried successfully.
  The same group restores selection and the sleeping companion's injury on reload. All six focused PlayMode tests passed.

Targeted changes postdate the 738,159,974-byte provisional package. Its unfiltered results remain tied to `d1e74676f`.
