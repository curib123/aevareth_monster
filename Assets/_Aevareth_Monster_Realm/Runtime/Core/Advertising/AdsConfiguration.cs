using System;
using UnityEngine;

namespace Aevareth.Core.Advertising
{
    public enum AdFormat { Rewarded, Interstitial, Banner }
    public enum AdSignal { Initialized, InitFailed, Loaded, LoadFailed, Displayed, Rewarded, Closed, DisplayFailed }
    public enum AdOpportunity { BattleVictory, ExplorationChest, Recovery, DrawTicket, DailyReward, WeeklyReward,
        ShopBonus, CaptureBonus, WorldCompletion, QuestCompletion, EndlessReward, OriginReward }
    public enum MockAdOutcome { Completed, Skipped, Failed, Unavailable }

    [CreateAssetMenu(menuName = "Aevareth/Development Ads Configuration")]
    public sealed class AdsConfiguration : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/DevelopmentAds";
        [Tooltip("Never enables production ads. Device tests additionally require AEVARETH_ADS_NETWORK_TESTS and a Development Build.")]
        public bool EnableNetworkTests;
        public string AndroidGameId = "";
        public string OrganizationCoreId = "";
        public string BannerAdUnit = "";
        public bool TestMode = true;
        [Tooltip("Live ads are unsupported and rejected by both runtime and build validation.")]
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
        // There is deliberately no live-ad or automatic-interstitial setting.
        public bool HasCredentials => !string.IsNullOrWhiteSpace(AndroidAppKey) &&
            !string.IsNullOrWhiteSpace(RewardedAdUnit) && !string.IsNullOrWhiteSpace(InterstitialAdUnit);
        public bool HasUnityCredentials => !string.IsNullOrWhiteSpace(AndroidGameId) &&
            !string.IsNullOrWhiteSpace(RewardedAdUnit) && !string.IsNullOrWhiteSpace(InterstitialAdUnit) &&
            !string.IsNullOrWhiteSpace(BannerAdUnit);
    }

    /// <summary>Explicit tester choices, kept in memory; character age is fictional and is never used as consent.</summary>
    public readonly struct AdsPrivacy
    {
        public readonly bool Resolved, DeviceAccessAllowed, Personalized, DoNotSell, ChildDirected;
        public AdsPrivacy(bool resolved, bool deviceAccessAllowed, bool personalized, bool doNotSell, bool childDirected)
        { Resolved = resolved; DeviceAccessAllowed = deviceAccessAllowed; Personalized = personalized; DoNotSell = doNotSell; ChildDirected = childDirected; }
        public bool AllowsInitialization => Resolved && DeviceAccessAllowed && !ChildDirected;
    }

    public static class AdsSafety
    {
        public static bool DevelopmentEnvironment
        {
            get
            {
#if UNITY_EDITOR
                return JourneySavePaths.IsTestSession;
#elif UNITY_ANDROID && DEVELOPMENT_BUILD && AEVARETH_ADS_NETWORK_TESTS
                return Application.identifier.EndsWith(".adstest", StringComparison.Ordinal);
#else
                return false;
#endif
            }
        }
        public static bool NetworkAllowed(AdsConfiguration config, AdsPrivacy privacy, bool online)
        {
#if UNITY_ANDROID && DEVELOPMENT_BUILD && AEVARETH_ADS_NETWORK_TESTS && !UNITY_EDITOR
            return DevelopmentEnvironment && ValidateNetworkConfiguration(config) && privacy.AllowsInitialization && online;
#else
            return false;
#endif
        }
        public static bool ValidateNetworkConfiguration(AdsConfiguration config) => config != null &&
            config.EnableNetworkTests && config.TestMode && !config.LiveAdsEnabled &&
            (config.HasUnityCredentials || config.HasCredentials && config.DashboardForcesUnityTestAds);
    }
}
