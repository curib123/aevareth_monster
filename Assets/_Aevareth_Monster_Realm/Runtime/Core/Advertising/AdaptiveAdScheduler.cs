namespace Aevareth.Core.Advertising
{
    public enum AdTransition { ReturningHome, MenuClosed, VictoryExit }
    public readonly struct AdGameplayContext
    {
        public readonly bool SafeTransition, Online, Ready, Busy, ProgressionReady;
        public AdGameplayContext(bool safeTransition, bool online, bool ready, bool busy, bool progressionReady)
        { SafeTransition = safeTransition; Online = online; Ready = ready; Busy = busy; ProgressionReady = progressionReady; }
    }
    public sealed class AdaptiveAdScheduler
    {
        private readonly AdFrequencyController _frequency;
        public AdaptiveAdScheduler(AdFrequencyController frequency) { _frequency = frequency; }
        public string Inspect(AdGameplayContext context, double now)
        {
            if (!context.SafeTransition || !context.ProgressionReady) return "Critical gameplay or no natural transition";
            if (!context.Online) return "Offline";
            if (context.Busy) return "Ad or reward already active";
            if (!context.Ready) return "No cached ad";
            return _frequency.InterstitialReason(now);
        }
        public bool Eligible(AdGameplayContext context, double now) => Inspect(context, now).Length == 0;
    }
}
