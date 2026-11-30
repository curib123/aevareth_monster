using System;

namespace Aevareth.Core.Advertising
{
    public interface IBannerAdProvider
    {
        void HideBanner();
    }
    public readonly struct AdEvent
    {
        public readonly AdSignal Signal;
        public readonly AdFormat Format;
        public readonly string RequestId, Detail;
        public AdEvent(AdSignal signal, AdFormat format = AdFormat.Rewarded, string requestId = "", string detail = "")
        { Signal = signal; Format = format; RequestId = requestId; Detail = detail; }
    }

    public interface IAdProvider : IDisposable
    {
        event Action<AdEvent> Event;
        bool IsMock { get; }
        void Initialize(AdsConfiguration config, AdsPrivacy privacy, bool suiteOnly);
        void Load(AdFormat format);
        bool IsReady(AdFormat format);
        void Show(AdFormat format, string requestId);
        // Called after settlement, failure or expiry; later SDK events cannot belong to another request.
        void ForgetRequest(string requestId);
        void LaunchTestSuite();
    }

    public sealed class DisabledAdProvider : IAdProvider
    {
        public event Action<AdEvent> Event { add { } remove { } }
        public bool IsMock => false;
        public void Initialize(AdsConfiguration config, AdsPrivacy privacy, bool suiteOnly) { }
        public void Load(AdFormat format) { }
        public bool IsReady(AdFormat format) => false;
        public void Show(AdFormat format, string requestId) { }
        public void ForgetRequest(string requestId) { }
        public void LaunchTestSuite() { }
        public void Dispose() { }
    }
}
