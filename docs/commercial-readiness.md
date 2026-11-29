# GodMon commercial readiness

This is a release gate, not a release certification. The game remains fully playable offline. Do not publish or enable live ads/purchases until the respective tests and external approvals are complete.

## Applied in this branch

- The shared acquisition policy permits 1,000 unique families, including the starter, with no per-element limit. Keep the battle party at four and preserve duplicate, retired-family and save protections.
- AdController correlates presentation failure and timeout to the correct request and format, including a delayed failure after another ad starts. Existing test-only safety and reward journals remain in place.
- The signed Android release builder accepts a new `.apk` or `.aab` output and restores temporary build settings. The receipt now includes `artifact` and `appBundle` while retaining the APK field for APK output.
- The Unity validation workflow provides scoped EditMode checks on a pull request and a full EditMode/PlayMode manual run. The hosted runner supplies an explicit validated batch token; normal player paths are unchanged.

Native validation of these changes is pending.

## Monetization design and boundaries

| Placement | Initial proposal | Required behavior |
| --- | --- | --- |
| Battle victory | Optional rewarded bonus of coins and one growth item, daily item cap | Commit ordinary victory first; never double ordinary EXP or delay Continue |
| Exploration chest | Optional rewarded bonus coins, one draw ticket per protected week | Ordinary chest reward remains free and durable |
| Sleeping companion recovery | Optional rewarded +5% max HP, once per protected UTC day | Existing ownership, recovery and battle guards |
| Daily Spin | One additional opt-in spin per protected day | Requires a separate production offer and exactly-once receipt; no automatic ad |
| Interstitial | Off at launch | Consider only at natural breaks after retention evidence; never during battle or navigation |
| Crystal purchases | Not available at launch until real billing is verified | No local price guesses, no grant from a button tap, no paid randomized reward until odds and policy review |
| Cosmetics / starter bundle | Optional fixed-content products | Google Play product catalog and localized prices; receipt verification and restore |

Use the existing AppRoot/AdvertisingService, AdController, WorldSession and atomic reward authority. Do not remove AdsSafety development gates or ship the mock provider. Development configuration is intentionally blank. A separate production provider, authored opt-in controls, consent and privacy policy, dashboard app/ad-unit IDs, verified callbacks, availability handling, frequency limits and real-device tests are required. Keep paid currency unavailable until purchase verification, idempotent entitlement delivery, interrupted/pending purchase recovery and applicable refund handling are designed and exercised. Keep all core campaign progression and draws obtainable offline. No real-money purchase should be required to progress.

Planning example only: 100 daily players x 3 paid impressions/day x 30 days x PHP 75/1000 = PHP 675 gross/month. Current production revenue remains zero; actual impression fill, completed views, geography, engagement, fees and taxes are not known.

## Release and validation

1. Run the focused GitHub Unity validation check on the branch. For full regression evidence, run the workflow with suite `full` after it is available on the default branch. Configure existing Unity activation secrets; do not commit them. Compare failing test names against the previous baseline, correct genuine regressions, and update only assertions whose former contract was deliberately changed. No skipped or failed test is a pass.
2. Use the isolated Android playtest build and verify the APK receipt, clean installation, upgrade installation, onboarding, capture, battle, all world transitions, purchase-free progression, save interruption/reload, offline startup and recovery. Profile frame time, memory, scene transitions and overdraw on low- and mid-range physical phones. Use existing performance and atlas receipts rather than arbitrarily reducing art quality.
3. Obtain title/trademark clearance for the intended markets. Preserve original saved monster IDs, art and package identity unless a deliberate migration is approved. Confirm the Google Play package identity, version code and signing arrangement before commercial release; never place passwords or signing keys in Git.
4. Build a signed Android App Bundle by setting `AEVARETH_ANDROID_OUTPUT` to a new path ending in `.aab` and using the existing `Aevareth.Editor.AndroidReleaseBuild.Build` batch entry point. Supply a fresh `AEVARETH_TEST_SESSION`, output receipt, signing key path/alias/password and app version/version code through private build configuration. Verify the signed artifact with bundletool and Play Console's internal testing track before release. APK output remains supported for sideload testing.
5. Configure production ad and billing accounts separately from development accounts. Complete privacy/consent, target audience and store data disclosure, test ads and billing in isolated environments, then obtain approval before live activation. Test unavailable ads, interrupted playback, duplicate/late callbacks, crash/restart, offline/online transitions and no-repeat grants.
6. Add consent-aware analytics only after privacy review. Use session starts, first battle/capture completion, world progress, D1/D7/D30 retention, crashes/ANRs, ad availability and completed impressions, opt-in rate and verified purchases. No player identifiers or personal data are needed for the initial aggregate plan. Do not infer DAU from install counts.

## Open blockers

The last documented full suite before final Codex fixes reported 393 failing EditMode cases out of 4,128; full PlayMode was incomplete. These are not reclassified as resolved. No native Unity execution, device profile, signed bundle, network advertisement or verified purchase has been produced by this branch's static implementation. Brand clearance and commercial account configuration are still external dependencies. Do not merge or release solely on the basis of this checklist.
