using System;
using UnityEngine;

namespace Aevareth.Core.Advertising
{
    public enum AdFormat { Rewarded, Interstitial }
    public enum AdSignal { Initialized, InitFailed, Loaded, LoadFailed, Displayed, Rewarded, Closed, DisplayFailed }
    public enum AdOpportunity { BattleVictory, ExplorationChest, Recovery }
    public enum MockAdOutcome { Completed, Skipped, Failed, Unavailable }

    [CreateAssetMenu(menuName = "Aevareth/Development Ads Configuration")]
    public sealed class AdsConfiguration : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/DevelopmentAds";
        [Tooltip("Never enables production ads. Device tests additionally require AEVARETH_ADS_NETWORK_TESTS and a Development Build.")]
        public bool EnableNetworkTests;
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
            config.EnableNetworkTests && config.HasCredentials && config.DashboardForcesUnityTestAds;
    }
}
