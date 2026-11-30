#if AEVARETH_LEVELPLAY_COMPATIBILITY && (UNITY_EDITOR || (UNITY_ANDROID && DEVELOPMENT_BUILD && AEVARETH_ADS_NETWORK_TESTS))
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
        private bool _initialized, _disposed, _suiteOnly;
        private string _interstitialId, _rewardAuction, _interstitialAuction, _shownInterstitialAuction;
        private readonly Dictionary<string, string> _rewardRequests = new Dictionary<string, string>();
        public void Initialize(AdsConfiguration config, AdsPrivacy privacy, bool suiteOnly)
        {
            // The controller owns request coalescing, timeout and retry. A second provider flag
            // would never reset when a silent SDK initialization reaches the controller's timeout.
            if (_disposed || _initialized) return;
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
            LevelPlay.Init(config.AndroidAppKey);
        }
        private void OnInitialized(LevelPlayConfiguration config)
        {
            if (_disposed || _initialized) return;
            _initialized = true;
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
        private void OnInitFailed(LevelPlayInitError error)
        {
            // Init listeners are SDK-global and carry no attempt ID. Success establishes the
            // one SDK instance; duplicate/late failure cannot take it back out of service.
            if (!_initialized) Emit(AdSignal.InitFailed, detail: "LevelPlay initialization failed");
        }
        public void Load(AdFormat format)
        {
            if (!_initialized || _disposed || _suiteOnly) return;
            if (format == AdFormat.Rewarded) _rewarded.LoadAd(); else _interstitial.LoadAd();
        }
        public bool IsReady(AdFormat format) => !_disposed && _initialized && !_suiteOnly &&
            (format == AdFormat.Rewarded ? _rewarded.IsAdReady() && !string.IsNullOrEmpty(_rewardAuction) &&
                !_rewardRequests.ContainsKey(_rewardAuction) : _interstitial.IsAdReady() && !string.IsNullOrEmpty(_interstitialAuction));
        public void Show(AdFormat format, string requestId)
        {
            if (!IsReady(format)) { Emit(AdSignal.DisplayFailed, format, requestId); return; }
            if (format == AdFormat.Rewarded)
            {
                if (_rewardRequests.Count >= AdController.MaximumPendingRewards)
                { Emit(AdSignal.DisplayFailed, format, requestId, "Pending test reward capacity reached"); return; }
                _rewardRequests.Add(_rewardAuction, requestId); _rewarded.ShowAd();
            }
            else { _interstitialId = requestId; _shownInterstitialAuction = _interstitialAuction; _interstitial.ShowAd(); }
        }
        public void ForgetRequest(string requestId)
        {
            string auction = null;
            foreach (var request in _rewardRequests)
                if (request.Value == requestId) { auction = request.Key; break; }
            if (auction != null) _rewardRequests.Remove(auction);
            if (_interstitialId == requestId) { _interstitialId = null; _shownInterstitialAuction = null; }
        }
        public void LaunchTestSuite() { if (_initialized && _suiteOnly && !_disposed) LevelPlay.LaunchTestSuite(); }
        private void RewardLoaded(LevelPlayAdInfo info)
        { _rewardAuction = info?.AuctionId; Emit(string.IsNullOrEmpty(_rewardAuction) ? AdSignal.LoadFailed : AdSignal.Loaded); }
        private void RewardLoadFailed(LevelPlayAdError error) => Emit(AdSignal.LoadFailed);
        private bool TryRewardRequest(LevelPlayAdInfo info, out string requestId)
        {
            requestId = null;
            return info != null && !string.IsNullOrEmpty(info.AuctionId) && _rewardRequests.TryGetValue(info.AuctionId, out requestId);
        }
        private static bool IsTestNetwork(LevelPlayAdInfo info) => string.Equals(info.AdNetwork, "UnityAds", StringComparison.OrdinalIgnoreCase);
        private void RewardDisplayed(LevelPlayAdInfo info)
        {
            if (!TryRewardRequest(info, out string id)) return;
            Emit(IsTestNetwork(info) ? AdSignal.Displayed : AdSignal.DisplayFailed, id: id,
                detail: IsTestNetwork(info) ? "" : "Unexpected network; no reward");
        }
        private void RewardCompleted(LevelPlayAdInfo info, LevelPlayReward reward)
        { if (TryRewardRequest(info, out string id) && IsTestNetwork(info)) Emit(AdSignal.Rewarded, id: id); }
        private void RewardClosed(LevelPlayAdInfo info)
        { if (TryRewardRequest(info, out string id)) Emit(AdSignal.Closed, id: id); }
        private void RewardDisplayFailed(LevelPlayAdInfo info, LevelPlayAdError error)
        { if (TryRewardRequest(info, out string id)) Emit(AdSignal.DisplayFailed, id: id); }
        private void InterstitialLoaded(LevelPlayAdInfo info)
        { _interstitialAuction = info?.AuctionId; Emit(string.IsNullOrEmpty(_interstitialAuction) ? AdSignal.LoadFailed : AdSignal.Loaded, AdFormat.Interstitial); }
        private void InterstitialLoadFailed(LevelPlayAdError error) => Emit(AdSignal.LoadFailed, AdFormat.Interstitial);
        private bool IsCurrentInterstitial(LevelPlayAdInfo info) => info != null && !string.IsNullOrEmpty(_interstitialId) &&
            !string.IsNullOrEmpty(info.AuctionId) && info.AuctionId == _shownInterstitialAuction;
        private void InterstitialDisplayed(LevelPlayAdInfo info)
        { if (IsCurrentInterstitial(info)) Emit(IsTestNetwork(info) ? AdSignal.Displayed : AdSignal.DisplayFailed, AdFormat.Interstitial, _interstitialId); }
        private void InterstitialClosed(LevelPlayAdInfo info)
        { if (IsCurrentInterstitial(info)) Emit(AdSignal.Closed, AdFormat.Interstitial, _interstitialId); }
        private void InterstitialDisplayFailed(LevelPlayAdInfo info, LevelPlayAdError error)
        { if (IsCurrentInterstitial(info)) Emit(AdSignal.DisplayFailed, AdFormat.Interstitial, _interstitialId); }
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
            _rewardRequests.Clear(); _interstitialId = _shownInterstitialAuction = null;
            if (ReferenceEquals(_owner, this)) _owner = null;
            Event = null;
        }
    }
}
#endif
