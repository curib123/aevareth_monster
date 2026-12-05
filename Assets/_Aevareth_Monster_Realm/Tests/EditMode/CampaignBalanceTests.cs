using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CampaignBalanceTests
    {
        [TestCase("verdant-reach", 11, "leafkit,bramblekin,barkskip,mosshellet", "gameplay-trainer-001,guardian")]
        [TestCase("clearpane-terraces", 45, "leafkit,cogwyrm,glasswing,hoardlet", "gameplay-trainer-003,gameplay-trainer-004,guardian")]
        [TestCase("twinfold-confluence", 92, "orblet,auram,cogwyrm,leafkit", "gameplay-trainer-002,gameplay-trainer-005,guardian")]
        [TestCase("eclipse-eternum", 100, "eclipsedrake,orblet,cogwyrm,auram", "gameplay-trainer-002,gameplay-trainer-004,guardian")]
        public void MeasureMatchedCampaignTrainingBuilds(string world, int level, string partyIds, string encounterIds)
        {
            const string monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var map = RealmAdventureCatalog.Load().Worlds.Single(candidate => candidate.Id == world);
            var party = partyIds.Split(',').Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + id + ".asset")).ToArray();
            Assert.That(party, Has.None.Null);
            var pick = OriginVisibleMove(observedOnly: true);
            (string Name, int Offence, int Defence, int Critical)[] builds = {
                ("Offence", 65, 10, 10), ("Defence", 20, 55, 0), ("Critical", 30, 10, 50), ("Balanced", 35, 25, 10),
                ("Support", 20, 30, 10), ("Status", 30, 15, 10), ("Control", 25, 35, 10), ("Hybrid", 45, 25, 15)
            };
            int[] seeds = { 7, 43, 109 };
            foreach (string id in encounterIds.Split(','))
            {
                var node = map.Nodes.Single(candidate => candidate.Id == id);
                Assert.That(node.TryGetTrainerTeam(out var opponents, out string error), Is.True, error);
                var first = opponents[0];
                BattleSkill[][] moves = party.Select(SharedMoves).ToArray();
                foreach (int readiness in new[] { 100, 75 })
                foreach (var build in builds)
                foreach (int leadIndex in new[] { 0, 1 })
                foreach (int seed in seeds)
                {
                    var members = party.Select((monster, index) =>
                    {
                        var stats = BuildStats(monster, build.Offence, build.Defence, build.Critical);
                        var charges = moves[index].ToDictionary(skill => skill.Id, skill => Math.Max(1, skill.MaxUses * readiness / 100));
                        return new BattlePartyMember(monster, level, Math.Max(1, stats.MaxHp * readiness / 100), stats, moves[index], charges);
                    }).ToArray();
                    if (leadIndex == 1) (members[0], members[1]) = (members[1], members[0]);
                    var lead = members[0];
                    int enemySeed = SkillLearning.Seed(seed, first.Monster.Id);
                    MonsterStats EnemyStats(TrainerTeamMember member) =>
                        GameBalance.Current.EnemyStats(map, node, member.Monster, member.Level, stage: member.Stage);
                    var battle = new BattleState(lead.Definition, first.Monster, true, seed, lead.Level, first.Level,
                        currentHp: lead.CurrentHp, playerStats: lead.Stats, equippedSkills: lead.Skills,
                        enemySkillSeed: enemySeed, enemyStats: EnemyStats(first), strategy: node.Strategy,
                        difficultyTier: node.DifficultyTier, enemyStage: first.Stage);
                    battle.ConfigurePlayerParty(members);
                    battle.ConfigureTrainerTeam(opponents.Select((member, index) => new BattleEnemyMember(member.Monster, member.Level,
                        EnemyStats(member), index == 0 ? enemySeed : SkillLearning.Seed(seed, member.Monster.Id + "/trainer/" + index),
                        node.Strategy, node.DifficultyTier, stage: member.Stage)).ToArray());
                    int skillUses = 0, command;
                    long outgoing = 0, incoming = 0, healing = 0, shielded = 0, reflected = 0;
                    int applications = 0, payoffs = 0;
                    var casts = new Dictionary<string, int>(StringComparer.Ordinal);
                    for (command = 0; command < 180 && !battle.IsOver; command++)
                    {
                        int move = battle.NeedsPlayerReplacement ? -1 : pick(battle, battle.PlayerMonster.Passive, battle.EnemyMonster.Passive);
                        if (move >= 0)
                        {
                            BattleSkill cast = battle.Skills[move];
                            Assert.That(battle.TryUseSkill(move), Is.True);
                            skillUses++;
                            casts[cast.Id] = casts.TryGetValue(cast.Id, out int count) ? count + 1 : 1;
                            applications += cast.Effects?.Applies != null && cast.Effects.Applies != ElementalCondition.None &&
                                battle.LastPlayerDebuffApplied == true ? 1 : 0;
                            payoffs += battle.LastPlayerCombo ? 1 : 0;
                            RecordTurn();
                            continue;
                        }
                        int reserve = Enumerable.Range(0, battle.PlayerPartyCount).Where(battle.CanSwitchPlayer)
                            .Where(index => battle.NeedsPlayerReplacement || Enumerable.Range(0, battle.GetPartySkills(index).Count)
                                .Any(slot => battle.GetPartySkillUses(index, slot) > 0)).DefaultIfEmpty(-1).First();
                        if (reserve < 0) break;
                        int previousTurn = battle.TurnNumber;
                        Assert.That(battle.TrySwitchPlayer(reserve), Is.True);
                        if (battle.TurnNumber > previousTurn) RecordTurn();
                    }
                    Assert.That(command, Is.LessThan(180), $"{world}/{id} stalled with the {build.Name} build.");
                    var remaining = Enumerable.Range(0, battle.PlayerPartyCount).Select(battle.GetPartyMember).ToArray();
                    int survivors = remaining.Count(member => !member.IsDefeated);
                    double health = 100d * remaining.Sum(member => member.Hp) / remaining.Sum(member => member.MaxHp);
                    int support = Enumerable.Range(0, battle.PlayerPartyCount).Sum(index => battle.GetPartyContribution(index).SupportActions);
                    TestContext.WriteLine(FormattableString.Invariant(
                        $"TRAINING_BUILD,{world},{level},{id},{build.Name},{lead.Definition.Id},{seed},{battle.Victory},{battle.TurnNumber},{skillUses},{survivors},{health:F1},{support},{readiness}"));
                    var remainingUses = Enumerable.Range(0, battle.PlayerPartyCount).Select(member =>
                        Enumerable.Range(0, battle.GetPartySkills(member).Count).Select(slot => battle.GetPartySkillUses(member, slot)))
                        .SelectMany(uses => uses).ToArray();
                    string usedMoves = string.Join('|', casts.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                        .Select(entry => FormattableString.Invariant($"{entry.Key}={entry.Value}")));
                    TestContext.WriteLine(FormattableString.Invariant(
                        $"TRAINING_BUILD_EFFECTS,{world},{id},{build.Name},{lead.Definition.Id},{seed},{readiness},{outgoing},{incoming},{healing},{shielded},{reflected},{applications},{payoffs},{remainingUses.Sum()},{remainingUses.Count(uses => uses == 0)},{usedMoves}"));

                    void RecordTurn()
                    {
                        outgoing += battle.LastPlayerDamage;
                        incoming += battle.LastEnemyDamage;
                        healing += battle.LastPlayerHealing;
                        shielded += battle.LastEnemyShieldAbsorbed;
                        reflected += battle.LastEnemyReflected;
                    }
                }

                BattleSkill[] SharedMoves(MonsterDefinition monster)
                {
                    var eligible = SkillLearning.Progression(monster)
                        .Where(skill => builds.All(build => SkillLearning.Eligible(skill, monster, level,
                            BuildStats(monster, build.Offence, build.Defence, build.Critical))))
                        .OrderByDescending(skill => skill.DealsDamage ? skill.PowerPercent *
                            Elements.EffectivenessPercent(skill.Element, first.Monster.Element) / 100 : 0).ToArray();
                    var primary = eligible.First(skill => skill.DealsDamage);
                    return new[] { primary }.Concat(eligible.Where(skill => skill.Kind == SkillKind.Shield).Take(1))
                        .Concat(eligible.Where(skill => skill.Status >= StatusKind.Weaken).Take(1))
                        .Concat(eligible).Distinct().Take(4).ToArray();
                }
            }

            MonsterStats BuildStats(MonsterDefinition monster, int offence, int defence, int critical)
            {
                int points = MonsterGrowth.PointBudget(level, monster.EvolutionFront.Length);
                var allocation = new StatAllocation { Offence = points * offence / 100,
                    Defence = points * defence / 100, Critical = points * critical / 100 };
                allocation.Hp = points - allocation.Total;
                return MonsterStats.For(monster, level, allocation);
            }
        }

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

        [Test]
        public void ProjectExperienceForEveryRequiredWinOnTheSoloRoute()
        {
            var catalog = RealmAdventureCatalog.Load();
            var maps = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            Assert.That(maps, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            var player = maps[0].EncounterPool.Single(monster => monster.Id == "leafkit");
            var rewardMethod = typeof(BattleExperienceDistribution).GetMethod("EncounterReward", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(rewardMethod, Is.Not.Null);
            var rewardFor = (Func<BattleState, NodeTrigger, bool, int>)rewardMethod.CreateDelegate(typeof(Func<BattleState, NodeTrigger, bool, int>));
            int experience = MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel);
            var shop = CommerceCatalog.Load();
            TestContext.WriteLine("All fights on the authored hunt route are assumed won with one companion. No side encounters, losses, captures or growth items.");
            TestContext.WriteLine("chapter,world,encounter,kind,enemy_max_level,level_before,xp_before,reward,xp_after,level_after,first_clear_coins,repeat_coins,prism_price,heal_price,companion_price,xp_target");

            for (int index = 0; index < maps.Length; index++)
            {
                var map = maps[index];
                var story = catalog.WorldStories.Single(entry => entry.WorldId == map.Id);
                var battles = story.GameplayObjectives.Where(objective => objective.Kind == GameplayObjectiveKind.Main)
                    .SelectMany(objective => objective.Requirements.All.Concat(objective.Requirements.Any.Take(1)))
                    .Where(condition => condition.Kind == ScenarioConditionKind.DefeatedEncounter ||
                        condition.Kind == ScenarioConditionKind.ResolvedEncounter).Select(condition => condition.Key)
                    .Append(map.GuardianChallengeNodeId).Distinct(StringComparer.Ordinal);
                foreach (string id in battles)
                {
                    var node = map.Nodes.Single(candidate => candidate.Id == id);
                    int level = MonsterGrowth.LevelFromExperience(experience);
                    var battle = CreateProjectedWin(map, node, player, level);
                    int ordinary = rewardFor(battle, node.Trigger, false);
                    int reward = CampaignBattleExperience.ForFirstVictory(map, node, experience, ordinary);
                    int after = Math.Min(MonsterGrowth.MaxExperience, experience + reward);
                    int enemyMax = Enumerable.Range(0, battle.EnemyTeamCount).Max(slot => battle.GetEnemyTeamMember(slot).Level);
                    TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15}",
                        index + 1, map.Id, id, node.Trigger, enemyMax, level, experience, reward, after, MonsterGrowth.LevelFromExperience(after),
                        node.RewardCoins, GameBalance.Current.CampaignCoins(index + 1, node.Trigger),
                        shop.FindItem(ItemIds.Prism(map.Element)).Price, shop.FindItem(ItemIds.VitalDraught).Price, shop.MonsterPrice,
                        MonsterGrowth.ExperienceForLevel(enemyMax)));
                    experience = after;
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SampleOriginChampionChallengeAtRepresentativeDepths(bool mixed) =>
            SampleOriginChampion(mixed, observedOnly: false);

        [TestCase(false)]
        [TestCase(true)]
        public void SampleOriginChampionUsingObservedCombat(bool mixed) =>
            SampleOriginChampion(mixed, observedOnly: true);

        private static void SampleOriginChampion(bool mixed, bool observedOnly)
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var catalog = RealmAdventureCatalog.Load();
            var origin = catalog.Worlds.Single(map => map.IsEndless);
            var boss = origin.Nodes.Single(node => node.Id == origin.GuardianChallengeNodeId);
            var campaign = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            var party = mixed
                ? campaign.Reverse().Skip(1).SelectMany(map => map.EncounterPool)
                    .Where(monster => monster.Kind == MonsterKind.Wild && !monster.IsRetired)
                    .GroupBy(monster => monster.Element).Take(4)
                    .Select(group => group.OrderByDescending(monster => monster.Attack)
                        .ThenBy(monster => monster.Id, StringComparer.Ordinal).First()).ToArray()
                : campaign.Last().EncounterPool.Where(monster => monster.Kind == MonsterKind.Wild && !monster.IsRetired)
                    .Take(4).ToArray();
            Assert.That(party, Has.Length.EqualTo(4));
            if (mixed) Assert.That(party.Select(monster => monster.Element), Is.Unique);
            var roster = origin.EncounterPool.Concat(origin.PostgameRoster).Concat(party).Distinct().ToArray();
            var pick = OriginVisibleMove(observedOnly);
            var rules = GameBalance.Current;
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "origin-audit-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            string profile = mixed ? "mixed" : "eclipse";
            if (observedOnly) profile += "-observed";
            TestContext.WriteLine($"Origin Champion: {profile} party ({string.Join(", ", party.Select(monster => monster.Id))}), allocated stats, full HP/uses, no items, skill-card and party actions only. " +
                "The first generated offer, encounter and outcome are read from production WorldSession. This does not replay the earlier convergences.");
            TestContext.WriteLine("depth,seed,party_level,enemy_count,enemy_min_level,enemy_max_level,band_min,band_max,difficulty,hp,route_budget,turns,won,coins,crystals,profile");
            try
            {
                foreach (int depth in new[] { 1, 4, 6, 12, 21, 52 })
                foreach (int level in new[] { 95, 100 })
                foreach (int seed in new[] { 7, 43, 109 })
                {
                    string path = Path.Combine(directory, $"{depth}-{level}-{seed}.json");
                    WritePreparedOriginSave(path, campaign, party, depth, level, seed);
                    var session = new WorldSession(path, () => new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)) { ExplorationContent = false };
                    Assert.That(session.TryInitializeAdventure(catalog, CommerceCatalog.Load(), party[0].Id, roster), Is.True, session.LastError);
                    Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
                    Assert.That(session.Progress.Endless.Depth, Is.EqualTo(depth));
                    Assert.That(session.TryBeginPlatformerTravel(origin, boss.Id), Is.True, session.LastError);
                    Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                    Assert.That(session.VisitNode(origin, boss.Id, seed), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                    string quotedChallenge = session.GetEndlessChallengeDescription(origin, boss);
                    var battle = session.CreateBattle(party[0].Id, roster, seed);
                    Assert.That(quotedChallenge, Is.EqualTo(EndlessChallenge.Description(battle.Challenge)));
                    Assert.That(battle.PlayerPartyCount, Is.EqualTo(party.Length));
                    Assert.That(battle.PlayerLevel, Is.EqualTo(level));
                    var enemies = Enumerable.Range(0, battle.EnemyTeamCount).Select(battle.GetEnemyTeamMember).ToArray();
                    var band = rules.PostgameLevelsForTier(depth + 1);
                    Assert.That(enemies.Select(enemy => enemy.Level), Is.All.InRange(band.MinimumLevel, band.MaximumLevel));
                    for (int slot = 0; slot < enemies.Length; slot++)
                    {
                        var enemy = enemies[slot];
                        var stats = EndlessChallenge.Apply(rules.EnemyStats(origin, boss, enemy.Definition, enemy.Level,
                            battle.Strategy, battle.DifficultyTier, enemy.Stage), battle.Challenge, reserve: slot > 0);
                        int expectedHp = slot == 0 || battle.Challenge == EndlessChallengeKind.None ? stats.MaxHp :
                            Math.Max(1, stats.MaxHp * rules.EndlessChampionReserveStatPercent / 100);
                        Assert.That(enemy.MaxHp, Is.EqualTo(expectedHp), $"Origin depth {depth}, enemy slot {slot}.");
                    }
                    int oldCoins = session.Progress.Coins, oldCrystals = session.Progress.Crystals;
                    FinishOriginChampion(session, battle, pick);
                    TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15}",
                        depth, seed, level, enemies.Length, enemies.Min(enemy => enemy.Level), enemies.Max(enemy => enemy.Level),
                        band.MinimumLevel, band.MaximumLevel, battle.DifficultyTier, enemies.Sum(enemy => enemy.MaxHp), rules.EndlessObjectiveStepsFor(depth),
                        battle.TurnNumber, battle.Victory ? 1 : 0, session.Progress.Coins - oldCoins, session.Progress.Crystals - oldCrystals, profile));
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static Func<BattleState, PassiveKind, PassiveKind, int> OriginVisibleMove(bool observedOnly = false)
        {
            var choose = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit")
                ?.GetMethod(observedOnly ? "ChoosePlayerObservableMove" : "ChooseVisibleMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null);
            return (Func<BattleState, PassiveKind, PassiveKind, int>)choose.CreateDelegate(typeof(Func<BattleState, PassiveKind, PassiveKind, int>));
        }

        private static int FinishOriginChampion(WorldSession session, BattleState battle, Func<BattleState, PassiveKind, PassiveKind, int> pick,
            ItemDefinition medicine = null, bool considerVoluntarySwitching = false)
        {
            int voluntarySwitches = 0;
            for (int commands = 0; commands < 180 && !battle.IsOver; commands++)
            {
                if (medicine != null && !battle.NeedsPlayerReplacement && battle.PlayerHp * 2 < battle.PlayerMaxHp &&
                    session.BattleItemUseError(battle, medicine, battle.ActivePlayerIndex).Length == 0)
                {
                    Assert.That(session.TryUseBattleItem(battle, medicine, Guid.NewGuid().ToString("N")), Is.True, session.LastError);
                    continue;
                }
                int move = battle.NeedsPlayerReplacement ? -1 : pick(battle, battle.PlayerMonster.Passive, battle.EnemyMonster.Passive);
                if (move >= 0)
                {
                    int substitute = considerVoluntarySwitching ? BetterOriginMatchup(battle, move) : -1;
                    if (substitute >= 0)
                    {
                        Assert.That(session.TrySwitchBattleMonster(battle, substitute, Guid.NewGuid().ToString("N"), battle.TurnNumber),
                            Is.True, session.LastError);
                        voluntarySwitches++;
                        continue;
                    }
                    Assert.That(session.TryUseBattleSkill(battle, move), Is.True, session.LastError);
                    continue;
                }
                int reserve = Enumerable.Range(0, battle.PlayerPartyCount).Where(battle.CanSwitchPlayer)
                    .Where(index => battle.NeedsPlayerReplacement || Enumerable.Range(0, battle.GetPartySkills(index).Count)
                        .Any(slot => battle.GetPartySkillUses(index, slot) > 0)).DefaultIfEmpty(-1).First();
                if (reserve >= 0)
                    Assert.That(session.TrySwitchBattleMonster(battle, reserve, Guid.NewGuid().ToString("N"), battle.TurnNumber), Is.True, session.LastError);
                else
                {
                    Assert.That(session.TryBattleRetreat(battle), Is.True, session.LastError);
                    return voluntarySwitches;
                }
            }
            Assert.That(battle.IsOver, Is.True, $"Origin depth {session.Progress.Endless.Depth} stalled.");
            return voluntarySwitches;
        }

        private static int BetterOriginMatchup(BattleState battle, int selectedMove)
        {
            if (battle.PreviewSkillDamage(selectedMove) >= (long)battle.EnemyHp + battle.EnemyShield) return -1;
            int active = battle.ActivePlayerIndex;
            int activeScore = Score(active);
            return Enumerable.Range(0, battle.PlayerPartyCount).Where(battle.CanSwitchPlayer)
                .Select(index => (Index: index, Score: Score(index)))
                .Where(candidate => candidate.Score >= activeScore + 35)
                .OrderByDescending(candidate => candidate.Score).Select(candidate => candidate.Index).DefaultIfEmpty(-1).First();

            int Score(int index)
            {
                var companion = battle.GetPartyMember(index);
                int attack = battle.GetPartySkills(index).Select((skill, slot) => (Skill: skill, Slot: slot))
                    .Where(move => move.Skill.DealsDamage && battle.GetPartySkillUses(index, move.Slot) > 0)
                    .Select(move => move.Skill.PowerPercent * Elements.EffectivenessPercent(move.Skill.Element, battle.EnemyElement) / 100)
                    .DefaultIfEmpty(0).Max();
                if (attack == 0) return int.MinValue / 2;
                int incoming = Elements.EffectivenessPercent(battle.EnemyElement, companion.Definition.Element);
                return attack - incoming + (int)((long)100 * companion.Hp / companion.MaxHp);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MeasureConsecutiveOriginGatesFromARecoveredLevelCappedParty(bool buyMedicine) =>
            MeasureConsecutiveOriginGates(buyMedicine, observed: false, considerVoluntarySwitching: false);

        [TestCase(21, false, false)]
        [TestCase(21, false, true)]
        [TestCase(21, true, false)]
        [TestCase(21, true, true)]
        [TestCase(52, true, false)]
        [TestCase(52, true, true)]
        public void MeasureObservedOriginGatesWithMatchedSwitchPolicies(int firstDepth, bool buyMedicine, bool considerVoluntarySwitching) =>
            MeasureConsecutiveOriginGates(buyMedicine, observed: true, considerVoluntarySwitching, firstDepth);

        private enum OriginTraining { Balanced, Offence, Differentiated }

        [TestCase(21, false)]
        [TestCase(21, true)]
        [TestCase(52, false)]
        [TestCase(52, true)]
        public void MeasureOriginGatesWithDistinctTrainingPlans(int firstDepth, bool offenceHeavy) =>
            MeasureConsecutiveOriginGates(buyMedicine: true, observed: true, considerVoluntarySwitching: false, firstDepth,
                offenceHeavy ? OriginTraining.Offence : OriginTraining.Differentiated);

        [TestCase(21, 43, false)]
        [TestCase(21, 43, true)]
        [TestCase(52, 43, false)]
        [TestCase(52, 43, true)]
        [TestCase(52, 109, false)]
        [TestCase(52, 109, true)]
        public void MeasureOriginGatesWithMixedElements(int firstDepth, int seed, bool offenceHeavy) =>
            MeasureConsecutiveOriginGates(buyMedicine: true, observed: true, considerVoluntarySwitching: false, firstDepth,
                offenceHeavy ? OriginTraining.Offence : OriginTraining.Differentiated, mixedRoster: true, seed: seed);

        [TestCase(21, 43)]
        [TestCase(52, 43)]
        [TestCase(52, 109)]
        public void MeasureOriginGatesWithPreparedSupportLoadouts(int firstDepth, int seed) =>
            MeasureConsecutiveOriginGates(buyMedicine: true, observed: true, considerVoluntarySwitching: false,
                firstDepth, OriginTraining.Differentiated, mixedRoster: true, seed: seed, prepareSupport: true);

        [TestCase(false)]
        [TestCase(true)]
        public void MeasureOriginPreparationWithAnEarnedSkillMemoryTome(bool buyTome) =>
            MeasureConsecutiveOriginGates(buyMedicine: true, observed: true, considerVoluntarySwitching: false,
                firstDepth: 21, training: OriginTraining.Differentiated, mixedRoster: true, prepareSupport: true,
                skillMemoryTrial: buyTome);

        [Test]
        public void OriginChampionMasteryPersistsOneRewardAcrossDistinctWins() =>
            MeasureConsecutiveOriginGates(buyMedicine: true, observed: true, considerVoluntarySwitching: false,
                firstDepth: 52, training: OriginTraining.Offence, verifyMastery: true);

        private static void MeasureConsecutiveOriginGates(bool buyMedicine, bool observed, bool considerVoluntarySwitching,
            int firstDepth = 21, OriginTraining training = OriginTraining.Balanced, bool mixedRoster = false, int seed = 43,
            bool verifyMastery = false, bool prepareSupport = false, bool? skillMemoryTrial = null)
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            var catalog = RealmAdventureCatalog.Load();
            var commerce = CommerceCatalog.Load();
            var medicine = buyMedicine ? commerce.FindItem(ItemIds.GreaterVitalDraught) : null;
            var campaign = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            var origin = catalog.Worlds.Single(map => map.IsEndless);
            var boss = origin.Nodes.Single(node => node.Id == origin.GuardianChallengeNodeId);
            var gate = origin.Nodes.Single(node => node.Trigger == NodeTrigger.Portal && node.TargetWorldId == origin.Id);
            var party = campaign.Last().EncounterPool.Where(monster => monster.Kind == MonsterKind.Wild && !monster.IsRetired).Take(4).ToArray();
            Assert.That(party, Has.Length.EqualTo(4));
            if (mixedRoster)
            {
                var available = campaign.SelectMany(map => map.EncounterPool.Concat(map.PostgameRoster))
                    .Where(monster => monster != null && monster.Kind == MonsterKind.Wild && !monster.IsRetired)
                    .Distinct().ToDictionary(monster => monster.Id);
                party = new[] { "orblet", "auram", "cogwyrm", "leafkit" }.Select(id => available[id]).ToArray();
                Assert.That(party.Select(monster => monster.Element).Distinct().Count(), Is.EqualTo(4));
            }
            var roster = origin.EncounterPool.Concat(origin.PostgameRoster).Concat(party).Distinct().ToArray();
            var pick = OriginVisibleMove(observed);
            var enterGate = (Func<WorldSession, MapDefinition, MapNodeDefinition, MapDefinition, bool, bool>)typeof(WorldSession)
                .GetMethod("TryUsePortal", BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { typeof(MapDefinition), typeof(MapNodeDefinition), typeof(MapDefinition), typeof(bool) }, null)
                .CreateDelegate(typeof(Func<WorldSession, MapDefinition, MapNodeDefinition, MapDefinition, bool, bool>));
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "chain-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "run.json");
            int maxRuns = verifyMastery ? 7 : 5;
            DateTime time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            try
            {
                string[][] loadouts = prepareSupport ? new[]
                {
                    new[] { "psychic-echo-palm-series", "psychic-mindquake-dome", "psychic-prism-mind-ward", "light-prism-lance-salvo" },
                    new[] { "light-radiant-lance-charge", "light-prism-lance-salvo", "light-sunpierce-ray", "water-torrent-combo" },
                    new[] { "electric-lightning-strike", "electric-chainspark-lash", "electric-faraday-lattice", "dragonic-scale-piston" },
                    new[] { "grass-rootbind-crush", "grass-thornbind", "grass-thornspire-barrage", "fire-flarecaster-salvo" }
                } : null;
                const int trainingSlot = 1;
                const string previousMove = "psychic-mindwave-ripple", preparedMove = "psychic-mindquake-dome";
                if (skillMemoryTrial.HasValue) loadouts[0][trainingSlot] = previousMove;
                WritePreparedOriginSave(path, campaign, party, firstDepth, MonsterGrowth.MaxLevel, seed, training, loadouts);
                TestContext.WriteLine("ORIGIN_TRAINING plan=" + training + " roster=" +
                    string.Join(",", party.Select(monster => monster.Id)));
                var session = Open();
                Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
                Assert.That(session.OriginChampionConditionCount, Is.EqualTo(6));
                if (prepareSupport)
                {
                    for (int i = 0; i < party.Length; i++)
                        Assert.That(session.Progress.GetEquippedSkills(party[i]).Select(skill => skill?.Id),
                            Is.EqualTo(loadouts[i]), party[i].Id);
                }
                TestContext.WriteLine("depth,challenge,turns,won,coins,crystals,recovery_seconds,reopened_depth,medicine_cost,medicine_used,voluntary_switches");
                int clears = 0;
                var mastered = new HashSet<EndlessChallengeKind>();
                bool boughtMemoryTome = false;
                for (int depth = firstDepth; depth < firstDepth + maxRuns; depth++)
                {
                    if (skillMemoryTrial == true && depth == firstDepth + 1)
                    {
                        var item = commerce.FindItem(ItemIds.LearnSkillItem);
                        Assert.That(item, Is.Not.Null);
                        int earned = session.Progress.Coins;
                        Assert.That(earned, Is.GreaterThanOrEqualTo(item.Price));
                        Assert.That(session.Progress.GetItemCount(item.Id), Is.Zero);
                        Assert.That(session.TryPurchaseItem(commerce, item.Id, 1, Guid.NewGuid().ToString("N")), Is.True, session.LastError);
                        Assert.That(session.TryLearnSkill(party[0].Id, preparedMove, trainingSlot, previousMove,
                            party[0].Id, roster, Guid.NewGuid().ToString("N")), Is.True, session.LastError);
                        boughtMemoryTome = true;
                        session = Open();
                        Assert.That(session.Progress.Coins, Is.EqualTo(earned - item.Price));
                        Assert.That(session.Progress.GetItemCount(item.Id), Is.Zero);
                        Assert.That(session.Progress.GetEquippedSkills(party[0])[trainingSlot].Id, Is.EqualTo(preparedMove));
                        TestContext.WriteLine($"ORIGIN_PREPARATION_SPEND depth={depth} coins_earned={earned} tome_cost={item.Price}");
                    }
                    int cost = 0;
                    int stock = medicine != null ? session.Progress.GetItemCount(medicine.Id) : 0;
                    if (medicine != null && depth > firstDepth)
                    {
                        int quantity = Math.Min(2 - stock, session.Progress.Coins / medicine.Price);
                        if (quantity > 0)
                        {
                            int before = session.Progress.Coins;
                            Assert.That(session.TryPurchaseItem(commerce, medicine.Id, quantity, Guid.NewGuid().ToString("N")), Is.True, session.LastError);
                            cost = before - session.Progress.Coins;
                            stock += quantity;
                            Assert.That(cost, Is.EqualTo(quantity * medicine.Price));
                        }
                    }
                    Assert.That(session.TryBeginPlatformerTravel(origin, boss.Id), Is.True, session.LastError);
                    Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                    int coins = session.Progress.Coins, crystals = session.Progress.Crystals;
                    Assert.That(session.VisitNode(origin, boss.Id, seed), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                    var accepted = session.CreateBattle(party[0].Id, roster, seed);
                    var acceptedHp = Enumerable.Range(0, accepted.EnemyTeamCount).Select(index => accepted.GetEnemyTeamMember(index).MaxHp).ToArray();
                    session = Open();
                    Assert.That(session.TryResumeItemBattle(new[] { origin }, roster, party[0].Id), Is.True, session.LastError);
                    var battle = session.CreateBattle(party[0].Id, roster, seed);
                    Assert.That(Enumerable.Range(0, battle.EnemyTeamCount).Select(index => battle.GetEnemyTeamMember(index).MaxHp), Is.EqualTo(acceptedHp));
                    int switches = FinishOriginChampion(session, battle, pick, medicine, considerVoluntarySwitching);
                    if (prepareSupport)
                    {
                        var contribution = Enumerable.Range(0, battle.PlayerPartyCount).Select(battle.GetPartyContribution).ToArray();
                        TestContext.WriteLine($"ORIGIN_SUPPORT depth={depth} actions={contribution.Sum(result => result.SupportActions)} " +
                            $"shield_absorbed={contribution.Sum(result => result.ShieldAbsorbed)} healing={contribution.Sum(result => result.HealingPerformed)}");
                    }
                    double recovery = 0;
                    int wonCoins = session.Progress.Coins - coins, wonCrystals = session.Progress.Crystals - crystals;
                    if (battle.Victory)
                    {
                        Assert.That(wonCoins, Is.GreaterThan(0));
                        foreach (var companion in party.Where(companion => session.Progress.NeedsRecovery(companion) && !session.IsMonsterSleeping(companion)))
                            Assert.That(session.TrySetMonsterSleeping(companion, true), Is.True, session.LastError);
                        recovery = Math.Ceiling(party.Max(session.RecoverySecondsRemaining));
                        time = time.AddSeconds(recovery);
                        Assert.That(session.TryUpdateRecovery(), Is.True, session.LastError);
                        Assert.That(party.Any(session.Progress.NeedsRecovery), Is.False);
                        Assert.That(enterGate(session, origin, gate, origin, true), Is.True, session.LastError);
                        clears++;
                    }
                    session = Open();
                    Assert.That(session.Progress.Endless.Depth, Is.EqualTo(depth + (battle.Victory ? 1 : 0)));
                    Assert.That(session.HasPendingBattle, Is.False);
                    Assert.That(session.Progress.Coins, Is.EqualTo(coins + wonCoins));
                    Assert.That(session.Progress.Crystals, Is.EqualTo(crystals + wonCrystals));
                    if (battle.Victory && battle.Challenge != EndlessChallengeKind.None) mastered.Add(battle.Challenge);
                    Assert.That(session.OriginChampionConditionsMastered, Is.EqualTo(mastered.Count));
                    bool complete = mastered.Count == session.OriginChampionConditionCount;
                    Assert.That(session.HasOriginChampionMastery, Is.EqualTo(complete));
                    Assert.That(session.Progress.GetItemCount(ItemIds.FieldRecoveryKit),
                        Is.EqualTo(complete ? GameBalance.Current.OriginChampionMasteryKitReward : 0));
                    int used = medicine != null ? stock - session.Progress.GetItemCount(medicine.Id) : 0;
                    TestContext.WriteLine(FormattableString.Invariant(
                        $"{depth},{battle.Challenge},{battle.TurnNumber},{(battle.Victory ? 1 : 0)},{wonCoins},{wonCrystals},{recovery:F0},{session.Progress.Endless.Depth},{cost},{used},{switches}"));
                    if (!battle.Victory) break;
                    Assert.That(session.Progress.Endless.CheckpointId, Is.EqualTo("arrival"));
                }
                if (!observed)
                    Assert.That(clears, Is.GreaterThanOrEqualTo(1), "The measured depth-21 winner must exercise a full gate transition.");
                if (skillMemoryTrial == true)
                    Assert.That(boughtMemoryTome, Is.True, "The party must earn the training purchase from a real Champion victory.");
                if (verifyMastery)
                    Assert.That(session.HasOriginChampionMastery, Is.True, "The chain must defeat all six distinct Origin Champion conditions.");
            }
            finally { Directory.Delete(directory, true); }

            WorldSession Open()
            {
                var session = new WorldSession(path, () => time) { ExplorationContent = false };
                Assert.That(session.TryInitializeAdventure(catalog, commerce, party[0].Id, roster), Is.True, session.LastError);
                return session;
            }
        }

        [Test]
        public void LevelCappedOriginGuidesToItsRotatingTreasureObjectiveAndPaysItOnce()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            var catalog = RealmAdventureCatalog.Load();
            var origin = catalog.Worlds.Single(map => map.IsEndless);
            var campaign = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            var party = campaign.Last().EncounterPool.Where(monster => monster.Kind == MonsterKind.Wild && !monster.IsRetired).Take(4).ToArray();
            var commerce = CommerceCatalog.Load();
            var balance = GameBalance.Current;
            int depth = (balance.EndlessMaxObjectiveSteps - balance.EndlessStartObjectiveSteps) * balance.EndlessDepthsPerObjectiveStep;
            var rotation = balance.PostgameObjectiveRotation;
            int treasureIndex = Array.FindIndex(rotation, objective => objective.Trigger == NodeTrigger.Treasure && objective.Count == 1);
            Assert.That(treasureIndex, Is.GreaterThanOrEqualTo(0));
            int seed = Enumerable.Range(1, 100).First(value => SkillLearning.Seed(value, origin.Id + "/objective") % rotation.Length == treasureIndex);
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "objective-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            var target = (Func<WorldSession, MapDefinition, MapNodeDefinition>)typeof(WorldSession)
                .GetMethod("EndlessObjectiveDestination", BindingFlags.Instance | BindingFlags.NonPublic)
                .CreateDelegate(typeof(Func<WorldSession, MapDefinition, MapNodeDefinition>));
            try
            {
                WritePreparedOriginSave(path, campaign, party, depth, MonsterGrowth.MaxLevel, seed);
                var session = Open();
                Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
                Assert.That(session.IsPostgameAdventureActive, Is.True);
                Assert.That(session.Progress.Endless.Depth, Is.EqualTo(depth));
                Assert.That(target(session, origin).Id, Is.EqualTo("origin-guide-001"));
                Arrive(session, target(session, origin));
                Assert.That(session.GetQuestObjective(), Is.EqualTo("Open chests (0/1)."));
                var chest = target(session, origin);
                Assert.That(chest.Trigger, Is.EqualTo(NodeTrigger.Treasure));
                Assert.That(target(Open(), origin), Is.SameAs(chest));
                Assert.That(session.HasNodeEvent(origin, chest), Is.True);
                int before = session.Progress.Coins;
                Arrive(session, chest);
                session.VisitNode(origin, chest.Id, seed);
                var reopened = Open();
                Assert.That(reopened.HasNodeEvent(origin, chest), Is.False, session.LastError);
                Assert.That(reopened.Progress.Coins - before, Is.GreaterThanOrEqualTo(rotation[treasureIndex].Coins));
                Assert.That(reopened.GetQuestObjective(), Is.Not.EqualTo("Open chests (0/1)."));
                Assert.That(target(reopened, origin), Is.Not.SameAs(chest));
                int committed = reopened.Progress.Coins;
                reopened.VisitNode(origin, chest.Id, seed);
                Assert.That(Open().Progress.Coins, Is.EqualTo(committed));
            }
            finally { Directory.Delete(directory, true); }

            WorldSession Open()
            {
                var session = new WorldSession(path) { ExplorationContent = false };
                Assert.That(session.TryInitializeAdventure(catalog, commerce, party[0].Id, party), Is.True, session.LastError);
                return session;
            }

            void Arrive(WorldSession session, MapNodeDefinition node)
            {
                Assert.That(session.TryBeginPlatformerTravel(origin, node.Id), Is.True, session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
            }
        }

        private static void WritePreparedOriginSave(string path, MapDefinition[] campaign, MonsterDefinition[] party,
            int depth, int level, int seed, OriginTraining training = OriginTraining.Balanced, string[][] loadouts = null)
        {
            string receipts = string.Join(",", campaign.Select(map => $"\"{map.Id}/{map.CampaignCompletionNodeId}\""));
            string ids = string.Join(",", party.Select(monster => $"\"{monster.Id}\""));
            int experience = MonsterGrowth.ExperienceForLevel(level);
            string levels = string.Join(",", party.Select(monster => $"{{\"monsterId\":\"{monster.Id}\",\"experience\":{experience}}}"));
            string allocations = string.Join(",", party.Select((monster, index) =>
            {
                int points = MonsterGrowth.PointBudget(level, monster.EvolutionFront.Length);
                (int offencePercent, int defencePercent, int criticalPercent) = (training, index) switch
                {
                    (OriginTraining.Offence, _) => (70, 10, 5),
                    (OriginTraining.Differentiated, 0) => (55, 15, 10),
                    (OriginTraining.Differentiated, 1) => (35, 40, 0),
                    (OriginTraining.Differentiated, 2) => (45, 10, 25),
                    (OriginTraining.Differentiated, _) => (25, 50, 5),
                    _ => (35, 25, 10)
                };
                int offence = points * offencePercent / 100;
                int defence = points * defencePercent / 100;
                int critical = points * criticalPercent / 100;
                return $"{{\"monsterId\":\"{monster.Id}\",\"offence\":{offence},\"defence\":{defence},\"critical\":{critical},\"hp\":{points - offence - defence - critical}}}";
            }));
            string equipped = loadouts == null ? string.Empty :
                ",\"equippedSkills\":[" + string.Join(",", party.Select((monster, index) =>
                    $"{{\"monsterId\":\"{monster.Id}\",\"skillIds\":[{string.Join(",", loadouts[index].Select(id => "\"" + id + "\""))}]}}")) + "]";
            File.WriteAllText(path, $"{{\"version\":22,\"skillSeed\":{seed},\"completedNodes\":[{receipts}],\"activeMonsterId\":\"{party[0].Id}\"," +
                $"\"capturedMonsterIds\":[{ids}],\"equippedMonsterIds\":[{ids}],\"monsterExperience\":[{levels}],\"statAllocations\":[{allocations}]{equipped}," +
                $"\"endless\":{{\"runSeed\":{seed},\"depth\":{depth},\"bestDepth\":{depth},\"checkpointId\":\"arrival\"}}}}");
        }

        [Test]
        public void MeasureCaptureOddsAcrossTheCampaign()
        {
            var catalog = RealmAdventureCatalog.Load();
            var maps = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            Assert.That(maps, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            TestContext.WriteLine("chapter,world,encounter,wild_full_mismatched,wild_half_matched,wild_low_matched,divine_full_mismatched,divine_half_matched,divine_low_matched,divine_low_after_eight_failures");
            for (int index = 0; index < maps.Length; index++)
            {
                var map = maps[index];
                var story = catalog.WorldStories.Single(entry => entry.WorldId == map.Id);
                var key = story.GameplayObjectives.Where(objective => objective.Kind == GameplayObjectiveKind.Main)
                    .Select(objective => objective.PrimaryRequirement).First(condition => condition?.Kind == ScenarioConditionKind.ResolvedEncounter).Key;
                var node = map.Nodes.Single(entry => entry.Id == key);
                var monster = node.FixedMonster ?? node.WildPool.FirstOrDefault() ?? map.EncounterPool.First();
                var mismatched = Elements.All.First(element => element != monster.Element);
                int hp = GameBalance.Current.EnemyStats(map, node, monster, monster.ResolveEncounterLevel(node.Level)).MaxHp;
                double full = PrismRules.Chance(mismatched, monster.Element, hp, hp, node.CaptureResistance);
                double half = PrismRules.Chance(monster.Element, monster.Element, Math.Max(1, hp / 2), hp, node.CaptureResistance);
                double low = PrismRules.Chance(monster.Element, monster.Element, Math.Max(1, hp / 10), hp, node.CaptureResistance);
                Assert.That(new[] { full, half, low }, Is.Ordered.And.All.InRange(0, 1), map.Id);
                TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F4},{4:F4},{5:F4},{6:F4},{7:F4},{8:F4},{9:F4}",
                    index + 1, map.Id, key, full, half, low, PrismRules.DivineChance(100, 100, false), PrismRules.DivineChance(50, 100, true),
                    PrismRules.DivineChance(10, 100, true), PrismRules.ProtectedDivineChance(10, 100, true, 8)));
            }
        }

        [Test]
        public void MeasureFormStatsAtTheSameLevelAndTraining()
        {
            var catalog = RealmAdventureCatalog.Load();
            var maps = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            Assert.That(maps, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            int level = GameBalance.Current.EvolutionThree;
            TestContext.WriteLine("chapter,world,monster,level,form,hp,offence,defence");
            for (int index = 0; index < maps.Length; index++)
            {
                var map = maps[index];
                var monster = map.EncounterPool.First(family => family != null && !family.IsRetired &&
                    family.Kind == MonsterKind.Wild && family.HasEvolutionStage(MonsterGrowth.MaxEvolutionStage));
                var previous = MonsterStats.For(monster, level, stage: 1);
                for (int stage = 1; stage <= MonsterGrowth.MaxEvolutionStage; stage++)
                {
                    var battle = new BattleState(monster, monster, false, 1, level, level, playerStage: stage, enemyStage: stage);
                    Assert.That(battle.PlayerStage, Is.EqualTo(stage), monster.Id);
                    var stats = MonsterStats.For(monster, level, stage: stage);
                    Assert.That(battle.PlayerMaxHp, Is.EqualTo(stats.MaxHp));
                    if (stage > 1)
                    {
                        Assert.That(stats.MaxHp, Is.GreaterThan(previous.MaxHp), monster.Id);
                        Assert.That(battle.PlayerDefence, Is.GreaterThan(previous.Defence), monster.Id);
                        Assert.That(battle.PlayerAttack, Is.GreaterThan(previous.Offence), monster.Id);
                        Assert.That(stats.CriticalChance, Is.EqualTo(Math.Min(.5f, previous.CriticalChance +
                            GameBalance.Current.EvolutionCriticalBasisPointsPerStage / 10000f + monster.EvolutionCriticalPoints / 100f))
                            .Within(.0001f), monster.Id);
                    }
                    previous = stats;
                    TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7}",
                        index + 1, map.Id, monster.Id, level, stage, battle.PlayerMaxHp, battle.PlayerAttack, battle.PlayerDefence));
                }
            }
        }

        [TestCase("leafkit", 4, 0, 0)]
        [TestCase("cogwyrm", 0, 4, 0)]
        [TestCase("glasswing", 0, 0, 4)]
        public void AuthoredFamilyEvolutionBonusStacksWithSharedFormStats(string family, int hp, int defence, int critical)
        {
            var original = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + family + ".asset");
            Assert.That(original, Is.Not.Null);
            var shared = UnityEngine.Object.Instantiate(original);
            shared.EvolutionHpPercent = shared.EvolutionDefencePercent = shared.EvolutionCriticalPoints = 0;
            int level = GameBalance.Current.EvolutionThree;
            var points = new StatAllocation { Hp = 8, Offence = 5, Defence = 5, Critical = 5 };
            try
            {
                for (int stage = 1; stage <= MonsterGrowth.MaxEvolutionStage && original.HasEvolutionStage(stage); stage++)
                {
                    var bonus = original.GetFamilyEvolutionBonus(stage);
                    Assert.That(bonus, Is.EqualTo((hp * (stage - 1), defence * (stage - 1), critical * (stage - 1))));
                    var standard = MonsterStats.For(shared, level, points, stage);
                    var evolved = MonsterStats.For(original, level, points, stage);
                    int hpBase = MonsterGrowth.ScaleMaxHp(original.MaxHp, level);
                    int defenceBase = MonsterGrowth.ScaleAttack(original.Defence, level);
                    Assert.That(evolved.MaxHp, Is.EqualTo(standard.MaxHp + (hpBase * bonus.HpPercent + 50) / 100));
                    Assert.That(evolved.Defence, Is.EqualTo(standard.Defence + (defenceBase * bonus.DefencePercent + 50) / 100));
                    Assert.That(evolved.Offence, Is.EqualTo(standard.Offence));
                    Assert.That(evolved.CriticalChance, Is.EqualTo(standard.CriticalChance + bonus.CriticalPoints / 100f).Within(.0001f));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(shared); }
        }

        private static BattleState CreateProjectedWin(MapDefinition map, MapNodeDefinition node, MonsterDefinition player, int level)
        {
            const int seed = 1;
            bool trainer = node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss;
            TrainerTeamMember[] opponents;
            if (trainer) Assert.That(node.TryGetTrainerTeam(out opponents, out string error), Is.True, error);
            else
            {
                Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Wild), map.Id + "/" + node.Id);
                var monster = node.FixedMonster ?? node.WildPool.FirstOrDefault() ?? map.EncounterPool.First();
                opponents = new[] { new TrainerTeamMember { Monster = monster, Level = monster.ResolveEncounterLevel(node.Level),
                    Stage = node.GuaranteedWildEvolutionStage } };
            }
            var first = opponents[0];
            // Only the EXP budget is measured. Forced attack power removes wins and losses from the projection.
            var stats = new MonsterStats(10000, 10000, 1000, 0);
            var battle = new BattleState(player, first.Monster, trainer, seed, level, first.Level, playerStats: stats,
                enemyStats: GameBalance.Current.EnemyStats(map, node, first.Monster, first.Level), strategy: node.Strategy,
                difficultyTier: node.DifficultyTier, enemyStage: first.Stage);
            if (trainer)
            {
                battle.ConfigurePlayerParty(new[] { new BattlePartyMember(player, level, stats.MaxHp, stats, battle.Skills) });
                battle.ConfigureTrainerTeam(opponents.Select((member, slot) => new BattleEnemyMember(member.Monster, member.Level,
                    GameBalance.Current.EnemyStats(map, node, member.Monster, member.Level),
                    slot == 0 ? battle.EnemySkillSeed : SkillLearning.Seed(seed, member.Monster.Id + "/trainer/" + slot),
                    node.Strategy, node.DifficultyTier, stage: member.Stage)).ToArray());
            }
            while (!battle.IsOver && battle.TurnNumber < 30) battle.Attack(false);
            Assert.That(battle.Victory, Is.True, map.Id + "/" + node.Id + " projection must reach the victory calculation.");
            return battle;
        }
    }
}
