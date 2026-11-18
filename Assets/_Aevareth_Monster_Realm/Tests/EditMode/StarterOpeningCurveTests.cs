using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class StarterOpeningCurveTests
    {
        private const string Data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
        private const int Seeds = 32;
        private static MapDefinition Verdant => AssetDatabase.LoadAssetAtPath<MapDefinition>(Data + "Maps/verdant-reach.asset");
        private static MonsterDefinition Monster(string id) => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Data + "Monsters/" + id + ".asset");

        [TestCase("leafkit")] [TestCase("aquafin")] [TestCase("flampio")]
        public void OrdinaryWildsHaveATwoHitNeutralWindow(string id)
        {
            var map = Verdant;
            var starter = Monster(id);
            var opener = BattleSkills.Find(starter.SkillProgression[0]);
            var neutral = new List<int>();
            var resisted = new List<int>();
            var advantaged = new List<int>();
            var critical = new List<int>();
            var recovery = new List<int>();
            foreach (var node in map.Nodes.Where(n => n.Trigger == NodeTrigger.Wild && !n.Legendary && n.DifficultyTier == 0))
            foreach (var enemy in (node.WildPool.Length == 0 ? map.EncounterPool : node.WildPool).Where(m => m.Type == MonsterType.Common))
            foreach (bool useOpener in new[] { false, true })
            {
                int level = Math.Max(GameBalance.Current.StarterLevel, node.Level);
                int effectiveness = useOpener ? Elements.EffectivenessPercent(opener.Element, enemy.Element) : 100;
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var battle = Battle(map, node, starter, enemy, level, seed, emptyMoves: !useOpener);
                    int hits = 0;
                    bool sawCritical = false, sawRecovery = false;
                    while (!battle.IsOver && battle.TurnNumber < 12)
                    {
                        if (useOpener) Assert.That(battle.TryUseSkill(0), Is.True);
                        else battle.Attack(false);
                        if (battle.LastPlayerDamage + battle.LastPlayerShieldAbsorbed > 0) hits++;
                        sawCritical |= battle.LastPlayerCritical;
                        sawRecovery |= battle.LastEnemyHealing > 0 || battle.LastPlayerHealing > 0;
                        if (node.Id == "wild-meadow" && battle.TurnNumber == 1 && !battle.LastPlayerCritical)
                            Assert.That(battle.EnemyHp, Is.GreaterThan(0), "Leave a first-Prism opportunity.");
                    }
                    Assert.That(battle.Victory, Is.True, node.Id + "/" + enemy.Id + " seed " + seed);
                    (effectiveness < 100 ? resisted : effectiveness > 100 ? advantaged : neutral).Add(hits);
                    if (sawCritical) critical.Add(hits);
                    if (sawRecovery) recovery.Add(hits);
                }
            }
            int two = neutral.Count(hits => hits == 2), twoOrThree = neutral.Count(hits => hits == 2 || hits == 3);
            TestContext.WriteLine(id + " landed-action distributions: neutral " + Distribution(neutral) +
                ", resisted " + Distribution(resisted) + ", advantaged " + Distribution(advantaged) +
                ", with a critical " + Distribution(critical) + ", with actual recovery " + Distribution(recovery));
            Assert.That(neutral.Count, Is.Positive);
            Assert.That(two, Is.GreaterThanOrEqualTo(.8 * neutral.Count));
            Assert.That(twoOrThree, Is.GreaterThanOrEqualTo(.9 * neutral.Count));
            Assert.That(resisted.All(hits => hits <= 4), Is.True);
        }

        [TestCase("dawnspire-sanctuary"), TestCase("venomfen-marsh"), TestCase("astral-reverie")]
        public void ReturningCompanionsHaveAnElementalAdvantageAtUnresolvedVerdantHabitats(string origin)
        {
            var homeland = AssetDatabase.LoadAssetAtPath<MapDefinition>(Data + "Maps/" + origin + ".asset");
            var native = homeland.Nodes.Single(n => n.Id == "roaming-wild-1");
            var companion = native.WildPool.Single();
            int level = companion.ResolveEncounterLevel(native.Level);
            var counts = new List<int>();
            var map = Verdant;
            var meadow = map.Nodes.Single(n => n.Id == "wild-meadow");
            foreach (var target in meadow.WildPool)
            for (int seed = 1; seed <= 16; seed++)
            {
                var battle = Battle(map, meadow, companion, target, level, seed);
                int move = Enumerable.Range(0, battle.Skills.Count).First(i => battle.Skills[i].DealsDamage &&
                    Elements.EffectivenessPercent(battle.Skills[i].Element, target.Element) > 100);
                int landed = 0;
                while (!battle.IsOver && battle.TurnNumber < 12)
                {
                    if (battle.CanUseSkill(move)) Assert.That(battle.TryUseSkill(move), Is.True);
                    else battle.Attack(false);
                    if (battle.LastPlayerDamage + battle.LastPlayerShieldAbsorbed > 0) landed++;
                }
                Assert.That(battle.Victory, Is.True, companion.Id + "/" + target.Id);
                counts.Add(landed);
            }
            TestContext.WriteLine(companion.Id + " at native catch level " + level + ", advantaged Verdant revisit: " + Distribution(counts));
            Assert.That(counts.Max(), Is.AtMost(2));
        }

        [TestCase("leafkit", false)] [TestCase("aquafin", false)] [TestCase("flampio", false)]
        [TestCase("leafkit", true)] [TestCase("aquafin", true)] [TestCase("flampio", true)]
        public void MandatoryStepsPrepareASoloStarterForOakwarden(string id, bool spendPoints)
        {
            var map = Verdant;
            var starter = Monster(id);
            var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Data + "WorldStories/verdant-reach.asset");
            var choose = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit")
                .GetMethod("ChooseMove", BindingFlags.NonPublic | BindingFlags.Static);
            var wins = new List<int>();
            int shieldedSeeds = 0, attackingSeeds = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                int xp = MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel);
                int? remainingHp = null;
                foreach (string beatId in story.Chapters.Single(c => c.MapId == map.Id).MainActivityIds)
                {
                    var activity = story.Activities.Single(a => a.Id == beatId);
                    if (activity.Kind != AdventureKind.Challenge)
                    {
                        xp += MonsterGrowth.RewardQuestExperience(activity.RewardExperience);
                        continue;
                    }
                    var node = map.Nodes.Single(n => n.Id == activity.NodeId);
                    int level = MonsterGrowth.LevelFromExperience(xp);
                    bool guardian = node.Trigger == NodeTrigger.Boss;
                    var enemy = guardian ? node.TrainerMonster : node.WildPool[seed % node.WildPool.Length];
                    if (guardian) Assert.That(level, Is.InRange(9, 11), "Mandatory rewards at the shrine.");
                    var battle = Battle(map, node, starter, enemy, level, seed, spendPoints, remainingHp);
                    bool shielded = false, attacked = false;
                    while (!battle.IsOver && battle.TurnNumber < 60)
                    {
                        var announced = battle.EnemyIntentSkill;
                        int choice = (int)choose.Invoke(null, new object[] { battle, starter.Passive, enemy.Passive });
                        if (choice < 0) battle.Attack(false);
                        else Assert.That(battle.TryUseSkill(choice), Is.True);
                        if (battle.LastEnemySkill != null && battle.LastEnemySkill == announced)
                        {
                            shielded |= announced.Id == "grass-root-aegis" && battle.EnemyShield > 0;
                            attacked |= announced.DealsDamage && battle.LastEnemyDamage + battle.LastEnemyShieldAbsorbed > 0;
                        }
                    }
                    if (guardian)
                    {
                        if (battle.Victory) wins.Add(battle.TurnNumber);
                        if (shielded) shieldedSeeds++;
                        if (attacked) attackingSeeds++;
                        break;
                    }
                    Assert.That(battle.Victory, Is.True, "The starter can pass Emerald Falls.");
                    remainingHp = battle.PlayerHp;
                    xp += MonsterGrowth.RewardExperience(node.Level, false, false, level);
                }
            }
            TestContext.WriteLine(id + " trained=" + spendPoints + " solo guardian wins " + wins.Count + "/" + Seeds + ", turns " + Distribution(wins) +
                ", telegraphed Root Aegis casts in " + shieldedSeeds + " seeds, landed announced attacks in " + attackingSeeds + " seeds");
            Assert.That(wins.Count, Is.EqualTo(Seeds), "No repeat fights, optional quests, items, or purchases.");
            Assert.That(shieldedSeeds, Is.Positive, "The Guardian must show its protective response.");
            Assert.That(attackingSeeds, Is.Positive, "The announced threat must land in actual combat.");
            wins.Sort();
            Assert.That(wins[wins.Count / 2], Is.InRange(6, 9), "The first Guardian needs time to show its threat and should reward offensive training.");
        }

        [Test]
        public void OrdinaryWildTuningLeavesSpecialEncountersAndOwnedSpeciesIntact()
        {
            var map = Verdant;
            var common = Monster("leafkit");
            int normalHp = MonsterStats.For(common, 5).MaxHp;
            foreach (var node in new[] {
                new MapNodeDefinition { Trigger = NodeTrigger.Trainer },
                new MapNodeDefinition { Trigger = NodeTrigger.Wild, Legendary = true },
                new MapNodeDefinition { Trigger = NodeTrigger.Wild, DifficultyTier = 1 },
                new MapNodeDefinition { Trigger = NodeTrigger.Wild, Strategy = EnemyStrategy.Aggressive } })
            {
                var stats = GameBalance.Current.EnemyStats(common, 5, node.Strategy, node.DifficultyTier);
                Assert.That(GameBalance.Current.EnemyStats(map, node, common, 5), Is.EqualTo(stats));
            }
            var ordinary = new MapNodeDefinition { Trigger = NodeTrigger.Wild };
            var unconfigured = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                Assert.That(GameBalance.Current.EnemyStats(unconfigured, ordinary, common, 5),
                    Is.EqualTo(GameBalance.Current.EnemyStats(common, 5, ordinary.Strategy, 0)));
            }
            finally { UnityEngine.Object.DestroyImmediate(unconfigured); }
            Assert.That(GameBalance.Current.EnemyStats(map, ordinary, common, 5).MaxHp, Is.LessThan(normalHp));
            Assert.That(MonsterStats.For(common, 5).MaxHp, Is.EqualTo(normalHp));
        }

        private static BattleState Battle(MapDefinition map, MapNodeDefinition node, MonsterDefinition player, MonsterDefinition enemy,
            int level, int seed, bool spendPoints = true, int? remainingHp = null, bool emptyMoves = false)
        {
            int points = spendPoints ? MonsterGrowth.PointBudget(level) : 0;
            int offence = points * 35 / 100, defence = points * 25 / 100, critical = points / 10;
            var stats = MonsterStats.For(player, level, new StatAllocation { Offence = offence, Defence = defence,
                Critical = critical, Hp = points - offence - defence - critical });
            int enemyLevel = enemy.ResolveEncounterLevel(node.Level);
            var learned = SkillLearning.Generate(player, level, stats, SkillLearning.Seed(seed, player.Id)).Take(4).ToArray();
            return new BattleState(player, enemy, node.Trigger == NodeTrigger.Boss, seed, level, enemyLevel,
                remainingHp, stats, learned, emptyMoves ? learned.ToDictionary(s => s.Id, s => 0) : null,
                SkillLearning.Seed(seed, enemy.Id), GameBalance.Current.EnemyStats(map, node, enemy, enemyLevel),
                node.Strategy, node.DifficultyTier, node.CaptureResistance, node.Legendary);
        }

        private static string Distribution(IEnumerable<int> values) =>
            string.Join(", ", values.GroupBy(n => n).OrderBy(group => group.Key).Select(g => g.Key + " turns Ã— " + g.Count()));

    }
}
