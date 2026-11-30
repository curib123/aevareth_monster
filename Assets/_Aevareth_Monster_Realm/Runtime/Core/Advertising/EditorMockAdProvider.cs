#if UNITY_EDITOR
using System;

namespace Aevareth.Core.Advertising
{
    /// <summary>Compiled out of every player. Never calls an SDK or a network.</summary>
    public sealed class EditorMockAdProvider : IAdProvider, IBannerAdProvider
    {
        public event Action<AdEvent> Event;
        public bool IsMock => true;
        public MockAdOutcome Outcome = MockAdOutcome.Completed;
        public bool FailInitialization;
        private readonly bool[] _ready = new bool[3];
        public void Initialize(AdsConfiguration config, AdsPrivacy privacy, bool suiteOnly) =>
            Emit(FailInitialization ? AdSignal.InitFailed : AdSignal.Initialized);
        public void Load(AdFormat format)
        {
            _ready[(int)format] = Outcome != MockAdOutcome.Unavailable;
            Emit(_ready[(int)format] ? AdSignal.Loaded : AdSignal.LoadFailed, format);
        }
        public bool IsReady(AdFormat format) => _ready[(int)format];
        public void Show(AdFormat format, string requestId)
        {
            if (!_ready[(int)format]) { Emit(AdSignal.DisplayFailed, format, requestId); return; }
            _ready[(int)format] = false;
            if (Outcome == MockAdOutcome.Failed) { Emit(AdSignal.DisplayFailed, format, requestId); return; }
            Emit(AdSignal.Displayed, format, requestId);
            if (format == AdFormat.Banner) return;
            if (format == AdFormat.Rewarded && Outcome == MockAdOutcome.Completed) Emit(AdSignal.Rewarded, format, requestId);
            Emit(AdSignal.Closed, format, requestId);
        }
        public void LaunchTestSuite() { }
        public void HideBanner() { _ready[(int)AdFormat.Banner] = true; }
        public void ForgetRequest(string requestId) { }
        private void Emit(AdSignal signal, AdFormat format = AdFormat.Rewarded, string id = "") => Event?.Invoke(new AdEvent(signal, format, id, "Editor mock: " + signal));
        public void Dispose() { Event = null; Array.Clear(_ready, 0, 3); }
    }
}
#endif
