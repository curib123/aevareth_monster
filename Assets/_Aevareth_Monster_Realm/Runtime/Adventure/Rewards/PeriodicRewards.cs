using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum PeriodicRewardKind { Daily, Weekly }

    /// <summary>What has been claimed so far (saved with the world progress).</summary>
    [Serializable]
    public sealed class PeriodicRewardState
    {
        /// <summary>Reset-day number of the last daily claim, or -1 when nothing was ever claimed.</summary>
        public long LastDailyDay = -1;
        /// <summary>Total daily claims carried forward from the saved daily reward cycle.</summary>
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
        /// <summary>Daily claims, counting today when already claimed.</summary>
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
            int claims = state.DailyStreak;
            int dailyDay = claimedToday ? (Math.Max(0, claims - 1) % PeriodicRewardTable.DailyCycleLength) + 1
                                        : (claims % PeriodicRewardTable.DailyCycleLength) + 1;
            int weekClaims = state.WeekIndex == week ? state.WeekClaims : 0;
            bool weeklyClaimed = state.LastWeeklyWeek == week;
            bool weeklyAvailable = !weeklyClaimed && weekClaims >= table.WeeklyRequiredClaims;
            TimeSpan untilDay = DayStart(today + 1, table.ResetHourUtc) - trustedUtc;
            TimeSpan untilWeek = DayStart((week + 1) * 7 - 3, table.ResetHourUtc) - trustedUtc;
            return new PeriodicRewardStatus(clockChanged, !claimedToday, dailyDay, claims, table.Daily[dailyDay - 1], untilDay, claimedToday,
                weeklyAvailable, weeklyClaimed, weekClaims, table.WeeklyRequiredClaims, table.Weekly, untilWeek, today, week);
        }
    }
}
