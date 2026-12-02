using System;
using UnityEngine;

namespace Aevareth.Core.Advertising
{
    public enum AdFormat { Rewarded, Interstitial, Banner }
    public enum AdSignal { Initialized, InitFailed, Loaded, LoadFailed, Displayed, Rewarded, Closed, DisplayFailed }
    public enum AdOpportunity { BattleVictory, ExplorationChest, Recovery, DrawTicket, DailyReward, WeeklyReward,
        ShopBonus, CaptureBonus, WorldCompletion, QuestCompletion, EndlessReward, OriginReward }
    public enum MockAdOutcome { Completed, Skipped, Failed, Unavailable }

    [CreateAssetMenu(menuName = "Aevareth/Ads Configuration")]
    public sealed class AdsConfiguration : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/DevelopmentAds";
        [Tooltip("Enable ads in development/test mode. Editor previews use the mock provider; Android uses Unity test ads.")]
        public bool EnableNetworkTests;
        public string AndroidGameId = "";
        public string OrganizationCoreId = "";
        public string BannerAdUnit = "";
        [Tooltip("Use test ads in release builds too. Editor, Development Builds and isolated test applications always force test ads.")]
        public bool TestMode = true;
        [Tooltip("Enable live ads in release builds when TestMode is off. Isolated test applications still force test ads.")]
        public bool LiveAdsEnabled;
        [Header("Adaptive frequency (active gameplay, seconds)")]
        [Min(600)] public float NewPlayerGraceSeconds = 600;
        [Min(120)] public float MinimumSessionSeconds = 180;
        [Min(240)] public float MinimumInterstitialSeconds = 240;
        [Min(5)] public int MinimumBattlesBetweenInterstitials = 5;
        [Range(0, 6)] public int MaximumInterstitialsPerHour = 6;
        [Min(300)] public float RewardedInterstitialSuppressionSeconds = 300;
        [Min(30)] public float MinimumAdGapSeconds = 60;
        [Min(30)] public float FailureCooldownSeconds = 60;
        [Min(300)] public float DeclinedOfferSuppressionSeconds = 600;
        [Min(60)] public float RewardOfferCooldownSeconds = 120;
        [Range(1, 12)] public int RewardedDailyLimit = 8;
        public bool AutomaticInterstitials = true;
        public bool BannersEnabled = true;
        public bool LocalAnalytics = true;
        public string ExperimentVariant = "control";
        public AdPlacementRule[] Placements = AdPlacementRegistry.Defaults();
        // Retained for the isolated LevelPlay compatibility fixture, never used by the active provider.
        public string AndroidAppKey = "";
        public string RewardedAdUnit = "";
        public string InterstitialAdUnit = "";
        [Tooltip("Confirm the dedicated Unity Ads project's dashboard forces test mode ON for ALL devices and has ONLY Unity Ads bidding enabled.")]
        public bool DashboardForcesUnityTestAds;
        public bool DiagnosticLogging;
        [Min(1)] public int BattleBonusCoins = 15;
        [Min(1)] public int ChestBonusCoins = 5;
        [Range(1, 10)] public int RecoveryPercent = 5;
        [Min(30)] public float InterstitialCooldownSeconds = 180;
        [Range(1, 5)] public int InterstitialSessionLimit = 2;
        [Range(0, 4)] public int MaximumRetries = 3;
        [Min(1)] public float RetryBaseSeconds = 2;
        [Min(5)] public float RequestTimeoutSeconds = 30;
        public bool HasCredentials => !string.IsNullOrWhiteSpace(AndroidAppKey) &&
            !string.IsNullOrWhiteSpace(RewardedAdUnit) && !string.IsNullOrWhiteSpace(InterstitialAdUnit);
        public bool HasUnityCredentials => !string.IsNullOrWhiteSpace(AndroidGameId) &&
            !string.IsNullOrWhiteSpace(RewardedAdUnit) && !string.IsNullOrWhiteSpace(InterstitialAdUnit) &&
            !string.IsNullOrWhiteSpace(BannerAdUnit) && RewardedAdUnit != InterstitialAdUnit &&
            RewardedAdUnit != BannerAdUnit && InterstitialAdUnit != BannerAdUnit;
    }

    /// <summary>Explicit privacy choices when supplied. Unresolved choices use Unity's consent mechanism, never invented consent.</summary>
    public readonly struct AdsPrivacy
    {
        public readonly bool Resolved, DeviceAccessAllowed, Personalized, DoNotSell, ChildDirected;
        public AdsPrivacy(bool resolved, bool deviceAccessAllowed, bool personalized, bool doNotSell, bool childDirected)
        { Resolved = resolved; DeviceAccessAllowed = deviceAccessAllowed; Personalized = personalized; DoNotSell = doNotSell; ChildDirected = childDirected; }
        public bool AllowsInitialization => Resolved && DeviceAccessAllowed && !ChildDirected;
    }

    public static class AdsSafety
    {
        public static bool SupportedEnvironment
        {
            get
            {
#if UNITY_EDITOR
                return Application.isPlaying || JourneySavePaths.IsTestSession;
#elif UNITY_ANDROID
                return true;
#else
                return false;
#endif
            }
        }
        public static bool DevelopmentEnvironment
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || AEVARETH_ADS_NETWORK_TESTS
                return true;
#else
                return IsTestApplicationId(Application.identifier);
#endif
            }
        }
        public static bool IsTestApplicationId(string applicationId) => applicationId != null &&
            (applicationId.EndsWith(".adstest", StringComparison.Ordinal) ||
             applicationId.EndsWith(".test", StringComparison.Ordinal) ||
             applicationId.EndsWith(".skilltest", StringComparison.Ordinal));

        public static bool NetworkAllowed(AdsConfiguration config, AdsPrivacy privacy, bool online)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return NetworkAllowed(config, privacy, online, DevelopmentEnvironment);
#else
            return false;
#endif
        }
        public static bool UseTestAds(AdsConfiguration config) => UseTestAds(config, DevelopmentEnvironment);
        public static bool UseTestAds(AdsConfiguration config, bool development) => development || config == null || config.TestMode;
        public static bool Enabled(AdsConfiguration config) => SupportedEnvironment && Enabled(config, DevelopmentEnvironment);
        public static bool Enabled(AdsConfiguration config, bool development) => config != null &&
            (UseTestAds(config, development) ? config.EnableNetworkTests : config.LiveAdsEnabled);
        public static bool NetworkAllowed(AdsConfiguration config, AdsPrivacy privacy, bool online, bool development) =>
            online && ValidateNetworkConfiguration(config, development) && !privacy.ChildDirected &&
            (!privacy.Resolved || privacy.AllowsInitialization);
        public static bool ValidateNetworkConfiguration(AdsConfiguration config) => ValidateNetworkConfiguration(config, DevelopmentEnvironment);
        public static bool ValidateNetworkConfiguration(AdsConfiguration config, bool development) => config != null &&
            (UseTestAds(config, development)
                ? config.EnableNetworkTests && (config.HasUnityCredentials || config.HasCredentials && config.DashboardForcesUnityTestAds)
                : config.LiveAdsEnabled && config.HasUnityCredentials);
    }
}
