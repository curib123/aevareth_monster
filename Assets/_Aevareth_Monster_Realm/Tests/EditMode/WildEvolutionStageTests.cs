using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WildEvolutionStageTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory, _path;
        private MonsterDefinition _monster;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-wild-forms-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world-progress.json");
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":41}");
            _monster = Monster("wild-form-test");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [TestCase(1, 1)]
        [TestCase(9, 1)]
        [TestCase(10, 2)]
        [TestCase(19, 2)]
        [TestCase(20, 3)]
        [TestCase(39, 3)]
        [TestCase(40, 4)]
        [TestCase(79, 4)]
        [TestCase(80, 5)]
        [TestCase(100, 5)]
        public void EveryEligibleStageCanAppearWithoutExceedingTheIndividualLevel(int level, int maximum)
        {
            var observed = new HashSet<int>();
            for (int seed = 0; seed < 256; seed++)
            {
                int stage = _monster.RollWildEvolutionStage(level, seed);
                Assert.That(stage, Is.InRange(1, maximum));
                observed.Add(stage);
            }
            Assert.That(observed.Count, Is.EqualTo(maximum));
        }

        [Test]
        public void FamiliesWithFewerFormsAndFixedSpeciesKeepTheirExistingCaps()
        {
            _monster.EvolutionFront = new Sprite[3];
            for (int seed = 0; seed < 100; seed++)
                Assert.That(_monster.RollWildEvolutionStage(100, seed), Is.InRange(1, 3));
            _monster.LockedEvolutionStage = 4;
            Assert.That(_monster.RollWildEvolutionStage(1, 5), Is.EqualTo(4));
            _monster.Type = MonsterType.AncientGuardian;
            Assert.That(_monster.RollWildEvolutionStage(1, 5), Is.EqualTo(5));
            _monster.Type = MonsterType.Common;
            _monster.LockedEvolutionStage = 0;
            _monster.EvolutionFront = Array.Empty<Sprite>();
            Assert.That(_monster.RollWildEvolutionStage(100, 5), Is.EqualTo(1));
        }

        [Test]
        public void HabitatWeightsExcludeZeroWeightStagesAndDoNotRequireAnEligibleUpperStage()
        {
            int[] weights = { 10, 0, 20, 0, 30 };
            var observed = new HashSet<int>();
            for (int seed = 0; seed < 256; seed++) observed.Add(_monster.RollWildEvolutionStage(90, seed, weights));
            Assert.That(observed, Is.EquivalentTo(new[] { 1, 3, 5 }));
            Assert.That(_monster.RollWildEvolutionStage(10, 7, weights), Is.EqualTo(1));
            Assert.That(_monster.RollWildEvolutionStage(90, 7, new[] { 1, 0, 0, 0, 0 }), Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => _monster.RollWildEvolutionStage(90, 7, new[] { 1, 2 }));
            Assert.Throws<InvalidOperationException>(() => _monster.RollWildEvolutionStage(90, 7, new[] { 0, 1, 1, 1, 1 }));
            Assert.Throws<InvalidOperationException>(() => _monster.RollWildEvolutionStage(90, 7, new[] { 1, -1, 1, 1, 1 }));
        }

        [Test]
        public void PreviewVisitCancelAndReloadShareOneIndividualWithoutWritingDuringPreview()
        {
            var map = Map(90);
            var session = new WorldSession(_path);
            Assert.That(session.Save(), Is.True, session.LastError);
            string saved = File.ReadAllText(_path);
            var progress = session.Progress;
            Assert.That(session.TryGetWildEncounterPreview(map, map.Nodes[0], out var monster, out int level, out int stage), Is.True);
            Assert.That(level, Is.EqualTo(90));
            Assert.That(session.GetWildPreview(map, map.Nodes[0], 1), Is.SameAs(monster));
            Assert.That(session.GetWildPreview(map, map.Nodes[0], 987654), Is.SameAs(monster));
            Assert.That(session.Progress, Is.SameAs(progress));
            Assert.That(session.Encounter, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(session.VisitNode(map, "wild", -13), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Encounter.Enemy, Is.SameAs(monster));
            Assert.That(session.Encounter.Level, Is.EqualTo(level));
            Assert.That(session.Encounter.Stage, Is.EqualTo(stage));
            session.CancelEncounter();
            var loaded = new WorldSession(_path);
            Assert.That(loaded.TryGetWildEncounterPreview(map, map.Nodes[0], out var restored, out int restoredLevel, out int restoredStage), Is.True);
            Assert.That(restored, Is.SameAs(monster));
            Assert.That(restoredLevel, Is.EqualTo(level));
            Assert.That(restoredStage, Is.EqualTo(stage));
            Assert.That(loaded.Progress.GetWildEncounterGeneration(map.Id, "wild"), Is.Zero);
        }

        [Test]
        public void SpawnUsesTheSpeciesActualLevelBeforeChoosingItsStage()
        {
            var map = Map(90);
            map.Nodes[0].FixedMonster = _monster;
            map.Nodes[0].WildEvolutionStageWeights = new[] { 1, 0, 0, 0, 0 };
            var session = new WorldSession(_path);
            Assert.That(session.VisitNode(map, "wild", 5), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Encounter.Level, Is.EqualTo(90));
            Assert.That(session.Encounter.Stage, Is.EqualTo(1));
            session.CancelEncounter();
            _monster.EncounterLevelRule = EncounterLevelPolicy.Fixed;
            _monster.EncounterLevelOverride = 9;
            map.Nodes[0].WildEvolutionStageWeights = Array.Empty<int>();
            Assert.That(session.VisitNode(map, "wild", 6), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Encounter.Level, Is.EqualTo(9));
            Assert.That(session.Encounter.Stage, Is.EqualTo(1));
        }

        [Test]
        public void DifferentWildLocationsCanContainDifferentFormsAtTheSameHighLevel()
        {
            var map = Map(90);
            var nodes = new MapNodeDefinition[128];
            for (int i = 0; i < nodes.Length; i++)
                nodes[i] = new MapNodeDefinition { Id = "wild-" + i, Trigger = NodeTrigger.Wild, Level = 90, FixedMonster = _monster };
            map.Nodes = nodes;
            var session = new WorldSession(_path);
            var stages = new HashSet<int>();
            foreach (var node in nodes)
            {
                Assert.That(session.TryGetWildEncounterPreview(map, node, out var monster, out int level, out int stage), Is.True);
                Assert.That(monster, Is.SameAs(_monster));
                Assert.That(level, Is.EqualTo(90));
                stages.Add(stage);
            }
            Assert.That(stages, Is.EquivalentTo(new[] { 1, 2, 3, 4, 5 }));
        }

        [Test]
        public void DisabledExplorationDoesNotExposeOrCreateWildIndividuals()
        {
            var map = Map(90);
            var session = new WorldSession(_path) { ExplorationContent = false };
            Assert.That(session.TryGetWildEncounterPreview(map, map.Nodes[0], out _, out _, out _), Is.False);
            Assert.That(session.VisitNode(map, "wild", 4), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(session.Encounter, Is.Null);
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = id;
            monster.EvolutionFront = new Sprite[5];
            return monster;
        }

        private MapDefinition Map(int level)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map);
            map.Id = "wild-evolution-world";
            map.EncounterPool = new[] { _monster, Monster("other-wild-form-test") };
            map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, Level = level,
                NeighborNodeIds = new[] { "rest" } }, new MapNodeDefinition { Id = "rest", NeighborNodeIds = new[] { "wild" } } };
            return map;
        }
    }
}
