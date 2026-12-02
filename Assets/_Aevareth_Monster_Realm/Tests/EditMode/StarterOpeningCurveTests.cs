using System;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class StarterOpeningCurveTests
    {
        private const string Data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
        private static MonsterDefinition Monster(string id) => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Data + "Monsters/" + id + ".asset");

        [TestCase("leafkit")] [TestCase("aquafin")] [TestCase("flampio")] [TestCase("tuskroot")]
        public void IncreasingAnEnemyLevelNeverRemovesCombatStats(string id)
        {
            var monster = Monster(id);
            foreach (EnemyStrategy strategy in Enum.GetValues(typeof(EnemyStrategy)))
            for (int tier = 0; tier <= 5; tier++)
            {
                var previous = GameBalance.Current.EnemyStats(monster, 1, strategy, tier);
                for (int level = 2; level <= MonsterGrowth.MaxLevel; level++)
                {
                    var current = GameBalance.Current.EnemyStats(monster, level, strategy, tier);
                    string context = id + " " + strategy + " tier " + tier + " level " + level;
                    Assert.That(current.MaxHp, Is.GreaterThanOrEqualTo(previous.MaxHp), context);
                    Assert.That(current.Offence, Is.GreaterThanOrEqualTo(previous.Offence), context);
                    Assert.That(current.Defence, Is.GreaterThanOrEqualTo(previous.Defence), context);
                    Assert.That(current.CriticalChance, Is.GreaterThanOrEqualTo(previous.CriticalChance), context);
                    previous = current;
                }
            }
        }

        [Test]
        public void OrdinaryCampaignWildsUseTheirLevelAndTrainingStats()
        {
            int checkedEncounters = 0;
            var catalog = RealmAdventureCatalog.Load();
            foreach (var map in catalog.Worlds.Where(candidate => !candidate.IsEndless))
            {
                Assert.That(map.CommonWildBaseHpCap, Is.Zero, map.Id + " must not suppress ordinary wild HP.");
                Assert.That(map.CommonWildOffencePercent, Is.EqualTo(100), map.Id + " must not suppress ordinary wild offence.");
                foreach (var node in map.Nodes.Where(node => node != null && !node.IsRetired && node.Trigger == NodeTrigger.Wild &&
                    !node.RequiresCapture && node.Strategy == EnemyStrategy.Balanced && node.DifficultyTier == 0))
                foreach (var enemy in (node.FixedMonster != null ? new[] { node.FixedMonster } :
                    node.WildPool.Length > 0 ? node.WildPool : map.EncounterPool).Where(monster => monster != null && !monster.IsRetired))
                {
                    int level = enemy.ResolveEncounterLevel(node.Level);
                    var expected = GameBalance.Current.EnemyStats(enemy, level, node.Strategy, node.DifficultyTier);
                    bool tutorial = map.Id == GameBalance.Current.OpeningEnemyMapId && node.Id == GameBalance.Current.OpeningEnemyNodeId;
                    if (!tutorial) Assert.That(GameBalance.Current.EnemyStats(map, node, enemy, level), Is.EqualTo(expected), map.Id + "/" + node.Id);
                    checkedEncounters++;
                }
            }
            Assert.That(checkedEncounters, Is.GreaterThan(100), "Check authored encounters across the campaign.");
        }

        [TestCase("leafkit")] [TestCase("aquafin")] [TestCase("flampio")]
        public void LevelTwelveGuardianOutstatsAnUntrainedLevelSixStarter(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Data + "Maps/verdant-reach.asset");
            var node = map.Nodes.Single(candidate => candidate.Id == map.GuardianChallengeNodeId);
            Assert.That(node.Level, Is.EqualTo(12));
            Assert.That(node.TrainerMonster.Id, Is.EqualTo("tuskroot"));
            var guardian = GameBalance.Current.EnemyStats(map, node, node.TrainerMonster, node.Level);
            var ordinary = GameBalance.Current.EnemyStats(node.TrainerMonster, node.Level, node.Strategy, node.DifficultyTier);
            var player = MonsterStats.For(Monster(id), 6);
            Assert.That(guardian.MaxHp, Is.EqualTo(ordinary.MaxHp * 85 / 100));
            Assert.That(guardian.MaxHp, Is.GreaterThan(player.MaxHp));
            Assert.That(guardian.Offence, Is.EqualTo(ordinary.Offence * 75 / 100));
            Assert.That(guardian.Offence, Is.GreaterThan(player.Offence));
            Assert.That(guardian.Defence, Is.GreaterThan(player.Defence));
        }

        [Test]
        public void VerdantHasOneExplicitIntroductoryGuardianBudget()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Data + "Maps/verdant-reach.asset");
            var guardian = map.ChallengeBudgets.Single(budget => budget.NodeId == map.GuardianChallengeNodeId);
            Assert.That((guardian.HpPercent, guardian.OffencePercent, guardian.DefencePercent), Is.EqualTo((85, 75, 85)));
            foreach (var budget in map.ChallengeBudgets.Where(budget => budget != guardian))
                Assert.That((budget.HpPercent, budget.OffencePercent, budget.DefencePercent), Is.EqualTo((100, 100, 100)), budget.NodeId);
        }

        [Test]
        public void LaterChapterWildsRetainTheirFullGrowthAfterTerraCrown()
        {
            var catalog = RealmAdventureCatalog.Load();
            var terra = catalog.Worlds.Single(map => map.Id == "terra-crown-badlands");
            var tideglass = catalog.Worlds.Single(map => map.Id == "tideglass-coast");
            var previous = terra.Nodes.Single(node => node.Id == "gameplay-wild-001");
            var next = tideglass.Nodes.Single(node => node.Id == "gameplay-wild-001");
            var first = previous.FixedMonster ?? previous.WildPool[0];
            var second = next.FixedMonster ?? next.WildPool[0];
            int previousLevel = first.ResolveEncounterLevel(previous.Level), nextLevel = second.ResolveEncounterLevel(next.Level);
            Assert.That(nextLevel, Is.GreaterThan(previousLevel));
            var earlier = GameBalance.Current.EnemyStats(terra, previous, first, previousLevel);
            var later = GameBalance.Current.EnemyStats(tideglass, next, second, nextLevel);
            Assert.That(later.MaxHp, Is.GreaterThan(earlier.MaxHp), "Chapter 3 must not reset wild HP to a tiny legacy cap.");
        }
    }
}
