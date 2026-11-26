using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class GuardianRewardSessionTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private readonly List<MonsterDefinition> _monsters = new List<MonsterDefinition>();
        private readonly List<MapDefinition> _maps = new List<MapDefinition>();
        private string _folder, _path;
        private MonsterDefinition _hero, _guardian;
        private MapDefinition _map;
        private RealmAdventureCatalog _catalog;
        private CommerceCatalog _commerce;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "aevareth-guardian-rewards-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
            _hero = Monster("hero", false);
            _hero.MaxHp = _hero.Attack = 100000;
            _guardian = Monster("fixture-guardian", true);
            _map = Map("verdant-reach", _guardian);
            _catalog = Asset<RealmAdventureCatalog>();
            _commerce = CommerceCatalog.CreateDefaults();
            _assets.Add(_commerce);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear(); _monsters.Clear(); _maps.Clear();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GuardianVictoryAwardsStageOneLevelOneWithBasicStatsEvenWithoutOptInFlags(bool scenario)
        {
            _guardian.AcquisitionMethods = MonsterAcquisitionMethods.Legacy;
            _guardian.AcquiredLevelRule = AcquisitionLevelPolicy.Fixed;
            _guardian.AcquiredLevelOverride = 88;
            if (scenario) ConfigureScenario();
            var session = Open(new SaveFixture());
            Initialize(session);
            var battle = Begin(session);
            Assert.That(battle.EnemyLevel, Is.EqualTo(90));
            Assert.That(battle.EnemyStage, Is.EqualTo(3));
            Assert.That(battle.EnemyMaxHp, Is.GreaterThan(_guardian.MaxHp));
            Win(session, battle);
            AssertFreshReward(session, _guardian);
            Assert.That(session.LastGuardianRewards, Is.EqualTo(new[] { _guardian }));
            var loaded = new WorldSession(_path);
            AssertFreshReward(loaded, _guardian);
            Assert.That(Read().version, Is.EqualTo(WorldSession.CurrentSaveVersion));
            Assert.That(Read().commerceClaims, Does.Contain(Claim(_guardian)));
        }

        [Test]
        public void WinningAnEntireBossTeamAwardsEachUniqueGuardianIncludingReserves()
        {
            var ordinary = Monster("ordinary-lead", false);
            var second = Monster("second-guardian", true);
            _map.Nodes[0].TrainerTeam = new[] { Member(ordinary), Member(_guardian), Member(second), Member(_guardian) };
            var session = Open(new SaveFixture());
            Initialize(session);
            Win(session, Begin(session));
            AssertFreshReward(session, _guardian);
            AssertFreshReward(session, second);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(ordinary.Id));
            Assert.That(session.LastGuardianRewards, Is.EqualTo(new[] { _guardian, second }));
            Assert.That(Read().commerceClaims.Count(value => value == Claim(_guardian)), Is.EqualTo(1));
        }

        [Test]
        public void BossTeamCapacityIsReservedForAllGuardiansBeforeBattleStarts()
        {
            var second = Monster("second-guardian", true);
            _map.Nodes[0].TrainerTeam = new[] { Member(_guardian), Member(second) };
            var fixture = new SaveFixture { capturedMonsterIds = Fillers(3) };
            var session = Open(fixture);
            Initialize(session);
            Assert.That(session.VisitNode(_map, "guardian", 1), Is.EqualTo(NodeVisitResult.Battle));
            string before = File.ReadAllText(_path);
            Assert.That(session.TryBindEncounterCompanion(_hero.Id, _hero.Id, _monsters.ToArray()), Is.False);
            Assert.That(session.LastError, Does.Contain("five"));
            Assert.That(session.HasPendingBattle, Is.False);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }

        [Test]
        public void FailedVictorySavePublishesNoAcquisitionAndRetryCommitsExactlyOnce()
        {
            var session = Open(new SaveFixture());
            Initialize(session);
            var battle = Begin(session);
            WithBlockedSave(() =>
            {
                Assert.That(session.TryBattleAttack(battle), Is.False);
                Assert.That(battle.IsOver, Is.False);
                Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
                Assert.That(session.LastGuardianRewards, Is.Empty);
            });
            Win(session, battle);
            AssertFreshReward(session, _guardian);
            Assert.That(session.LastGuardianRewards, Is.EqualTo(new[] { _guardian }));
            string saved = File.ReadAllText(_path);
            Assert.That(session.ResolveBattle(battle), Is.True);
            Assert.That(session.ResolveBattle(battle), Is.True);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(Read().commerceClaims.Count(value => value == Claim(_guardian)), Is.EqualTo(1));
        }

        [Test]
        public void ReleasedClaimedGuardianIsNeverRegrantedAndANewBattleClearsTheNotice()
        {
            var session = Open(new SaveFixture());
            Initialize(session);
            Win(session, Begin(session));
            Assert.That(session.TryRemoveMonster(_guardian.Id, _hero.Id, _monsters.ToArray()), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            Initialize(loaded);
            Assert.That(loaded.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
            var repeat = Begin(session);
            Assert.That(session.LastGuardianRewards, Is.Empty);
            Win(session, repeat);
            Assert.That(session.LastGuardianRewards, Is.Empty);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ARealVictoryReacquiresRetainedProgressWithoutResettingTrainingOrForms(bool alreadyOwned)
        {
            var fixture = new SaveFixture
            {
                capturedMonsterIds = alreadyOwned ? new[] { _guardian.Id } : Array.Empty<string>(),
                monsterExperience = new[] { Experience(_guardian, 30) },
                statAllocations = new[] { new AllocationFixture { monsterId = _guardian.Id, offence = 2, hp = 3 } },
                monsterForms = new[] { new FormFixture { monsterId = _guardian.Id, stage = 2, level = 25 } }
            };
            var session = Open(fixture);
            Initialize(session);
            int experience = session.Progress.GetMonsterExperience(_guardian.Id);
            var stats = session.Progress.GetMonsterStats(_guardian);
            int stage = session.Progress.GetMonsterStage(_guardian);
            Win(session, Begin(session));
            Assert.That(session.Progress.CapturedMonsterIds, Does.Contain(_guardian.Id));
            Assert.That(session.Progress.GetMonsterExperience(_guardian.Id), Is.EqualTo(experience));
            Assert.That(session.Progress.GetMonsterStats(_guardian), Is.EqualTo(stats));
            Assert.That(session.Progress.GetMonsterStage(_guardian), Is.EqualTo(stage));
            Assert.That(session.LastGuardianRewards.Count, Is.EqualTo(alreadyOwned ? 0 : 1));
        }

        [Test]
        public void HistoricalCanonicalVictoryIsReconciledWithoutBattleRewardsOrRematch()
        {
            var fixture = new SaveFixture { version = 19, coins = 17, completedNodes = new[] { Key(_map) } };
            var session = Open(fixture);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id), "Loading without content does not grant companions.");
            Initialize(session);
            AssertFreshReward(session, _guardian);
            Assert.That(session.Progress.Coins, Is.EqualTo(17));
            Assert.That(session.Progress.GetMonsterExperience(_hero.Id), Is.Zero);
            Assert.That(session.LastGuardianRewards, Is.EqualTo(new[] { _guardian }));
            string saved = File.ReadAllText(_path);
            Initialize(session);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            var loaded = new WorldSession(_path);
            Initialize(loaded);
            Assert.That(loaded.LastGuardianRewards, Is.Empty);
            AssertFreshReward(loaded, _guardian);
        }

        [Test]
        public void HistoricalAwardsCountEachNewCompanionAndDeferWhenTheElementIsFull()
        {
            var second = Monster("second-guardian", true);
            var secondMap = Map("tideglass-coast", second);
            secondMap.Nodes[0].Id = secondMap.CampaignGuardianNodeId = "ancient-sanctum";
            var held = Fillers(3);
            var session = Open(new SaveFixture { capturedMonsterIds = held,
                completedNodes = new[] { Key(_map), Key(secondMap) } });
            Initialize(session);
            AssertFreshReward(session, _guardian);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(second.Id));
            Assert.That(Read().commerceClaims, Does.Not.Contain(Claim(second)));
            Assert.That(session.TryRemoveMonster(held[0], _hero.Id, _monsters.ToArray()), Is.True, session.LastError);
            Initialize(session);
            AssertFreshReward(session, second);
            Assert.That(session.LastGuardianRewards, Is.EqualTo(new[] { second }));
        }

        [Test]
        public void HistoricalReconciliationPreservesOwnedLegacyAndUnownedRetainedProgress()
        {
            var second = Monster("released-unclaimed-guardian", true);
            var secondMap = Map("tideglass-coast", second);
            var fixture = new SaveFixture
            {
                version = 19, capturedMonsterIds = new[] { _guardian.Id },
                completedNodes = new[] { Key(_map), Key(secondMap) },
                monsterExperience = new[] { Experience(_guardian, 30), Experience(second, 20) }
            };
            var session = Open(fixture);
            Initialize(session);
            Assert.That(session.Progress.GetMonsterLevel(_guardian.Id), Is.EqualTo(30));
            Assert.That(session.Progress.GetMonsterStage(_guardian), Is.EqualTo(3));
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(second.Id));
            Assert.That(session.Progress.GetMonsterLevel(second.Id), Is.EqualTo(20));
            Assert.That(Read().commerceClaims, Does.Contain(Claim(_guardian)));
            Assert.That(Read().commerceClaims, Does.Not.Contain(Claim(second)));
            Assert.That(session.LastGuardianRewards, Is.Empty);
        }

        [Test]
        public void HistoricalRewardWaitsForMatchingCatalogAndCanonicalCompletion()
        {
            var side = new MapNodeDefinition { Id = "optional-boss", Trigger = NodeTrigger.Boss, TrainerMonster = _guardian, Level = 90 };
            _map.Nodes = new[] { _map.Nodes[0], side };
            var session = Open(new SaveFixture { completedNodes = new[] { _map.Id + "/" + side.Id } });
            Initialize(session);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
            session = Open(new SaveFixture { completedNodes = new[] { Key(_map) } });
            Assert.That(session.TryInitializeAdventure(_catalog, _commerce, _hero.Id, new[] { _hero }, _maps.ToArray()), Is.True, session.LastError);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
            Initialize(session);
            AssertFreshReward(session, _guardian);
        }

        [Test]
        public void HistoricalRewardSaveFailureKeepsEntitlementAndCanRetry()
        {
            var session = Open(new SaveFixture { completedNodes = new[] { Key(_map) } });
            WithBlockedSave(() =>
            {
                Assert.That(session.TryInitializeAdventure(_catalog, _commerce, _hero.Id, _monsters.ToArray(), _maps.ToArray()), Is.False);
                Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
                Assert.That(session.LastGuardianRewards, Is.Empty);
            });
            Initialize(session);
            AssertFreshReward(session, _guardian);
            Assert.That(Read().commerceClaims.Count(value => value == Claim(_guardian)), Is.EqualTo(1));
        }

        [Test]
        public void HistoricalRewardWaitsUntilAnExistingBattleHasFinished()
        {
            var session = Open(new SaveFixture { completedNodes = new[] { Key(_map) } });
            Assert.That(session.TryInitializeAdventure(_catalog, _commerce, _hero.Id, _monsters.ToArray()), Is.True, session.LastError);
            Begin(session);
            var loaded = new WorldSession(_path);
            Initialize(loaded);
            Assert.That(loaded.HasPendingBattle, Is.True);
            Assert.That(loaded.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
            Assert.That(loaded.LastGuardianRewards, Is.Empty);
        }

        [Test]
        public void RetreatGrantsNoGuardian()
        {
            var session = Open(new SaveFixture());
            Initialize(session);
            Assert.That(session.TryBattleRetreat(Begin(session)), Is.True, session.LastError);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Not.Contain(_guardian.Id));
            Assert.That(session.LastGuardianRewards, Is.Empty);
            Assert.That(session.Progress.HasCompleted(_map.Id, "guardian"), Is.False);
        }

        private void AssertFreshReward(WorldSession session, MonsterDefinition guardian)
        {
            Assert.That(session.Progress.CapturedMonsterIds, Does.Contain(guardian.Id));
            Assert.That(session.Progress.GetMonsterLevel(guardian.Id), Is.EqualTo(1));
            Assert.That(session.Progress.GetMonsterStage(guardian), Is.EqualTo(1));
            Assert.That(session.Progress.GetAllocation(guardian.Id).Total, Is.Zero);
            Assert.That(session.Progress.GetFreeStatPoints(guardian), Is.Zero);
            Assert.That(session.Progress.GetMonsterStats(guardian), Is.EqualTo(MonsterStats.For(guardian, 1)));
            Assert.That(session.Progress.GetMonsterHp(guardian), Is.EqualTo(guardian.MaxHp));
            Assert.That(session.Progress.GetKnownSkillIds(guardian), Is.EqualTo(new[] { guardian.SkillProgression[0] }));
        }

        private WorldSession Open(SaveFixture fixture)
        {
            File.WriteAllText(_path, JsonUtility.ToJson(fixture));
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Empty);
            return session;
        }

        private void Initialize(WorldSession session) =>
            Assert.That(session.TryInitializeAdventure(_catalog, _commerce, _hero.Id, _monsters.ToArray(), _maps.ToArray()), Is.True, session.LastError);

        private BattleState Begin(WorldSession session)
        {
            Assert.That(session.VisitNode(_map, "guardian", 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            return session.CreateBattle(_hero.Id, _monsters.ToArray(), 0);
        }

        private static void Win(WorldSession session, BattleState battle)
        {
            for (int turn = 0; turn < 12 && !battle.IsOver; turn++) Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
            Assert.That(battle.Victory, Is.True);
        }

        private void WithBlockedSave(Action action)
        {
            string saved = File.ReadAllText(_path);
            File.Delete(_path); Directory.CreateDirectory(_path);
            try { action(); }
            finally { Directory.Delete(_path); File.WriteAllText(_path, saved); }
        }

        private SaveFixture Read() => JsonUtility.FromJson<SaveFixture>(File.ReadAllText(_path));
        private static string Claim(MonsterDefinition guardian) => "guardian-monster:" + guardian.Id;
        private static string Key(MapDefinition map) => map.Id + "/" + map.Nodes[0].Id;
        private static TrainerTeamMember Member(MonsterDefinition monster) => new TrainerTeamMember { Monster = monster, Level = 90 };
        private static ExperienceFixture Experience(MonsterDefinition monster, int level) =>
            new ExperienceFixture { monsterId = monster.Id, experience = MonsterGrowth.ExperienceForLevel(level) };

        private string[] Fillers(int count)
        {
            var ids = new string[count];
            for (int i = 0; i < count; i++) ids[i] = Monster("held-" + i, false).Id;
            return ids;
        }

        private T Asset<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>(); _assets.Add(asset); return asset;
        }

        private MonsterDefinition Monster(string id, bool guardian)
        {
            var monster = Asset<MonsterDefinition>();
            monster.Id = monster.DisplayName = id; monster.Element = MapElement.Grass;
            monster.MaxHp = 72; monster.Attack = 12; monster.Defence = 6; monster.CritPercent = 5;
            monster.EvolutionFront = new Sprite[3];
            monster.Type = guardian ? MonsterType.AncientGuardian : MonsterType.Common;
            monster.LockedEvolutionStage = guardian ? 3 : 0;
            monster.AcquisitionMethods = MonsterAcquisitionMethods.Legacy;
            var skills = BattleSkills.ForElement(monster.Element);
            monster.SkillProgression = new[] { skills[0].Id, skills[1].Id };
            monster.SkillUnlockLevels = new[] { 1, 80 };
            _monsters.Add(monster);
            return monster;
        }

        private MapDefinition Map(string id, MonsterDefinition guardian)
        {
            var map = Asset<MapDefinition>(); map.Id = id;
            map.Nodes = new[] { new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss,
                TrainerMonster = guardian, Level = 90, AllowReplay = true } };
            _maps.Add(map); return map;
        }

        private void ConfigureScenario()
        {
            _catalog.ScenariosEnabled = true;
            _map.Nodes[0].ScenarioEncounterId = "fixture-guardian-battle";
            var story = Asset<RealmWorldStory>(); story.WorldId = _map.Id;
            story.Scenarios = new[] { new ScenarioQuestDefinition { Id = "fixture-main", WorldId = _map.Id,
                Enabled = true, EntryNodeId = "done", Nodes = new[] { new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete,
                    GrantedFlags = new[] { "guardian-ready" } } } } };
            story.ScenarioEncounters = new[] { new ScenarioEncounterDefinition
            {
                Id = _map.Nodes[0].ScenarioEncounterId, WorldId = _map.Id, LocationId = "guardian",
                RespawnPolicy = ScenarioEncounterRespawnPolicy.RepeatableTraining, GrantGuardianCompanion = false,
                Requirements = new ScenarioRequirements { All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.Flag, Key = "guardian-ready" } } }
            } };
            typeof(RealmAdventureCatalog).GetField("_worldStories", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_catalog, new[] { story });
            Assert.That(ScenarioValidation.Validate(_catalog, _maps.ToArray(), _monsters.ToArray(), _commerce), Is.Empty);
        }

        [Serializable] private sealed class SaveFixture
        {
            public int version = WorldSession.CurrentSaveVersion, skillSeed = 7, coins;
            public string activeMonsterId = "hero";
            public ExperienceCurveProfile experienceCurve = GameBalance.Current.ExperienceCurve;
            public string[] capturedMonsterIds = Array.Empty<string>(), completedNodes = Array.Empty<string>(), commerceClaims = Array.Empty<string>();
            public ExperienceFixture[] monsterExperience = Array.Empty<ExperienceFixture>();
            public AllocationFixture[] statAllocations = Array.Empty<AllocationFixture>();
            public FormFixture[] monsterForms = Array.Empty<FormFixture>();
        }
        [Serializable] private sealed class ExperienceFixture { public string monsterId; public int experience; }
        [Serializable] private sealed class AllocationFixture { public string monsterId; public int offence, defence, hp, critical; }
        [Serializable] private sealed class FormFixture { public string monsterId; public int stage, level; }
    }
}
