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
    /// <summary>Diagnostic seeded domain simulations, not a substitute for a player or device playtest.</summary>
    public sealed class VerdantTrainerBalanceSimulationTests
    {
        private const string Maps = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";
        private const string MapPath = Maps + "verdant-reach.asset";
        private const string Monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
        private const int SeedCount = 24;
        private const int TurnLimit = 180;
        private static readonly string[] PartyIds = { "leafkit", "barkskip", "bramblekin", "tuskroot" };
        private static readonly (string Id, int TeamSize)[] Encounters = {
            ("sparring", 1), ("sentinel", 2), ("rival", 3), ("root-warden", 4) };

        private readonly struct Outcome
        {
            public readonly bool Victory, Stalled;
            public readonly int Turns;
            public Outcome(bool victory, bool stalled, int turns) { Victory = victory; Stalled = stalled; Turns = turns; }
        }

        [Test]
        public void AuthoredTrainerTeamsRunDeterministicSingleAndFourCompanionStrategies()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            Assert.That(map, Is.Not.Null);
            var players = PartyIds.Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Monsters + id + ".asset")).ToArray();
            Assert.That(players.All(monster => monster != null), Is.True, "The diagnostic uses existing starter and Verdant species only.");
            var audit = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit");
            var choose = audit?.GetMethod("ChooseMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null, "Use the project's existing legal tactical-move policy.");
            TestContext.WriteLine("Seeded domain simulation: 24 seeds per row, full HP/uses, balanced free-point allocation, no items; " +
                "lead at trainer lead level, reserves two levels lower. Four-member roster availability is assumed, not a playthrough claim.");
            TestContext.WriteLine("trainer,team,party,policy,wins,losses,stalls,win_rate,avg_winning_turns,min_winning_turns,max_winning_turns");
            foreach (var example in Encounters)
            {
                var node = map.Nodes.Single(n => n != null && n.Id == example.Id);
                Assert.That(node.TryGetTrainerTeam(out var opponents, out string error), Is.True, error);
                Assert.That(opponents.Length, Is.EqualTo(example.TeamSize), example.Id);
                foreach (int count in new[] { 1, 4 })
                foreach (bool tactical in new[] { false, true })
                {
                    var outcomes = new List<Outcome>();
                    var landed = new List<int>();
                    for (int seed = 1; seed <= SeedCount; seed++)
                        outcomes.Add(Simulate(map, node, opponents, players, count, seed, tactical, choose, opponentHits: landed));
                    landed.Sort();
                    if (landed.Count > 0)
                    {
                        int median = landed[landed.Count / 2];
                        TestContext.WriteLine($"{example.Id} party={count} tactical={tactical}: " +
                            $"median {median} landed actions per defeated opponent ({landed.Count} samples)");
                        if (example.Id == "sparring") Assert.That(median, Is.InRange(3, 5), "First trainer");
                        if (example.Id == "root-warden") Assert.That(median, Is.InRange(4, 6), "Optional elite");
                    }
                    var wins = outcomes.Where(outcome => outcome.Victory).ToArray();
                    int stalls = outcomes.Count(outcome => outcome.Stalled);
                    double mean = wins.Length == 0 ? 0 : wins.Average(outcome => outcome.Turns);
                    TestContext.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4},{5},{6},{7:F1}%,{8:F1},{9},{10}",
                        example.Id, opponents.Length, count, tactical ? "existing-tactical" : "basic-attack",
                        wins.Length, SeedCount - wins.Length - stalls, stalls, 100d * wins.Length / SeedCount, mean,
                        wins.Length == 0 ? 0 : wins.Min(outcome => outcome.Turns), wins.Length == 0 ? 0 : wins.Max(outcome => outcome.Turns)));
                    Assert.That(stalls, Is.Zero, example.Id + " must resolve within the diagnostic turn limit.");
                }
            }
        }

        [Test]
        public void CompareLowerTrainerReserveLevelsWithoutChangingAuthoredAssets()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            Assert.That(map, Is.Not.Null);
            var players = PartyIds.Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Monsters + id + ".asset")).ToArray();
            Assert.That(players.All(monster => monster != null), Is.True);
            var audit = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit");
            var choose = audit?.GetMethod("ChooseMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null);
            TestContext.WriteLine("Controlled comparison: authored lead and all other encounter/party settings unchanged; " +
                "only temporary in-memory trainer reserve levels vary. Existing tactical policy, 24 seeds, full HP/uses, no items.");
            TestContext.WriteLine("trainer,profile,lead_level,reserve_levels,party,wins,losses,stalls,win_rate,avg_winning_turns,min_winning_turns,max_winning_turns");
            foreach (var example in new[] { (Id: "rival", Levels: new[] { 6, 4, 2 }), (Id: "root-warden", Levels: new[] { 14, 10, 6 }) })
            {
                var node = map.Nodes.Single(n => n != null && n.Id == example.Id);
                Assert.That(node.TryGetTrainerTeam(out var authored, out string error), Is.True, error);
                var originalLevels = authored.Select(member => member.Level).ToArray();
                var originalMonsters = authored.Select(member => member.Monster).ToArray();
                var variants = new List<(string Label, int? ReserveLevel)> { ("authored", null) };
                foreach (int level in example.Levels)
                    if (!originalLevels.Skip(1).All(original => original == level)) variants.Add(("reserves-" + level, level));
                foreach (var variant in variants)
                {
                    var candidate = authored.Select((member, index) => new TrainerTeamMember {
                        Monster = member.Monster, Level = index == 0 ? member.Level : variant.ReserveLevel ?? member.Level }).ToArray();
                    Assert.That(candidate[0].Monster, Is.SameAs(authored[0].Monster));
                    Assert.That(candidate[0].Level, Is.EqualTo(authored[0].Level));
                    foreach (int count in new[] { 1, 4 })
                    {
                        var outcomes = new List<Outcome>();
                        for (int seed = 1; seed <= SeedCount; seed++) outcomes.Add(Simulate(map, node, candidate, players, count, seed, true, choose));
                        var wins = outcomes.Where(outcome => outcome.Victory).ToArray();
                        int stalls = outcomes.Count(outcome => outcome.Stalled);
                        TestContext.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4},{5},{6},{7},{8:F1}%,{9:F1},{10},{11}", example.Id, variant.Label,
                            candidate[0].Level, string.Join("/", candidate.Skip(1).Select(member => member.Level)), count,
                            wins.Length, SeedCount - wins.Length - stalls, stalls, 100d * wins.Length / SeedCount,
                            wins.Length == 0 ? 0 : wins.Average(outcome => outcome.Turns),
                            wins.Length == 0 ? 0 : wins.Min(outcome => outcome.Turns), wins.Length == 0 ? 0 : wins.Max(outcome => outcome.Turns)));
                    }
                    Assert.That(node.TryGetTrainerTeam(out var current, out error), Is.True, error);
                    Assert.That(current.Select(member => member.Level).ToArray(), Is.EqualTo(originalLevels),
                        "The authored trainer levels must remain unchanged by the diagnostic.");
                    Assert.That(current.Select(member => member.Monster).ToArray(), Is.EqualTo(originalMonsters),
                        "The authored trainer roster must remain unchanged by the diagnostic.");
                }
            }
        }

        [Test]
        public void AllWorldTrainerTeamsResolveWithSeededSoloAndFourCompanionStrategies()
        {
            var audit = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit");
            var choose = audit?.GetMethod("ChooseMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null);
            const int seeds = 3;
            int encounters = 0;
            TestContext.WriteLine("All 124 saved trainers: 3 deterministic seeds per roster, solo/four native Common companions, " +
                "full HP/uses, balanced allocated stats, trainer-level lead and reserves two levels lower, existing tactical policy, no items. " +
                "This is diagnostic comparison; native roster ownership and human balance are not certified.");
            TestContext.WriteLine("world,party,battles,wins,losses,stalls,win_percent,mean_winning_turns,max_turns");
            foreach (string worldId in RealmAdventureContent.WorldIds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + worldId + ".asset");
                Assert.That(map, Is.Not.Null);
                var trainers = map.Nodes.Where(node => node.Trigger == NodeTrigger.Trainer).ToArray();
                encounters += trainers.Length;
                var players = map.EncounterPool.Where(monster => monster != null && monster.Type == MonsterType.Common).Take(4).ToArray();
                Assert.That(players, Has.Length.EqualTo(4));
                foreach (int count in new[] { 1, 4 })
                {
                    var outcomes = new List<Outcome>();
                    foreach (var node in trainers)
                    {
                        Assert.That(node.TryGetTrainerTeam(out var opponents, out string error), Is.True, error);
                        for (int seed = 1; seed <= seeds; seed++)
                        {
                            var outcome = Simulate(map, node, opponents, players, count, seed, true, choose);
                            Assert.That(outcome.Stalled, Is.False, worldId + "/" + node.Id + ", party " + count + ", seed " + seed);
                            outcomes.Add(outcome);
                        }
                    }
                    var wins = outcomes.Where(outcome => outcome.Victory).ToArray();
                    int stalls = outcomes.Count(outcome => outcome.Stalled);
                    TestContext.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4},{5},{6:F1},{7:F1},{8}", worldId, count, outcomes.Count,
                        wins.Length, outcomes.Count - wins.Length - stalls, stalls, 100d * wins.Length / outcomes.Count,
                        wins.Length == 0 ? 0 : wins.Average(outcome => outcome.Turns), outcomes.Max(outcome => outcome.Turns)));
                    if (count == 4) Assert.That(wins.Length, Is.GreaterThan(0), worldId + " needs achievable trained-party encounters.");
                }
            }
            Assert.That(encounters, Is.EqualTo(124));
        }

        [Test]
        public void RegionalGuardiansHaveAPlayableRouteWithAWornRotatingParty()
        {
            var choose = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit")
                .GetMethod("ChooseMove", BindingFlags.Static | BindingFlags.NonPublic);
            var shortfalls = new List<string>();
            foreach (var world in FallingStarStory.Worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + world.Id + ".asset");
                var node = map.Nodes.Single(n => n.Id == "guardian");
                Assert.That(node.TryGetTrainerTeam(out var team, out string error), Is.True, error);
                // Capturable native commons only. Rotate the lead across trials, arrive three levels below the
                // Guardian at two-thirds HP, and retain only two uses of the first equipped move on each member.
                var local = map.EncounterPool.Where(m => m.Type == MonsterType.Common).Distinct().ToArray();
                int wins = 0, turns = 0;
                var moves = new HashSet<string>();
                for (int seed = 0; seed < 12; seed++)
                {
                    var party = Enumerable.Range(0, 3).Select(i => local[(seed + i) % local.Length]).ToArray();
                    var result = Simulate(map, node, team, party, party.Length, seed + 1, true, choose, true, moves);
                    Assert.That(result.Stalled, Is.False, world.Id);
                    if (!result.Victory) continue;
                    wins++;
                    turns += result.Turns;
                }
                TestContext.WriteLine($"{world.Id} worn three-member party: {wins}/12 wins; mean winning turns {(double)turns / Math.Max(1, wins):F1}");
                TestContext.WriteLine(world.Id + " Guardian " + node.Strategy + "/T" + node.DifficultyTier +
                    " executed skills: " + string.Join(", ", moves.OrderBy(name => name)));
                if (wins < 6) shortfalls.Add(world.Id + ": " + wins + "/12 wins");
            }
            Assert.That(shortfalls, Is.Empty, "A reduced-resource party should have a feasible fight in every world.");
        }

        private static Outcome Simulate(MapDefinition map, MapNodeDefinition node, TrainerTeamMember[] opponents, MonsterDefinition[] monsters,
            int count, int seed, bool tactical, MethodInfo choose, bool worn = false, ISet<string> moves = null, List<int> opponentHits = null)
        {
            var party = new List<BattlePartyMember>();
            for (int i = 0; i < count; i++)
            {
                var monster = monsters[i]; int level = Math.Max(1, node.Level - (worn ? 3 : i == 0 ? 0 : 2));
                int points = MonsterGrowth.PointBudget(level, Math.Max(1, monster.EvolutionFront?.Length ?? 1));
                int offence = points * 35 / 100, defence = points * 25 / 100, critical = points / 10;
                var stats = MonsterStats.For(monster, level, new StatAllocation { Offence = offence, Defence = defence,
                    Critical = critical, Hp = points - offence - defence - critical });
                var skills = SkillLearning.Generate(monster, level, stats, SkillLearning.Seed(seed, monster.Id)).Take(4).ToArray();
                Assert.That(skills.Length, Is.InRange(1, 4), monster.Id + " needs at least one eligible move, up to the four equipped slots.");
                Assert.That(skills.All(skill => SkillLearning.Eligible(skill, monster, level, stats)), Is.True, monster.Id);
                var uses = worn ? skills.ToDictionary(s => s.Id, s => s == skills[0] ? 2 : 0) : null;
                party.Add(new BattlePartyMember(monster, level, worn ? stats.MaxHp * 2 / 3 : stats.MaxHp, stats, skills, uses));
            }
            var lead = party[0]; var first = opponents[0];
            var enemyStats = GameBalance.Current.EnemyStats(map, node, first.Monster, first.Level);
            var battle = new BattleState(lead.Definition, first.Monster, true, seed, lead.Level, first.Level,
                lead.CurrentHp, lead.Stats, lead.Skills, lead.RemainingUses, SkillLearning.Seed(seed, first.Monster.Id), enemyStats,
                node.Strategy, node.DifficultyTier, node.CaptureResistance, node.Legendary);
            battle.ConfigurePlayerParty(party);
            var enemies = new List<BattleEnemyMember>();
            for (int i = 0; i < opponents.Length; i++)
            {
                var member = opponents[i];
                int skillSeed = i == 0 ? battle.EnemySkillSeed : SkillLearning.Seed(seed, member.Monster.Id + "/trainer/" + i);
                enemies.Add(new BattleEnemyMember(member.Monster, member.Level,
                    GameBalance.Current.EnemyStats(map, node, member.Monster, member.Level),
                    skillSeed, node.Strategy, battle.DifficultyTier));
            }
            battle.ConfigureTrainerTeam(enemies);
            int landed = 0;
            while (!battle.IsOver && battle.TurnNumber < TurnLimit)
            {
                if (battle.NeedsPlayerReplacement)
                {
                    int replacement = -1;
                    for (int i = 0; i < battle.PlayerPartyCount; i++) if (battle.CanSwitchPlayer(i)) { replacement = i; break; }
                    Assert.That(replacement, Is.GreaterThanOrEqualTo(0));
                    int before = battle.TurnNumber;
                    Assert.That(battle.TrySwitchPlayer(replacement), Is.True);
                    Assert.That(battle.TurnNumber, Is.EqualTo(before), "A forced replacement costs no extra turn.");
                    continue;
                }
                int prior = battle.TurnNumber, target = battle.ActiveEnemyIndex;
                int choice = tactical ? (int)choose.Invoke(null, new object[] { battle, battle.PlayerMonster.Passive, battle.EnemyMonster.Passive }) : -1;
                if (choice < 0) battle.Attack(false);
                else Assert.That(battle.TryUseSkill(choice), Is.True, "The existing tactical policy must choose a legal skill.");
                if (opponentHits != null)
                {
                    if (battle.LastPlayerDamage + battle.LastPlayerShieldAbsorbed > 0) landed++;
                    if (battle.ActiveEnemyIndex != target || battle.Victory) { opponentHits.Add(landed); landed = 0; }
                }
                if (moves != null && battle.LastEnemySkill != null)
                    moves.Add(battle.LastEnemySkill.Id + " (" + battle.LastEnemySkill.Kind + ")");
                Assert.That(battle.TurnNumber, Is.EqualTo(prior + 1), "Each combat decision must advance exactly one turn.");
            }
            return new Outcome(battle.Victory, !battle.IsOver, battle.TurnNumber);
        }
    }
}
