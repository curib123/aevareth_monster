using System;
using System.Collections.Generic;
using Aevareth.Adventure;

namespace Aevareth.Core.Advertising
{
    [Serializable]
    public sealed class AdFrequencyState
    {
        public int Version = 1, JourneySeed, CompletedBattles, BattlesAtInterstitial, ConsecutiveDeclines;
        public double ActiveSeconds, LastAd = -100000, LastInterstitial = -100000, SuppressUntil, RetryAfter, PromptsAfter, RewardOfferAfter;
        public List<double> Interstitials = new List<double>();
        public TrustedClockState Clock = new TrustedClockState();
        public bool IsValid
        {
            get
            {
                if (Version != 1 || Clock == null || Interstitials == null || Interstitials.Count > 6 || CompletedBattles < 0 ||
                    BattlesAtInterstitial < 0 || BattlesAtInterstitial > CompletedBattles || ConsecutiveDeclines < 0 || ConsecutiveDeclines > 8 ||
                    !Number(ActiveSeconds) || ActiveSeconds < 0 || !Number(LastAd) || !Number(LastInterstitial) || !Number(SuppressUntil) ||
                    !Number(RetryAfter) || !Number(PromptsAfter) || !Number(RewardOfferAfter) || Clock.AnchorTrustedTicks < 0 ||
                    Clock.AnchorTrustedTicks > DateTime.MaxValue.Ticks || Clock.HighWaterTicks < 0 || Clock.HighWaterTicks > DateTime.MaxValue.Ticks ||
                    Clock.AnchorMonotonicMilliseconds < 0 || Clock.BootId != null && Clock.BootId.Length > 32) return false;
                foreach (double time in Interstitials) if (!Number(time) || time < 0) return false;
                return true;
            }
        }
        private static bool Number(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && value >= -100000 && value <= DateTime.MaxValue.Ticks / (double)TimeSpan.TicksPerSecond;
    }

    /// <summary>Persisted cross-scene/session frequency; the host supplies protected UTC seconds and active play time.</summary>
    public sealed class AdFrequencyController
    {
        public AdFrequencyState State { get; }
        private readonly AdsConfiguration _config;
        public double SessionActiveSeconds { get; private set; }
        public bool PersistenceHealthy { get; set; } = true;
        public AdFrequencyController(AdsConfiguration config, AdFrequencyState state = null)
        { _config = config; State = state ?? new AdFrequencyState(); }
        public void BindJourney(int seed)
        {
            if (State.JourneySeed == seed) return;
            State.JourneySeed = seed; State.ActiveSeconds = 0; State.CompletedBattles = State.BattlesAtInterstitial = 0;
        }
        public void Active(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return;
            seconds = Math.Min(seconds, 2); // Background stalls never count as gameplay.
            State.ActiveSeconds += seconds; SessionActiveSeconds += seconds;
        }
        public void BattleCompleted() { if (State.CompletedBattles < int.MaxValue) State.CompletedBattles++; }
        public bool PromptsAllowed(double now) => now >= State.PromptsAfter && now >= State.RewardOfferAfter && now >= State.RetryAfter &&
            now - State.LastAd >= Math.Max(30, _config.MinimumAdGapSeconds);
        public void Declined(double now)
        {
            State.ConsecutiveDeclines = Math.Min(8, State.ConsecutiveDeclines + 1);
            if (State.ConsecutiveDeclines >= 2)
                State.PromptsAfter = now + Math.Max(300, _config.DeclinedOfferSuppressionSeconds);
        }
        public void CompletedReward(double now)
        {
            State.ConsecutiveDeclines = 0;
            State.PromptsAfter = 0;
            State.RewardOfferAfter = now + Math.Max(60, _config.RewardOfferCooldownSeconds);
            State.SuppressUntil = Math.Max(State.SuppressUntil, now + Math.Max(300, _config.RewardedInterstitialSuppressionSeconds));
        }
        public void Failed(double now) => State.RetryAfter = Math.Max(State.RetryAfter, now + Math.Max(30, _config.FailureCooldownSeconds));
        public void Displayed(AdFormat format, double now)
        {
            State.LastAd = now;
            if (format != AdFormat.Interstitial) return;
            Prune(now); State.Interstitials.Add(now); State.LastInterstitial = now;
            State.BattlesAtInterstitial = State.CompletedBattles;
        }
        public void Closed(double now) => State.LastAd = now; // Gap starts at close, not at the start of a long video.
        internal void Prune(double now) => State.Interstitials.RemoveAll(time => now - time >= 3600);
        public double AdaptiveInterval => Math.Max(240, _config.MinimumInterstitialSeconds) * (State.ConsecutiveDeclines >= 2 ? 2 : 1);
        public string InterstitialReason(double now)
        {
            Prune(now);
            if (!PersistenceHealthy) return "Frequency storage unavailable";
            if (!_config.AutomaticInterstitials) return "Automatic ads off";
            if (SessionActiveSeconds < Math.Max(120, _config.MinimumSessionSeconds)) return "Session warm-up";
            if (State.ActiveSeconds < Math.Max(600, _config.NewPlayerGraceSeconds)) return "New-player grace";
            if (State.CompletedBattles - State.BattlesAtInterstitial < Math.Max(5, _config.MinimumBattlesBetweenInterstitials)) return "More completed battles needed";
            if (now < State.SuppressUntil) return "Rewarded engagement protection";
            if (now < State.RetryAfter) return "Failed-request cooldown";
            if (now - State.LastAd < Math.Max(30, _config.MinimumAdGapSeconds)) return "Another ad just closed";
            if (now - State.LastInterstitial < AdaptiveInterval) return "Interstitial cooldown";
            if (State.Interstitials.Count >= Math.Min(6, Math.Max(0, _config.MaximumInterstitialsPerHour))) return "Rolling-hour cap";
            return string.Empty;
        }
    }
}
