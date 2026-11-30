# Unity Ads test monetization

The current integration uses official `com.unity.ads` **4.22.0** (Unity 6000.0+), with Android Game ID `800460123`, organization `18968478028879`, and `BP_Rewarded_Android`, `BP_Interstitial_Android`, `BP_Banner_Android`. The Stats API key is unset. No device advertising ID or dashboard secret is stored.

`UnityAdsProvider` always initializes with literal `testMode: true`. Network requests require an isolated `.adstest` Android Development Build, `AEVARETH_ADS_NETWORK_TESTS`, the saved test configuration, connectivity and explicit tester privacy choices. Release builds use the disabled provider. Build validation rejects live settings; production monetization requires a separately authorized change. A dashboard override must never force live ads.

Unity's [migration guidance](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/migrate-from-unity-ads-to-levelplay) recommends LevelPlay bidding for revenue performance and warns against installing both packages. The supplied direct Game ID is not a LevelPlay App Key. LevelPlay and its native mediation/adapter dependencies have been removed from the active build; the previous provider remains only for the dependency-free compatibility fixture, explicitly labeled obsolete. The existing `IAdProvider` boundary remains the mediation extension point.

This SDK/configuration change compiled in the closed batch Editor. The existing native advertising suite passed 39 of 40 cases; its one malformed-null receipt failure matches the recorded baseline and is addressed with the reward integration. The LevelPlay compatibility harness passed 472 assertions using the installed .NET 10 SDK override. No network ad request or device impression was made.

The following prior setup is retained as historical documentation until the adaptive integration report replaces it; its blank credentials, manual-only policy and LevelPlay dependency instructions no longer describe the current configuration.

---

# Unity Ads development setup

This integration is for isolated development tests only. The saved configuration
has blank credentials and network requests disabled. Normal and release players
use a disabled provider; nothing initializes the advertising SDK during startup.
There are no banners or automatic interstitials.

## Dependencies and ownership

`Packages/manifest.json` pins Ads Mediation (`com.unity.services.levelplay`) 9.6.0.
Its C# APIs were checked against the installed package. Android dependencies are
declared once in `Assets/Plugins/Android/AevarethAds.androidlib/build.gradle`:

| Dependency | Version |
| --- | --- |
| LevelPlay Android mediation SDK | 9.7.0 |
| Unity Ads bidding adapter | 5.15.0 |
| Google advertising ID library | 18.1.0 |

These native versions match the Network Manager dependency records retrieved
during integration. Gradle resolves the Unity Ads SDK transitively through its
adapter. Do not add Advertisement Legacy, another mediation SDK, another network
adapter or a second dependency resolver. When updating, verify the official
Network Manager dependency records together and rebuild the APK.

`AdvertisingService` is serialized on the existing persistent AppRoot prefab.
`AdController` owns availability, bounded retries, callbacks, presentation timeout,
interstitial cooldown and session cap. Providers implement `IAdProvider`: Editor
mock, gated Android LevelPlay test provider, or disabled provider. The Home scene
owns the saved Ads Test Panel and optional reward controls. The explicit command
`Tools > Aevareth > Ads > Author Development Integration` adds missing bindings;
it refuses dirty scenes. It does not run at import or startup.

## Offline Editor mock

Close the interactive Editor, set a fresh `AEVARETH_TEST_SESSION` token containing
only letters, digits, hyphens or underscores, then launch the project. Scoped
Editor journeys live under `Temp/AevarethTests/<token>` and use scoped preference
keys. An ordinary Editor session does not enable the testing panel or rewards.

In Home, wait for loading/tutorials to finish, select **Ads Test**, then initialize
the mock. Load a rewarded or interstitial ad before showing it. The four mock
outcomes are completed, skipped, failed and unavailable; changing the outcome
clears cached availability. Diagnostic rewarded ads grant no economy rewards.
The network integration suite is unavailable in the mock.

Earn an ordinary victory or chest reward first to enable its optional bonus.
Recovery help requires the active owned companion to be sleeping and injured.
Defaults are 15 victory coins, 5 chest coins and 5% maximum HP recovery, once per
UTC recovery day. Inspector values are capped at 100 coins, 25 coins and 10% HP.
Rewards use WorldSession's existing atomic save and commerce receipts/claims;
the save schema stays at version 15. Only a matched provider completion callback
records a durable reward receipt. Repeated callbacks and receipt replay cannot
grant twice. Interrupted saves retry from the receipt journal; a replacement
journey cannot redeem the previous journey's offer.

## Dashboard setup before any device ad request

1. Create dedicated, unpublished Android test apps in LevelPlay and Unity Ads,
   using an application ID ending in `.adstest`. Keep production apps separate.
2. Follow the official [Unity Ads bidding integration guide](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/networks/guides/unity-ads).
   Enable **only Unity Ads bidding** for rewarded and interstitial ad units.
   Do not enable ironSource Ads or other mediated networks.
3. In the Unity Ads test project's Android test settings, enable **Override client
   test mode** and **Force test mode ON for all devices**, then save. Follow
   [Unity's test-mode instructions](https://docs.unity.com/grow/ads/optimization/test-ads-integration).
   Register testing devices as required by the dashboard. Keep forced test mode
   enabled for the lifetime of this integration.
4. Enter the real development LevelPlay App Key and its rewarded/interstitial
   **LevelPlay ad unit IDs** into the existing `DevelopmentAds` asset under
   `Resources/Aevareth`. Unity Ads Game IDs and placement IDs belong in the
   dashboard; they are not substitutes for these LevelPlay values. Never put
   dashboard API secrets in this asset.
5. After verifying those external settings, enable `DashboardForcesUnityTestAds`
   and `EnableNetworkTests` in the Inspector. The acknowledgement is a local
   guard, not remote verification: this client cannot audit the dashboard or
   prove that somebody has not changed its settings. Leave requests disabled
   whenever the external test configuration is uncertain.

No credentials are supplied or invented in this repository. Missing credentials,
unconfirmed dashboard test mode, unresolved privacy choices and offline devices
all prevent SDK initialization. Do not disable these guards to get an ad to load.

## Isolated Android development APK

Use a closed batch Unity 6000.5.6f1 Editor with Android support, SDK, NDK and JDK:

```powershell
$env:AEVARETH_TEST_SESSION = 'ads-apk-your-unique-token'
$env:AEVARETH_ADS_APK = 'C:/absolute/new/output/AevarethAdsDevelopment.apk'
& 'C:/Program Files/Unity/Hub/Editor/6000.5.6f1-x86_64/Editor/Unity.exe' `
  -batchmode -quit -projectPath 'C:/Users/PK/Desktop/Curib App/aevareth_monster' `
  -buildTarget Android -executeMethod Aevareth.Editor.AdsAndroidDevelopmentBuild.Build `
  -logFile 'Logs/Ads/android-development.log'
```

The build helper temporarily appends `.adstest` to the Android application ID,
enables Development Build and adds `AEVARETH_ADS_NETWORK_TESTS` for that build.
It restores the application ID and development setting afterward. The output
must be a new absolute path. Test-player documents use `AdsDevelopment` storage
and scoped preference keys. These players cannot read the normal app's saves.
The helper does not enable network requests in the configuration.

On the test device, open Home's Ads Test Panel. Explicitly confirm eligibility as
an adult tester and permission for SDK device access. Initialization passes
non-personalized consent and do-not-sell preferences before calling LevelPlay.
Fictional character age is never used as a privacy decision. Children and
unresolved tester choices are blocked; this is not a production consent system.

For normal ad lifecycle testing, select **Initialize test ads**, then load/show.
For the [official integration suite](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/integration-test-suite),
restart the test app, select **Initialize suite only**, wait for initialization,
then **Launch integration suite**. Suite-only initialization sets
`is_test_suite=enable` before initialization and never creates or loads ordinary
ad units. Restart the app to change between suite and normal testing sessions.

Interstitials are manual Home-only actions: never during navigation, loading,
tutorials, travel, pending battles or encounters. Defaults are a 180-second
cooldown and two displayed interstitials per process session. Failed shows do
not consume the displayed-ad cap. Skipped/failed/unavailable rewarded views do
not grant rewards. Ads never gate story travel, essential items or monsters.

## Production remains disabled

Release behavior uses the disabled provider, compiles out the Editor mock and
Android test provider, and strips marked testing UI from built scenes. Build
validation rejects a network-test define without a Development Build and
`.adstest` identity. An explicit tester initialization is still required in
eligible test builds; app startup and returning Home never initialize or show ads.

Future live monetization requires a separate authorized implementation and
release review. Before that work, inspect the merged Android manifest and actual
SDK behavior, complete the Google Play Data Safety and advertising-ID declarations,
publish the app's privacy policy, disclose SDK data collection/sharing, resolve
regional consent and target-audience requirements, and assess Google Play Families
rules where applicable. The native plugin currently declares Internet, network
state and `AD_ID` permissions; disabled ad presentation alone is not an assessment
of the SDK's data behavior. Consult [Google Play app-content declarations](https://support.google.com/googleplay/android-developer/answer/9859455),
[advertising ID policy](https://support.google.com/googleplay/android-developer/answer/6048248),
[User Data policy](https://support.google.com/googleplay/android-developer/answer/10144311)
and [Unity privacy APIs](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/regulation-advanced-settings).
No production consent management, live-ad delivery or compliance certification is
claimed by this development integration.
