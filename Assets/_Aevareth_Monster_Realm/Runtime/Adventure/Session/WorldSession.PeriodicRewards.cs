using System;

namespace Aevareth.Adventure
{
    /// <summary>Daily and weekly rewards: saved claims, the protected clock, and the claim command.</summary>
    public sealed partial class WorldSession
    {
        [Serializable]
        private sealed class PeriodicRewardData
        {
            public int version;
            public long lastDailyDay, weekIndex, lastWeeklyWeek;
            public int dailyStreak, weekClaims;
            public bool hasAnchor;
            public long anchorTrustedTicks, anchorMonotonicMilliseconds, highWaterTicks;
            public string bootId;
        }

        /// <summary>The device clocks behind the protected game clock. Tests replace it; players never see it.</summary>
        public IRewardTimeSource RewardTimeSource { get; set; } = new DeviceTimeSource();

        private static PeriodicRewardData ToPeriodicData(PeriodicRewardState state)
        {
            var clock = state.Clock ?? new TrustedClockState();
            return new PeriodicRewardData
            {
                version = 1, lastDailyDay = state.LastDailyDay, weekIndex = state.WeekIndex, lastWeeklyWeek = state.LastWeeklyWeek,
                dailyStreak = state.DailyStreak, weekClaims = state.WeekClaims, hasAnchor = clock.HasAnchor,
                anchorTrustedTicks = clock.AnchorTrustedTicks, anchorMonotonicMilliseconds = clock.AnchorMonotonicMilliseconds,
                highWaterTicks = clock.HighWaterTicks, bootId = clock.BootId ?? string.Empty
            };
        }

        // Older documents have no rewards block (JsonUtility gives an empty default object): they start with nothing claimed.
        private static PeriodicRewardState ReadPeriodic(PeriodicRewardData data)
        {
            var state = new PeriodicRewardState();
            if (data == null || data.version < 1) return state;
            state.LastDailyDay = data.lastDailyDay; state.WeekIndex = data.weekIndex; state.LastWeeklyWeek = data.lastWeeklyWeek;
            state.DailyStreak = data.dailyStreak; state.WeekClaims = data.weekClaims;
            state.Clock = new TrustedClockState
            {
                HasAnchor = data.hasAnchor, AnchorTrustedTicks = data.anchorTrustedTicks, AnchorMonotonicMilliseconds = data.anchorMonotonicMilliseconds,
                HighWaterTicks = data.highWaterTicks, BootId = data.bootId ?? string.Empty
            };
            return state;
        }

        private static bool ValidPeriodic(PeriodicRewardData data)
        {
            if (data == null || data.version == 0) return true;
            return data.version == 1 && data.lastDailyDay >= -1 && data.weekIndex >= -1 && data.lastWeeklyWeek >= -1 &&
                data.dailyStreak >= 0 && data.weekClaims >= 0 && data.weekClaims <= 7 &&
                data.anchorTrustedTicks >= 0 && data.anchorTrustedTicks <= DateTime.MaxValue.Ticks &&
                data.highWaterTicks >= 0 && data.highWaterTicks <= DateTime.MaxValue.Ticks && data.anchorMonotonicMilliseconds >= 0 &&
                (data.bootId == null || data.bootId.Length <= 32);
        }

        /// <summary>What can be claimed right now, judged by the protected clock (the phone's date alone is never trusted).</summary>
        public PeriodicRewardStatus GetPeriodicRewardStatus(PeriodicRewardTable table = null)
        {
            table = table != null ? table : PeriodicRewardTable.Load();
            var state = Progress.Periodic;
            var now = TrustedClock.Evaluate(state.Clock, RewardTimeSource, out bool changed);
            return PeriodicRewardRules.Evaluate(state, table, now, changed);
        }

        /// <summary>Claims today's reward or the weekly chest in one saved transaction. Repeating a confirmed claim is harmless.</summary>
        public bool TryClaimPeriodicReward(PeriodicRewardKind kind, string transactionId, PeriodicRewardTable table = null)
        {
            table = table != null ? table : PeriodicRewardTable.Load();
            if (!table.IsValid) return CommerceFail("The rewards are unavailable right now.");
            var updated = Progress.Copy();
            var state = updated.Periodic;
            var now = TrustedClock.Evaluate(state.Clock, RewardTimeSource, out bool changed);
            var status = PeriodicRewardRules.Evaluate(state, table, now, changed);
            string operation = kind == PeriodicRewardKind.Daily ? "claim-daily:" + status.Today : "claim-weekly:" + status.Week;
            if (!CheckCommerceReceipt(transactionId, operation, out bool done)) return false;
            if (done) return true;
            if (!CanManageCommerce()) return false;

            PeriodicReward reward;
            if (kind == PeriodicRewardKind.Daily)
            {
                if (!status.DailyAvailable) return CommerceFail("Today's reward is already claimed. Come back after the reset.");
                reward = status.DailyReward;
            }
            else
            {
                if (status.WeeklyClaimed) return CommerceFail("This week's chest is already open.");
                if (!status.WeeklyAvailable) return CommerceFail("Claim " + status.WeeklyRequiredClaims + " daily rewards in a week to open the chest.");
                reward = status.WeeklyReward;
            }
            if (reward.HasItem)
            {
                var catalog = CommerceCatalog.Load();
                if (catalog == null || catalog.FindItem(reward.ItemId) == null) return CommerceFail("This reward's item is unavailable.");
            }
            if (reward.Coins > 0) updated.AddCoins(reward.Coins);
            if (reward.HasItem) updated.GrantRewardItem(reward.ItemId, reward.ItemCount);   // anything that does not fit the bag becomes coins

            if (kind == PeriodicRewardKind.Daily)
            {
                bool continues = state.LastDailyDay == status.Today - 1;
                state.DailyStreak = (continues ? state.DailyStreak : 0) + 1;
                state.LastDailyDay = status.Today;
                if (state.WeekIndex != status.Week) { state.WeekIndex = status.Week; state.WeekClaims = 0; }
                state.WeekClaims = Math.Min(7, state.WeekClaims + 1);
            }
            else state.LastWeeklyWeek = status.Week;
            AddEarnedAdOffer(updated, kind == PeriodicRewardKind.Daily ? Core.Advertising.AdOpportunity.DailyReward : Core.Advertising.AdOpportunity.WeeklyReward);
            updated.RecordCommerceReceipt(transactionId, operation);
            return CommitCommerce(updated);
        }
    }
}
