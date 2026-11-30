using System;

namespace Aevareth.Core.Advertising
{
    /// <summary>One cached banner, no manual refresh loop; late callbacks cannot reopen an ineligible screen.</summary>
    public sealed class BannerController : IDisposable
    {
        private readonly IAdProvider _provider;
        private readonly AdsConfiguration _config;
        private readonly Func<double> _clock;
        private bool _eligible, _loading, _ready, _showing, _disposed;
        private int _failures;
        private double _retryAt, _deadline;
        private string _request;
        public bool Visible { get; private set; }
        public bool Reserved => _eligible && (_loading || _ready || _showing);
        public event Action<AdEvent> AcceptedEvent;
        public BannerController(IAdProvider provider, AdsConfiguration config, Func<double> clock)
        { _provider = provider; _config = config; _clock = clock; _provider.Event += Event; }
        public void Tick(bool eligible)
        {
            if (_disposed) return;
            bool entering = eligible && !_eligible;
            _eligible = eligible && _config.BannersEnabled && _provider is IBannerAdProvider;
            if (!_eligible) { Hide(); return; }
            double now = _clock();
            if (_loading && now >= _deadline) { _loading = false; Failure(); }
            if (_showing) return;
            if (_ready && _provider.IsReady(AdFormat.Banner))
            {
                if (entering) return; // Reserve and lay out the footer for one frame before reopening a cached native view.
                _showing = true; _request = Guid.NewGuid().ToString("N");
                try { _provider.Show(AdFormat.Banner, _request); } catch (Exception) { Failure(); }
            }
            else if (!_loading && now >= _retryAt && _failures <= Math.Min(3, Math.Max(0, _config.MaximumRetries)))
            {
                _loading = true; _deadline = now + Math.Max(5, _config.RequestTimeoutSeconds); _retryAt = now + 120;
                try { _provider.Load(AdFormat.Banner); } catch (Exception) { _loading = false; Failure(); }
            }
        }
        public void Hide()
        {
            _eligible = false;
            if (_showing || Visible) (_provider as IBannerAdProvider)?.HideBanner();
            Visible = _showing = false;
            if (_request != null) _provider.ForgetRequest(_request);
            _request = null;
        }
        private void Failure()
        { _ready = _showing = Visible = false; _failures++; _retryAt = _clock() + Math.Max(60, _config.FailureCooldownSeconds); }
        public void ConnectivityReturned() { _failures = 0; }
        private void Event(AdEvent signal)
        {
            if (_disposed || signal.Format != AdFormat.Banner) return;
            if (signal.Signal == AdSignal.Loaded && _loading) { _loading = false; _ready = true; _failures = 0; }
            else if (signal.Signal == AdSignal.LoadFailed && _loading) { _loading = false; Failure(); }
            else if (signal.RequestId == _request && _request != null)
            {
                if (signal.Signal == AdSignal.Displayed)
                {
                    if (!_eligible) { Hide(); return; }
                    if (Visible) return;
                    Visible = true;
                }
                else if (signal.Signal == AdSignal.DisplayFailed) Failure();
                else if (signal.Signal == AdSignal.Closed) { Visible = false; _showing = false; }
            }
            else return;
            AcceptedEvent?.Invoke(signal);
        }
        public void Dispose() { if (_disposed) return; Hide(); _disposed = true; _provider.Event -= Event; AcceptedEvent = null; }
    }
}
