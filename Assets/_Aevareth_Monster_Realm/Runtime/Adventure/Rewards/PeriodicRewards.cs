using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum PeriodicRewardKind { Daily, Weekly }

    /// <summary>One gift: some coins, an item, or both.</summary>
    [Serializable]
    public sealed class PeriodicReward
    {
        public int Coins;
        public string ItemId;
        public int ItemCount;

        public bool HasItem => !string.IsNullOrEmpty(ItemId) && ItemCount > 0;
        public bool IsValid => Coins >= 0 && ItemCount >= 0 && (Coins > 0 || HasItem) && (ItemCount == 0 || !string.IsNullOrEmpty(ItemId));
    }

    /// <summary>The seven-day cycle and the weekly chest. Authored as an asset; the defaults match docs/economy-balance.md.</summary>
    [CreateAssetMenu(menuName = "Aevareth/Periodic Reward Table")]
    public sealed class PeriodicRewardTable : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/Adventure/PeriodicRewards";
        public const int DailyCycleLength = 7;
        [SerializeField] private PeriodicReward[] _daily = Array.Empty<PeriodicReward>();
        [SerializeField] private PeriodicReward _weekly = new PeriodicReward();
        [Tooltip("Daily claims in one week that open the weekly chest.")]
        [SerializeField, Range(1, 7)] private int _weeklyRequiredClaims = 5;
        [Tooltip("Hour of the day (UTC) when the daily reward and the week reset.")]
        [SerializeField, Range(0, 23)] private int _resetHourUtc;

        private static PeriodicRewardTable _fallback;
        public PeriodicReward[] Daily => _daily;
        public PeriodicReward Weekly => _weekly;
        public int WeeklyRequiredClaims => _weeklyRequiredClaims;
        public int ResetHourUtc => _resetHourUtc;

        public bool IsValid
        {
            get
            {
                if (_daily == null || _daily.Length != DailyCycleLength || _weekly == null || !_weekly.IsValid) return false;
                foreach (var reward in _daily) if (reward == null || !reward.IsValid) return false;
                return _weeklyRequiredClaims >= 1 && _weeklyRequiredClaims <= 7 && _resetHourUtc >= 0 && _resetHourUtc <= 23;
            }
        }

        /// <summary>The authored table, or the shipped defaults when none is authored (never null).</summary>
        public static PeriodicRewardTable Load()
        {
            var authored = Resources.Load<PeriodicRewardTable>(ResourcePath);
            if (authored != null && authored.IsValid) return authored;
            return _fallback != null ? _fallback : (_fallback = CreateDefaults());
        }

        public static PeriodicRewardTable CreateDefaults()
        {
            var table = CreateInstance<PeriodicRewardTable>();
            table._daily = new[]
            {
                new PeriodicReward { Coins = 20 },
                new PeriodicReward { ItemId = ItemIds.VitalDraught, ItemCount = 1 },
                new PeriodicReward { ItemId = ItemIds.Prism(MapElement.Grass), ItemCount = 1 },
                new PeriodicReward { Coins = 30 },
                new PeriodicReward { ItemId = ItemIds.SkillRenewalTonic, ItemCount = 1 },
                new PeriodicReward { ItemId = ItemIds.GreaterVitalDraught, ItemCount = 1 },
                new PeriodicReward { Coins = 20, ItemId = ItemIds.RevivalDraught, ItemCount = 1 }
            };
            table._weekly = new PeriodicReward { Coins = 50, ItemId = ItemIds.AegisTonic, ItemCount = 1 };
            table._weeklyRequiredClaims = 5;
            table._resetHourUtc = 0;
            return table;
        }

#if UNITY_EDITOR
        public void CopyFrom(PeriodicRewardTable other)
        {
            _daily = other._daily; _weekly = other._weekly; _weeklyRequiredClaims = other._weeklyRequiredClaims; _resetHourUtc = other._resetHourUtc;
        }
#endif
    }

    /// <summary>What has been claimed so far (saved with the world progress).</summary>
    [Serializable]
    public sealed class PeriodicRewardState
    {
        /// <summary>Reset-day number of the last daily claim, or -1 when nothing was ever claimed.</summary>
        public long LastDailyDay = -1;
        /// <summary>Consecutive days claimed in the current run (a missed day starts the run over).</summary>
        public int DailyStreak;
        /// <summary>The Monday-based week the claim count below belongs to, and the week the chest was last opened.</summary>
        public long WeekIndex = -1, LastWeeklyWeek = -1;
        public int WeekClaims;
        public TrustedClockState Clock = new TrustedClockState();

        public PeriodicRewardState Clone()
        {
            var copy = (PeriodicRewardState)MemberwiseClone();
            copy.Clock = Clock != null ? Clock.Clone() : new TrustedClockState();
            return copy;
        }
    }

    /// <summary>Everything the rewards screen needs, derived from the saved claims and the protected clock.</summary>
    public readonly struct PeriodicRewardStatus
    {
        public bool DeviceClockChanged { get; }
        public bool DailyAvailable { get; }
        /// <summary>1 to 7: the day of the cycle the next (or today's) claim belongs to.</summary>
        public int DailyDay { get; }
        /// <summary>Days claimed in the current unbroken run, counting today when already claimed.</summary>
        public int DailyStreak { get; }
        public PeriodicReward DailyReward { get; }
        public TimeSpan UntilDailyReset { get; }
        public bool DailyClaimedToday { get; }
        public bool WeeklyAvailable { get; }
        public bool WeeklyClaimed { get; }
        public int WeekClaims { get; }
        public int WeeklyRequiredClaims { get; }
        public PeriodicReward WeeklyReward { get; }
        public TimeSpan UntilWeekReset { get; }
        internal long Today { get; }
        internal long Week { get; }

        internal PeriodicRewardStatus(bool clockChanged, bool dailyAvailable, int dailyDay, int streak, PeriodicReward daily, TimeSpan untilDaily,
            bool claimedToday, bool weeklyAvailable, bool weeklyClaimed, int weekClaims, int required, PeriodicReward weekly, TimeSpan untilWeek, long today, long week)
        {
            DeviceClockChanged = clockChanged; DailyAvailable = dailyAvailable; DailyDay = dailyDay; DailyStreak = streak; DailyReward = daily;
            UntilDailyReset = untilDaily; DailyClaimedToday = claimedToday; WeeklyAvailable = weeklyAvailable; WeeklyClaimed = weeklyClaimed;
            WeekClaims = weekClaims; WeeklyRequiredClaims = required; WeeklyReward = weekly; UntilWeekReset = untilWeek; Today = today; Week = week;
        }
    }

    public static class PeriodicRewardRules
    {
        /// <summary>Days since 1970-01-01 in the table's reset schedule.</summary>
        public static long DayNumber(DateTime trustedUtc, int resetHourUtc) =>
            (long)Math.Floor((trustedUtc.Ticks - DateTime.UnixEpoch.Ticks - resetHourUtc * TimeSpan.TicksPerHour) / (double)TimeSpan.TicksPerDay);

        /// <summary>Weeks run Monday to Sunday (1970-01-01 was a Thursday).</summary>
        public static long WeekNumber(long day) => (long)Math.Floor((day + 3) / 7.0);

        public static DateTime DayStart(long day, int resetHourUtc) =>
            new DateTime(DateTime.UnixEpoch.Ticks + day * TimeSpan.TicksPerDay + resetHourUtc * TimeSpan.TicksPerHour, DateTimeKind.Utc);

        public static PeriodicRewardStatus Evaluate(PeriodicRewardState state, PeriodicRewardTable table, DateTime trustedUtc, bool clockChanged)
        {
            long today = DayNumber(trustedUtc, table.ResetHourUtc), week = WeekNumber(today);
            bool claimedToday = state.LastDailyDay == today;
            bool continues = state.LastDailyDay == today - 1;
            int streakBefore = claimedToday || continues ? state.DailyStreak : 0;
            int dailyDay = claimedToday ? ((state.DailyStreak - 1) % PeriodicRewardTable.DailyCycleLength) + 1
                                        : (streakBefore % PeriodicRewardTable.DailyCycleLength) + 1;
            int streak = claimedToday ? state.DailyStreak : streakBefore;
            int weekClaims = state.WeekIndex == week ? state.WeekClaims : 0;
            bool weeklyClaimed = state.LastWeeklyWeek == week;
            bool weeklyAvailable = !weeklyClaimed && weekClaims >= table.WeeklyRequiredClaims;
            TimeSpan untilDay = DayStart(today + 1, table.ResetHourUtc) - trustedUtc;
            TimeSpan untilWeek = DayStart((week + 1) * 7 - 3, table.ResetHourUtc) - trustedUtc;
            return new PeriodicRewardStatus(clockChanged, !claimedToday, dailyDay, streak, table.Daily[dailyDay - 1], untilDay, claimedToday,
                weeklyAvailable, weeklyClaimed, weekClaims, table.WeeklyRequiredClaims, table.Weekly, untilWeek, today, week);
        }
    }
}
