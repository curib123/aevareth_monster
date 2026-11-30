// Controlled SDK event source only. No network, Unity runtime, SDK implementation or credentials.
using System;

namespace UnityEngine
{
    public class ScriptableObject { }
    public static class Application { public static string identifier = "com.aevareth.fixture.adstest"; }
    public sealed class CreateAssetMenuAttribute : Attribute { public string menuName; }
    public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string value) { } }
    public sealed class MinAttribute : Attribute { public MinAttribute(float value) { } }
    public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string value) { } }
    public sealed class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }
}

namespace Unity.Services.LevelPlay
{
    public sealed class LevelPlayConfiguration { }
    public sealed class LevelPlayInitError { }
    public sealed class LevelPlayAdError { }
    public sealed class LevelPlayReward { }
    public sealed class LevelPlayAdInfo { public string AuctionId, AdNetwork = "UnityAds"; }
    public static class LevelPlayPrivacySettings
    {
        public static void SetGDPRConsent(bool value) { }
        public static void SetCCPA(bool value) { }
        public static void SetCOPPA(bool value) { }
    }
    public static class LevelPlay
    {
        public static event Action<LevelPlayConfiguration> OnInitSuccess;
        public static event Action<LevelPlayInitError> OnInitFailed;
        public static int InitCalls;
        public static void SetMetaData(string key, string value) { }
        public static void SetAdaptersDebug(bool value) { }
        public static void Init(string key) => InitCalls++;
        public static void LaunchTestSuite() { }
        public static void Complete() => OnInitSuccess?.Invoke(new LevelPlayConfiguration());
        public static void Fail() => OnInitFailed?.Invoke(new LevelPlayInitError());
        public static void Reset() { InitCalls = 0; OnInitSuccess = null; OnInitFailed = null; }
    }
    public sealed class LevelPlayRewardedAd
    {
        public static LevelPlayRewardedAd Latest;
        public bool Ready;
        public int LoadCalls, ShowCalls;
        public event Action<LevelPlayAdInfo> OnAdLoaded, OnAdDisplayed, OnAdClosed;
        public event Action<LevelPlayAdInfo, LevelPlayReward> OnAdRewarded;
        public event Action<LevelPlayAdError> OnAdLoadFailed;
        public event Action<LevelPlayAdInfo, LevelPlayAdError> OnAdDisplayFailed;
        public LevelPlayRewardedAd(string unit) => Latest = this;
        public void LoadAd() => LoadCalls++;
        public bool IsAdReady() => Ready;
        public void ShowAd() { Ready = false; ShowCalls++; }
        public void Dispose() { }
        private static LevelPlayAdInfo Info(string auction) => auction == null ? null : new LevelPlayAdInfo { AuctionId = auction };
        public void Loaded(string auction) { Ready = true; OnAdLoaded?.Invoke(Info(auction)); }
        public void Displayed(string auction, string network = "UnityAds") => OnAdDisplayed?.Invoke(auction == null ? null : new LevelPlayAdInfo { AuctionId = auction, AdNetwork = network });
        public void Closed(string auction) => OnAdClosed?.Invoke(Info(auction));
        public void Failed(string auction) => OnAdDisplayFailed?.Invoke(Info(auction), new LevelPlayAdError());
        public void Reward(string auction) => OnAdRewarded?.Invoke(Info(auction), new LevelPlayReward());
    }
    public sealed class LevelPlayInterstitialAd
    {
        public static LevelPlayInterstitialAd Latest;
        public bool Ready;
        public int LoadCalls, ShowCalls;
        public event Action<LevelPlayAdInfo> OnAdLoaded, OnAdDisplayed, OnAdClosed;
        public event Action<LevelPlayAdError> OnAdLoadFailed;
        public event Action<LevelPlayAdInfo, LevelPlayAdError> OnAdDisplayFailed;
        public LevelPlayInterstitialAd(string unit) => Latest = this;
        public void LoadAd() => LoadCalls++;
        public bool IsAdReady() => Ready;
        public void ShowAd() { Ready = false; ShowCalls++; }
        public void Dispose() { }
        private static LevelPlayAdInfo Info(string auction) => auction == null ? null : new LevelPlayAdInfo { AuctionId = auction };
        public void Loaded(string auction) { Ready = true; OnAdLoaded?.Invoke(Info(auction)); }
        public void Displayed(string auction) => OnAdDisplayed?.Invoke(Info(auction));
        public void Closed(string auction) => OnAdClosed?.Invoke(Info(auction));
        public void Failed(string auction) => OnAdDisplayFailed?.Invoke(Info(auction), new LevelPlayAdError());
    }
}
