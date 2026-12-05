using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class StarterBattleBalanceTests
    {
        [Test]
        public void LoadingTheDiscoveredFragmentDoesNotGrantExperience()
        {
            string path = Path.Combine(Path.GetTempPath(), "aevareth-camp-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                string save = "{\"version\":12,\"currentMapId\":\"verdant-reach\",\"skillSeed\":7," +
                    "\"storyFlags\":[\"adventure-complete-verdant-reach-star-5\"]}";
                File.WriteAllText(path, save);
                var oldJourney = new WorldSession(path);
                Assert.That(oldJourney.Progress.GetMonsterExperience("leafkit"), Is.Zero);
                Assert.That(File.ReadAllText(path), Is.EqualTo(save), "Loading preserves the saved discovery.");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AcceptedBattleRetainsItsStatsWhenTheCourseIsRetuned(bool trainer)
        {
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + "leafkit.asset");
            var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + "barkskip.asset");
            var catalog = new[] { player, enemy };
            var map = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            string path = Path.Combine(Path.GetTempPath(), "aevareth-wild-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                map.Id = "wild-balance-test";
                map.Nodes = new[] { new MapNodeDefinition { Id = "meadow", Trigger = trainer ? NodeTrigger.Trainer : NodeTrigger.Wild,
                    TrainerMonster = trainer ? enemy : null, WildPool = new[] { enemy } } };
                var session = new WorldSession(path);
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, "meadow", 1), Is.EqualTo(NodeVisitResult.Battle));
                var accepted = session.CreateBattle(player.Id, catalog, 7);
                string checkpoint = File.ReadAllText(path);
                map.CommonWildBaseHpCap = 13;
                map.CommonWildOffencePercent = 55;
                map.ChallengeBudgets = new[] { new EncounterStatBudget { NodeId = "meadow", HpPercent = 40, OffencePercent = 72, DefencePercent = 25 } };
                var reopened = new WorldSession(path);
                Assert.That(reopened.TryResumeItemBattle(new[] { map }, catalog, player.Id), Is.True, reopened.LastError);
                var resumed = reopened.CreateBattle(player.Id, catalog, 7);
                Assert.That(resumed.EnemyMaxHp, Is.EqualTo(accepted.EnemyMaxHp));
                Assert.That(resumed.EnemyAttack, Is.EqualTo(accepted.EnemyAttack));
                Assert.That(resumed.EnemyDefence, Is.EqualTo(accepted.EnemyDefence));
                Assert.That(resumed.EnemySkillSeed, Is.EqualTo(accepted.EnemySkillSeed));
                Assert.That(resumed.EnemySkills.Select(skill => skill.Id), Is.EqualTo(accepted.EnemySkills.Select(skill => skill.Id)));
                Assert.That(File.ReadAllText(path), Is.EqualTo(checkpoint));
                Assert.That(reopened.TryExecuteBattleCommand(resumed, BattleCommandKind.Retreat, -1, "leave-meadow", 0), Is.True, reopened.LastError);
                Assert.That(reopened.VisitNode(map, "meadow", 1), Is.EqualTo(NodeVisitResult.Battle));
                var fresh = reopened.CreateBattle(player.Id, catalog, 7);
                Assert.That(fresh.EnemyMaxHp, Is.LessThan(accepted.EnemyMaxHp));
                Assert.That(fresh.EnemyAttack, Is.LessThan(accepted.EnemyAttack));
                if (trainer) Assert.That(fresh.EnemyDefence, Is.LessThan(accepted.EnemyDefence));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(map);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [TestCase("oakwarden")]
        [TestCase("tuskroot")]
        public void VerdantGuardianAppliesCheckpointPolicyForAcceptedSpecies(string acceptedSpecies)
        {
            const string data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            MonsterDefinition Monster(string id) => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(data + id + ".asset");
            var starter = Monster("leafkit");
            var current = Monster("tuskroot");
            bool retired = acceptedSpecies == "oakwarden";
            var original = retired ? UnityEngine.Object.Instantiate(Monster(acceptedSpecies)) : current;
            var catalog = new[] { starter, original, current }.Distinct().ToArray();
            var map = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            string path = Path.Combine(Path.GetTempPath(), "aevareth-oakwarden-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Assert.That(original.IsRetired, Is.EqualTo(retired));
                if (retired)
                    original.IsRetired = false;
                map.Id = "verdant-reach";
                var node = new MapNodeDefinition { Id = "guardian", Level = 12, Trigger = NodeTrigger.Boss,
                    TrainerMonster = original, Strategy = EnemyStrategy.Guardian, DifficultyTier = 1 };
                map.GuardianChallengeNodeId = node.Id;
                map.Nodes = new[] { node };
                map.ChallengeBudgets = new[] { new EncounterStatBudget { NodeId = node.Id, HpPercent = 59, OffencePercent = 40, DefencePercent = 10 } };
                var first = new WorldSession(path);
                first.SelectMap(map);
                Assert.That(first.VisitNode(map, node.Id, 7), Is.EqualTo(NodeVisitResult.Battle));
                var accepted = first.CreateBattle(starter.Id, catalog, 7);
                string checkpoint = File.ReadAllText(path);

                node.TrainerMonster = current;
                node.Strategy = EnemyStrategy.Adaptive;
                map.ChallengeBudgets[0].DefencePercent = 60;
                var loaded = new WorldSession(path);
                if (retired)
                {
                    original.IsRetired = true;
                    Assert.That(loaded.TryResumeItemBattle(new[] { map }, catalog, starter.Id), Is.False);
                    Assert.That(File.ReadAllText(path), Is.EqualTo(checkpoint));
                    int coins = loaded.Progress.Coins;
                    Assert.That(loaded.TryClearRemovedRosterBattle(starter.Id, catalog), Is.True, loaded.LastError);
                    loaded = new WorldSession(path);
                    Assert.That(loaded.HasPendingBattle, Is.False);
                    Assert.That(loaded.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(node.Id));
                    Assert.That(loaded.Progress.HasCompleted(map.Id, node.Id), Is.False);
                    Assert.That(loaded.Progress.Coins, Is.EqualTo(coins));
                    Assert.That(loaded.VisitNode(map, node.Id, 7), Is.EqualTo(NodeVisitResult.Battle));
                    Assert.That(loaded.Encounter.Enemy, Is.SameAs(current));
                    Assert.That(loaded.CreateBattle(starter.Id, catalog, 7).Strategy, Is.EqualTo(EnemyStrategy.Adaptive));
                    return;
                }
                Assert.That(loaded.TryResumeItemBattle(new[] { map }, catalog, starter.Id), Is.True, loaded.LastError);
                var resumed = loaded.CreateBattle(starter.Id, catalog, 7);
                Assert.That(resumed.Strategy, Is.EqualTo(EnemyStrategy.Guardian));
                Assert.That(resumed.EnemySkills.Select(s => s.Id), Is.EqualTo(accepted.EnemySkills.Select(s => s.Id)));
                Assert.That(resumed.EnemyDefence, Is.EqualTo(accepted.EnemyDefence));
                Assert.That(resumed.EnemyIntent, Is.EqualTo(accepted.EnemyIntent));
                Assert.That(loaded.Encounter.Enemy.Id, Is.EqualTo(acceptedSpecies));
                Assert.That(File.ReadAllText(path), Is.EqualTo(checkpoint));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(map);
                if (retired) UnityEngine.Object.DestroyImmediate(original);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void AcceptedVerdantGuardianKeepsItsPriorBudgetWhenFreshBattlesUseTheSavedBudget()
        {
            ValidationSession.RequireSafeStorage();
            const string data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
            var authored = AssetDatabase.LoadAssetAtPath<MapDefinition>(data + "Maps/verdant-reach.asset");
            var guardian = authored.Nodes.Single(node => node.Id == authored.GuardianChallengeNodeId);
            var currentBudget = authored.ChallengeBudgets.Single(row => row.NodeId == guardian.Id);
            var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(data + "Monsters/leafkit.asset");
            var catalog = new[] { starter, guardian.TrainerMonster };
            var map = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            string directory = JourneySavePaths.IsTestSession ? JourneySavePaths.DirectoryPath : Path.GetTempPath();
            string path = Path.Combine(directory, "aevareth-verdant-budget-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var node = new MapNodeDefinition { Id = guardian.Id, Trigger = guardian.Trigger, Level = guardian.Level,
                    TrainerMonster = guardian.TrainerMonster, Strategy = guardian.Strategy, DifficultyTier = guardian.DifficultyTier };
                map.Id = authored.Id;
                map.GuardianChallengeNodeId = node.Id;
                map.CampaignGuardianNodeId = node.Id;
                map.Nodes = new[] { node };
                map.ChallengeBudgets = new[] { new EncounterStatBudget { NodeId = node.Id,
                    HpPercent = 85, OffencePercent = 75, DefencePercent = 85 } };
                var previous = new WorldSession(path);
                previous.SelectMap(map);
                Assert.That(previous.VisitNode(map, node.Id, 7), Is.EqualTo(NodeVisitResult.Battle), previous.LastError);
                var accepted = previous.CreateBattle(starter.Id, catalog, 7);
                Assert.That(accepted.EnemyMaxHp, Is.EqualTo(105));
                Assert.That(accepted.EnemyAttack, Is.EqualTo(15));
                Assert.That(accepted.EnemyDefence, Is.EqualTo(10));
                string checkpoint = File.ReadAllText(path);

                map.ChallengeBudgets = new[] { currentBudget };
                var loaded = new WorldSession(path);
                Assert.That(loaded.TryResumeItemBattle(new[] { map }, catalog, starter.Id), Is.True, loaded.LastError);
                var resumed = loaded.CreateBattle(starter.Id, catalog, 7);
                Assert.That(resumed.EnemyHp, Is.EqualTo(accepted.EnemyHp));
                Assert.That(resumed.EnemyMaxHp, Is.EqualTo(accepted.EnemyMaxHp));
                Assert.That(resumed.EnemyAttack, Is.EqualTo(accepted.EnemyAttack));
                Assert.That(resumed.EnemyDefence, Is.EqualTo(accepted.EnemyDefence));
                Assert.That(resumed.EnemyIntent, Is.EqualTo(accepted.EnemyIntent));
                Assert.That(File.ReadAllText(path), Is.EqualTo(checkpoint));

                Assert.That(loaded.TryBattleRetreat(resumed), Is.True, loaded.LastError);
                Assert.That(loaded.VisitNode(map, node.Id, 7), Is.EqualTo(NodeVisitResult.Battle), loaded.LastError);
                var fresh = loaded.CreateBattle(starter.Id, catalog, 7);
                Assert.That(fresh.EnemyMaxHp, Is.EqualTo(80));
                Assert.That(fresh.EnemyAttack, Is.EqualTo(9));
                Assert.That(fresh.EnemyDefence, Is.EqualTo(7));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(map);
                foreach (string suffix in new[] { string.Empty, ".battle-backup", ".recovery-backup",
                    ".backup-autosave-1", ".backup-autosave-2", ".backup-autosave-3" })
                    File.Delete(path + suffix);
            }
        }

        [Test]
        public void AcceptedBattleKeepsOriginalStatsWhenItsFamilyGainsAnEvolutionBonus()
        {
            ValidationSession.RequireSafeStorage();
            const string definitions = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var released = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definitions + "leafkit.asset");
            var opponent = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definitions + "bramblekin.asset");
            Assert.That(released.EvolutionHpPercent, Is.GreaterThan(0));
            var companion = UnityEngine.Object.Instantiate(released);
            companion.EvolutionHpPercent = 0;
            var map = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "evolution-save-probe";
            var challenge = new MapNodeDefinition { Id = "sparring", Trigger = NodeTrigger.Trainer,
                TrainerMonster = opponent, StandaloneGameplay = true, Level = GameBalance.Current.EvolutionThree };
            map.Nodes = new[] { challenge };
            var monsters = new[] { companion, opponent };
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "evolution-save-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            try
            {
                int experience = MonsterGrowth.ExperienceForLevel(GameBalance.Current.EvolutionThree);
                File.WriteAllText(path, $"{{\"version\":{WorldSession.CurrentSaveVersion},\"monsterExperience\":[{{\"monsterId\":\"{companion.Id}\",\"experience\":{experience}}}]}}");
                var session = new WorldSession(path);
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                Assert.That(session.VisitNode(map, challenge.Id, 7), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                var accepted = session.CreateBattle(companion.Id, monsters, 7);
                Assert.That(accepted.PlayerStage, Is.GreaterThan(1));
                string checkpoint = File.ReadAllText(path);

                companion.EvolutionHpPercent = released.EvolutionHpPercent;
                var loaded = new WorldSession(path);
                Assert.That(loaded.Progress.GetMonsterStats(companion).MaxHp, Is.GreaterThan(accepted.PlayerMaxHp));
                Assert.That(loaded.TryResumeItemBattle(new[] { map }, monsters, companion.Id), Is.True, loaded.LastError);
                var resumed = loaded.CreateBattle(companion.Id, monsters, 7);
                Assert.That(resumed.PlayerMaxHp, Is.EqualTo(accepted.PlayerMaxHp));
                Assert.That(resumed.PlayerHp, Is.EqualTo(accepted.PlayerHp));
                Assert.That(resumed.PlayerStage, Is.EqualTo(accepted.PlayerStage));
                Assert.That(File.ReadAllText(path), Is.EqualTo(checkpoint));

                Assert.That(loaded.TryBattleRetreat(resumed), Is.True, loaded.LastError);
                Assert.That(loaded.VisitNode(map, challenge.Id, 7), Is.EqualTo(NodeVisitResult.Battle), loaded.LastError);
                var fresh = loaded.CreateBattle(companion.Id, monsters, 7);
                Assert.That(fresh.PlayerMaxHp, Is.EqualTo(loaded.Progress.GetMonsterStats(companion).MaxHp));
                Assert.That(fresh.PlayerMaxHp, Is.GreaterThan(resumed.PlayerMaxHp));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(map);
                UnityEngine.Object.DestroyImmediate(companion);
                Directory.Delete(directory, true);
            }
        }

        [TestCase("defence", 20f)]
        [TestCase("critical", .09f)]
        public void TrainingSpecializationAppliesToNewBattlesWithoutChangingAcceptedStatsOrEnemyTraining(
            string stat, float increase)
        {
            ValidationSession.RequireSafeStorage();
            const string definitions = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var companion = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definitions + "leafkit.asset");
            var opponent = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definitions + "bramblekin.asset");
            var map = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "training-save-probe";
            var challenge = new MapNodeDefinition { Id = "sparring", Trigger = NodeTrigger.Trainer,
                TrainerMonster = opponent, StandaloneGameplay = true, Level = 60, Strategy = EnemyStrategy.Guardian };
            map.Nodes = new[] { challenge };
            var monsters = new[] { companion, opponent };
            var rules = GameBalance.Current;
            int defenceBonus = rules.DefenceSpecializationBonus;
            int criticalBonus = rules.CriticalSpecializationBonusBasisPoints;
            bool defence = stat == "defence";
            float PlayerStat(BattleState battle) => defence ? battle.PlayerDefence : battle.PlayerCriticalChance;
            float EnemyStat(BattleState battle) => defence ? battle.EnemyDefence : battle.EnemyCriticalChance;
            void SetTrainingRules(bool enabled)
            {
                rules.DefenceSpecializationBonus = enabled || !defence ? defenceBonus : 0;
                rules.CriticalSpecializationBonusBasisPoints = enabled || defence ? criticalBonus : 0;
            }
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "training-save-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            try
            {
                Assert.That(defenceBonus, Is.EqualTo(2), "Verify the authored defence specialization.");
                Assert.That(criticalBonus, Is.EqualTo(50), "Verify the authored critical specialization.");
                const int spent = 36;
                int experience = MonsterGrowth.ExperienceForLevel(60);
                File.WriteAllText(path, $"{{\"version\":{WorldSession.CurrentSaveVersion}," +
                    $"\"monsterExperience\":[{{\"monsterId\":\"{companion.Id}\",\"experience\":{experience}}}]," +
                    $"\"statAllocations\":[{{\"monsterId\":\"{companion.Id}\",\"{stat}\":{spent}}}]}}");
                SetTrainingRules(false);
                var session = new WorldSession(path);
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                Assert.That(session.VisitNode(map, challenge.Id, 7), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                var accepted = session.CreateBattle(companion.Id, monsters, 7);
                string checkpoint = File.ReadAllText(path);

                SetTrainingRules(true);
                var loaded = new WorldSession(path);
                var allocation = loaded.Progress.GetAllocation(companion.Id);
                var stats = loaded.Progress.GetMonsterStats(companion);
                Assert.That(defence ? allocation.Defence : allocation.Critical, Is.EqualTo(spent));
                Assert.That(defence ? stats.Defence : stats.CriticalChance,
                    Is.EqualTo(PlayerStat(accepted) + increase).Within(.00001f));
                Assert.That(loaded.TryResumeItemBattle(new[] { map }, monsters, companion.Id), Is.True, loaded.LastError);
                var resumed = loaded.CreateBattle(companion.Id, monsters, 7);
                Assert.That(PlayerStat(resumed), Is.EqualTo(PlayerStat(accepted)));
                Assert.That(EnemyStat(resumed), Is.EqualTo(EnemyStat(accepted)));
                Assert.That(File.ReadAllText(path), Is.EqualTo(checkpoint));

                Assert.That(loaded.TryBattleRetreat(resumed), Is.True, loaded.LastError);
                Assert.That(loaded.VisitNode(map, challenge.Id, 7), Is.EqualTo(NodeVisitResult.Battle), loaded.LastError);
                var fresh = loaded.CreateBattle(companion.Id, monsters, 7);
                Assert.That(PlayerStat(fresh), Is.EqualTo(PlayerStat(accepted) + increase).Within(.00001f));
                Assert.That(EnemyStat(fresh), Is.EqualTo(EnemyStat(accepted)));
            }
            finally
            {
                SetTrainingRules(true);
                UnityEngine.Object.DestroyImmediate(map);
                Directory.Delete(directory, true);
            }
        }

        [TestCase("gameplay-trainer-004", 85)]
        [TestCase("guardian", 90)]
        public void ClearpaneRequiredEncountersUseTheAuthoredOffenceAllowance(string nodeId, int offencePercent)
        {
            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == "clearpane-terraces");
            var node = map.Nodes.Single(location => location.Id == nodeId);
            var budget = map.ChallengeBudgets.Single(row => row.NodeId == nodeId);
            Assert.That((budget.HpPercent, budget.OffencePercent, budget.DefencePercent), Is.EqualTo((100, offencePercent, 100)));
            Assert.That(node.TryGetTrainerTeam(out var team, out string error), Is.True, error);
            var priorMap = UnityEngine.Object.Instantiate(map);
            priorMap.ChallengeBudgets = map.ChallengeBudgets.Where(row => row.NodeId != nodeId).ToArray();
            try
            {
                foreach (var member in team)
                {
                    var rules = GameBalance.Current;
                    var prior = rules.EnemyStats(priorMap, node, member.Monster, member.Level, stage: member.Stage);
                    var current = rules.EnemyStats(map, node, member.Monster, member.Level, stage: member.Stage);
                    Assert.That(current.MaxHp, Is.EqualTo(prior.MaxHp));
                    Assert.That(current.Defence, Is.EqualTo(prior.Defence));
                    Assert.That(current.CriticalChance, Is.EqualTo(prior.CriticalChance));
                    Assert.That(current.Offence, Is.EqualTo(prior.Offence * offencePercent / 100), member.Monster.Id);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(priorMap); }
        }

        [Test]
        public void AcceptedTerraGuardianKeepsItsOriginalStatsWhileFreshBattlesUseTheSavedBudget()
        {
            ValidationSession.RequireSafeStorage();
            const string data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
            var authored = AssetDatabase.LoadAssetAtPath<MapDefinition>(data + "Maps/terra-crown-badlands.asset");
            var guardian = authored.Nodes.Single(node => node.Id == authored.GuardianChallengeNodeId);
            var budget = authored.ChallengeBudgets.Single(row => row.NodeId == guardian.Id);
            Assert.That((budget.HpPercent, budget.OffencePercent, budget.DefencePercent), Is.EqualTo((85, 85, 90)));
            Assert.That(guardian.TryGetTrainerTeam(out var team, out string error), Is.True, error);
            Assert.That(team.Length, Is.EqualTo(1));
            Assert.That((team[0].Monster.Id, team[0].Level), Is.EqualTo(("shalecrest", 16)));
            var rules = GameBalance.Current;
            var savedStats = rules.EnemyStats(authored, guardian, team[0].Monster, team[0].Level);
            Assert.That((savedStats.MaxHp, savedStats.Offence, savedStats.Defence), Is.EqualTo((130, 22, 16)));
            var growth = (rules.LevelCriticalBasisPoints, rules.EvolutionHpPercentPerStage,
                rules.EvolutionOffencePercentPerStage, rules.EvolutionCriticalBasisPointsPerStage);

            var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(data + "Monsters/aquafin.asset");
            var catalog = new[] { starter, team[0].Monster };
            var map = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            string directory = JourneySavePaths.IsTestSession ? JourneySavePaths.DirectoryPath : Path.GetTempPath();
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "aevareth-terra-budget-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var node = new MapNodeDefinition { Id = guardian.Id, Trigger = guardian.Trigger, Level = guardian.Level,
                    TrainerMonster = guardian.TrainerMonster, Strategy = guardian.Strategy, DifficultyTier = guardian.DifficultyTier };
                map.Id = authored.Id;
                map.GuardianChallengeNodeId = node.Id;
                map.Nodes = new[] { node };
                File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":7," +
                    "\"monsterExperience\":[{\"monsterId\":\"aquafin\",\"experience\":" + MonsterGrowth.ExperienceForLevel(13) + "}]}");
                var previous = new WorldSession(path);
                previous.SelectMap(map);
                Assert.That(previous.VisitNode(map, node.Id, 7), Is.EqualTo(NodeVisitResult.Battle), previous.LastError);
                BattleState accepted;
                try
                {
                    (rules.LevelCriticalBasisPoints, rules.EvolutionHpPercentPerStage,
                        rules.EvolutionOffencePercentPerStage, rules.EvolutionCriticalBasisPointsPerStage) = (0, 0, 0, 0);
                    accepted = previous.CreateBattle(starter.Id, catalog, 7);
                }
                finally
                {
                    (rules.LevelCriticalBasisPoints, rules.EvolutionHpPercentPerStage,
                        rules.EvolutionOffencePercentPerStage, rules.EvolutionCriticalBasisPointsPerStage) = growth;
                }
                Assert.That(accepted.PlayerLevel, Is.EqualTo(13));
                Assert.That((accepted.EnemyMaxHp, accepted.EnemyAttack, accepted.EnemyDefence), Is.EqualTo((150, 25, 18)));
                Assert.That(previous.TryUseBattleSkill(accepted, 0), Is.True, previous.LastError);
                Assert.That(accepted.IsOver, Is.False);
                Assert.That(accepted.TurnNumber, Is.EqualTo(1));
                Assert.That(accepted.EnemyHp, Is.LessThan(150));
                byte[] checkpoint = File.ReadAllBytes(path);

                map.ChallengeBudgets = new[] { budget };
                var loaded = new WorldSession(path);
                Assert.That(loaded.TryResumeItemBattle(new[] { map }, catalog, starter.Id), Is.True, loaded.LastError);
                var resumed = loaded.CreateBattle(starter.Id, catalog, 99);
                Assert.That(resumed.EnemyMaxHp, Is.EqualTo(150));
                Assert.That(resumed.EnemyHp, Is.EqualTo(accepted.EnemyHp));
                Assert.That(resumed.EnemyAttack, Is.EqualTo(accepted.EnemyAttack));
                Assert.That(resumed.EnemyDefence, Is.EqualTo(accepted.EnemyDefence));
                Assert.That(resumed.EnemyCriticalChance, Is.EqualTo(accepted.EnemyCriticalChance));
                Assert.That(resumed.EnemySkillSeed, Is.EqualTo(accepted.EnemySkillSeed));
                Assert.That(resumed.EnemyIntent, Is.EqualTo(accepted.EnemyIntent));
                Assert.That(resumed.TurnNumber, Is.EqualTo(accepted.TurnNumber));
                Assert.That(resumed.GetSkillUses(0), Is.EqualTo(accepted.GetSkillUses(0)));
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(checkpoint));

                Assert.That(loaded.TryBattleRetreat(resumed), Is.True, loaded.LastError);
                Assert.That(loaded.VisitNode(map, node.Id, 7), Is.EqualTo(NodeVisitResult.Battle), loaded.LastError);
                var fresh = loaded.CreateBattle(starter.Id, catalog, 7);
                Assert.That((fresh.EnemyMaxHp, fresh.EnemyAttack, fresh.EnemyDefence),
                    Is.EqualTo((savedStats.MaxHp, savedStats.Offence, savedStats.Defence)));
                Assert.That(fresh.EnemyCriticalChance, Is.GreaterThan(accepted.EnemyCriticalChance));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(map);
                foreach (string suffix in new[] { string.Empty, ".battle-backup", ".recovery-backup",
                    ".backup-autosave-1", ".backup-autosave-2", ".backup-autosave-3" })
                    File.Delete(path + suffix);
            }
        }

        [TestCase("leafkit")] [TestCase("aquafin")] [TestCase("flampio")]
        public void EachStarterCanUseItsOnlyOpeningSkill(string id)
        {
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + id + ".asset");
            var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + "leafkit.asset");
            var skills = SkillLearning.Generate(player, 1, MonsterStats.For(player, 1), 1);
            Assert.That(skills.Count, Is.EqualTo(1));
            var battle = new BattleState(player, enemy, false, 3, 1, 1, equippedSkills: skills);
            Assert.That(battle.CanUseSkill(0), Is.True);
            Assert.That(battle.PreviewSkillDamage(0), Is.GreaterThan(0));
            Assert.That(battle.TryUseSkill(0), Is.True);
        }

        [Test]
        public void OpeningAllowanceOnlyAppliesToItsExplicitTutorialEncounter()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/bramblekin.asset");
            var map = UnityEngine.ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id = GameBalance.Current.OpeningEnemyMapId;
                var tutorial = new MapNodeDefinition { Id = GameBalance.Current.OpeningEnemyNodeId, Trigger = NodeTrigger.Wild };
                var full = GameBalance.Current.EnemyStats(monster, 3, EnemyStrategy.Balanced, 0);
                var opening = GameBalance.Current.EnemyStats(map, tutorial, monster, 3);
                Assert.That(opening.MaxHp, Is.LessThan(full.MaxHp));
                Assert.That(opening.Offence, Is.LessThan(full.Offence));
                var ordinary = new MapNodeDefinition { Id = "another-wild", Trigger = NodeTrigger.Wild };
                for (int level = 1; level <= 6; level++)
                {
                    var stats = GameBalance.Current.EnemyStats(monster, level, EnemyStrategy.Balanced, 0);
                    Assert.That(GameBalance.Current.EnemyStats(map, ordinary, monster, level), Is.EqualTo(stats));
                    Assert.That(stats.MaxHp, Is.GreaterThanOrEqualTo(MonsterStats.For(monster, level).MaxHp));
                }
                Assert.That(GameBalance.Current.EnemyStats(map, tutorial, monster, 6),
                    Is.EqualTo(GameBalance.Current.EnemyStats(monster, 6, EnemyStrategy.Balanced, 0)));
                tutorial.DifficultyTier = 1;
                Assert.That(GameBalance.Current.EnemyStats(map, tutorial, monster, 3),
                    Is.EqualTo(GameBalance.Current.EnemyStats(monster, 3, EnemyStrategy.Balanced, 1)));
                tutorial.DifficultyTier = 0;
                map.Id = "another-world";
                Assert.That(GameBalance.Current.EnemyStats(map, tutorial, monster, 3), Is.EqualTo(full));
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }
    }
}
