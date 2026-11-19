using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionTrainingPersistenceTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory, _path;
        private MonsterDefinition _monster;
        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-training-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _monster = Monster("leafkit"); _monster.EvolutionFront = new Sprite[5];
        }
        [TearDown] public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset); _assets.Clear();
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string path in Directory.GetFiles(_directory)) File.Delete(path);
            Directory.Delete(_directory);
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)]
        public void LegacyLoadsAreReadOnlyAndTheFirstCommitUpgradesWithoutLosingKnownOrUnknownProgress(int version)
        {
            string document = "{\"version\":" + version + ",\"currentMapId\":\"retired-future-world\"," +
                "\"capturedMonsterIds\":[\"future-monster\"],\"storyFlags\":[\"kept-story\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + MonsterGrowth.ExperienceForLevel(20) + "}]," +
                "\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}],\"farmSlots\":[\"\",\"\",\"\"]}";
            File.WriteAllText(_path, document); var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Empty);
            int level = version >= 4 ? 20 : 1;
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(MonsterGrowth.PointBudget(level, 5)));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(document));
            Assert.That(session.Save(), Is.True);
            var loaded = new WorldSession(_path);
            Assert.That(JsonUtility.FromJson<SaveHeader>(File.ReadAllText(_path)).version, Is.EqualTo(15));
            Assert.That(loaded.Progress.CurrentMapId, Is.EqualTo("retired-future-world"));
            Assert.That(loaded.Progress.CapturedMonsterIds, Does.Contain("future-monster"));
            Assert.That(loaded.Progress.HasStoryFlag("kept-story"), Is.True);
            Assert.That(loaded.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(level));
            if (version == 7) Assert.That(loaded.Progress.GetMonsterHp(_monster), Is.EqualTo(7));
        }
        [Test]
        public void StatsSpendExactlyOnePointAndHpAddsOnlyItsIncreaseToExistingInjury()
        {
            var session = Session(10); var before = session.Progress.GetMonsterStats(_monster);
            int budget = session.Progress.GetFreeStatPoints(_monster);
            foreach (MonsterStat stat in Enum.GetValues(typeof(MonsterStat)))
                Assert.That(session.TryAllocateStat(_monster.Id, stat, _monster.Id, new[] { _monster }), Is.True);
            var after = session.Progress.GetMonsterStats(_monster);
            Assert.That(after.Offence, Is.EqualTo(before.Offence + 1));
            Assert.That(after.Defence, Is.EqualTo(before.Defence + 1));
            Assert.That(after.MaxHp, Is.EqualTo(before.MaxHp + 5));
            Assert.That(after.CriticalChance, Is.EqualTo(before.CriticalChance + .005f).Within(.00001f));
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(12));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(budget - 4));
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.Progress.GetAllocation(_monster.Id).Total, Is.EqualTo(4));
            Assert.That(reloaded.Progress.GetMonsterHp(_monster), Is.EqualTo(12));
            var restored = reloaded.Progress.GetMonsterStats(_monster);
            Assert.That(restored.MaxHp, Is.EqualTo(after.MaxHp));
            Assert.That(restored.Offence, Is.EqualTo(after.Offence));
            Assert.That(restored.Defence, Is.EqualTo(after.Defence));
            Assert.That(restored.CriticalChance, Is.EqualTo(after.CriticalChance).Within(.00001f));
            StatAllocation detached = session.Progress.GetAllocation(_monster.Id); detached.Hp = 999;
            Assert.That(session.Progress.GetAllocation(_monster.Id).Hp, Is.EqualTo(1));
        }
        [Test]
        public void FailedPointWriteLeavesTheOriginalProgressObjectAndCanBeRetriedOnce()
        {
            var session = Session(10); WorldProgress before = session.Progress;
            int free = before.GetFreeStatPoints(_monster);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Assert.That(before.GetAllocation(_monster.Id).Total, Is.Zero);
            Assert.That(before.GetMonsterHp(_monster), Is.EqualTo(7));
            Directory.Delete(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, new[] { _monster }), Is.True);
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(free - 1));
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(12));
        }
        [TestCase(1, 0)] [TestCase(9, 8)] [TestCase(10, 14)] [TestCase(20, 24)] [TestCase(40, 44)] [TestCase(80, 84)] [TestCase(100, 104)]
        public void UnproducedStagesNeverAwardEvolutionPoints(int level, int expected)
        {
            _monster.EvolutionFront = new Sprite[2]; var session = Session(level);
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(expected));
        }
        [Test]
        public void NoPointsUnownedSpeciesInvalidStatsAndCriticalCapDoNotChangeTheDocument()
        {
            var session = Session(1); string original = File.ReadAllText(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Offence, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(session.TryAllocateStat("unowned", MonsterStat.Hp, _monster.Id, new[] { _monster, Monster("unowned") }), Is.False);
            Assert.That(session.TryAllocateStat(_monster.Id, (MonsterStat)999, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            session = Session(100); _monster.CritPercent = 50; original = File.ReadAllText(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Critical, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }
        [TestCase(1, 1)] [TestCase(10, 3)] [TestCase(40, 5)] [TestCase(100, 9)]
        public void AuthoredMovesAreDerivedFromLevelWithoutAWrite(int level, int count)
        {
            var session = Session(level); string original = File.ReadAllText(_path);
            Assert.That(session.Progress.GetKnownSkillIds(_monster).Count, Is.EqualTo(count));
            Assert.That(session.Progress.GetEquippedSkills(_monster).Count, Is.EqualTo(4));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }
        [Test]
        public void AuthoredCrossElementSkillsAndFourDistinctSlotsPersistAndRespectUnlockLevels()
        {
            var session = Session(1); var catalog = new[] { _monster };
            BattleSkill crossElement = SkillLearning.Progression(_monster)[4];
            BattleSkill late = SkillLearning.Progression(_monster)[5];
            Assert.That(crossElement.Element, Is.Not.EqualTo(_monster.Element));
            Assert.That(session.TryLearnSkill(_monster.Id, late.Id, _monster.Id, catalog), Is.False);
            Assert.That(session.TryEquipSkill(_monster.Id, crossElement.Id, 0, _monster.Id, catalog), Is.False);
            session = Session(SkillLearning.UnlockLevel(_monster, crossElement));
            Assert.That(session.TryLearnSkill(_monster.Id, late.Id, _monster.Id, catalog), Is.False);
            Assert.That(session.TryLearnSkill(_monster.Id, crossElement.Id, _monster.Id, catalog), Is.True);
            Assert.That(session.TryEquipSkill(_monster.Id, crossElement.Id, -1, _monster.Id, catalog), Is.False);
            Assert.That(session.TryEquipSkill(_monster.Id, crossElement.Id, 4, _monster.Id, catalog), Is.False);
            Assert.That(session.TryEquipSkill(_monster.Id, crossElement.Id, 2, _monster.Id, catalog), Is.True);
            Assert.That(session.TryEquipSkill(_monster.Id, crossElement.Id, 1, _monster.Id, catalog), Is.False);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.Progress.GetKnownSkillIds(_monster), Does.Contain(crossElement.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(crossElement.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(_monster).Select(s => s.Id).Distinct().Count(), Is.EqualTo(4));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.Empty);
        }
        [Test]
        public void UnknownMonsterRecordsSurviveAndUnavailableSkillSlotsUseFallbacks()
        {
            var progression = SkillLearning.Progression(_monster);
            var move = progression[4];
            File.WriteAllText(_path, "{\"version\":8,\"statAllocations\":[{\"monsterId\":\"future-monster\",\"offence\":7}]," +
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + MonsterGrowth.ExperienceForLevel(SkillLearning.UnlockLevel(_monster, move)) + "}]," +
                "\"learnedSkills\":[{\"monsterId\":\"future-monster\",\"skillIds\":[\"" + progression[0].Id + "\"]},{\"monsterId\":\"leafkit\",\"skillIds\":[\"future-move\"]}]," +
                "\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"future-move\",\"" + progression[0].Id + "\",\"" + progression[1].Id + "\",\"" + progression[2].Id + "\"]}]}" );
            var session = new WorldSession(_path); Assert.That(session.LastError, Is.Empty);
            Assert.That(session.TryLearnSkill(_monster.Id, move.Id, _monster.Id, new[] { _monster }), Is.True);
            Assert.That(session.TryEquipSkill(_monster.Id, move.Id, 1, _monster.Id, new[] { _monster }), Is.True);
            var saved = JsonUtility.FromJson<TrainingSave>(File.ReadAllText(_path));
            var equipped = saved.equippedSkills.Single(r => r.monsterId == _monster.Id).skillIds;
            Assert.That(equipped[0], Is.EqualTo(progression[3].Id));
            Assert.That(equipped[1], Is.EqualTo(move.Id));
            Assert.That(saved.learnedSkills.Single(r => r.monsterId == "future-monster").skillIds, Does.Contain(progression[0].Id));
            Assert.That(new WorldSession(_path).Progress.GetAllocation("future-monster").Offence, Is.EqualTo(7));
            Assert.That(session.GetOwnedMonsters(_monster.Id, new[] { _monster, Monster("future-monster") }).Count, Is.EqualTo(1));
        }
        [TestCase("\"statAllocations\":[null]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\",\"hp\":-1}]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\",\"offence\":1000,\"hp\":1}]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\",\"offence\":2147483647}]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\"},{\"monsterId\":\"leafkit\"}]")]
        [TestCase("\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"future\",\"future\"]}]")]
        [TestCase("\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"bad\\nmove\"]}]")]
        [TestCase("\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"a\",\"b\",\"c\"]}]")]
        [TestCase("\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"a\",\"a\",\"b\",\"c\"]}]")]
        public void MalformedTrainingProtectsTheOriginalSave(string fragment)
        {
            string document = "{\"version\":8," + fragment + "}"; File.WriteAllText(_path, document);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(session.TryLearnSkill(_monster.Id, BattleSkills.ForElement(MapElement.Water)[0].Id, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(document));
        }
        [Test]
        public void FarmRestAndBattleSnapshotUseTrainedMaximumAndOffence()
        {
            var session = Session(10); var catalog = new[] { _monster };
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.True);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Offence, _monster.Id, catalog), Is.True);
            Assert.That(session.TryAssignFarm(0, _monster.Id, _monster.Id, catalog), Is.True);
            Assert.That(session.TryRestFarm(_monster.Id, catalog), Is.True);
            var trained = session.Progress.GetMonsterStats(_monster);
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(trained.MaxHp));
            Assert.That(session.TryWithdrawFarm(0), Is.True);
            var map = Map();
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            var battle = session.CreateBattle(_monster.Id, catalog, 0);
            Assert.That(battle.PlayerMaxHp, Is.EqualTo(trained.MaxHp));
            Assert.That(battle.PlayerAttack, Is.EqualTo(trained.Offence));
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.False);
        }
        [Test]
        public void FailedEvolutionVictoryCannotGrantOrConsumeItsDerivedPointsBeforeTheSuccessfulRetry()
        {
            var session = Session(9,MonsterGrowth.ExperienceForLevel(10)-1); var map = Map(); map.Nodes[0].Level = 10;
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.TryBindEncounterCompanion(_monster.Id, _monster.Id, new[] { _monster }), Is.True);
            WorldProgress before = session.Progress; EncounterContext pending = session.Encounter;
            Assert.That(before.GetFreeStatPoints(_monster), Is.EqualTo(8));
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.ResolveEncounter(true, false), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Assert.That(session.Encounter, Is.SameAs(pending));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(8));
            Directory.Delete(_path);
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(session.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(10));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(14));
            Assert.That(session.ResolveEncounter(true, false), Is.False);
            Assert.That(new WorldSession(_path).Progress.GetFreeStatPoints(_monster), Is.EqualTo(14));
        }
        [Test]
        public void AHighLevelCaptureHasOnlyThePointsForItsProducedFormsWithoutASeparateGrantRecord()
        {
            var session = Session(1); var map = Map(); map.Nodes[0].Level = 40;
            MonsterDefinition captured = map.EncounterPool[0]; captured.EvolutionFront = new Sprite[3];
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.ResolveEncounter(true, true), Is.True);
            Assert.That(new WorldSession(_path).Progress.GetMonsterLevel(captured.Id), Is.EqualTo(40));
            Assert.That(session.Progress.GetFreeStatPoints(captured), Is.EqualTo(49));
        }
        [Test]
        public void TravelAndPendingEncountersBlockTrainingWithoutChangingTheReservedAction()
        {
            var session = Session(10); var map = Map(); var catalog = new[] { _monster };
            session.SelectMap(map);
            string original = File.ReadAllText(_path);
            Assert.That(session.TryBeginTravel(map, "trail"), Is.True);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.False);
            Assert.That(session.TryLearnSkill(_monster.Id, BattleSkills.ForElement(MapElement.Water)[0].Id, _monster.Id, catalog), Is.False);
            Assert.That(session.IsTravelling, Is.True);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            session.CancelTravel();
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            EncounterContext pending = session.Encounter;
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.False);
            Assert.That(session.TryLearnSkill(_monster.Id, BattleSkills.ForElement(MapElement.Water)[0].Id, _monster.Id, catalog), Is.False);
            Assert.That(session.TryEquipSkill(_monster.Id, BattleSkills.ForElement(MapElement.Grass)[0].Id, 0, _monster.Id, catalog), Is.False);
            Assert.That(session.Encounter, Is.SameAs(pending));
        }
        private WorldSession Session(int level,int? experienceOverride=null)
        {
            File.WriteAllText(_path, "{\"version\":7,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                (experienceOverride??MonsterGrowth.ExperienceForLevel(level)) + "}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}]}" );
            return new WorldSession(_path);
        }
        private MonsterDefinition Monster(string id)
        {
            string template = id == "aquafin" ? "aquafin" : "leafkit";
            var authored = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + template + ".asset");
            var monster = Object.Instantiate(authored); _assets.Add(monster);
            monster.Id = monster.DisplayName = id; monster.MaxHp = 60; monster.Attack = 12; monster.Passive = PassiveKind.None; return monster;
        }
        private MapDefinition Map()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>(); _assets.Add(map); map.Id = "training-map";
            map.EncounterPool = new[] { Monster("aquafin") };
            map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, NeighborNodeIds = new[] { "trail" } },
                new MapNodeDefinition { Id = "trail", NeighborNodeIds = new[] { "wild" } } };
            return map;
        }
        [Serializable] private sealed class SaveHeader { public int version; }
        [Serializable] private sealed class SkillSave { public string monsterId; public string[] skillIds; }
        [Serializable] private sealed class TrainingSave { public SkillSave[] learnedSkills; public SkillSave[] equippedSkills; }
    }
}
