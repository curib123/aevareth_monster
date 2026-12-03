using System;
using System.Collections.Generic;
using System.Globalization;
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

        internal readonly struct Outcome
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
            var choose = audit?.GetMethod("ChooseVisibleMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null);
            const int seeds = 3;
            var catalog = RealmAdventureCatalog.Load();
            var maps = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            Assert.That(maps, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            TestContext.WriteLine("Campaign trainers, Guardians and one required Wild per world: 3 deterministic seeds per policy. " +
                "Full HP/uses, encounter-level lead and reserves two levels lower, equipped skills and available party switches, no items. " +
                "The offense-heavy party uses the previous region's Wild roster, or rotates the native roster in Verdant. " +
                "The worn party starts three levels below the node, with two-thirds HP and two remaining uses of its first skill. " +
                "Parties are assumed available at the specified levels. These are independent battles.");
            TestContext.WriteLine("chapter,world,encounter,kind,enemies,enemy_level,party,battles,wins,losses,stalls,mean_turns,max_turns,required,profile,enemy_hp");
            var stalled = new List<string>();
            for (int chapter = 1; chapter <= maps.Length; chapter++)
            {
                var map = maps[chapter - 1];
                var trainers = map.Nodes.Where(node => CampaignLevels.IsCampaignBattle(node) && node.Trigger == NodeTrigger.Trainer).ToArray();
                var guardian = map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId);
                var story = catalog.WorldStories.Single(entry => entry.WorldId == map.Id);
                var requiredSites = story.GameplayObjectives.Where(objective => objective.Kind == GameplayObjectiveKind.Main)
                    .SelectMany(objective => objective.Requirements.All.Concat(objective.Requirements.Any.Take(1)))
                    .Select(condition => condition.Key)
                    .Append(guardian.Id).ToHashSet(StringComparer.Ordinal);
                var wild = map.Nodes.FirstOrDefault(node => requiredSites.Contains(node.Id) && node.Trigger == NodeTrigger.Wild);
                Assert.That(wild, Is.Not.Null, map.Id + " has an authored hunt encounter to sample.");
                var players = map.EncounterPool.Where(monster => monster != null && !monster.IsRetired && monster.Kind == MonsterKind.Wild)
                    .GroupBy(monster => monster.Id, StringComparer.Ordinal).Select(group => group.First()).ToArray();
                var alternatives = chapter == 1 ? players.Skip(1).Concat(players.Take(1)).ToArray() :
                    maps[chapter - 2].EncounterPool.Where(monster => monster != null && !monster.IsRetired && monster.Kind == MonsterKind.Wild)
                        .GroupBy(monster => monster.Id, StringComparer.Ordinal).Select(group => group.First()).ToArray();
                Assert.That(trainers, Is.Not.Empty, map.Id);
                Assert.That(players.Length, Is.GreaterThanOrEqualTo(4), map.Id);
                Assert.That(alternatives.Length, Is.GreaterThanOrEqualTo(4), map.Id);
                int preparedTrainerWins = 0;
                foreach (var node in trainers.Append(guardian).Append(wild))
                {
                    TrainerTeamMember[] opponents;
                    if (node.Trigger == NodeTrigger.Wild)
                    {
                        var monster = node.FixedMonster ?? node.WildPool.FirstOrDefault() ?? map.EncounterPool.First();
                        int level = monster.ResolveEncounterLevel(node.Level);
                        opponents = new[] { new TrainerTeamMember { Monster = monster, Level = level,
                            Stage = node.GuaranteedWildEvolutionStage > 0 ? node.GuaranteedWildEvolutionStage :
                                monster.RollWildEvolutionStage(level, 1, node.WildEvolutionStageWeights) } };
                    }
                    else Assert.That(node.TryGetTrainerTeam(out opponents, out string error), Is.True, error);
                    int enemyHp = opponents.Sum(member => GameBalance.Current.EnemyStats(map, node, member.Monster, member.Level,
                        stage: member.Stage).MaxHp);
                    bool required = requiredSites.Contains(node.Id);
                    foreach (var profile in new[] { (Name: "native-solo", Count: 1, Offence: false, Worn: false),
                        (Name: "native-party", Count: 4, Offence: false, Worn: false),
                        (Name: "offence-party", Count: 4, Offence: true, Worn: false),
                        (Name: "worn-party", Count: 4, Offence: false, Worn: true) })
                    {
                        if ((profile.Offence || profile.Worn) && !required) continue;
                        var outcomes = new Outcome[seeds];
                        for (int seed = 1; seed <= seeds; seed++)
                            outcomes[seed - 1] = Simulate(map, node, opponents, profile.Offence ? alternatives : players,
                                profile.Count, seed, true, choose, worn: profile.Worn, offenceHeavy: profile.Offence, visibleOnly: true);
                        int wins = outcomes.Count(outcome => outcome.Victory);
                        int stalls = outcomes.Count(outcome => outcome.Stalled);
                        if (profile.Name == "native-party" && node.Trigger == NodeTrigger.Trainer) preparedTrainerWins += wins;
                        if (stalls > 0) stalled.Add($"{map.Id}/{node.Id}, {profile.Name}: {stalls}");
                        TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11:F1},{12},{13},{14},{15}",
                            chapter, map.Id, node.Id, node.Trigger, opponents.Length, opponents.Max(member => member.Level), profile.Count,
                            seeds, wins, seeds - wins - stalls, stalls, outcomes.Average(outcome => outcome.Turns),
                            outcomes.Max(outcome => outcome.Turns), required ? 1 : 0, profile.Name, enemyHp));
                    }
                }
                Assert.That(preparedTrainerWins, Is.GreaterThan(0), map.Id + " needs achievable trained-party encounters.");
            }
            Assert.That(stalled, Is.Empty, "Capped trials: " + string.Join("; ", stalled));
        }

        [Test]
        public void PsionicRouteComparesPreparedNativeAndMixedElementParties()
        {
            const int seeds = 64;
            var campaign = RealmAdventureCatalog.Load().Worlds;
            var map = campaign.Single(world => world.Id == "psionic-crystal-nexus");
            var native = map.EncounterPool.Where(monster => monster != null && monster.Kind == MonsterKind.Wild && !monster.IsRetired).Take(4).ToArray();
            var previous = campaign.TakeWhile(world => world != map).SelectMany(world => world.EncounterPool)
                .Where(monster => monster != null && monster.Kind == MonsterKind.Wild && !monster.IsRetired)
                .GroupBy(monster => monster.Element).Select(group => group.OrderByDescending(monster => monster.Attack)
                    .ThenBy(monster => monster.Id, StringComparer.Ordinal).First()).ToArray();
            var choose = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit")
                ?.GetMethod("ChooseVisibleMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null);
            Assert.That(native, Has.Length.EqualTo(4));
            TestContext.WriteLine("Psionic Crystal Nexus: 64 seeds per row, four prepared level-95 or level-100 companions, " +
                "full HP and uses, no items. Mixed offence prefers favorable element matchups across previous worlds. " +
                "Only equipped skill cards and party switches are used.");
            TestContext.WriteLine("encounter,profile,party_level,enemy_levels,party,battles,wins,stalls,mean_turns");
            var nativeLevel95Wins = new List<int>();
            foreach (string id in new[] { "gameplay-trainer-003", "gameplay-trainer-004", "gameplay-trainer-005", map.GuardianChallengeNodeId })
            {
                var node = map.Nodes.Single(candidate => candidate.Id == id);
                Assert.That(node.TryGetTrainerTeam(out var opponents, out string error), Is.True, error);
                var mixed = previous.OrderByDescending(monster => opponents.Sum(enemy =>
                        Elements.EffectivenessPercent(monster.Element, enemy.Monster.Element) -
                        Elements.EffectivenessPercent(enemy.Monster.Element, monster.Element)))
                    .ThenByDescending(monster => monster.Attack).ThenBy(monster => monster.Id, StringComparer.Ordinal).Take(4).ToArray();
                Assert.That(mixed, Has.Length.EqualTo(4));
                Assert.That(mixed.Select(monster => monster.Element), Is.Unique);
                foreach (int level in new[] { 95, 100 })
                foreach (var profile in new[] { (Name: "native-balanced", Party: native, Offence: false),
                    (Name: "mixed-offence", Party: mixed, Offence: true) })
                {
                    var outcomes = Enumerable.Range(1, seeds).Select(seed => Simulate(map, node, opponents, profile.Party,
                        4, seed, true, choose, partyLevel: level, offenceHeavy: profile.Offence, visibleOnly: true)).ToArray();
                    int wins = outcomes.Count(outcome => outcome.Victory);
                    int stalls = outcomes.Count(outcome => outcome.Stalled);
                    TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8:F1}",
                        id, profile.Name, level, string.Join("/", opponents.Select(enemy => enemy.Level)),
                        string.Join("/", profile.Party.Select(monster => monster.Id)), seeds, wins,
                        stalls, outcomes.Average(outcome => outcome.Turns)));
                    string context = id + "/" + profile.Name + "/" + level;
                    Assert.That(stalls, Is.Zero, context);
                    Assert.That(wins, Is.GreaterThanOrEqualTo(seeds / 2), context + " remains achievable after preparation.");
                    if (!profile.Offence && level == 95) nativeLevel95Wins.Add(wins);
                }
            }
            Assert.That(nativeLevel95Wins.Last(), Is.LessThanOrEqualTo(nativeLevel95Wins.Min()),
                "At level 95 the Guardian must be at least as challenging as each required trainer.");
            Assert.That(nativeLevel95Wins.Last(), Is.LessThan(seeds), "The Guardian must challenge the on-level native party.");
        }


        [Test]
        public void MeasureLeafkitAtTheVenomfenStoryDuel()
        {
            const int seeds = 64;
            var maps = RealmAdventureCatalog.Load().Worlds;
            var map = maps.Single(world => world.Id == "venomfen-marsh");
            var node = map.Nodes.Single(location => location.Id == "gameplay-trainer-002");
            Assert.That(node.TryGetTrainerTeam(out var opponents, out string error), Is.True, error);
            var candidates = maps.TakeWhile(world => world != map).SelectMany(world => world.EncounterPool)
                .Where(monster => monster.Kind == MonsterKind.Wild && !monster.IsRetired).Distinct().ToArray();
            var lead = candidates.Single(monster => monster.Id == "leafkit");
            var native = new[] { lead }.Concat(candidates.Where(monster => monster != lead && monster.Element == lead.Element)
                .Take(3)).ToArray();
            var mixed = new[] { lead }.Concat(candidates.Where(monster => monster.Element != lead.Element)
                .OrderByDescending(monster => opponents.Sum(enemy => Elements.EffectivenessPercent(monster.Element, enemy.Monster.Element) -
                    Elements.EffectivenessPercent(enemy.Monster.Element, monster.Element)))
                .ThenByDescending(monster => monster.Attack).ThenBy(monster => monster.Id, StringComparer.Ordinal)
                .GroupBy(monster => monster.Element).Select(group => group.First()).Take(3)).ToArray();
            var choose = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit")
                ?.GetMethod("ChooseVisibleMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null);
            TestContext.WriteLine("Leafkit leads four companions with full HP and uses, equipped skill cards, switches and no items.");
            TestContext.WriteLine("enemy_levels,profile,party_level,party,battles,wins,stalls,mean_turns");
            foreach (int level in new[] { 32, GameBalance.Current.CampaignMinimum(Array.IndexOf(maps, map)), node.Level })
            foreach (var profile in new[] { (Name: "Verdant", Party: native, Offence: false),
                (Name: "Mixed elements", Party: mixed, Offence: true) })
            {
                Assert.That(profile.Party, Has.Length.EqualTo(4));
                var outcomes = Enumerable.Range(1, seeds).Select(seed => Simulate(map, node, opponents, profile.Party,
                    4, seed, true, choose, partyLevel: level, offenceHeavy: profile.Offence, visibleOnly: true)).ToArray();
                int stalls = outcomes.Count(outcome => outcome.Stalled);
                Assert.That(stalls, Is.Zero, profile.Name + "/" + level);
                TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7:F1}",
                    string.Join("/", opponents.Select(monster => monster.Level)), profile.Name, level,
                    string.Join("/", profile.Party.Select(monster => monster.Id)), seeds, outcomes.Count(outcome => outcome.Victory),
                    stalls, outcomes.Average(outcome => outcome.Turns)));
            }
        }

        /// <summary>A zero <paramref name="partyLevel"/> keeps the lead at the node's level and reserves two levels lower.</summary>
        internal static Outcome Simulate(MapDefinition map, MapNodeDefinition node, TrainerTeamMember[] opponents, MonsterDefinition[] monsters,
            int count, int seed, bool tactical, MethodInfo choose, bool worn = false, ISet<string> moves = null, List<int> opponentHits = null,
            int partyLevel = 0, bool offenceHeavy = false, bool visibleOnly = false)
        {
            var party = new List<BattlePartyMember>();
            for (int i = 0; i < count; i++)
            {
                var monster = monsters[i];
                int level = partyLevel > 0 ? partyLevel : Math.Max(1, node.Level - (worn ? 3 : i == 0 ? 0 : 2));
                int points = MonsterGrowth.PointBudget(level, Math.Max(1, monster.EvolutionFront?.Length ?? 1));
                int offence = points * (offenceHeavy ? 65 : 35) / 100, defence = points * (offenceHeavy ? 10 : 25) / 100,
                    critical = points / 10;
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
            bool trainer = node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss;
            var battle = new BattleState(lead.Definition, first.Monster, trainer, seed, lead.Level, first.Level,
                lead.CurrentHp, lead.Stats, lead.Skills, lead.RemainingUses, SkillLearning.Seed(seed, first.Monster.Id), enemyStats,
                node.Strategy, node.DifficultyTier, node.CaptureResistance, enemyStage: first.Stage);
            battle.ConfigurePlayerParty(party);
            if (trainer)
            {
                var enemies = new List<BattleEnemyMember>();
                for (int i = 0; i < opponents.Length; i++)
                {
                    var member = opponents[i];
                    int skillSeed = i == 0 ? battle.EnemySkillSeed : SkillLearning.Seed(seed, member.Monster.Id + "/trainer/" + i);
                    enemies.Add(new BattleEnemyMember(member.Monster, member.Level,
                        GameBalance.Current.EnemyStats(map, node, member.Monster, member.Level),
                        skillSeed, node.Strategy, battle.DifficultyTier, stage: member.Stage));
                }
                battle.ConfigureTrainerTeam(enemies);
            }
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
                if (choice < 0 && visibleOnly)
                {
                    int replacement = Enumerable.Range(0, battle.PlayerPartyCount).Where(battle.CanSwitchPlayer)
                        .Where(index => Enumerable.Range(0, battle.GetPartySkills(index).Count)
                            .Any(slot => battle.GetPartySkillUses(index, slot) > 0)).DefaultIfEmpty(-1).First();
                    // The player can retreat when the remaining team has no usable attack.
                    if (replacement < 0) return new Outcome(false, false, battle.TurnNumber);
                    Assert.That(battle.TrySwitchPlayer(replacement), Is.True);
                    continue;
                }
                if (choice < 0) battle.Attack(false);
                else Assert.That(battle.TryUseSkill(choice), Is.True, "The tactical policy must choose a legal skill.");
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
