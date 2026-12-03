using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Daily and weekly rewards and the protected clock that keeps them honest when the phone's date changes.</summary>
    public sealed class PeriodicRewardTests
    {
        private sealed class FakeTime : IRewardTimeSource
        {
            public DateTime Utc = new DateTime(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);   // a Monday
            public long Uptime = 3_600_000;
            public string Boot = "1";
            public DateTime UtcNow => Utc;
            public long MonotonicMilliseconds => Uptime;
            public string BootId => Boot;
            /// <summary>Real time passes: both the phone's clock and the device uptime advance.</summary>
            public void Pass(TimeSpan time) { Utc += time; Uptime += (long)time.TotalMilliseconds; }
            public void Restart(string boot = "2") { Boot = boot; Uptime = 60_000; }
        }

        private string _folder, _path;
        private PeriodicRewardTable _table;
        private FakeTime _time;

        [SetUp] public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethRewardTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
            _table = PeriodicRewardTable.CreateDefaults();
            _time = new FakeTime();
        }

        [TearDown] public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_table);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private WorldSession Session(string extra = "")
        {
            File.WriteAllText(_path, "{\"version\":14,\"coins\":0,\"activeMonsterId\":\"m0\",\"capturedMonsterIds\":[]" + extra + "}");
            return new WorldSession(_path) { RewardTimeSource = _time };
        }

        private bool ClaimDaily(WorldSession session, string id) => session.TryClaimPeriodicReward(PeriodicRewardKind.Daily, id, _table);
        private bool ClaimWeekly(WorldSession session, string id) => session.TryClaimPeriodicReward(PeriodicRewardKind.Weekly, id, _table);
        private PeriodicRewardStatus Status(WorldSession session) => session.GetPeriodicRewardStatus(_table);

        // ---------------------------------------------------------------- the protected clock

        [Test] public void FirstLaunchFollowsThePhoneAndRemembersIt()
        {
            var state = new TrustedClockState();
            var now = TrustedClock.Evaluate(state, _time, out bool changed);
            Assert.That(now, Is.EqualTo(_time.Utc));
            Assert.That(changed, Is.False);
            Assert.That(state.HasAnchor, Is.True);
        }

        [Test] public void MovingThePhoneClockBackDuringPlayChangesNothing()
        {
            var state = new TrustedClockState();
            var start = TrustedClock.Evaluate(state, _time, out _);
            _time.Utc -= TimeSpan.FromDays(3);     // the player sets the date back; uptime is unaffected
            _time.Uptime += 60 * 60 * 1000;        // one real hour passes
            var now = TrustedClock.Evaluate(state, _time, out bool changed);
            Assert.That(now, Is.EqualTo(start + TimeSpan.FromHours(1)));
            Assert.That(changed, Is.True, "The game notices the phone disagrees with its own clock.");
        }

        [Test] public void MovingThePhoneClockForwardDuringPlayIsIgnored()
        {
            var state = new TrustedClockState();
            var start = TrustedClock.Evaluate(state, _time, out _);
            _time.Utc += TimeSpan.FromDays(2);
            _time.Uptime += 30 * 60 * 1000;
            var now = TrustedClock.Evaluate(state, _time, out bool changed);
            Assert.That(now, Is.EqualTo(start + TimeSpan.FromMinutes(30)));
            Assert.That(changed, Is.True);
        }

        [Test] public void NormalPlayNeverLooksLikeTampering()
        {
            var state = new TrustedClockState();
            TrustedClock.Evaluate(state, _time, out _);
            for (int i = 0; i < 50; i++)
            {
                _time.Pass(TimeSpan.FromMinutes(37));
                TrustedClock.Evaluate(state, _time, out bool changed);
                Assert.That(changed, Is.False);
            }
        }

        [Test] public void AfterARestartTheDateIsNeverEarlierThanTheLatestTimeSeen()
        {
            var state = new TrustedClockState();
            var seen = TrustedClock.Evaluate(state, _time, out _);
            _time.Restart();
            _time.Utc = seen - TimeSpan.FromDays(10);   // restarted with the date set back
            var now = TrustedClock.Evaluate(state, _time, out bool changed);
            Assert.That(now, Is.EqualTo(seen), "Trusted time stays at the latest time already seen.");
            Assert.That(changed, Is.True);
            _time.Pass(TimeSpan.FromHours(2));
            Assert.That(TrustedClock.Evaluate(state, _time, out _), Is.EqualTo(seen + TimeSpan.FromHours(2)), "It then moves on with real time only.");
        }

        [Test] public void AfterAnHonestRestartTheDateIsUsedAgain()
        {
            var state = new TrustedClockState();
            TrustedClock.Evaluate(state, _time, out _);
            _time.Restart();
            _time.Utc += TimeSpan.FromDays(1) + TimeSpan.FromHours(3);   // the phone really was off for a day
            _time.Uptime = 3 * 60 * 60 * 1000;                           // and has been on longer than at the last check
            var now = TrustedClock.Evaluate(state, _time, out bool changed);
            Assert.That(now, Is.EqualTo(_time.Utc));
            Assert.That(changed, Is.False);
        }

        [Test] public void WithoutABootIdARestartIsStillDetectedWhenUptimeGoesBackwards()
        {
            _time.Boot = string.Empty;
            var state = new TrustedClockState();
            TrustedClock.Evaluate(state, _time, out _);
            _time.Utc += TimeSpan.FromDays(1);
            _time.Uptime = 30_000;   // smaller than before: the device restarted
            Assert.That(TrustedClock.Evaluate(state, _time, out _), Is.EqualTo(_time.Utc));
        }

        // ---------------------------------------------------------------- the rules

        [Test] public void DaysAndWeeksFollowTheResetScheduleAndMondayStartsTheWeek()
        {
            var monday = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc);
            long day = PeriodicRewardRules.DayNumber(monday, 0);
            Assert.That(PeriodicRewardRules.DayNumber(monday.AddHours(23), 0), Is.EqualTo(day));
            Assert.That(PeriodicRewardRules.DayNumber(monday.AddDays(1), 0), Is.EqualTo(day + 1));
            Assert.That(PeriodicRewardRules.DayNumber(monday.AddHours(3), 4), Is.EqualTo(day - 1), "Before the 04:00 reset it is still yesterday.");
            Assert.That(PeriodicRewardRules.WeekNumber(day), Is.EqualTo(PeriodicRewardRules.WeekNumber(day + 6)), "Monday to Sunday is one week.");
            Assert.That(PeriodicRewardRules.WeekNumber(day + 7), Is.EqualTo(PeriodicRewardRules.WeekNumber(day) + 1));
            Assert.That(PeriodicRewardRules.WeekNumber(day - 1), Is.EqualTo(PeriodicRewardRules.WeekNumber(day) - 1), "Sunday belongs to the week before.");
        }

        [Test] public void DefaultTableIsCompleteAndItsItemsExistInTheShop()
        {
            Assert.That(_table.IsValid, Is.True);
            Assert.That(_table.Daily.Length, Is.EqualTo(7));
            var catalog = CommerceCatalog.Load();
            foreach (var reward in _table.Daily.Concat(new[] { _table.Weekly }).Where(reward => reward.HasItem))
                Assert.That(catalog.FindItem(reward.ItemId), Is.Not.Null, reward.ItemId);
            Assert.That(_table.Daily[0].ItemId, Is.EqualTo(ItemIds.GrowthBerry));
            Assert.That(_table.Daily[3].ItemId, Is.EqualTo(WayfarerDrawCatalog.DrawTicketId));
            var rewards = _table.Daily.Concat(new[] { _table.Weekly }).ToArray();
            Assert.That(rewards.Where(reward => reward.ItemId == ItemIds.GrowthBerry).Sum(reward => reward.ItemCount), Is.EqualTo(1));
            Assert.That(rewards.Where(reward => reward.ItemId == WayfarerDrawCatalog.DrawTicketId).Sum(reward => reward.ItemCount), Is.EqualTo(1));

            // The regular gifts retain their original value range alongside the authored Berry and Draw Ticket.
            int regularValue = rewards.Sum(reward => reward.Coins);
            foreach (var reward in rewards.Where(reward => reward.HasItem &&
                reward.ItemId != ItemIds.GrowthBerry && reward.ItemId != WayfarerDrawCatalog.DrawTicketId))
                regularValue += catalog.FindItem(reward.ItemId).Price * reward.ItemCount;
            int wild = Resources.Load<GameBalance>(GameBalance.ResourcePath).RepeatWildCoins;
            Assert.That(regularValue, Is.InRange(wild * 15, wild * 35));
        }

        // ---------------------------------------------------------------- claims

        [Test] public void DailyRewardIsClaimedOnceAndPaidThroughTheSavedTransaction()
        {
            var session = Session();
            Assert.That(Status(session).DailyAvailable, Is.True);
            Assert.That(Status(session).DailyDay, Is.EqualTo(1));
            Assert.That(ClaimDaily(session, "d1"), Is.True, session.LastError);
            Assert.That(session.Progress.Coins, Is.EqualTo(20));
            Assert.That(Status(session).DailyAvailable, Is.False);
            Assert.That(Status(session).DailyClaimedToday, Is.True);
            Assert.That(ClaimDaily(session, "d1-again"), Is.False, "A second tap with a new confirmation is refused.");
            Assert.That(session.Progress.Coins, Is.EqualTo(20));
            Assert.That(ClaimDaily(session, "d1"), Is.True, "Retrying the confirmed claim is harmless.");
            Assert.That(session.Progress.Coins, Is.EqualTo(20), "...and pays nothing more.");
            var reloaded = new WorldSession(_path) { RewardTimeSource = _time };
            Assert.That(reloaded.Progress.Coins, Is.EqualTo(20));
            Assert.That(reloaded.GetPeriodicRewardStatus(_table).DailyAvailable, Is.False, "The claim survives a restart of the game.");
        }

        [Test] public void MissedDaysPreserveTheNextGiftAcrossReload()
        {
            var session = Session();
            for (int day = 1; day <= 3; day++)
            {
                Assert.That(Status(session).DailyDay, Is.EqualTo(day));
                Assert.That(ClaimDaily(session, "run-" + day), Is.True, session.LastError);
                _time.Pass(TimeSpan.FromHours(24));
            }
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1), "Day 2 was a Vital Draught.");
            Assert.That(session.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)), Is.EqualTo(1), "Day 3 was a Grass Prism.");
            Assert.That(Status(session).DailyDay, Is.EqualTo(4));
            Assert.That(Status(session).DailyStreak, Is.EqualTo(3));
            _time.Pass(TimeSpan.FromDays(10));
            session = new WorldSession(_path) { RewardTimeSource = _time };
            Assert.That(Status(session).DailyDay, Is.EqualTo(4));
            Assert.That(Status(session).DailyStreak, Is.EqualTo(3));
            Assert.That(ClaimDaily(session, "return"), Is.True, session.LastError);
            Assert.That(session.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(1));
            Assert.That(ClaimDaily(session, "extra"), Is.False);
        }

        [Test] public void TheSeventhDayPaysTheBigGiftAndTheCycleRepeats()
        {
            var session = Session();
            for (int day = 1; day <= 7; day++) { Assert.That(ClaimDaily(session, "cycle-" + day), Is.True, session.LastError); _time.Pass(TimeSpan.FromHours(24)); }
            Assert.That(session.Progress.GetItemCount(ItemIds.RevivalDraught), Is.EqualTo(1));
            Assert.That(Status(session).DailyDay, Is.EqualTo(1), "Day eight is day one of the next cycle.");
            Assert.That(Status(session).DailyStreak, Is.EqualTo(7));
        }

        [Test] public void TheWeeklyChestNeedsFiveDailyClaimsAndOpensOncePerWeek()
        {
            var session = Session();   // Monday 12:00
            for (int day = 0; day < 4; day++) { Assert.That(ClaimDaily(session, "w-" + day), Is.True, session.LastError); _time.Pass(TimeSpan.FromHours(24)); }
            Assert.That(Status(session).WeeklyAvailable, Is.False);
            Assert.That(ClaimWeekly(session, "early"), Is.False);
            Assert.That(session.LastError, Does.Contain("5"));
            Assert.That(ClaimDaily(session, "w-4"), Is.True);
            Assert.That(Status(session).WeekClaims, Is.EqualTo(5));
            Assert.That(Status(session).WeeklyAvailable, Is.True);
            int coins = session.Progress.Coins;
            Assert.That(ClaimWeekly(session, "chest"), Is.True, session.LastError);
            Assert.That(session.Progress.Coins, Is.EqualTo(coins + 50));
            Assert.That(session.Progress.GetItemCount(ItemIds.AegisTonic), Is.EqualTo(1));
            Assert.That(ClaimWeekly(session, "chest-2"), Is.False, "Only one chest per week.");
            _time.Pass(TimeSpan.FromHours(24 * 3));   // next Monday: a new week
            Assert.That(Status(session).WeekClaims, Is.Zero);
            Assert.That(Status(session).WeeklyClaimed, Is.False);
        }

        [Test] public void MovingThePhoneClockBackNeverGrantsAnotherClaim()
        {
            var session = Session();
            Assert.That(ClaimDaily(session, "once"), Is.True);
            _time.Utc -= TimeSpan.FromDays(5);
            _time.Uptime += 120_000;
            Assert.That(Status(session).DailyAvailable, Is.False);
            Assert.That(Status(session).DeviceClockChanged, Is.True);
            Assert.That(ClaimDaily(session, "twice"), Is.False);
            // Even a restart with the date moved back cannot reopen a claimed day.
            var reloaded = new WorldSession(_path) { RewardTimeSource = _time };
            _time.Restart();
            Assert.That(reloaded.GetPeriodicRewardStatus(_table).DailyAvailable, Is.False);
            Assert.That(reloaded.TryClaimPeriodicReward(PeriodicRewardKind.Daily, "thrice", _table), Is.False);
            Assert.That(reloaded.Progress.Coins, Is.EqualTo(20));
        }

        [Test] public void MovingThePhoneClockForwardWhileTheDeviceStaysOnGrantsNothing()
        {
            var session = Session();
            Assert.That(ClaimDaily(session, "today"), Is.True);
            _time.Utc += TimeSpan.FromDays(3);   // uptime unchanged apart from a minute of real time
            _time.Uptime += 60_000;
            Assert.That(Status(session).DailyAvailable, Is.False);
            Assert.That(ClaimDaily(session, "skipahead"), Is.False);
            // The same holds after relaunching the game without restarting the phone.
            var relaunched = new WorldSession(_path) { RewardTimeSource = _time };
            Assert.That(relaunched.GetPeriodicRewardStatus(_table).DailyAvailable, Is.False);
            Assert.That(relaunched.Progress.Coins, Is.EqualTo(20));
        }

        [Test] public void ARealDayPassingAfterARestartIsHonoured()
        {
            var session = Session();
            Assert.That(ClaimDaily(session, "today"), Is.True);
            _time.Restart();
            _time.Utc += TimeSpan.FromHours(30);
            var after = new WorldSession(_path) { RewardTimeSource = _time };
            Assert.That(after.GetPeriodicRewardStatus(_table).DailyAvailable, Is.True);
            Assert.That(after.TryClaimPeriodicReward(PeriodicRewardKind.Daily, "tomorrow", _table), Is.True, after.LastError);
            Assert.That(after.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1));
        }

        [Test] public void GiftsThatDoNotFitTheBagBecomeCoins()
        {
            var session = Session(",\"inventory\":[{\"itemId\":\"vital-draught\",\"count\":99}]");
            Assert.That(ClaimDaily(session, "d1"), Is.True);
            _time.Pass(TimeSpan.FromHours(24));
            int coins = session.Progress.Coins;
            Assert.That(ClaimDaily(session, "d2"), Is.True, session.LastError);
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(99));
            Assert.That(session.Progress.Coins, Is.EqualTo(coins + CommerceCatalog.Load().FindItem(ItemIds.VitalDraught).Price));
        }

        [Test] public void OlderSavesWithoutTheRewardsBlockStartWithNothingClaimed()
        {
            var session = Session();
            Assert.That(Status(session).DailyAvailable, Is.True);
            Assert.That(Status(session).DailyStreak, Is.Zero);
            Assert.That(Status(session).WeekClaims, Is.Zero);
            Assert.That(Status(session).WeeklyAvailable, Is.False);
        }

        [Test] public void ACorruptedRewardsBlockIsRejectedWithoutDamagingTheSave()
        {
            File.WriteAllText(_path, "{\"version\":14,\"coins\":5,\"periodicRewards\":{\"version\":1,\"lastDailyDay\":-9,\"dailyStreak\":1}}");
            string before = File.ReadAllText(_path);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before), "The original document is preserved.");
        }
    }
}
