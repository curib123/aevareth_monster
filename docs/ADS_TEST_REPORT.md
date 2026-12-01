# Adaptive advertising implementation report

## Production integration follow-up, 2026-12-02

Work started on main `64a0b92ba`. The user confirmed the existing Android Game ID `800460123` and `BP_Rewarded_Android`, `BP_Interstitial_Android`, `BP_Banner_Android` units for production. The saved asset now selects live release delivery. Editor mocks and Android Development Builds always use test ads, regardless of that release selection. Disabling test delivery leaves development ads off; it never falls back to live delivery. Existing Inspector flags switch modes without source edits.

The persistent service prepares ads automatically at the first safe point after onboarding/tutorials. Release builds now include the official provider, supplemental reward transactions and durable receipt recovery, which were previously gated to development. Explicit privacy choices remain respected; unresolved choices leave Unity's consent mechanism in control. The adapter snapshots its initialized Game ID, effective test mode and distinct units, rejects mutated configuration, and retains original callback/request correlation. No live ad request was made during this work.

The explicit Editor authoring command removed Home's player-facing diagnostic hierarchy and no longer recreates it. Build processing strips diagnostic roots from all builds; the retained marker disables old diagnostic roots at runtime. The compatibility script keeps its GUID and has an obsolete label and documented retention condition. The structural comparison removed exactly 279 diagnostic objects, retained 18,353 original objects, and found only the two expected retained-record changes: the removed root's parent binding and Home's old diagnostic reference. All other retained serialized values/references and all existing configuration IDs, placement rewards and frequency tuning are preserved.

Final focused native tests passed **91/91 EditMode** and **9/9 PlayMode** checks. Coverage includes the development/release mode matrix and disabled-test case, SDK identity and callback matching, duplicate/skipped/failed rewards, durable recovery, limits/cooldowns, banner safety, authored bindings, automatic Home preparation without diagnostic controls, optional Shop rewards and the shared weekly Draw Ticket. PlayMode uses pointer input and produced a runtime Home camera capture. Both test logs contain zero compile errors and zero unexpected exceptions; the recorded batch licensing and Windows Application Control/Burst messages remain environmental.

Native camera fixtures generated 21 images of Home, Shop, Inventory, Draw, periodic Rewards, Victory and the reserved banner footer at 540x960, 540x1200 and 660x880. Representative images across all three shapes and the runtime Home capture were visually inspected: optional actions fit beside regular controls and the mock banner keeps navigation clear. These are Editor presentation fixtures, not SDK impressions or device evidence.

Android release and development player script compilations succeeded with 30 assemblies each. The production changes do not change packages, native dependencies, Gradle configuration, game save formats or regular economy. The earlier APK documented below predates this follow-up. No new APK packaging result, full-repository suite result or physical-device result is claimed for this follow-up. No Android device is attached: dashboard overrides, real SDK test/live fill and physical banner placement remain unverified.

Local follow-up evidence is under `Logs/AdsProduction-20261202/`, with compiled assemblies and saved-screen fixtures under `Logs/AdsValidation/`. Each native run uses a fresh explicit `AEVARETH_TEST_SESSION`, preserving production save locations and preference keys.

## Earlier adaptive implementation, 2026-12-01

Date: 2026-12-01, Asia/Manila. Unity 6000.5.6f1, current checkout. Work began from main `b78c27037`; SDK/configuration commit `e744f4119`. No live advertisement was requested.

## Audit and preserved authority

Reviewed the prior LevelPlay development harness, package/native dependencies, AppRoot lifecycle, receipt journal, WorldSession saves and commerce claims, combat payout/party EXP, protected periodic clock, chest rewards, shop/catalog prices, draw pools, recovery, story/quest/world completion, and Endless/Origin slot rewards. Inspected connected presenters and saved composition before adding UI. Existing save versions, asset GUIDs, normal payouts, item/monster/world IDs, capture odds, evolution and difficulty rules remain in use.

Economy anchors: opening wild win 12 coins; basic Prism 30; Vital Draught 20; Growth Berry 60 for 25% of a level span; Draw Ticket 180. These are bounded starting ad rewards, not a measured revenue or retention optimum. Ordinary gameplay and all regular rewards remain available offline.

## Rewarded placements

All offers are optional. Each successful view consumes one of eight protected-day rewards globally. Default offer cooldown is 120 seconds. The table gives additional per-placement limits. A quoted earned offer is saved with the normal gameplay transaction before the player can watch. There is one pending offer per placement/day.

| Placement | Additional reward | Limit | Presentation / eligibility |
| --- | --- | --- | --- |
| Normal battle victory | Up to 100 bonus coins matching the earned coin payout; 25% of each contributor's earned EXP, capped at 25% of that companion's current level span | 3/day | Existing Victory card after its progression queue; excludes captures, bosses and Divine encounters |
| Exploration chest | 5 coins | 2/day | Home's quiet optional reward action after the ordinary chest grant |
| Monster recovery | 5% maximum HP; respects normal sleeping/recovery rules | 1/day | Home action for the owned sleeping injured companion |
| Item / Monster / Mixed Draw | One shared Draw Ticket; normal draw payment and pool rules still apply | 1/week, shared across modes | Existing Draw Hub beside the normal Draw action |
| Daily reward | 5 coins | 1/day | Existing Rewards card, after normal daily claim |
| Weekly chest | 15 coins | 1/week | Same card, after normal weekly claim |
| Shop bonus | 10 coins | 1/day | Shop heading action; hidden in purchase details |
| Capture bonus | One basic Prism matching the active companion's element | 1/day | Inventory heading action; no Guardian Prism or capture guarantee |
| World completion | 25 coins | 1/day | Home after the original completion transaction |
| Eligible quest completion | 5 coins | 2/day | Home after gameplay objectives, scenario quest completion or a final local-job activity |
| Endless Adventure | 10 coins | 2/day | Home after a resolved regional postgame slot |
| Origin Realm | 15 coins | 2/day | Home after an authored Origin/Endless slot reward |

Home prioritizes world, Origin, Endless, quest and chest offers before recovery. No additional reward popup is introduced. Ads never grant a companion directly. Tickets use the existing draw pools, which exclude Divine, Guardian and secret families and respect unlocked worlds/capacity. Existing inventory overflow conversion remains authoritative. Older verified development offers retain their original small coin/food/ticket protocol for save compatibility.

Cached recovery quotes require their quoted companion to remain owned, injured and sleeping. Eligibility is checked again when the action is tapped; waking or completing recovery hides the offer without consuming it.

## Forced-ad policy

Every applicable condition must pass: complete onboarding and no tutorial/dialogue/progression animation, no active travel/encounter/battle/save recovery, cached ad availability, connectivity (or explicit Editor mock), no other ad or pending reward, healthy persisted frequency state and a natural transition.

Critical presentation guards include every loaded scene, preserving parent-screen dialogue and tutorial protection when a course loads additively.

* First 600 active seconds of a new journey: no forced ad. Each process session also has a 180-second warm-up.
* At least 240 seconds between interstitials and five completed ordinary victories since the previous one.
* At most six impressions in any rolling hour; this history survives scene changes and restarts.
* Rewarded completion suppresses interstitials for at least 300 seconds.
* At least 60 seconds after a fullscreen ad closes before another ad opportunity/banner.
* Two declined offers or skipped rewarded views suppress prompts for 600 seconds and double the interstitial interval. Completion restores the normal interval.
* Failed requests apply a 60-second presentation cooldown, with separately bounded SDK load/init retries and timeouts.

Interstitials are considered only when returning Home, closing an eligible Home commerce menu, or explicitly exiting a completed normal Victory card. They never fire from a timer during movement or combat. No cached ad means immediate continuation. SDK failure/close/timeout releases a pending transition. Manual development diagnostics are separate from automatic scheduling.

## Banners, safety and analytics

Banners are limited to Shop and Inventory, outside detail/purchase dialogs. Authored footers reserve space and move the existing commerce frame above it. Unsafe bottom insets, insufficient width/height, critical presentation, loss of connectivity or a fullscreen ad hide the banner. A cached banner reopens only after a layout frame; there is no aggressive manual refresh loop. The direct SDK cannot position inside an arbitrary safe-area rectangle, so devices whose native bottom anchor cannot fit safely receive no banner.

Only a matched original SDK request with a confirmed COMPLETED callback can record a reward. The journal is flushed before the atomic world grant. Offer/proof claims make replay idempotent; failed saves remain recoverable. Unknown, stale, duplicated, skipped and failed callbacks cannot grant another offer. A malformed null receipt queue now fails closed rather than being treated as empty. Request callbacks, retries, pending receipts and diagnostics are bounded and disposed with their owners.

Local analytics distinguish MOCK from SDK events. They count offers, opt-ins, confirmed impressions/completions, skips/declines, failures/error codes, grant quantities, sessions and active duration. Recent logs hold 32 events; aggregates hold 256 keys; active-day proxies hold 14 days. A short exit-after-ad indicator is correlation only. No advertising/device/user ID, network ad payload, secret, revenue estimate or claimed retention result is collected by this local layer. No remote analytics/Stats API is configured. The Inspector variant label separates future experiment aggregates; no A/B outcome or automatic optimization is claimed.

## Validation status

The final focused PlayMode selection passed all 10 checks: service lifetime/cleanup, pause/resume, four mock outcomes, the old debug-panel reward flow, optional Shop rewards and shared Draw Ticket flow, diagnostic attribution, and the existing draw journey. Real pointer input and native runtime camera captures were used for the new menu flows.

The final advertising-only EditMode run passed **83/83** cases, including all twelve placements, SDK request/unit correlation, skipped/duplicate callbacks, restart/save recovery, capped bonus EXP, frequency simulations, test/live rejection, authored bindings, additive-scene guards and cached recovery eligibility. Across the broader 289 distinct EditMode checks, the latest results are **287 passed, two failed**. One failure is the recorded periodic-table assertion: it expects 180 to 420 coins of weekly value while the unchanged table is worth 580. The other is the global serialized-reference audit, which identifies missing local references in the untouched Astral Reverie and Dawnspire Sanctuary scenes and their existing course prefab; those inputs are byte-unchanged from the starting commit. The global no-missing-scripts check passed. The existing null-receipt baseline failure was corrected. A separate control execution of the untouched reference failure was not run.

Native saved-screen camera fixtures cover Home, Shop, Inventory, Draw, daily/weekly Rewards, Victory and reserved banner space at 540x960, 540x1200 and 660x880. They are presentation evidence; they do not represent SDK/device impressions. Runtime Shop/Draw captures are Editor PlayMode evidence.

The final Android development build **succeeded** from runtime source commit `5bc975b61`, using all enabled build scenes. Artifact: `build/AdsAdaptive-20261201/GodMonAdsTestFinal.apk` (862,381,682 bytes). APK inspection confirms the isolated `com.DefaultCompany.aevareth_monster.adstest` application ID, the development/debuggable flag, ARM64, minimum API 26 and target API 36. APK Signature Scheme v2 verification passed. The original application ID and development setting were restored after building; the incidental renderer-settings normalization was reverted.

Artifact SHA-256: `62c2c24f88bddda5d3475ef258b0cb39ac622592b530288053b7c4ae7d1aefae`.

Final EditMode, PlayMode and Android log checks found zero compile errors and zero unexpected exceptions. The workstation still reports the recorded batch-licensing 404 and Windows Application Control/Burst JIT 4551 messages. Android packaging also reported legacy-icon/manifest warnings. No physical Android device was attached. Real network test fill, dashboard override, on-device density/banner placement, device frame time, memory and retention/revenue outcomes remain unverified. Full-repository suites retain a substantial recorded baseline and have not been rerun wholesale for this change.

Local evidence is under `Logs/AdsAdaptive-20261130/`. Every native invocation uses a fresh explicit `AEVARETH_TEST_SESSION`; short tokens avoid Windows migration-backup path limits; real player documents and preferences are preserved. The two new flow tests initially exposed a deliberately inconsistent clock fixture and cross-test persisted cooldowns; the fixtures now use the original monotonic clock and isolate ad sidecars, and all ten current flow checks pass. A dependency-free compatibility run passed 472 assertions at SDK/configuration integration; a later rerun was blocked by Windows Application Control for the generated .NET executable/assembly. Native Unity checks provide the current controller evidence.

## Modified owners and files

SDK/configuration: `Packages/manifest.json`, `Packages/packages-lock.json`, `Assets/Plugins/Android/AevarethAds.androidlib/build.gradle`, the Android main/settings/properties Gradle templates and settings-template metadata, `.gitignore` for the generated resolver cache, `Runtime/Aevareth.Runtime.asmdef`, `Resources/Aevareth/DevelopmentAds.asset`, `Editor/Advertising/AdsBuildSafety.cs`, `AdsDevelopmentAuthoring.cs`, retained `LevelPlayTestAdProvider.cs` and its metadata label, `Editor/Organization/folder-organization.json`, and the advertising-domain compatibility fixture. The official managed package is 4.22.0; its resolver declares the native Android dependency range `[4.19.0,4.20[`.

Engine: `Runtime/Core/Advertising/AdvertisingService.cs`, `AdsConfiguration.cs`, `AdController.cs`, `IAdProvider.cs`, `EditorMockAdProvider.cs`, `UnityAdsProvider.cs`, `AdPlacementRegistry.cs`, `AdFrequencyController.cs`, `AdaptiveAdScheduler.cs`, `AdRewardService.cs`, `AdRewardJournal.cs`, `AdAnalyticsService.cs`, `BannerController.cs`.

Gameplay integration: `WorldProgress.Commerce.cs`; `WorldSession.AdRewards.cs`, `.Advertising.cs`, `.Adventure.cs`, `.Endless.cs`, `.GameplayObjectives.cs`, `.PeriodicRewards.cs`, `.ScenarioRewards.cs` and `WorldSession.cs`. Only ad offers/verified supplemental grants use these additions; normal gameplay authority stays here.

Presentation: `AdRewardButton.cs`, `AdBannerSlot.cs`, `AdsTestPanel.cs`, `BattleScreen.cs`, `CommerceHost.cs`, `WayfarerDrawView.cs`, `HomeScreen.cs`, `PeriodicRewardsView.cs`, `WorldMapScreen.cs`; saved Home, World Map and Battle scenes; `AdaptiveAdsAuthoring.cs` and `.Capture.cs`. Inspector tuning owns optional layouts and saved action references.

Validation: `AdaptiveAdvertisingTests.cs`, `AdvertisingTests.cs`, `AdTestStorageScope.cs`, `AdvertisingPlayModeTests.cs`, `AdventureFlowTests.cs`, `AdventureFlowTests.AdaptiveAds.cs`. New Assets scripts include their `.meta` files. Setup, economy and this report document the final configuration; scratch plans/captures remain ignored.
