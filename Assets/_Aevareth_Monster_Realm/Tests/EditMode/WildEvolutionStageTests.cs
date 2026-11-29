using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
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
        [TestCase(14, 1)]
        [TestCase(15, 2)]
        [TestCase(19, 2)]
        [TestCase(20, 2)]
        [TestCase(39, 2)]
        [TestCase(40, 3)]
        [TestCase(79, 3)]
        [TestCase(80, 3)]
        [TestCase(100, 3)]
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
            _monster.EvolutionFront = new Sprite[5];
            for (int seed = 0; seed < 100; seed++)
                Assert.That(_monster.RollWildEvolutionStage(100, seed), Is.InRange(1, 3));
            _monster.LockedEvolutionStage = 5;
            Assert.That(_monster.RollWildEvolutionStage(1, 5), Is.EqualTo(3));
            _monster.LockedEvolutionStage = 0;
            _monster.EvolutionFront = Array.Empty<Sprite>();
            Assert.That(_monster.RollWildEvolutionStage(100, 5), Is.EqualTo(1));
        }

        [Test]
        public void HabitatWeightsExcludeZeroWeightStagesAndDoNotRequireAnEligibleUpperStage()
        {
            int[] weights = { 10, 0, 20, 100, 100 };
            var observed = new HashSet<int>();
            for (int seed = 0; seed < 256; seed++) observed.Add(_monster.RollWildEvolutionStage(90, seed, weights));
            Assert.That(observed, Is.EquivalentTo(new[] { 1, 3 }));
            Assert.That(_monster.RollWildEvolutionStage(10, 7, weights), Is.EqualTo(1));
            Assert.That(_monster.RollWildEvolutionStage(90, 7, new[] { 1, 0, 0 }), Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => _monster.RollWildEvolutionStage(90, 7, new[] { 1, 2 }));
            Assert.Throws<InvalidOperationException>(() => _monster.RollWildEvolutionStage(90, 7, new[] { 0, 1, 1 }));
            Assert.Throws<InvalidOperationException>(() => _monster.RollWildEvolutionStage(90, 7, new[] { 1, -1, 1 }));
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
            map.Nodes[0].WildEvolutionStageWeights = new[] { 1, 0, 0 };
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
        public void ReservedHabitatSharesItsExactFormAcrossPreviewBattleAndReload()
        {
            var map = Map(90);
            var node = map.Nodes[0];
            node.FixedMonster = _monster;
            node.GuaranteedWildEvolutionStage = 2;
            node.WildEvolutionStageWeights = new[] { 1, 0, 0 };
            var session = new WorldSession(_path);
            string saved = File.ReadAllText(_path);
            Assert.That(session.TryGetWildEncounterPreview(map, node, out var monster, out int level, out int stage), Is.True);
            Assert.That(monster, Is.SameAs(_monster));
            Assert.That(level, Is.EqualTo(90));
            Assert.That(stage, Is.EqualTo(2));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(session.VisitNode(map, node.Id, 123), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            Assert.That(session.Encounter.Stage, Is.EqualTo(stage));
            session.CancelEncounter();
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.TryGetWildEncounterPreview(map, node, out _, out _, out int restoredStage), Is.True);
            Assert.That(restoredStage, Is.EqualTo(stage));
            Assert.That(reloaded.Progress.GetWildEncounterGeneration(map.Id, node.Id), Is.Zero);
        }

        [Test]
        public void InvalidReservedFormCannotStartAnEncounterOrChangeTheSave()
        {
            var map = Map(90);
            var node = map.Nodes[0];
            node.FixedMonster = _monster;
            node.GuaranteedWildEvolutionStage = 3;
            _monster.EncounterLevelRule = EncounterLevelPolicy.Fixed;
            _monster.EncounterLevelOverride = 9;
            var session = new WorldSession(_path);
            string saved = File.ReadAllText(_path);
            Assert.That(session.TryGetWildEncounterPreview(map, node, out _, out _, out _), Is.False);
            Assert.That(session.VisitNode(map, node.Id, 0), Is.EqualTo(NodeVisitResult.Locked));
            Assert.That(session.Encounter, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));

            _monster.EncounterLevelOverride = 90;
            _monster.Kind = MonsterKind.Divine;
            Assert.That(node.HasValidWildFormConfiguration, Is.False);
            _monster.Kind = MonsterKind.Wild;
            node.FixedMonster = null;
            Assert.That(node.HasValidWildFormConfiguration, Is.False);
        }

        [TestCase(5)]
        [TestCase(6)]
        public void CoverageReservesEveryPairThenLeavesExtraSlotsWeighted(int familyCount)
        {
            var families = Enumerable.Range(0, familyCount).Select(index => Monster("family-" + index)).ToArray();
            var levels = Enumerable.Repeat(40, familyCount * 3 + 2).ToArray();
            var plan = PlatformerWorldSceneAuthoring.PlanWildCoverage(families, levels, Array.Empty<MapNodeDefinition>());
            var reserved = plan.Where(entry => entry.Family != null).ToArray();
            Assert.That(reserved, Has.Length.EqualTo(familyCount * 3));
            foreach (var family in families)
                Assert.That(reserved.Where(entry => entry.Family == family).Select(entry => entry.Stage), Is.EquivalentTo(new[] { 1, 2, 3 }));
            Assert.That(plan.Count(entry => entry.Family == null && entry.Stage == 0), Is.EqualTo(2));
            Assert.That(PlatformerWorldSceneAuthoring.PlanWildCoverage(families.Reverse().ToArray(), levels, null), Is.EqualTo(plan));
        }

        [Test]
        public void LimitedPopulationSpreadsSlotsAcrossFamiliesAndAvailableStages()
        {
            var families = Enumerable.Range(0, 5).Select(index => Monster("family-" + index)).ToArray();
            var levels = Enumerable.Repeat(40, families.Length).ToArray();
            var plan = PlatformerWorldSceneAuthoring.PlanWildCoverage(families, levels, null);
            Assert.That(plan.Select(entry => entry.Family), Is.EquivalentTo(families));
            Assert.That(plan.Select(entry => entry.Stage).Distinct(), Is.EquivalentTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void ConstrainedCoverageReassignsFlexiblePairsWithoutBreakingLevelRules()
        {
            var flexible = Monster("a-fixed");
            flexible.EncounterLevelRule = EncounterLevelPolicy.Fixed;
            flexible.EncounterLevelOverride = 40;
            var authored = Monster("z-authored");
            var levels = new[] { 40, 1, 15, 1, 1, 1 };
            var plan = PlatformerWorldSceneAuthoring.PlanWildCoverage(new[] { flexible, authored }, levels, null);
            Assert.That(plan[0], Is.EqualTo((authored, 3)));
            Assert.That(plan[2], Is.EqualTo((authored, 2)));
            Assert.That(plan.Where(entry => entry.Family == flexible).Select(entry => entry.Stage), Is.EquivalentTo(new[] { 1, 2, 3 }));
            Assert.That(plan.Where(entry => entry.Family == authored).Select(entry => entry.Stage), Is.EquivalentTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void CoverageKeepsExistingFixedFormsAndExcludesDivineAndRetiredFamilies()
        {
            var divine = Monster("divine");
            divine.Kind = MonsterKind.Divine;
            var retired = Monster("retired");
            retired.IsRetired = true;
            var existing = new[] {
                new MapNodeDefinition { Trigger = NodeTrigger.Wild, WildPool = new[] { _monster }, Level = 5 },
                new MapNodeDefinition { Trigger = NodeTrigger.Wild, FixedMonster = _monster, Level = 15, GuaranteedWildEvolutionStage = 2 }
            };
            var plan = PlatformerWorldSceneAuthoring.PlanWildCoverage(new[] { divine, retired, _monster }, new[] { 40, 40 }, existing);
            Assert.That(plan.Where(entry => entry.Family != null).ToArray(), Is.EqualTo(new[] { (_monster, 3) }));
            Assert.That(existing[0].WildPool, Is.EqualTo(new[] { _monster }));
            Assert.That(existing[0].Level, Is.EqualTo(5));
            Assert.That(existing[1].FixedMonster, Is.SameAs(_monster));
            Assert.That(existing[1].GuaranteedWildEvolutionStage, Is.EqualTo(2));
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
            Assert.That(stages, Is.EquivalentTo(new[] { 1, 2, 3 }));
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
