using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using Random = System.Random;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// Seeded domain simulation of the Verdant main route for each first bond. A solo starter replays the
    /// latest replayable wild until each next battle is at least an even fight. Not a player or device playtest.
    /// </summary>
    public sealed class StarterOpeningCurveTests
    {
        private const string MapPath = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset";
        private const string Monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
        private const string Act = "adv-verdant-reach-act-";
        private const int SeedCount = 24;
        private const int TurnLimit = 180;
        private const int GrindLimit = 60;
        private static readonly string[] Starters = { "leafkit", "aquafin", "flampio" };
        // The saved Verdant course order (VerdantCoursePrefabTests): the three acts' required trials interleave with
        // the map battles. The optional roaming wild beside arrival and sparring trainer after the meadow are included.
        private static readonly string[] Route =
        {
            "roaming-wild-1", Act + "ranger-network-trial-a", Act + "ranger-network-trial-b",
            Act + "willow-refuge-trial-a", Act + "willow-refuge-trial-b", "wild-meadow", "sparring",
            Act + "hollow-witness-trial-a", Act + "hollow-witness-trial-b", "wild-canopy", "wild-ruins",
            "sentinel", "rival", "guardian"
        };

        private readonly struct RouteRow
        {
            public readonly string Node;
            public readonly int PlayerLevel, EnemyLevel, Wins, Grinds;
            public readonly double AverageTurns;
            public RouteRow(string node, int player, int enemy, int wins, int grinds, double turns)
            { Node = node; PlayerLevel = player; EnemyLevel = enemy; Wins = wins; Grinds = grinds; AverageTurns = turns; }
        }

        [TestCase("leafkit")] [TestCase("aquafin")] [TestCase("flampio")]
        public void EachStarterClearsTheVerdantRouteFromTheConfiguredLevelWithoutAGrindWall(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Monsters + id + ".asset");
            Assert.That(map, Is.Not.Null); Assert.That(starter, Is.Not.Null);
            Assert.That(GameBalance.Current.StarterLevel, Is.EqualTo(3));
            var rows = RunRoute(map, starter, GameBalance.Current.StarterLevel, ChooseMove()).ToArray();
            TestContext.WriteLine("Solo " + id + " from level " + GameBalance.Current.StarterLevel + ", balanced allocation, full HP per battle, " +
                "existing tactical policy, no items, " + SeedCount + " seeds. Grinds replay the latest replayable wild until the battle is at least 50%.");
            TestContext.WriteLine("node,player_level,enemy_level,grinds,win_rate,avg_winning_turns");
            foreach (var row in rows)
                TestContext.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F1}%,{5:F1}",
                    row.Node, row.PlayerLevel, row.EnemyLevel, row.Grinds, 100d * row.Wins / SeedCount, row.AverageTurns));
            // Every first bond can win its first battle; its opener must suit the first world's Grass natives.
            Assert.That(rows[0].Wins, Is.GreaterThanOrEqualTo(SeedCount * 9 / 10), id + " " + rows[0].Node);
            Assert.That(rows[0].AverageTurns, Is.GreaterThanOrEqualTo(3), id + " " + rows[0].Node + " should not be a one-hit formality.");
            foreach (var row in rows)
            {
                Assert.That(row.Wins * 2, Is.GreaterThanOrEqualTo(SeedCount), id + " " + row.Node + " stays an even fight or better after grinding.");
                Assert.That(row.Grinds, Is.LessThanOrEqualTo(10), id + " " + row.Node + " must not need a long grind.");
            }
            Assert.That(rows.Sum(row => row.Grinds), Is.LessThanOrEqualTo(25), id + " total Verdant grinding.");
        }

        [Test]
        public void StarterOpenersAreNotResistedByTheFirstWorldAndAreTheOnlyMoveAtTheStartingLevel()
        {
            var verdant = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            Assert.That(verdant, Is.Not.Null);
            foreach (string id in Starters)
            {
                var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Monsters + id + ".asset");
                var opener = BattleSkills.Find(starter.SkillProgression[0]);
                Assert.That(opener, Is.Not.Null, id);
                Assert.That(opener.DealsDamage, Is.True, id + " opens with a damaging move.");
                foreach (var native in verdant.EncounterPool)
                    Assert.That(Elements.EffectivenessPercent(opener.Element, native.Element), Is.GreaterThanOrEqualTo(100),
                        id + " opener " + opener.Id + " must not be resisted by " + native.Id + ".");
                int level = GameBalance.Current.StarterLevel;
                Assert.That(SkillLearning.Generate(starter, level, MonsterStats.For(starter, level), 1).Select(skill => skill.Id),
                    Is.EqualTo(new[] { opener.Id }));
            }
        }

        private static IEnumerable<RouteRow> RunRoute(MapDefinition map, MonsterDefinition starter, int startLevel, MethodInfo choose)
        {
            int experience = MonsterGrowth.ExperienceForLevel(startLevel);
            var cache = new Dictionary<(string, int), (int Wins, double Turns, int Enemy)>();
            MapNodeDefinition grind = null;
            foreach (string nodeId in Route)
            {
                var node = map.Nodes.Single(n => n != null && n.Id == nodeId);
                int grinds = 0;
                var result = Evaluate(map, node, starter, MonsterGrowth.LevelFromExperience(experience), choose, cache);
                while (result.Wins * 2 < SeedCount && grind != null && grinds < GrindLimit)
                {
                    int level = MonsterGrowth.LevelFromExperience(experience);
                    experience += Reward(grind, Evaluate(map, grind, starter, level, choose, cache).Enemy, level);
                    grinds++;
                    result = Evaluate(map, node, starter, MonsterGrowth.LevelFromExperience(experience), choose, cache);
                }
                int playerLevel = MonsterGrowth.LevelFromExperience(experience);
                yield return new RouteRow(nodeId, playerLevel, result.Enemy, result.Wins, grinds, result.Turns);
                experience += Reward(node, result.Enemy, playerLevel);
                if (node.Trigger == NodeTrigger.Wild && node.AllowReplay) grind = node;
            }
        }

        private static int Reward(MapNodeDefinition node, int enemyLevel, int playerLevel)
        {
            bool trainer = node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss;
            return MonsterGrowth.RewardExperience(enemyLevel, trainer, node.Trigger == NodeTrigger.Boss, playerLevel);
        }

        private static (int Wins, double Turns, int Enemy) Evaluate(MapDefinition map, MapNodeDefinition node,
            MonsterDefinition starter, int level, MethodInfo choose, Dictionary<(string, int), (int, double, int)> cache)
        {
            if (cache.TryGetValue((node.Id, level), out var known)) return known;
            int wins = 0, enemyLevel = 0; long turns = 0;
            for (int seed = 1; seed <= SeedCount; seed++)
            {
                var opponents = Opponents(map, node, seed);
                enemyLevel = opponents[0].Level;
                var battle = Simulate(node, opponents, starter, level, seed, choose);
                Assert.That(battle.IsOver, Is.True, starter.Id + "/" + node.Id + " seed " + seed + " stalled.");
                if (battle.Victory) { wins++; turns += battle.TurnNumber; }
            }
            var value = (wins, wins == 0 ? 0 : turns / (double)wins, enemyLevel);
            cache[(node.Id, level)] = value;
            return value;
        }

        private static TrainerTeamMember[] Opponents(MapDefinition map, MapNodeDefinition node, int seed)
        {
            if (node.Trigger == NodeTrigger.Wild)
            {
                // Mirrors WorldSession.GetWildPreview.
                var pool = node.WildPool != null && node.WildPool.Length > 0 ? node.WildPool : map.EncounterPool;
                var wild = pool[new Random(seed).Next(pool.Length)];
                return new[] { new TrainerTeamMember { Monster = wild, Level = wild.ResolveEncounterLevel(node.Level) } };
            }
            Assert.That(node.TryGetTrainerTeam(out var opponents, out string error), Is.True, error);
            return opponents;
        }

        private static BattleState Simulate(MapNodeDefinition node, TrainerTeamMember[] opponents, MonsterDefinition monster,
            int level, int seed, MethodInfo choose)
        {
            int points = MonsterGrowth.PointBudget(level, Math.Max(1, monster.EvolutionFront?.Length ?? 1));
            int offence = points * 35 / 100, defence = points * 25 / 100, critical = points / 10;
            var stats = MonsterStats.For(monster, level, new StatAllocation { Offence = offence, Defence = defence,
                Critical = critical, Hp = points - offence - defence - critical });
            var skills = SkillLearning.Generate(monster, level, stats, SkillLearning.Seed(seed, monster.Id)).Take(4).ToArray();
            var first = opponents[0];
            bool trainer = node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss;
            var battle = new BattleState(monster, first.Monster, trainer, seed, level, first.Level, stats.MaxHp, stats, skills,
                null, SkillLearning.Seed(seed, first.Monster.Id),
                GameBalance.Current.EnemyStats(first.Monster, first.Level, node.Strategy, node.DifficultyTier),
                node.Strategy, node.DifficultyTier, node.CaptureResistance, node.Legendary);
            battle.ConfigurePlayerParty(new List<BattlePartyMember> { new BattlePartyMember(monster, level, stats.MaxHp, stats, skills) });
            if (trainer)
            {
                var enemies = new List<BattleEnemyMember>();
                for (int i = 0; i < opponents.Length; i++)
                {
                    var member = opponents[i];
                    int skillSeed = i == 0 ? battle.EnemySkillSeed : SkillLearning.Seed(seed, member.Monster.Id + "/trainer/" + i);
                    enemies.Add(new BattleEnemyMember(member.Monster, member.Level,
                        GameBalance.Current.EnemyStats(member.Monster, member.Level, node.Strategy, node.DifficultyTier),
                        skillSeed, node.Strategy, battle.DifficultyTier));
                }
                battle.ConfigureTrainerTeam(enemies);
            }
            while (!battle.IsOver && battle.TurnNumber < TurnLimit)
            {
                int choice = (int)choose.Invoke(null, new object[] { battle, battle.PlayerMonster.Passive, battle.EnemyMonster.Passive });
                if (choice < 0) battle.Attack(false);
                else Assert.That(battle.TryUseSkill(choice), Is.True, "The existing tactical policy must choose a legal skill.");
            }
            return battle;
        }

        private static MethodInfo ChooseMove()
        {
            var audit = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit");
            var choose = audit?.GetMethod("ChooseMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null, "Use the project's existing legal tactical-move policy.");
            return choose;
        }
    }
}
