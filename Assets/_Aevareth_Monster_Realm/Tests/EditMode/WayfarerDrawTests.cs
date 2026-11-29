using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class WayfarerDrawTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory, _path;
        private FakeTime _time;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "AevarethDrawTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world.json");
            _time = new FakeTime();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets) UnityEngine.Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [TestCase(DrawMode.Item, 8, 1, "50,25,15,8,2")]
        [TestCase(DrawMode.Monster, 12, 1, "80,20")]
        [TestCase(DrawMode.Mixed, 10, 1, "42,24,12,3,15,4")]
        [TestCase(DrawMode.DailySpin, 0, 0, "55,30,12,3")]
        [TestCase(DrawMode.WeeklySpecial, 0, 0, "35,25,20,15,5")]
        public void DrawTablePinsCostsWeightsAndGuaranteedReward(DrawMode mode, int crystals, int tickets, string weights)
        {
            var catalog = WayfarerDrawCatalog.Load();
            Assert.That(catalog.IsValid, Is.True);
            var pool = catalog.Find(mode);
            Assert.That(pool.CrystalCost, Is.EqualTo(crystals));
            Assert.That(pool.TicketCost, Is.EqualTo(tickets));
            Assert.That(string.Join(",", pool.Entries.Select(entry => entry.Weight)), Is.EqualTo(weights));
            Assert.That(pool.MinimumReward, Is.Not.Empty);
            Assert.That(pool.Entries.Count(entry => entry.Kind == DrawRewardKind.Companion),
                Is.EqualTo(mode == DrawMode.Monster || mode == DrawMode.Mixed ? 1 : 0));
            if (mode == DrawMode.Monster || mode == DrawMode.Mixed || mode == DrawMode.WeeklySpecial)
                Assert.That(pool.Entries.Single(entry => entry.Kind == DrawRewardKind.Coins).Amount, Is.EqualTo(160));
        }

        [Test]
        public void ConfirmedDrawChargesOnceAndReloadReturnsTheSamePrize()
        {
            var world = Session(PaidSeed(roll => roll < 50), crystals: 20);
            string initial = File.ReadAllText(_path);
            var progress = world.Progress;
            var quote = Quote(world, DrawMode.Item, DrawPayment.Crystals);
            Assert.That(quote.Available, Is.True, quote.Error);
            Assert.That(quote.Cost, Is.EqualTo(8));
            Assert.That(quote.Odds.Sum(odds => odds.WeightPercent), Is.EqualTo(100));
            Quote(world, DrawMode.Mixed, DrawPayment.Ticket);
            Assert.That(world.Progress, Is.SameAs(progress));
            Assert.That(progress.Crystals, Is.EqualTo(20));
            Assert.That(progress.Coins, Is.Zero);
            Assert.That(progress.GetItemCount(ItemIds.GrowthBerry), Is.Zero);
            Assert.That(progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.Zero);
            Assert.That(progress.CapturedMonsterIds, Is.Empty);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(initial));

            Assert.That(Draw(world, DrawMode.Item, DrawPayment.Crystals, "item-draw", out var reward), Is.True, world.LastError);
            Assert.That(reward.ItemId, Is.EqualTo("growth-berry"));
            Assert.That(reward.ItemCount, Is.EqualTo(2));
            Assert.That(reward, Is.EqualTo(quote.Odds[0].Preview), "Quoting cannot advance the paid sequence.");
            var reopened = Reopen();
            Assert.That(Draw(reopened, DrawMode.Item, DrawPayment.Crystals, "item-draw", out var retry), Is.True, reopened.LastError);
            Assert.That(retry, Is.EqualTo(reward));
            Assert.That(reopened.Progress.Crystals, Is.EqualTo(12));
            Assert.That(reopened.Progress.GetItemCount(reward.ItemId), Is.EqualTo(2));
            Assert.That(Draw(reopened, DrawMode.Mixed, DrawPayment.Crystals, "item-draw", out _), Is.False);
            Assert.That(reopened.LastError, Does.Contain("another transaction"));
        }

        [Test]
        public void FailedSaveCannotPublishARewardChargeATicketOrMoveTheRandomSequence()
        {
            var world = Session(PaidSeed(roll => roll >= 75 && roll < 90), tickets: 1);
            var previous = world.Progress;
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(Draw(world, DrawMode.Item, DrawPayment.Ticket, "failed", out var failed), Is.False);
            Assert.That(failed.Tickets, Is.Zero);
            Assert.That(world.Progress, Is.SameAs(previous));
            Assert.That(world.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(1));
            Directory.Delete(_path);

            Assert.That(Draw(world, DrawMode.Item, DrawPayment.Ticket, "retry", out var reward), Is.True, world.LastError);
            Assert.That(reward.Tickets, Is.EqualTo(1), "The saved sequence still hits its original ticket outcome.");
            Assert.That(reward.ItemId, Is.Empty);
            Assert.That(world.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(1));
            Assert.That(Draw(Reopen(), DrawMode.Item, DrawPayment.Ticket, "retry", out var receipt), Is.True);
            Assert.That(receipt, Is.EqualTo(reward));
        }

        [Test]
        public void MonsterDrawUsesUnownedWildSpeciesThenDisablesWithoutChargingTheExhaustedPool()
        {
            int seed = Enumerable.Range(1, 1000).First(value => PaidRoll(value, 0) < 80 && PaidRoll(value, 1) < 80);
            var world = Session(seed, crystals: 24);
            var early = Monster("open-common");
            var locked = Monster("locked-common");
            var secret = Monster("secret-common", MonsterAcquisitionMethods.SecretEncounter);
            var removed = Monster("retired-species");
            removed.IsRetired = true;
            var maps = new[] { Map("open-world", early, secret, removed), Map("locked-world", locked) };
            maps[1].RequiredWorldId = maps[0].Id;
            var roster = new[] { early, locked, secret, removed };

            Assert.That(world.TryDraw(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, roster, "monster-one", out var first),
                Is.True, world.LastError);
            Assert.That(first.MonsterId, Is.EqualTo(early.Id));
            Assert.That(first.MonsterLevel, Is.EqualTo(1));
            Assert.That(world.Progress.GetMonsterHp(early), Is.EqualTo(world.Progress.GetMonsterStats(early).MaxHp));
            Assert.That(world.Progress.HasSeenMonster(early.Id), Is.True);
            var quote = world.GetDrawQuote(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, roster);
            var exhausted = quote.Odds.Single(row => row.Kind == DrawRewardKind.Companion);
            Assert.That(quote.Available, Is.False);
            Assert.That(quote.Error, Does.Contain("No unowned Wild"));
            Assert.That(exhausted.EligibleMonsters, Is.Empty);
            Assert.That(exhausted.Preview.Coins, Is.Zero);
            Assert.That(exhausted.WeightPercent, Is.EqualTo(80));
            string saved = File.ReadAllText(_path);
            Assert.That(world.TryDraw(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, roster, "monster-two", out var second),
                Is.False);
            Assert.That(second.MonsterId, Is.Null.Or.Empty);
            Assert.That(second.Coins, Is.Zero);
            Assert.That(world.Progress.Crystals, Is.EqualTo(12));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(world.Progress.CapturedMonsterIds, Is.EqualTo(new[] { early.Id }));
            Assert.That(world.GetDrawQuote(DrawMode.Item, DrawPayment.Crystals, "starter", maps, roster).Available, Is.True);
            Assert.That(world.GetDrawQuote(DrawMode.Mixed, DrawPayment.Crystals, "starter", maps, roster).Available, Is.True);
            Assert.That(world.TryDraw(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, roster, "monster-one", out var retry), Is.True);
            Assert.That(retry, Is.EqualTo(first), "A receipt remains retryable after its award exhausts the pool.");
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }

        [Test]
        public void MonsterQuoteListsEligibleCandidatesWithoutAwardingOrPromisingFallbackCoins()
        {
            var world = Session(49, crystals: 24);
            var commonB = Monster("common-b");
            var commonA = Monster("common-a");
            var retired = Monster("retired-common");
            retired.IsRetired = true;
            var secret = Monster("secret", MonsterAcquisitionMethods.SecretEncounter);
            var divine = Monster("divine-wild-flags", MonsterAcquisitionMethods.WildEncounter);
            divine.Kind = MonsterKind.Divine;
            var locked = Monster("locked");
            var maps = new[] { Map("open-world", commonB, commonA, retired, secret, divine), Map("locked-world", locked) };
            maps[1].RequiredWorldId = maps[0].Id;
            var roster = new[] { commonB, retired, locked, secret, commonA, divine };
            string initial = File.ReadAllText(_path);
            var quote = world.GetDrawQuote(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, roster);
            var commons = quote.Odds.Single(row => row.Kind == DrawRewardKind.Companion);

            Assert.That(commons.EligibleMonsters.Select(monster => monster.Id), Is.EqualTo(new[] { commonA.Id, commonB.Id }));
            Assert.That(commons.WeightPercent / commons.EligibleMonsters.Count, Is.EqualTo(40));
            Assert.That(commons.Label, Does.Contain("2 available").And.Not.Contain("Coins"));
            Assert.That(commons.Preview.Coins, Is.Zero);
            Assert.That(commons.Preview.MonsterId, Is.Empty, "A preview never chooses a monster in advance.");
            var coins = quote.Odds.Single(row => row.Kind == DrawRewardKind.Coins);
            Assert.That(coins.EligibleMonsters, Is.Empty);
            Assert.That(coins.Preview.Coins, Is.EqualTo(160));
            Assert.That(world.Progress.CapturedMonsterIds, Is.Empty);
            Assert.That(world.Progress.Crystals, Is.EqualTo(24));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(initial));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void ItemOverflowUsesTheCanonicalCoinValueAndReportsTheActualGrant(int room)
        {
            var item = CommerceCatalog.Load().FindItem("growth-berry");
            Assert.That(item, Is.Not.Null, "Growth Berry is in the shipped item catalogue.");
            var world = Session(PaidSeed(roll => roll < 50), crystals: 8, berries: GameBalance.Current.MaxItemStack - room);
            var quote = Quote(world, DrawMode.Item, DrawPayment.Crystals);
            Assert.That(quote.Odds[0].Label, Does.Contain((2 - room) * item.Price + " Coins"));
            Assert.That(quote.Odds[0].Kind, Is.EqualTo(DrawRewardKind.Item));
            Assert.That(quote.Odds[0].EligibleMonsters, Is.Empty);
            Assert.That(quote.Odds[0].Preview.ItemCount, Is.EqualTo(room));
            Assert.That(Draw(world, DrawMode.Item, DrawPayment.Crystals, "overflow", out var reward), Is.True, world.LastError);
            Assert.That(reward.ItemId, Is.EqualTo(room > 0 ? item.Id : string.Empty));
            Assert.That(reward.ItemCount, Is.EqualTo(room));
            Assert.That(reward.Coins, Is.EqualTo((2 - room) * item.Price));
            Assert.That(reward, Is.EqualTo(quote.Odds[0].Preview));
            Assert.That(Reopen().Progress.GetItemCount(item.Id), Is.EqualTo(GameBalance.Current.MaxItemStack));
        }

        [TestCase(DrawPayment.Ticket)]
        [TestCase(DrawPayment.Crystals)]
        public void TicketPreviewAccountsForTheSelectedPaymentBeforeBagOverflow(DrawPayment payment)
        {
            var world = Session(PaidSeed(roll => roll >= 75 && roll < 90), crystals: 8, tickets: GameBalance.Current.MaxItemStack);
            var quote = Quote(world, DrawMode.Item, payment);
            var preview = quote.Odds.Single(row => row.Kind == DrawRewardKind.Tickets).Preview;
            int price = CommerceCatalog.Load().FindItem(WayfarerDrawCatalog.DrawTicketId).Price;
            Assert.That(preview.Tickets, Is.EqualTo(payment == DrawPayment.Ticket ? 1 : 0));
            Assert.That(preview.Coins, Is.EqualTo(payment == DrawPayment.Ticket ? 0 : price));
            Assert.That(world.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(GameBalance.Current.MaxItemStack));
            Assert.That(Draw(world, DrawMode.Item, payment, "ticket-preview", out var reward), Is.True, world.LastError);
            Assert.That(reward, Is.EqualTo(preview));
        }

        [Test]
        public void MixedCompensationPreviewReportsOnlyTheCoinsThatFit()
        {
            var world = Session(PaidSeed(roll => roll >= 81 && roll < 96), crystals: 12, coins: int.MaxValue - 2);
            var quote = Quote(world, DrawMode.Mixed, DrawPayment.Crystals);
            var preview = quote.Odds.Single(row => row.Kind == DrawRewardKind.Companion).Preview;
            Assert.That(preview.Coins, Is.EqualTo(2));
            Assert.That(Draw(world, DrawMode.Mixed, DrawPayment.Crystals, "coin-cap-preview", out var reward), Is.True, world.LastError);
            Assert.That(reward, Is.EqualTo(preview));
            Assert.That(world.Progress.Coins, Is.EqualTo(int.MaxValue));
        }

        [TestCase(DrawPayment.Ticket)]
        [TestCase(DrawPayment.Crystals)]
        public void DivineOnlyHabitatDisablesMonsterDrawAndPreservesTheSelectedPayment(DrawPayment payment)
        {
            var world = Session(49, crystals: 24, tickets: 2);
            var divine = Monster("divine-only", MonsterAcquisitionMethods.Legacy);
            divine.Kind = MonsterKind.Divine;
            var roster = new[] { divine };
            var maps = new[] { Map("open-world", divine) };
            string saved = File.ReadAllText(_path);
            Assert.That(world.GetDrawQuote(DrawMode.Monster, payment, "starter", maps, roster).Available, Is.False);
            Assert.That(world.TryDraw(DrawMode.Monster, payment, "starter", maps, roster, "no-wild", out _), Is.False);
            Assert.That(world.Progress.Crystals, Is.EqualTo(24));
            Assert.That(world.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(2));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(world.GetDrawQuote(DrawMode.Item, payment, "starter", maps, roster).Available, Is.True);
            Assert.That(world.GetDrawQuote(DrawMode.Mixed, payment, "starter", maps, roster).Available, Is.True);
        }

        [Test]
        public void DailyAndWeeklyDrawsUseProtectedPeriodsWithoutReplacingExistingRewards()
        {
            var world = Session(49);
            Assert.That(Quote(world, DrawMode.WeeklySpecial, DrawPayment.Free).Available, Is.False);
            Assert.That(Draw(world, DrawMode.DailySpin, DrawPayment.Free, "monday-spin", out var spin), Is.True, world.LastError);
            Assert.That(world.GetPeriodicRewardStatus().DailyAvailable, Is.True, "Spin keeps the existing daily gift available.");
            var reopened = Reopen();
            _time.Utc = _time.Utc.AddDays(3);
            Assert.That(Quote(reopened, DrawMode.DailySpin, DrawPayment.Free).Available, Is.False, "The phone's date cannot bypass a spin claim.");
            Assert.That(Draw(reopened, DrawMode.DailySpin, DrawPayment.Free, "monday-spin", out var retry), Is.True);
            Assert.That(retry, Is.EqualTo(spin));
            Assert.That(Draw(reopened, DrawMode.DailySpin, DrawPayment.Free, "duplicate", out _), Is.False);
            _time.Utc = _time.Utc.AddDays(-3);

            for (int day = 0; day < 5; day++)
            {
                Assert.That(reopened.TryClaimPeriodicReward(PeriodicRewardKind.Daily, "daily-" + day), Is.True, reopened.LastError);
                if (day < 4) _time.PassDay();
            }
            var weekly = Quote(reopened, DrawMode.WeeklySpecial, DrawPayment.Free);
            Assert.That(weekly.Available, Is.True, weekly.Error);
            Assert.That(weekly.WeeklyProgress, Is.EqualTo(5));
            Assert.That(Draw(reopened, DrawMode.WeeklySpecial, DrawPayment.Free, "weekly-draw", out _), Is.True, reopened.LastError);
            Assert.That(reopened.GetPeriodicRewardStatus().WeeklyAvailable, Is.True, "Special draw keeps the existing weekly chest available.");
            Assert.That(Draw(Reopen(), DrawMode.WeeklySpecial, DrawPayment.Free, "repeat-weekly", out _), Is.False);
            _time.PassDay();
            Assert.That(Quote(Reopen(), DrawMode.DailySpin, DrawPayment.Free).Available, Is.True);
        }

        private WorldSession Session(int seed, int crystals = 0, int tickets = 0, int berries = 0, int coins = 0)
        {
            File.WriteAllText(_path, "{\"version\":15,\"skillSeed\":" + seed + ",\"crystals\":" + crystals + ",\"coins\":" + coins +
                ",\"inventory\":[{\"itemId\":\"draw-ticket\",\"count\":" + tickets + "},{\"itemId\":\"growth-berry\",\"count\":" + berries + "}]}");
            return Reopen();
        }

        private WorldSession Reopen() => new WorldSession(_path) { RewardTimeSource = _time };
        private static DrawQuote Quote(WorldSession world, DrawMode mode, DrawPayment payment) => world.GetDrawQuote(mode, payment, "starter", null, null);
        private static bool Draw(WorldSession world, DrawMode mode, DrawPayment payment, string token, out DrawResult reward) =>
            world.TryDraw(mode, payment, "starter", null, null, token, out reward);

        private static int PaidSeed(Func<int, bool> accepts) => Enumerable.Range(1, 1000).First(seed => accepts(PaidRoll(seed, 0)));
        private static int PaidRoll(int seed, int sequence) => new System.Random(SkillLearning.Seed(seed, "draw:v1:paid:" + sequence)).Next(100);

        private MonsterDefinition Monster(string id, MonsterAcquisitionMethods acquisition = MonsterAcquisitionMethods.Legacy)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = id;
            monster.AcquisitionMethods = acquisition;
            return monster;
        }

        private MapDefinition Map(string id, params MonsterDefinition[] monsters)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map);
            map.Id = id;
            map.EncounterPool = monsters;
            return map;
        }

        private sealed class FakeTime : IRewardTimeSource
        {
            public DateTime Utc = new DateTime(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);
            private long _uptime = 3_600_000;
            public DateTime UtcNow => Utc;
            public long MonotonicMilliseconds => _uptime;
            public string BootId => "draw-test";
            public void PassDay() { Utc = Utc.AddDays(1); _uptime += 86_400_000; }
        }
    }
}
