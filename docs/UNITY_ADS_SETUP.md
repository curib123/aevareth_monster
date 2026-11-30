# Unity Ads test monetization

The active provider is official `com.unity.ads` 4.22.0, compatible with Unity 6000.0+. The game remains an offline RPG. Ads operate only in isolated development test environments; release requests remain disabled.

The package's Android resolver declares native `com.unity3d.ads:unity-ads:[4.19.0,4.20[`. The checked-in Gradle templates retain that official dependency, its repositories and AndroidX settings. The resolver's generated dependency cache is local build state and is not a game configuration asset.

## Saved configuration

`Resources/Aevareth/DevelopmentAds.asset` retains its original GUID. Android Game ID: `800460123`; organization core: `18968478028879`; rewarded: `BP_Rewarded_Android`; interstitial: `BP_Interstitial_Android`; banner: `BP_Banner_Android`. Stats API credentials are unset. No advertising ID or dashboard secret is stored. Register test devices in the dashboard only.

`UnityAdsProvider` initializes with literal `testMode: true`. Runtime and build guards reject non-test or live settings. Android requests additionally require a Development Build, application ID ending `.adstest`, `AEVARETH_ADS_NETWORK_TESTS`, configured test credentials, connectivity and explicit tester privacy choices. Do not set a dashboard override that forces live ads. The client cannot verify dashboard settings.

Unity's [registry metadata](https://packages.unity.com/com.unity.ads) supplies the package version. Its [migration guide](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/migrate-from-unity-ads-to-levelplay) recommends LevelPlay bidding for production performance and warns against installing both packages. The supplied direct Game ID is not a LevelPlay App Key. LevelPlay and its native mediation/adapter dependencies were removed from the active build. The retained, labeled old provider is used only by its fake-SDK compatibility harness. `IAdProvider` remains the future mediation boundary.

## Editor mock

Close the interactive Editor and launch the current checkout with a fresh `AEVARETH_TEST_SESSION` token. Scoped documents/preferences use `Temp/AevarethTests/<token>`. Home's **Ads Test** sheet supports initialization, load/show, four mock outcomes, banner testing in Shop, scheduler reasons and remaining protection/retry/prompt time, reward status, recent errors and local analytics. Editor mocks never call an ad network. An ordinary Editor session does not enable the integration.

Initialize the mock, then play normally or use the diagnostic controls. Diagnostic rewarded shows grant no currency. Earned offers require their original gameplay reward; recovery requires an injured, sleeping owned companion. Production consent is not inferred from a fictional character's age.

## Authored UI and tuning

Run `Aevareth.Editor.AdaptiveAdsAuthoring.Author` explicitly in a closed clean batch Editor with a scoped session. It adds/binds fixed optional actions and banner footers in the saved Home, World Map and Battle scenes. Runtime builds no fixed UI. Normal actions retain their full authored layout while ads are unavailable. The saved configuration exposes placement quantities, limits, cooldowns, scheduler thresholds, local analytics and an experiment-variant label.

Runtime owners: `AdvertisingService` is the existing AdsManager on AppRoot; `AdController` manages SDK callbacks/retries; `UnityAdsProvider` adapts the official SDK; `AdaptiveAdScheduler` and `AdFrequencyController` enforce eligibility; `AdPlacementRegistry` reads configured rewards; `AdRewardService` and `AdRewardJournal` orchestrate verified receipts; WorldSession alone grants/saves rewards; `BannerController` and `AdBannerSlot` reserve safe menu space; the existing `AdsTestPanel` is the development debug panel.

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

The helper temporarily appends `.adstest`, enables Development Build and adds the test symbol for that build, then restores the original application ID and development setting. Test-player saves use `AdsDevelopment` storage and scoped preferences. Choose a new output file. On the device, open Ads Test, explicitly confirm eligible-adult/device-access choices, then initialize test ads. No live-ad enable switch or automatic privacy acceptance is provided. Enabling production monetization requires a separately authorized change.

See [the implementation and validation report](ADS_TEST_REPORT.md) for every placement, economy bounds, tests and current Android build status. SDK integration references: [initialization](https://docs.unity.com/en-us/grow/ads/unity-sdk/initialize-sdk), [completion callbacks](https://docs.unity.com/en-us/grow/ads/unity-sdk/rewarded-ads), [banners](https://docs.unity.com/en-us/grow/ads/unity-sdk/banner-ads).
