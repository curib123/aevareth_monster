#if UNITY_EDITOR || UNITY_ANDROID
using System;
using System.Collections.Generic;
using UnityEngine.Advertisements;

namespace Aevareth.Core.Advertising
{
    /// <summary>Direct SDK adapter. Each listener and initialized identity stay bound to their original request/configuration.</summary>
    public sealed class UnityAdsProvider : IAdProvider, IBannerAdProvider, IUnityAdsInitializationListener
    {
        public event Action<AdEvent> Event;
        public bool IsMock => false;
        private static UnityAdsProvider _owner;
        private AdsConfiguration _config;
        private string _gameId;
        private readonly string[] _units = new string[3];
        private bool _testMode;
        private bool _disposed, _initialized;
        private readonly bool[] _ready = new bool[3];
        private readonly int[] _loads = new int[3];
        private readonly HashSet<string> _requests = new HashSet<string>();

        public void Initialize(AdsConfiguration config, AdsPrivacy privacy, bool suiteOnly)
        {
            if (_disposed || !AdsSafety.NetworkAllowed(config, privacy, true) || !config.HasUnityCredentials || suiteOnly ||
                _owner != null && _owner != this) return;
            _owner = this; _config = config;
            _gameId = config.AndroidGameId; _testMode = AdsSafety.UseTestAds(config);
            _units[0] = config.RewardedAdUnit; _units[1] = config.InterstitialAdUnit; _units[2] = config.BannerAdUnit;
            // An SDK initialized outside this owner has unknown test-mode settings: fail closed.
            if (Advertisement.isInitialized && !_initialized)
            { Emit(AdSignal.InitFailed, detail: "SDK already initialized outside the advertising owner"); return; }
            if (privacy.Resolved)
            {
                var gdpr = new MetaData("gdpr"); gdpr.Set("consent", privacy.Personalized); Advertisement.SetMetaData(gdpr);
                var privacyData = new MetaData("privacy"); privacyData.Set("consent", !privacy.DoNotSell); Advertisement.SetMetaData(privacyData);
            }
            Advertisement.Initialize(_gameId, _testMode, this);
        }
        public void OnInitializationComplete() { _initialized = true; Emit(AdSignal.Initialized); }
        public void OnInitializationFailed(UnityAdsInitializationError error, string message) => Emit(AdSignal.InitFailed, detail: error.ToString());
        private string Unit(AdFormat format) => _units[(int)format];
        private bool ConfigurationUnchanged => _config != null && AdsSafety.ValidateNetworkConfiguration(_config) &&
            _testMode == AdsSafety.UseTestAds(_config) && _gameId == _config.AndroidGameId &&
            _units[0] == _config.RewardedAdUnit && _units[1] == _config.InterstitialAdUnit && _units[2] == _config.BannerAdUnit;
        public void Load(AdFormat format)
        {
            if (_disposed || !_initialized || !ConfigurationUnchanged) return;
            int generation = ++_loads[(int)format];
            _ready[(int)format] = false;
            if (format == AdFormat.Banner)
            {
                Advertisement.Banner.SetPosition(BannerPosition.BOTTOM_CENTER);
                Advertisement.Banner.Load(Unit(format), new BannerLoadOptions
                {
                    loadCallback = () => Loaded(format, generation, true),
                    errorCallback = _ => Loaded(format, generation, false)
                });
            }
            else Advertisement.Load(Unit(format), new LoadListener(this, format, generation));
        }
        private void Loaded(AdFormat format, int generation, bool success, string detail = "")
        {
            if (_disposed || generation != _loads[(int)format]) return;
            _ready[(int)format] = success;
            Emit(success ? AdSignal.Loaded : AdSignal.LoadFailed, format, detail: detail);
        }
        public bool IsReady(AdFormat format) => !_disposed && _initialized && ConfigurationUnchanged &&
            !Advertisement.isShowing && _ready[(int)format];
        public void Show(AdFormat format, string requestId)
        {
            if (!IsReady(format) || string.IsNullOrEmpty(requestId)) { Emit(AdSignal.DisplayFailed, format, requestId); return; }
            _ready[(int)format] = false; _requests.Add(requestId);
            if (format == AdFormat.Banner)
                Advertisement.Banner.Show(Unit(format), new BannerOptions
                {
                    showCallback = () => Signal(requestId, format, AdSignal.Displayed),
                    hideCallback = () => { Signal(requestId, format, AdSignal.Closed); ForgetRequest(requestId); }
                });
            else Advertisement.Show(Unit(format), new ShowListener(this, format, requestId));
        }
        private void Signal(string id, AdFormat format, AdSignal signal, string detail = "")
        { if (!_disposed && _requests.Contains(id)) Emit(signal, format, id, detail); }
        public void HideBanner() { if (_initialized && !_disposed) { Advertisement.Banner.Hide(); _ready[(int)AdFormat.Banner] = Advertisement.Banner.isLoaded; } }
        public void ForgetRequest(string requestId) { _requests.Remove(requestId); }
        public void LaunchTestSuite() { } // The direct SDK has no LevelPlay integration suite.
        private void Emit(AdSignal signal, AdFormat format = AdFormat.Rewarded, string id = "", string detail = "")
        { if (!_disposed) Event?.Invoke(new AdEvent(signal, format, id, detail)); }
        public void Dispose()
        {
            HideBanner(); _disposed = true; _requests.Clear(); Event = null;
            // Do not adopt the still-initialized global SDK into a replacement owner.
            if (_owner == this && !_initialized) _owner = null;
        }
        private sealed class LoadListener : IUnityAdsLoadListener
        {
            private readonly UnityAdsProvider _host; private readonly AdFormat _format; private readonly int _generation;
            public LoadListener(UnityAdsProvider host, AdFormat format, int generation) { _host = host; _format = format; _generation = generation; }
            public void OnUnityAdsAdLoaded(string unit) { if (unit == _host.Unit(_format)) _host.Loaded(_format, _generation, true); }
            public void OnUnityAdsFailedToLoad(string unit, UnityAdsLoadError error, string message)
            { if (unit == _host.Unit(_format)) _host.Loaded(_format, _generation, false, error.ToString()); }
        }
        private sealed class ShowListener : IUnityAdsShowListener
        {
            private readonly UnityAdsProvider _host; private readonly AdFormat _format; private readonly string _id;
            public ShowListener(UnityAdsProvider host, AdFormat format, string id) { _host = host; _format = format; _id = id; }
            public void OnUnityAdsShowStart(string unit) { if (unit == _host.Unit(_format)) _host.Signal(_id, _format, AdSignal.Displayed); }
            public void OnUnityAdsShowClick(string unit) { }
            public void OnUnityAdsShowFailure(string unit, UnityAdsShowError error, string message)
            { if (unit == _host.Unit(_format)) { _host.Signal(_id, _format, AdSignal.DisplayFailed, error.ToString()); _host.ForgetRequest(_id); } }
            public void OnUnityAdsShowComplete(string unit, UnityAdsShowCompletionState state)
            {
                if (unit != _host.Unit(_format)) return;
                if (_format == AdFormat.Rewarded && state == UnityAdsShowCompletionState.COMPLETED) _host.Signal(_id, _format, AdSignal.Rewarded);
                _host.Signal(_id, _format, AdSignal.Closed); _host.ForgetRequest(_id);
            }
        }
    }
}
#endif
