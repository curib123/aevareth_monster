#if UNITY_EDITOR || (UNITY_ANDROID && DEVELOPMENT_BUILD && AEVARETH_ADS_NETWORK_TESTS)
using System;
using System.Collections.Generic;
using Unity.Services.LevelPlay;

namespace Aevareth.Core.Advertising
{
    /// <summary>Only created on explicitly isolated Android development players. Dashboard force-test mode is mandatory.</summary>
    public sealed class LevelPlayTestAdProvider : IAdProvider
    {
        public event Action<AdEvent> Event;
        public bool IsMock => false;
        private static LevelPlayTestAdProvider _owner;
        private LevelPlayRewardedAd _rewarded;
        private LevelPlayInterstitialAd _interstitial;
        private AdsConfiguration _config;
        private bool _initialized, _initializing, _disposed, _suiteOnly;
        private string _rewardId, _interstitialId, _rewardAuction, _interstitialAuction;
        private readonly Dictionary<string, string> _rewardRequests = new Dictionary<string, string>();
        public void Initialize(AdsConfiguration config, AdsPrivacy privacy, bool suiteOnly)
        {
            if (_disposed || _initialized || _initializing) return;
            if (!AdsSafety.NetworkAllowed(config, privacy, true) || (_owner != null && !ReferenceEquals(_owner, this)))
            { Emit(AdSignal.InitFailed, detail: "Test policy blocked SDK initialization; restart after configuration changes"); return; }
            _owner = this; _config = config; _suiteOnly = suiteOnly;
            LevelPlayPrivacySettings.SetGDPRConsent(privacy.Personalized);
            LevelPlayPrivacySettings.SetCCPA(privacy.DoNotSell);
            LevelPlayPrivacySettings.SetCOPPA(privacy.ChildDirected);
            LevelPlay.SetMetaData("UnityAds_coppa", privacy.ChildDirected ? "true" : "false");
            if (suiteOnly) LevelPlay.SetMetaData("is_test_suite", "enable");
            LevelPlay.SetAdaptersDebug(config.DiagnosticLogging);
            LevelPlay.OnInitSuccess -= OnInitialized; LevelPlay.OnInitFailed -= OnInitFailed;
            LevelPlay.OnInitSuccess += OnInitialized; LevelPlay.OnInitFailed += OnInitFailed;
            _initializing = true;
            LevelPlay.Init(config.AndroidAppKey);
        }
        private void OnInitialized(LevelPlayConfiguration config)
        {
            if (_disposed || _initialized) return;
            _initialized = true; _initializing = false;
            // Suite sessions must never create/load normal ad units before LaunchTestSuite.
            if (!_suiteOnly)
            {
                _rewarded = new LevelPlayRewardedAd(_config.RewardedAdUnit);
                _interstitial = new LevelPlayInterstitialAd(_config.InterstitialAdUnit);
                _rewarded.OnAdLoaded += RewardLoaded; _rewarded.OnAdLoadFailed += RewardLoadFailed;
                _rewarded.OnAdDisplayed += RewardDisplayed; _rewarded.OnAdRewarded += RewardCompleted;
                _rewarded.OnAdClosed += RewardClosed; _rewarded.OnAdDisplayFailed += RewardDisplayFailed;
                _interstitial.OnAdLoaded += InterstitialLoaded; _interstitial.OnAdLoadFailed += InterstitialLoadFailed;
                _interstitial.OnAdDisplayed += InterstitialDisplayed; _interstitial.OnAdClosed += InterstitialClosed;
                _interstitial.OnAdDisplayFailed += InterstitialDisplayFailed;
            }
            Emit(AdSignal.Initialized);
        }
        private void OnInitFailed(LevelPlayInitError error) { _initializing = false; Emit(AdSignal.InitFailed, detail: "LevelPlay initialization failed"); }
        public void Load(AdFormat format)
        {
            if (!_initialized || _disposed || _suiteOnly) return;
            if (format == AdFormat.Rewarded) _rewarded.LoadAd(); else _interstitial.LoadAd();
        }
        public bool IsReady(AdFormat format) => !_disposed && _initialized && !_suiteOnly &&
            (format == AdFormat.Rewarded ? _rewarded.IsAdReady() : _interstitial.IsAdReady());
        public void Show(AdFormat format, string requestId)
        {
            if (!IsReady(format)) { Emit(AdSignal.DisplayFailed, format, requestId); return; }
            if (format == AdFormat.Rewarded) { _rewardId = requestId; _rewardRequests[_rewardAuction] = requestId; _rewarded.ShowAd(); }
            else { _interstitialId = requestId; _interstitial.ShowAd(); }
        }
        public void LaunchTestSuite() { if (_initialized && _suiteOnly && !_disposed) LevelPlay.LaunchTestSuite(); }
        private void RewardLoaded(LevelPlayAdInfo info) { _rewardAuction = info.AuctionId; Emit(AdSignal.Loaded); }
        private void RewardLoadFailed(LevelPlayAdError error) => Emit(AdSignal.LoadFailed);
        private bool RewardMatches(LevelPlayAdInfo info) => info != null && !string.IsNullOrEmpty(info.AuctionId) &&
            _rewardRequests.ContainsKey(info.AuctionId) && string.Equals(info.AdNetwork, "UnityAds", StringComparison.OrdinalIgnoreCase);
        private void RewardDisplayed(LevelPlayAdInfo info)
        {
            if (RewardMatches(info)) Emit(AdSignal.Displayed, id: _rewardRequests[info.AuctionId]);
            else Emit(AdSignal.DisplayFailed, id: _rewardId, detail: "Unexpected network or auction; no reward");
        }
        private void RewardCompleted(LevelPlayAdInfo info, LevelPlayReward reward)
        { if (RewardMatches(info)) Emit(AdSignal.Rewarded, id: _rewardRequests[info.AuctionId]); }
        private void RewardClosed(LevelPlayAdInfo info) { if (info != null && _rewardRequests.TryGetValue(info.AuctionId, out var id)) Emit(AdSignal.Closed, id: id); }
        private void RewardDisplayFailed(LevelPlayAdInfo info, LevelPlayAdError error) => Emit(AdSignal.DisplayFailed, id: _rewardId);
        private void InterstitialLoaded(LevelPlayAdInfo info) { _interstitialAuction = info.AuctionId; Emit(AdSignal.Loaded, AdFormat.Interstitial); }
        private void InterstitialLoadFailed(LevelPlayAdError error) => Emit(AdSignal.LoadFailed, AdFormat.Interstitial);
        private void InterstitialDisplayed(LevelPlayAdInfo info) => Emit(AdSignal.Displayed, AdFormat.Interstitial, _interstitialId);
        private void InterstitialClosed(LevelPlayAdInfo info) { if (info.AuctionId == _interstitialAuction) Emit(AdSignal.Closed, AdFormat.Interstitial, _interstitialId); }
        private void InterstitialDisplayFailed(LevelPlayAdInfo info, LevelPlayAdError error) => Emit(AdSignal.DisplayFailed, AdFormat.Interstitial, _interstitialId);
        private void Emit(AdSignal signal, AdFormat format = AdFormat.Rewarded, string id = "", string detail = "")
        { if (!_disposed) Event?.Invoke(new AdEvent(signal, format, id, detail)); }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            LevelPlay.OnInitSuccess -= OnInitialized; LevelPlay.OnInitFailed -= OnInitFailed;
            if (_rewarded != null)
            {
                _rewarded.OnAdLoaded -= RewardLoaded; _rewarded.OnAdLoadFailed -= RewardLoadFailed;
                _rewarded.OnAdDisplayed -= RewardDisplayed; _rewarded.OnAdRewarded -= RewardCompleted;
                _rewarded.OnAdClosed -= RewardClosed; _rewarded.OnAdDisplayFailed -= RewardDisplayFailed;
                _rewarded.Dispose();
            }
            if (_interstitial != null)
            {
                _interstitial.OnAdLoaded -= InterstitialLoaded; _interstitial.OnAdLoadFailed -= InterstitialLoadFailed;
                _interstitial.OnAdDisplayed -= InterstitialDisplayed; _interstitial.OnAdClosed -= InterstitialClosed;
                _interstitial.OnAdDisplayFailed -= InterstitialDisplayFailed; _interstitial.Dispose();
            }
            Event = null;
        }
    }
}
#endif
