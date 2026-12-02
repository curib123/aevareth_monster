# Unity Ads integration

The active provider is official `com.unity.ads` 4.22.0. `AdvertisingService` on AppRoot owns one persistent integration. Normal gameplay, rewards and navigation remain available without ads or connectivity. The service initializes automatically after onboarding and critical presentations finish; there is no player-facing testing sheet.

The package's Android resolver declares native `com.unity3d.ads:unity-ads:[4.19.0,4.20[`. The checked-in Gradle templates retain that official dependency, its repositories and AndroidX settings. The resolver's generated dependency cache is local build state and is not a game configuration asset.

## Saved configuration

`Resources/Aevareth/DevelopmentAds.asset` retains its original GUID. Android Game ID: `800460123`; organization core: `18968478028879`; rewarded: `BP_Rewarded_Android`; interstitial: `BP_Interstitial_Android`; banner: `BP_Banner_Android`. Stats API credentials are unset. No advertising ID or dashboard secret is stored. Register test devices in the dashboard only.

The user has selected these existing IDs for production too. Mode selection is centralized in `AdsSafety`:

| Build / configuration | Delivery |
| --- | --- |
| Editor Play Mode | Automatic mock test ads; no SDK network requests |
| Android Development Build, an isolated `.test`, `.skilltest` or `.adstest` application, or the explicit test-build symbol | SDK test ads when `EnableNetworkTests` is on |
| Android release, `TestMode` on | SDK test ads |
| Android release, `TestMode` off and `LiveAdsEnabled` on | Live ads using the configured Game ID and three distinct units |
| Unsupported platform or disabled applicable mode | No ads; normal gameplay continues |

`EnableNetworkTests` enables test delivery; `LiveAdsEnabled` enables release live delivery. Configure mode in the existing Inspector asset, or run `AdsDevelopmentAuthoring.ConfigureUnityTestAds` / `ConfigureProductionAds` in a closed batch Editor with `AEVARETH_TEST_SESSION`. These commands retain IDs, placement tuning and asset GUIDs. Restart after changing IDs or mode: the SDK owner freezes its initialized identity and rejects further requests if configuration changes underneath it.

Register development devices in the dashboard and keep their delivery forced to tests. Production must permit live delivery rather than a global forced-test override. The client cannot verify dashboard state or ad fill; see Unity's [testing instructions](https://docs.unity.com/en-us/ads-unity/4.21.0/sdk-integration/test-integration).

Unresolved privacy choices use [Unity's consent mechanism](https://docs.unity.com/en-us/grow/ads/privacy). The adapter does not invent consent metadata. Explicit supplied choices are respected; denied device access or child-directed requests remain blocked. Fictional character age is never used as privacy consent.

Unity's [registry metadata](https://packages.unity.com/com.unity.ads) supplies the package version. Its [migration guide](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/migrate-from-unity-ads-to-levelplay) recommends LevelPlay bidding for production performance and warns against installing both packages. The supplied direct Game ID is not a LevelPlay App Key. LevelPlay and its native mediation/adapter dependencies were removed from the active build. The retained, labeled old provider is used only by its fake-SDK compatibility harness. `IAdProvider` remains the future mediation boundary.

## Editor mock

Play normally in the Editor to exercise mock test ads without diagnostic buttons. Automated fixtures supply completed, skipped, failed and unavailable outcomes through the existing provider. Editor mocks never call an ad network. Native validation uses a closed Editor and a fresh `AEVARETH_TEST_SESSION`; its documents/preferences stay under `Temp/AevarethTests/<token>`.

Earned offers require the original gameplay reward to be committed first; recovery requires an owned, injured, sleeping companion. Only a correlated COMPLETED SDK callback can grant a reward. Receipts precede the atomic WorldSession grant and replay exactly once. Existing receipt filenames, claims and save formats are retained for compatibility.

## Authored UI and tuning

Run `Aevareth.Editor.AdaptiveAdsAuthoring.Author` explicitly in a closed clean batch Editor with a scoped session. It adds/binds fixed optional actions and banner footers in the saved Home, World Map and Battle scenes. Runtime builds no fixed UI. Normal actions retain their full authored layout while ads are unavailable. The saved configuration exposes placement quantities, limits, cooldowns, scheduler thresholds, local analytics and an experiment-variant label.

`AdsDevelopmentAuthoring.Author` binds the existing service and removes the saved Home diagnostic hierarchy. It never recreates a test sheet. Build processing strips diagnostic markers from every build; the retained compatibility marker also disables old diagnostic roots at runtime. `AdsTestPanel` is labeled obsolete and retained for old authored-scene compatibility, with its GUID and retention condition in the organization register.

Runtime owners remain `AdvertisingService`, `AdController`, `UnityAdsProvider`, `AdaptiveAdScheduler`, `AdFrequencyController`, `AdPlacementRegistry`, `AdRewardService`, `AdRewardJournal`, `BannerController` and `AdBannerSlot`. WorldSession retains all economy and persistence authority.

Rewarded actions are optional and appear only when ready on eligible Home, Victory, Shop, Inventory, Draw and periodic reward surfaces. Interstitials occur only at eligible natural transitions, never during movement or battle. Defaults retain ten minutes of new-player grace, three minutes of session warm-up, four minutes and five completed battles between interstitials, six per rolling hour, five minutes of suppression after rewarded completion, a post-close gap and bounded failure retries. Banners are limited to Shop/Inventory with reserved safe-area space and hide during details, critical presentations, fullscreen ads or loss of connectivity. No measured revenue optimum is claimed.

## Isolated Android build

Close the interactive Editor, then use the installed Unity 6000.5.6f1 Editor with Android SDK, NDK and JDK. Use a fresh short test token to avoid Windows path limits:

```powershell
$env:AEVARETH_TEST_SESSION = 'ab-' + [guid]::NewGuid().ToString('N').Substring(0,12)
$env:AEVARETH_ADS_APK = 'C:/absolute/new/output/GodMonAdsTest.apk'
& 'C:/Program Files/Unity/Hub/Editor/6000.5.6f1/Editor/Unity.exe' `
  -batchmode -quit -projectPath 'C:/Users/studi/aevareth_monster' `
  -buildTarget Android -executeMethod Aevareth.Editor.AdsAndroidDevelopmentBuild.Build `
  -logFile 'Logs/Ads/android-development.log'
```

The helper temporarily appends `.adstest`, enables Development Build and adds the test symbol, then restores the original application ID and development setting. Test-player saves use `AdsDevelopment` storage and scoped preferences. Choose a new output file. Ads prepare automatically at the first eligible safe point; test controls are absent. For production, use the ordinary non-development Android build with the saved release configuration. No source-code changes are needed to switch modes.

`AdsBuildSafety.CompileAndroidAdPlayers` compiles both development and release Android player scripts without requesting advertisements. Outputs go to `Logs/AdsValidation/PlayerAssemblies`. Run the advertising EditMode suite, normal optional-reward PlayMode flows and saved-screen previews before publishing. Actual device delivery, dashboard overrides and fill require device verification.

See [the implementation and validation report](ADS_TEST_REPORT.md) for every placement, economy bounds, tests and current Android build status. SDK integration references: [initialization](https://docs.unity.com/en-us/grow/ads/unity-sdk/initialize-sdk), [completion callbacks](https://docs.unity.com/en-us/grow/ads/unity-sdk/rewarded-ads), [banners](https://docs.unity.com/en-us/grow/ads/unity-sdk/banner-ads).
