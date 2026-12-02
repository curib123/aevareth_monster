using System;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CampaignBalanceTests
    {
        [Test]
        public void EveryCampaignChapterAdvancesTowardTheFinalLevelCap()
        {
            var rules = GameBalance.Current;
            Assert.That(rules.CampaignMinimumLevels, Has.Length.EqualTo(24));
            Assert.That(rules.CampaignMaximumLevels, Has.Length.EqualTo(24));
            for (int chapter = 1; chapter <= 24; chapter++)
            {
                int expected = 12 + (int)Math.Round(88.0 * (chapter - 1) / 23, MidpointRounding.AwayFromZero);
                int boss = rules.CampaignBossLevel(chapter);
                Assert.That(boss, Is.EqualTo(expected), "Chapter " + chapter);
                for (int offset = 0; offset <= 60; offset++)
                {
                    Assert.That(rules.CampaignEncounterLevel(chapter, NodeTrigger.Wild, offset), Is.InRange(1, boss - 3));
                    Assert.That(rules.CampaignEncounterLevel(chapter, NodeTrigger.Trainer, offset), Is.InRange(1, boss - 1));
                    Assert.That(rules.CampaignEncounterLevel(chapter, NodeTrigger.Trainer, offset, true), Is.InRange(1, Math.Min(100, boss + 2)));
                }
            }
            Assert.That(rules.CampaignMaximum(9), Is.LessThan(rules.CampaignMaximum(10)));
            Assert.That(rules.CampaignMaximum(22), Is.LessThan(100));
            Assert.That(rules.CampaignMaximum(23), Is.EqualTo(100));
        }

        [Test]
        public void AuthoredMapsAndEveryTrainerMemberUseTheFullAtlasCurve()
        {
            var catalog = RealmAdventureCatalog.Load();
            Assert.That(catalog, Is.Not.Null);
            var maps = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            Assert.That(maps, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            for (int index = 0; index < maps.Length; index++)
            {
                var map = maps[index];
                int boss = GameBalance.Current.CampaignBossLevel(index + 1);
                Assert.That(map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId).Level, Is.EqualTo(boss), map.Id);
                foreach (var node in map.Nodes.Where(CampaignLevels.IsCampaignBattle))
                {
                    Assert.That(node.Level, Is.EqualTo(CampaignLevels.For(map, node, catalog)), map.Id + "/" + node.Id);
                    Assert.That(node.HasValidWildFormConfiguration, Is.True, map.Id + "/" + node.Id);
                    if (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss)
                        Assert.That(node.TryGetTrainerTeam(out _, out string error), Is.True, map.Id + "/" + node.Id + ": " + error);
                    if (index == 0) continue; // Keep the opening tutorial's trained reserves and its later return duel.
                    int maximum = Math.Min(100, boss + (node.Trigger == NodeTrigger.Boss ? 0 : node.PostgameRole == PostgameTrainerRole.Elite ? 2 : -1));
                    foreach (var member in node.TrainerTeam)
                        Assert.That(member.Level, Is.InRange(1, maximum), map.Id + "/" + node.Id + "/" + member.Monster.Id);
                }
                var copy = Object.Instantiate(map);
                try { Assert.That(CampaignLevels.Apply(copy, catalog), Is.False, "Retuning should be idempotent: " + map.Id); }
                finally { Object.DestroyImmediate(copy); }
            }
        }

        [Test]
        public void RepeatAndOrdinaryFirstWinCoinsScaleWithCampaignChapter()
        {
            var rules = GameBalance.Current;
            for (int chapter = 1; chapter <= 24; chapter++)
            {
                Assert.That(rules.CampaignCoins(chapter, NodeTrigger.Wild), Is.EqualTo(12 + 2 * (chapter - 1)));
                Assert.That(rules.CampaignCoins(chapter, NodeTrigger.Trainer), Is.EqualTo(22 + 4 * (chapter - 1)));
                Assert.That(rules.CampaignCoins(chapter, NodeTrigger.Boss), Is.EqualTo(40 + 8 * (chapter - 1)));
            }
            foreach (var map in RealmAdventureCatalog.Load().Worlds.Where(map => !map.IsEndless))
                foreach (var node in map.Nodes.Where(node => CampaignLevels.IsCampaignBattle(node) && node.Id != map.GuardianChallengeNodeId &&
                    (node.Trigger == NodeTrigger.Wild && !(map.Id == "verdant-reach" && node.Id == "wild-meadow") ||
                     !node.IsStory && !node.Id.StartsWith("adv-", StringComparison.Ordinal))))
                    Assert.That(node.RewardCoins, Is.EqualTo(rules.CampaignCoins(CampaignLevels.Chapter(map), node.Trigger)), map.Id + "/" + node.Id);
        }

        [Test]
        public void GuardianFirstClearCoinsRiseWithEveryChapter()
        {
            var rules = GameBalance.Current;
            var catalog = RealmAdventureCatalog.Load();
            Assert.That(rules.CampaignGuardianCoins(1), Is.EqualTo(250), "Chapter one keeps its retained payoff, the price of a companion.");
            int previous = 0;
            foreach (var map in catalog.Worlds.Where(world => !world.IsEndless))
            {
                int chapter = CampaignLevels.Chapter(map, catalog);
                int coins = map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId).RewardCoins;
                Assert.That(coins, Is.EqualTo(rules.CampaignGuardianCoins(chapter)), map.Id);
                Assert.That(coins, Is.GreaterThan(previous), map.Id + " must pay more than the Guardian before it.");
                Assert.That(coins, Is.GreaterThan(rules.CampaignCoins(chapter, NodeTrigger.Boss)), map.Id + ": a first clear pays more than a rematch.");
                previous = coins;
            }
        }
    }
}
