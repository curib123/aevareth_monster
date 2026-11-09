using System;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The shop, coin, inventory and reward numbers keep their intended shape (see docs/economy-balance.md).</summary>
    public sealed class EconomyBalanceTests
    {
        private string _folder, _path;
        private CommerceCatalog _catalog;

        [SetUp] public void SetUp()
        {
            _catalog = CommerceCatalog.Load();
            _folder = Path.Combine(Path.GetTempPath(), "AevarethEconomyTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        private static GameBalance Balance() => Resources.Load<GameBalance>(GameBalance.ResourcePath);
        private int Price(string id) => _catalog.FindItem(id).Price;

        private WorldSession Load(string inventory = "", int coins = 1000)
        {
            File.WriteAllText(_path, "{\"version\":13,\"coins\":" + coins + ",\"activeMonsterId\":\"m0\",\"capturedMonsterIds\":[]" + inventory + "}");
            return new WorldSession(_path);
        }

        [Test] public void RepeatPayoutsRiseWithTheDifficultyOfTheBattle()
        {
            var balance = Balance();
            Assert.That(balance.IsValid, Is.True);
            Assert.That(balance.RepeatWildCoins, Is.EqualTo(12));
            Assert.That(balance.RepeatTrainerCoins, Is.EqualTo(22));
            Assert.That(balance.RepeatBossCoins, Is.EqualTo(40));
            Assert.That(balance.RepeatTrainerCoins, Is.GreaterThanOrEqualTo(balance.RepeatWildCoins * 3 / 2));
            Assert.That(balance.RepeatBossCoins, Is.GreaterThanOrEqualTo(balance.RepeatWildCoins * 3));
            var broken = UnityEngine.Object.Instantiate(balance);
            try { broken.RepeatTrainerCoins = broken.RepeatWildCoins - 1; Assert.That(broken.IsValid, Is.False, "A trainer must never pay less than a wild monster."); }
            finally { UnityEngine.Object.DestroyImmediate(broken); }
        }

        [Test] public void EveryPriceIsReachableInAReasonableNumberOfWins()
        {
            int wild = Balance().RepeatWildCoins;
            foreach (var id in new[] { ItemIds.VitalDraught, ItemIds.PurifyingDraught, ItemIds.AegisTonic, ItemIds.SkillRenewalTonic, ItemIds.EmpowerTonic, ItemIds.WeakeningVial })
                Assert.That(Price(id), Is.LessThanOrEqualTo(wild * 3), id + ": everyday items cost at most three wild wins");
            foreach (var id in new[] { ItemIds.GreaterVitalDraught, ItemIds.RevivalDraught, ItemIds.SkillRenewalElixir, ItemIds.EmpowerElixir, ItemIds.WeakeningFlask })
                Assert.That(Price(id), Is.LessThanOrEqualTo(wild * 5), id + ": strong items cost at most five wild wins");
            foreach (var id in new[] { ItemIds.SupremeVitalDraught, ItemIds.RevivalPotion })
                Assert.That(Price(id), Is.LessThanOrEqualTo(wild * 10), id + ": premium items cost at most ten wild wins");
            Assert.That(Price(ItemIds.Prism(MapElement.Fire)), Is.EqualTo(Balance().PrismPrice));
        }

        [Test] public void TiersCostMoreThanTheirLesserVersionsAndRevivalCostsMoreThanTheSameHealing()
        {
            Assert.That(Price(ItemIds.VitalDraught), Is.LessThan(Price(ItemIds.GreaterVitalDraught)));
            Assert.That(Price(ItemIds.GreaterVitalDraught), Is.LessThan(Price(ItemIds.SupremeVitalDraught)));
            Assert.That(Price(ItemIds.RevivalDraught), Is.LessThan(Price(ItemIds.RevivalPotion)));
            Assert.That(Price(ItemIds.SkillRenewalTonic), Is.LessThan(Price(ItemIds.SkillRenewalElixir)));
            Assert.That(Price(ItemIds.RevivalDraught), Is.GreaterThan(Price(ItemIds.GreaterVitalDraught)), "Bringing a monster back costs more than the same 50% healing.");
            Assert.That(Price(ItemIds.RevivalPotion), Is.GreaterThan(Price(ItemIds.SupremeVitalDraught)), "Bringing a monster back costs more than the same 100% healing.");
            // Price per percent of HP stays close across the healing tiers (no tier is a bargain or a trap).
            double vital = Price(ItemIds.VitalDraught) / 25.0, greater = Price(ItemIds.GreaterVitalDraught) / 50.0, supreme = Price(ItemIds.SupremeVitalDraught) / 100.0;
            Assert.That(Math.Max(vital, Math.Max(greater, supreme)) / Math.Min(vital, Math.Min(greater, supreme)), Is.LessThan(1.2));
        }

        [Test] public void TheBagCarriesNinetyNineOfEachItemAndRefusesMoreWithoutTakingCoins()
        {
            Assert.That(Balance().MaxItemStack, Is.EqualTo(99));
            var session = Load(coins: 5000);
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.VitalDraught, 99, "fill"), Is.True, session.LastError);
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(99));
            int coins = session.Progress.Coins;
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.VitalDraught, 1, "over"), Is.False);
            Assert.That(session.LastError, Does.Contain("at most 99"));
            Assert.That(session.Progress.Coins, Is.EqualTo(coins), "A refused purchase costs nothing.");
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.GreaterVitalDraught, 1, "other"), Is.True, "The limit is per item.");
            Assert.That(new WorldSession(_path).Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(99));
        }

        [Test] public void OlderLargerStacksAreKeptAndStillUsableButCannotGrow()
        {
            var session = Load(",\"inventory\":[{\"itemId\":\"vital-draught\",\"count\":150}]");
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(150));
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.VitalDraught, 1, "grow"), Is.False);
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(150), "Nothing is taken from an older save.");
        }

        [Test] public void RewardsThatDoNotFitTheBagBecomeCoinsAtTheItemPrice()
        {
            var session = Load(",\"inventory\":[{\"itemId\":\"vital-draught\",\"count\":97}]", 0);
            var grant = typeof(WorldProgress).GetMethod("GrantRewardItem", BindingFlags.Instance | BindingFlags.NonPublic);
            grant.Invoke(session.Progress, new object[] { ItemIds.VitalDraught, 5 });
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(99), "Two fit.");
            Assert.That(session.Progress.Coins, Is.EqualTo(3 * Price(ItemIds.VitalDraught)), "Three convert to coins at the shop price.");
            grant.Invoke(session.Progress, new object[] { ItemIds.VitalDraught, 2 });
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(99));
            Assert.That(session.Progress.Coins, Is.EqualTo(5 * Price(ItemIds.VitalDraught)));
        }
    }
}
