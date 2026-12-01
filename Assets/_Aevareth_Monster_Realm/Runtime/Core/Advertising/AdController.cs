using System;
using System.Collections.Generic;

namespace Aevareth.Core.Advertising
{
    /// <summary>One event-driven lifecycle for both formats. Time/connectivity are supplied by the persistent host.</summary>
    public sealed class AdController : IDisposable
    {
        internal const int MaximumPendingRewards = 32;
        internal const double LateRewardGraceSeconds = 300;
        private readonly IAdProvider _provider;
        private readonly AdsConfiguration _config;
        private readonly Func<double> _clock;
        private readonly bool _enabled;
        private readonly bool[] _ready = new bool[2], _loading = new bool[2];
        private readonly int[] _attempts = new int[2];
        private readonly double[] _retryAt = { double.PositiveInfinity, double.PositiveInfinity }, _deadline = new double[2];
        private bool _online, _paused, _disposed, _initializing, _suiteOnly, _initRequested;
        private AdsPrivacy _privacy;
        private int _initAttempts;
        private double _initDeadline, _initRetryAt = double.PositiveInfinity;
        private readonly Dictionary<string, PendingReward> _completions = new Dictionary<string, PendingReward>();
        private readonly List<string> _expiredRewards = new List<string>();
        private string _requestId;
        private AdFormat _showFormat;
        private bool _displayed;
        private double _showDeadline;
        private double _lastInterstitial = double.NegativeInfinity;
        private int _interstitialCount;
        public bool Initialized { get; private set; }
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "Disabled or waiting for initialization";
        public event Action Changed;
        public event Action<AdEvent> AcceptedEvent;
        public bool IsMock => _provider.IsMock;
        private readonly struct PendingReward
        {
            public readonly Action<string> Complete;
            public readonly double ExpiresAt;
            public PendingReward(Action<string> complete, double expiresAt)
            { Complete = complete; ExpiresAt = expiresAt; }
        }
        public AdController(IAdProvider provider, AdsConfiguration config, Func<double> clock, bool enabled)
        {
            _provider = provider; _config = config; _clock = clock; _enabled = enabled;
            _provider.Event += OnEvent;
        }
        public void SetEnvironment(bool online, bool paused)
        {
            bool returned = online && !_online || !paused && _paused;
            _online = online; _paused = paused;
            if (!online || paused) { Notify(); return; }
            if (returned && _initRequested && !Initialized && !_initializing) Initialize(_privacy, _suiteOnly);
            if (returned && Initialized && !_suiteOnly) { Load(AdFormat.Rewarded); Load(AdFormat.Interstitial); }
            Notify();
        }
        public void Initialize(AdsPrivacy privacy, bool suiteOnly = false)
        {
            if (!_enabled || _disposed || _config == null || Initialized || _initializing) return;
            _privacy = privacy; _suiteOnly = suiteOnly; _initRequested = true;
            if (!IsMock && (!AdsSafety.NetworkAllowed(_config, privacy, _online) || _paused))
            { Status = "Waiting for valid configuration, privacy, connectivity or an active application"; Notify(); return; }
            if (_paused) return;
            _initializing = true; _initDeadline = _clock() + Timeout;
            Status = IsMock || AdsSafety.UseTestAds(_config) ? "Initializing test ads" : "Initializing ads"; Notify();
            try { _provider.Initialize(_config, privacy, suiteOnly); }
            catch (Exception) { OnEvent(new AdEvent(AdSignal.InitFailed, detail: "Provider initialization exception")); }
        }
        private double Timeout => Math.Max(5, _config.RequestTimeoutSeconds);
        private bool RequestPolicy => IsMock || AdsSafety.NetworkAllowed(_config, _privacy, _online);
        public bool Available(AdFormat format) => _enabled && !_disposed && Initialized && !_suiteOnly && !Busy && !_paused && RequestPolicy &&
            (_online || IsMock) && (format != AdFormat.Rewarded || _completions.Count < MaximumPendingRewards) &&
            _ready[(int)format] && _provider.IsReady(format);
        public void Load(AdFormat format)
        {
            int i = (int)format;
            if (!_enabled || _disposed || !Initialized || _suiteOnly || Busy || _paused || !RequestPolicy || (!_online && !IsMock) || _loading[i]) return;
            // Loaded availability can expire inside the SDK without another load-failed event.
            if (_ready[i] && _provider.IsReady(format)) return;
            _ready[i] = false;
            _loading[i] = true; _retryAt[i] = double.PositiveInfinity; _deadline[i] = _clock() + Timeout;
            try { _provider.Load(format); }
            catch (Exception) { OnEvent(new AdEvent(AdSignal.LoadFailed, format, detail: "Provider load exception")); }
        }
        public bool ShowRewarded(Action<string> verifiedReward, bool safeToPresent)
        {
            if (_disposed || !_enabled) return false;
            ExpirePendingRewards();
            if (verifiedReward == null || !safeToPresent || !Available(AdFormat.Rewarded)) return false;
            // Never replace a previous completion callback with one from a new screen.
            return Show(AdFormat.Rewarded, verifiedReward);
        }
        public bool ShowManualInterstitial(bool homeIdle)
        {
            if (!homeIdle || !Available(AdFormat.Interstitial) || _interstitialCount >= Math.Max(1, _config.InterstitialSessionLimit) ||
                _clock() - _lastInterstitial < Math.Max(30, _config.InterstitialCooldownSeconds)) return false;
            return Show(AdFormat.Interstitial);
        }
        public bool ShowScheduledInterstitial(bool eligible) => eligible && Available(AdFormat.Interstitial) && Show(AdFormat.Interstitial);
        private bool Show(AdFormat format, Action<string> completion = null)
        {
            Busy = true; _ready[(int)format] = false; _requestId = Guid.NewGuid().ToString("N");
            _showFormat = format; _displayed = false; _showDeadline = _clock() + 300;
            if (completion != null) _completions.Add(_requestId, new PendingReward(completion, double.PositiveInfinity));
            Status = "Showing " + format; Notify();
            try { _provider.Show(format, _requestId); }
            catch (Exception) { OnEvent(new AdEvent(AdSignal.DisplayFailed, format, _requestId, "Provider show exception")); }
            return true;
        }
        public void LaunchTestSuite()
        {
            if (_enabled && !_disposed && Initialized && _suiteOnly && !IsMock && RequestPolicy && !Busy && !_paused && _online) _provider.LaunchTestSuite();
        }
        public void ResetMockAvailability()
        {
            if (!IsMock || Busy || _disposed) return;
            for (int i = 0; i < 2; i++) { _ready[i] = _loading[i] = false; _attempts[i] = 0; _retryAt[i] = double.PositiveInfinity; }
            Status = "Mock outcome changed; load the next test ad"; Notify();
        }
        public void Tick()
        {
            if (_disposed || !_enabled || _paused || (!_online && !IsMock)) return;
            double now = _clock();
            if (Busy && now >= _showDeadline) OnEvent(new AdEvent(AdSignal.DisplayFailed, _showFormat, _requestId, "Presentation timed out"));
            ExpirePendingRewards();
            if (_initializing && now >= _initDeadline) OnEvent(new AdEvent(AdSignal.InitFailed, detail: "Initialization timed out"));
            if (!Initialized && !_initializing && now >= _initRetryAt)
            { _initRetryAt = double.PositiveInfinity; Initialize(_privacy, _suiteOnly); }
            for (int i = 0; i < 2; i++)
            {
                if (_loading[i] && now >= _deadline[i]) OnEvent(new AdEvent(AdSignal.LoadFailed, (AdFormat)i, detail: "Load timed out"));
                if (!_loading[i] && now >= _retryAt[i]) Load((AdFormat)i);
            }
        }
        private void ExpirePendingRewards()
        {
            double now = _clock();
            _expiredRewards.Clear();
            foreach (var pending in _completions)
                if (now >= pending.Value.ExpiresAt) _expiredRewards.Add(pending.Key);
            foreach (string id in _expiredRewards)
            { _completions.Remove(id); _provider.ForgetRequest(id); }
            _expiredRewards.Clear();
        }
        private double Backoff(int attempt) => _clock() + Math.Min(60, Math.Max(1, _config.RetryBaseSeconds) * Math.Pow(2, attempt - 1));
        private void OnEvent(AdEvent e)
        {
            if (_disposed || !_enabled) return;
            if (e.Format == AdFormat.Banner) return;
            int i = (int)e.Format;
            switch (e.Signal)
            {
                case AdSignal.Initialized:
                    if (!_initRequested || Initialized) return;
                    Initialized = true; _initializing = false; _initRetryAt = double.PositiveInfinity;
                    break;
                case AdSignal.InitFailed:
                    if (Initialized || !_initializing) return;
                    _initializing = false;
                    if (++_initAttempts <= _config.MaximumRetries) _initRetryAt = Backoff(_initAttempts);
                    break;
                case AdSignal.Loaded:
                    if (!_loading[i]) return;
                    _loading[i] = false; _ready[i] = true; _attempts[i] = 0; _retryAt[i] = double.PositiveInfinity; break;
                case AdSignal.LoadFailed:
                    if (!_loading[i]) return;
                    _loading[i] = _ready[i] = false;
                    if (++_attempts[i] <= _config.MaximumRetries) _retryAt[i] = Backoff(_attempts[i]);
                    break;
                default:
                    if (e.Signal == AdSignal.Rewarded)
                    {
                        if (e.Format != AdFormat.Rewarded || string.IsNullOrEmpty(e.RequestId) ||
                            !_completions.TryGetValue(e.RequestId, out var pending)) return;
                        _completions.Remove(e.RequestId);
                        if (e.RequestId != _requestId) _provider.ForgetRequest(e.RequestId);
                        if (_clock() >= pending.ExpiresAt) return;
                        pending.Complete.Invoke(e.RequestId);
                        AcceptedEvent?.Invoke(e); Notify(); return;
                    }
                    if (e.Signal == AdSignal.DisplayFailed && e.Format == AdFormat.Rewarded &&
                        !string.IsNullOrEmpty(e.RequestId) && _completions.Remove(e.RequestId))
                        _provider.ForgetRequest(e.RequestId);
                    if (string.IsNullOrEmpty(_requestId) || e.RequestId != _requestId || e.Format != _showFormat) return;
                    if (e.Signal == AdSignal.Displayed)
                    {
                        if (_displayed) return;
                        _displayed = true;
                        if (e.Format == AdFormat.Interstitial) { _lastInterstitial = _clock(); _interstitialCount++; }
                    }
                    if (e.Signal == AdSignal.Closed || e.Signal == AdSignal.DisplayFailed)
                    {
                        Busy = false; _requestId = null;
                        // Close may precede reward. Keep only this request's bounded late-callback window.
                        if (e.Signal == AdSignal.Closed && _completions.TryGetValue(e.RequestId, out var awaiting))
                            _completions[e.RequestId] = new PendingReward(awaiting.Complete, _clock() + LateRewardGraceSeconds);
                        else { _completions.Remove(e.RequestId); _provider.ForgetRequest(e.RequestId); }
                    }
                    break;
            }
            Status = e.Signal + (string.IsNullOrEmpty(e.Detail) ? "" : ": " + e.Detail);
            AcceptedEvent?.Invoke(e); Notify();
        }
        private void Notify() => Changed?.Invoke();
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true; _provider.Event -= OnEvent; _provider.Dispose(); _completions.Clear(); Changed = null; AcceptedEvent = null;
            Busy = false; Initialized = false;
        }
    }
}
