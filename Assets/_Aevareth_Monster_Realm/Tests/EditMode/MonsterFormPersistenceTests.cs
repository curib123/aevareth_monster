using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterFormPersistenceTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory, _path;
        private MonsterDefinition _monster;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-monster-forms-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world-progress.json");
            _monster = Monster("leafkit");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [Test]
        public void CapturedFormSurvivesTransactionalCopiesAndReloadWithoutChangingCombatPower()
        {
            var session = Write(Fixture(90, 1, 90, generation: 7));
            var original = session.Progress;
            var stats = original.GetMonsterStats(_monster);
            var skills = original.GetKnownSkillIds(_monster).ToArray();
            int points = original.GetFreeStatPoints(_monster);
            Assert.That(original.GetMonsterStage(_monster), Is.EqualTo(1));
            Assert.That(session.TrySetActiveMonster(_monster.Id, _monster.Id, new[] { _monster }), Is.True, session.LastError);
            Assert.That(session.Progress, Is.Not.SameAs(original));

            var loaded = new WorldSession(_path);
            Assert.That(loaded.LastError, Is.Empty);
            Assert.That(loaded.Progress.GetMonsterStage(_monster), Is.EqualTo(1));
            Assert.That(loaded.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(90));
            Assert.That(loaded.Progress.GetMonsterStats(_monster), Is.EqualTo(stats));
            Assert.That(loaded.Progress.GetKnownSkillIds(_monster), Is.EqualTo(skills));
            Assert.That(loaded.Progress.GetFreeStatPoints(_monster), Is.EqualTo(points));
            Assert.That(loaded.Progress.GetWildEncounterGeneration("form-world", "wild"), Is.EqualTo(7));
            Assert.That(JsonUtility.FromJson<SaveFixture>(File.ReadAllText(_path)).version, Is.EqualTo(WorldSession.CurrentSaveVersion));
        }

        [TestCase(90, 1)]
        [TestCase(91, 2)]
        [TestCase(92, 3)]
        [TestCase(93, 3)]
        [TestCase(94, 3)]
        [TestCase(100, 3)]
        public void HighLevelCaptureAdvancesAtMostOneStageForEachLaterEarnedLevel(int level, int expected)
        {
            var session = Write(Fixture(level, 1, 90));
            string saved = File.ReadAllText(_path);
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(expected));
            Assert.That(session.Progress.GetMonsterStats(_monster), Is.EqualTo(MonsterStats.For(_monster, level, stage: expected)));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }

        [TestCase(30, 1)]
        [TestCase(31, 2)]
        [TestCase(32, 2)]
        [TestCase(39, 2)]
        [TestCase(40, 3)]
        public void CapturedFormCannotAdvanceBeyondItsLevelEligibility(int level, int expected)
        {
            var session = Write(Fixture(level, 1, 30));
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(expected));
        }

        [TestCase(10, 2)]
        [TestCase(14, 2)]
        [TestCase(20, 3)]
        [TestCase(39, 3)]
        public void EarlierSavesRetainEarnedFormsAfterEvolutionPacingChanges(int level, int expected)
        {
            var fixture = Fixture(level, 1, 1);
            fixture.version = 26;
            fixture.monsterForms = null;
            var session = Write(fixture);
            string source = File.ReadAllText(_path);
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(expected));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(source), "Loading must not replace the original save.");
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetMonsterStage(_monster), Is.EqualTo(expected));
        }

        [TestCase(30, 1)]
        [TestCase(31, 2)]
        [TestCase(32, 3)]
        public void EarlierCaptureAnchorsPreserveTheirActualEarnedStage(int level, int expected)
        {
            var fixture = Fixture(level, 1, 30);
            fixture.version = 26;
            var session = Write(fixture);
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(expected));
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetMonsterStage(_monster), Is.EqualTo(expected));
        }

        [Test]
        public void AcquiredLevelResetDoesNotEraseTheFormActuallyCaptured()
        {
            var session = Write(Fixture(1, 3, 1));
            Assert.That(_monster.GetEvolutionStage(1), Is.EqualTo(1));
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(3));
            Assert.That(session.Progress.GetMonsterStage(_monster, 2), Is.EqualTo(3));
            Assert.That(session.Progress.GetMonsterStage(_monster, 80), Is.EqualTo(3));
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetMonsterStage(_monster), Is.EqualTo(3));
        }

        [Test]
        public void LockedSpeciesKeepForcedForms()
        {
            var session = Write(Fixture(90, 1, 90));
            _monster.LockedEvolutionStage = 3;
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(3));
        }

        [Test]
        public void SchemaEighteenWithoutAnchorsKeepsItsExistingFormAndLoadsWithoutWriting()
        {
            var fixture = Fixture(90, 1, 90);
            fixture.version = 18;
            fixture.monsterForms = null;
            fixture.wildEncounterGenerations = null;
            var session = Write(fixture);
            string original = File.ReadAllText(_path);
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(3));
            Assert.That(session.Progress.GetWildEncounterGeneration("form-world", "wild"), Is.Zero);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetMonsterStage(_monster), Is.EqualTo(3));
        }

        [TestCase(0, 90)]
        [TestCase(6, 90)]
        [TestCase(1, 0)]
        [TestCase(1, 101)]
        [TestCase(1, 91)]
        public void InvalidFormOrCaptureLevelProtectsTheOriginalDocument(int stage, int anchorLevel)
        {
            Write(Fixture(90, stage, anchorLevel));
            AssertProtectedSave();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CaptureAnchorAboveMissingExperienceProtectsTheOriginalDocument(bool missingArray)
        {
            var fixture = Fixture(90, 1, 90);
            if (missingArray) fixture.monsterExperience = null;
            else fixture.monsterExperience[0].monsterId = "another-species";
            Write(fixture);
            AssertProtectedSave();
        }

        [Test]
        public void LevelOneCaptureAnchorMayUseTheDefaultZeroExperience()
        {
            var fixture = Fixture(1, 3, 1);
            fixture.monsterExperience = null;
            var session = Write(fixture);
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(1));
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(3));
        }

        [Test]
        public void ScenarioTrainingRetreatAndReloadKeepTheSameWildIndividual()
        {
            var session = Write(Fixture(90, 1, 90));
            var catalog = TrainingScenario(out var map, out var enemy, out var commerce);
            var monsters = new[] { _monster, enemy };
            Assert.That(session.TryInitializeAdventure(catalog, commerce, _monster.Id, monsters, new[] { map }), Is.True, session.LastError);
            var node = map.Nodes[0];
            Assert.That(session.TryGetWildEncounterPreview(map, node, out var preview, out int level, out int stage), Is.True);
            Assert.That(preview, Is.SameAs(enemy));
            Assert.That(level, Is.EqualTo(90));
            for (int attempt = 1; attempt <= 8; attempt++)
            {
                Assert.That(session.VisitNode(map, node.Id, attempt), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                Assert.That(session.Encounter.Stage, Is.EqualTo(stage));
                var battle = session.CreateBattle(_monster.Id, monsters, attempt);
                Assert.That(battle.EnemyStage, Is.EqualTo(stage));
                Assert.That(session.TryBattleRetreat(battle), Is.True, session.LastError);
                Assert.That(session.Progress.GetScenarioCounter("encounter:" + node.ScenarioEncounterId), Is.EqualTo(attempt));
                Assert.That(session.Progress.GetWildEncounterGeneration(map.Id, node.Id), Is.Zero);
                session = new WorldSession(_path);
                Assert.That(session.TryInitializeAdventure(catalog, commerce, _monster.Id, monsters, new[] { map }), Is.True, session.LastError);
                Assert.That(session.TryGetWildEncounterPreview(map, node, out preview, out level, out int restoredStage), Is.True);
                Assert.That(preview, Is.SameAs(enemy));
                Assert.That(level, Is.EqualTo(90));
                Assert.That(restoredStage, Is.EqualTo(stage));
            }
        }

        [Test]
        public void PendingScenarioBattleOwnsItsPreviewAcrossReloadAndHabitatRetuning()
        {
            var session = Write(Fixture(90, 1, 90));
            var catalog = TrainingScenario(out var map, out var enemy, out var commerce);
            var monsters = new[] { _monster, enemy };
            var node = map.Nodes[0];
            node.WildEvolutionStageWeights = new[] { 1, 0, 0 };
            Assert.That(session.TryInitializeAdventure(catalog, commerce, _monster.Id, monsters, new[] { map }), Is.True, session.LastError);
            Assert.That(session.VisitNode(map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.CreateBattle(_monster.Id, monsters, 1).EnemyStage, Is.EqualTo(1));
            node.Level = 1;
            node.WildEvolutionStageWeights = new int[3];
            var loaded = new WorldSession(_path);
            Assert.That(loaded.TryInitializeAdventure(catalog, commerce, _monster.Id, monsters, new[] { map }), Is.True, loaded.LastError);
            string original = File.ReadAllText(_path);
            Assert.That(loaded.TryGetWildEncounterPreview(map, node, out var preview, out int level, out int stage), Is.True);
            Assert.That(preview, Is.SameAs(enemy));
            Assert.That(level, Is.EqualTo(90));
            Assert.That(stage, Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            Assert.That(loaded.TryResumeItemBattle(new[] { map }, monsters, _monster.Id), Is.True, loaded.LastError);
            Assert.That(loaded.Encounter.Stage, Is.EqualTo(stage));
            Assert.That(loaded.Encounter.Level, Is.EqualTo(level));
        }

        [Test]
        public void InvalidScenarioHabitatWeightsLockEntryWithoutWriting()
        {
            var session = Write(Fixture(90, 1, 90));
            var catalog = TrainingScenario(out var map, out var enemy, out var commerce);
            Assert.That(session.TryInitializeAdventure(catalog, commerce, _monster.Id, new[] { _monster, enemy }, new[] { map }), Is.True, session.LastError);
            var node = map.Nodes[0];
            node.WildEvolutionStageWeights = new int[3];
            string original = File.ReadAllText(_path);
            Assert.That(session.TryGetWildEncounterPreview(map, node, out _, out _, out _), Is.False);
            Assert.That(session.VisitNode(map, node.Id, 1), Is.EqualTo(NodeVisitResult.Locked));
            Assert.That(session.Encounter, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test]
        public void WildPostgameChallengeUsesItsPreviewAndRejectsInvalidWeightsBeforeSaving()
        {
            var fixture = Fixture(90, 1, 90);
            fixture.completedNodes = PostgameRules.WorldIds.Select(id => id + "/guardian").ToArray();
            fixture.storyFlags = new[] { AdventureFlags.EpilogueDone, "realm-expansion-legacy-cohort" };
            var session = Write(fixture);
            var pooledEnemy = Monster("pooled-enemy");
            var fixedEnemy = Monster("fixed-enemy");
            var map = Map(pooledEnemy, 90);
            map.Id = "verdant-reach";
            var node = map.Nodes[0];
            node.FixedMonster = fixedEnemy;
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _assets.Add(catalog);
            catalog.Challenges = new[] { new RealmChallenge { Id = "fixture-challenge", MapId = map.Id, NodeId = node.Id } };
            var commerce = CommerceCatalog.CreateDefaults();
            _assets.Add(commerce);
            var monsters = new[] { _monster, pooledEnemy, fixedEnemy };
            var previousCatalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _assets.Add(previousCatalog);
            previousCatalog.ScenariosEnabled = true;
            Assert.That(session.TryInitializeAdventure(previousCatalog, commerce, _monster.Id, monsters, new[] { map }), Is.True, session.LastError);
            Assert.That(session.PostgameUnlocked, Is.True);
            Assert.That(session.TryGetWildEncounterPreview(map, node, out _, out _, out _), Is.False);
            Assert.That(session.TryBeginAdventureChallenge(catalog, "fixture-challenge", new[] { map }, monsters, _monster.Id), Is.True, session.LastError);
            Assert.That(session.TryGetWildEncounterPreview(map, node, out var preview, out int level, out int stage), Is.True);
            Assert.That(preview, Is.SameAs(fixedEnemy));
            Assert.That(level, Is.EqualTo(90));
            Assert.That(stage, Is.EqualTo(1));
            Assert.That(session.Encounter.Enemy, Is.SameAs(preview));
            Assert.That(session.Encounter.Level, Is.EqualTo(level));
            Assert.That(session.Encounter.Stage, Is.EqualTo(stage));
            session.CancelEncounter();
            node.WildEvolutionStageWeights = new int[3];
            string original = File.ReadAllText(_path);
            Assert.That(session.TryBeginAdventureChallenge(catalog, "fixture-challenge", new[] { map }, monsters, _monster.Id), Is.False);
            Assert.That(session.Encounter, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test]
        public void DuplicateAndNullAnchorsProtectTheOriginalDocument()
        {
            var fixture = Fixture(90, 1, 90);
            fixture.monsterForms = new[] { fixture.monsterForms[0], fixture.monsterForms[0] };
            Write(fixture);
            AssertProtectedSave();
            fixture.monsterForms = new FormFixture[] { null };
            Write(fixture);
            AssertProtectedSave();
        }

        [Test]
        public void NegativeOrDuplicateWildGenerationProtectsTheOriginalDocument()
        {
            var fixture = Fixture(90, 1, 90, generation: -1);
            Write(fixture);
            AssertProtectedSave();
            fixture.wildEncounterGenerations[0].generation = 2;
            fixture.wildEncounterGenerations = new[] { fixture.wildEncounterGenerations[0], fixture.wildEncounterGenerations[0] };
            Write(fixture);
            AssertProtectedSave();
        }

        [Test]
        public void UnknownSpeciesAnchorsSurviveWithoutGrantingOwnership()
        {
            var fixture = Fixture(90, 1, 90);
            fixture.monsterExperience[0].monsterId = "future-species";
            fixture.monsterForms[0].monsterId = "future-species";
            var session = Write(fixture);
            Assert.That(session.TrySetActiveMonster(_monster.Id, _monster.Id, new[] { _monster }), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            var future = Monster("future-species");
            Assert.That(loaded.Progress.GetMonsterStage(future), Is.EqualTo(1));
            Assert.That(loaded.Progress.CapturedMonsterIds, Does.Not.Contain(future.Id));
            Assert.That(loaded.GetOwnedMonsters(_monster.Id, new[] { _monster, future }), Is.EqualTo(new[] { _monster }));
        }

        [Test]
        public void DelayedEvolutionReceiptSurvivesReloadAndAcknowledgesExactlyOnce()
        {
            var fixture = Fixture(91, 1, 90);
            fixture.pendingProgression = new[] { new PendingFixture
            {
                monsterId = _monster.Id, beforeExperience = MonsterGrowth.ExperienceForLevel(91) - 1,
                afterExperience = MonsterGrowth.ExperienceForLevel(91), evolutionStages = new[] { 2 }
            } };
            var session = Write(fixture);
            var receipt = session.GetPendingProgression(new[] { _monster }).Single();
            Assert.That(receipt.InitialStage, Is.EqualTo(1));
            Assert.That(receipt.FinalStage, Is.EqualTo(2));
            Assert.That(receipt.Evolutions.Select(step => step.Stage), Is.EqualTo(new[] { 2 }));
            int experience = session.Progress.GetMonsterExperience(_monster.Id);
            Assert.That(session.TryCompleteEvolution(_monster.Id, 2), Is.True, session.LastError);
            Assert.That(session.TryCompleteEvolution(_monster.Id, 2), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.GetPendingProgression(new[] { _monster }), Is.Empty);
            Assert.That(loaded.Progress.GetMonsterStage(_monster), Is.EqualTo(2));
            Assert.That(loaded.Progress.GetMonsterExperience(_monster.Id), Is.EqualTo(experience));
        }

        [Test]
        public void RealExperienceAwardQueuesTheCapturedFormsNextStage()
        {
            var fixture = Fixture(90, 1, 90);
            fixture.monsterExperience[0].experience = MonsterGrowth.ExperienceForLevel(91) - 1;
            var session = Write(fixture);
            var enemy = Monster("aquafin");
            var map = Map(enemy, 90);
            _monster.Attack = 100000;
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            var catalog = new[] { _monster, enemy };
            Assert.That(session.TryBindEncounterCompanion(_monster.Id, _monster.Id, catalog), Is.True, session.LastError);
            var battle = session.CreateBattle(_monster.Id, catalog, 42);
            Assert.That(battle.PlayerStage, Is.EqualTo(1));
            Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
            Assert.That(battle.Victory, Is.True);
            Assert.That(session.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(91));
            Assert.That(session.Progress.GetMonsterStage(_monster), Is.EqualTo(2));
            Assert.That(session.LastBattleProgression.Single().Evolutions.Select(step => step.Stage), Is.EqualTo(new[] { 2 }));
            Assert.That(new WorldSession(_path).GetPendingProgression(catalog).Single().FinalStage, Is.EqualTo(2));
        }

        [Test]
        public void CaptureAndGenerationCommitTogetherAndFailedRetryCannotRerollOrDoubleAdvance()
        {
            var session = new WorldSession(_path);
            var enemy = Monster("aquafin");
            var map = Map(enemy, 90);
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Encounter.Stage, Is.EqualTo(1));
            var encounter = session.Encounter;
            var original = session.Progress;
            if (File.Exists(_path)) File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(session.ResolveEncounter(true, true), Is.False);
            Assert.That(session.Progress, Is.SameAs(original));
            Assert.That(session.Encounter, Is.SameAs(encounter));
            Assert.That(session.Progress.GetWildEncounterGeneration(map.Id, "wild"), Is.Zero);
            Directory.Delete(_path);

            Assert.That(session.ResolveEncounter(true, true), Is.True, session.LastError);
            Assert.That(session.Progress.GetMonsterStage(enemy), Is.EqualTo(1));
            Assert.That(session.Progress.GetMonsterLevel(enemy.Id), Is.EqualTo(90));
            Assert.That(session.Progress.GetWildEncounterGeneration(map.Id, "wild"), Is.EqualTo(1));
            Assert.That(session.ResolveEncounter(true, true), Is.False);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.Progress.GetMonsterStage(enemy), Is.EqualTo(1));
            Assert.That(loaded.Progress.GetWildEncounterGeneration(map.Id, "wild"), Is.EqualTo(1));
        }

        [Test]
        public void CancelAndDefeatDoNotAdvanceTheWildGeneration()
        {
            var session = new WorldSession(_path);
            var map = Map(Monster("aquafin"), 90);
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            int stage = session.Encounter.Stage;
            session.CancelEncounter();
            Assert.That(session.Progress.GetWildEncounterGeneration(map.Id, "wild"), Is.Zero);
            Assert.That(session.VisitNode(map, "wild", 999), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Encounter.Stage, Is.EqualTo(stage));
            Assert.That(session.ResolveEncounter(false, false), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetWildEncounterGeneration(map.Id, "wild"), Is.Zero);
        }

        [Test]
        public void PortableExportImportPreservesCapturedFormAndWildGeneration()
        {
            Write(Fixture(90, 1, 90, generation: 9));
            var source = new SaveLocation(_directory, false);
            File.WriteAllText(source.ProfilePath, "{\"version\":3,\"characterId\":\"wayfarer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21,\"onboardingStage\":4,\"tutorialPage\":4}");
            string package = Path.Combine(_directory, "forms.aevsave");
            Assert.That(PortableJourneySaves.Export(source, package).Success, Is.True);
            string destination = Path.Combine(_directory, "imported");
            Directory.CreateDirectory(destination);
            var target = new SaveLocation(destination, false, () => string.Empty);
            Assert.That(PortableJourneySaves.Import(target, package).Success, Is.True);
            var loaded = new WorldSession(target.WorldPath);
            Assert.That(loaded.Progress.GetMonsterStage(_monster), Is.EqualTo(1));
            Assert.That(loaded.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(90));
            Assert.That(loaded.Progress.GetWildEncounterGeneration("form-world", "wild"), Is.EqualTo(9));
        }

        private SaveFixture Fixture(int level, int stage, int anchorLevel, int generation = 0) => new SaveFixture
        {
            version = WorldSession.CurrentSaveVersion, experienceCurve = GameBalance.Current.ExperienceCurve,
            monsterExperience = new[] { new ExperienceFixture { monsterId = _monster.Id, experience = MonsterGrowth.ExperienceForLevel(level) } },
            monsterForms = new[] { new FormFixture { monsterId = _monster.Id, stage = stage, level = anchorLevel } },
            wildEncounterGenerations = new[] { new GenerationFixture { mapId = "form-world", nodeId = "wild", generation = generation } }
        };

        private WorldSession Write(SaveFixture fixture)
        {
            File.WriteAllText(_path, JsonUtility.ToJson(fixture));
            return new WorldSession(_path);
        }

        private RealmAdventureCatalog TrainingScenario(out MapDefinition map, out MonsterDefinition enemy, out CommerceCatalog commerce)
        {
            enemy = Monster("training-enemy");
            enemy.Attack = 1;
            map = Map(enemy, 90);
            map.Id = "verdant-reach";
            map.Nodes[0].ScenarioEncounterId = "fixture-training";
            map.Nodes[0].WildEvolutionStageWeights = new[] { 1, 1, 1 };
            var story = ScriptableObject.CreateInstance<RealmWorldStory>();
            _assets.Add(story);
            story.WorldId = map.Id;
            story.Scenarios = new[] { new ScenarioQuestDefinition
            {
                Id = "fixture-main", WorldId = map.Id, Enabled = true, EntryNodeId = "done",
                Nodes = new[] { new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete,
                    GrantedFlags = new[] { "fixture-training-ready" } } }
            } };
            story.ScenarioEncounters = new[] { new ScenarioEncounterDefinition
            {
                Id = map.Nodes[0].ScenarioEncounterId, WorldId = map.Id, LocationId = map.Nodes[0].Id, Monster = enemy,
                RespawnPolicy = ScenarioEncounterRespawnPolicy.RepeatableTraining,
                Requirements = new ScenarioRequirements { All = new[] { new ScenarioCondition
                    { Kind = ScenarioConditionKind.Flag, Key = "fixture-training-ready" } } }
            } };
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _assets.Add(catalog);
            catalog.ScenariosEnabled = true;
            typeof(RealmAdventureCatalog).GetField("_worldStories", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(catalog, new[] { story });
            commerce = CommerceCatalog.CreateDefaults();
            _assets.Add(commerce);
            Assert.That(ScenarioValidation.Validate(catalog, new[] { map }, new[] { _monster, enemy }, commerce), Is.Empty);
            return catalog;
        }

        private void AssertProtectedSave()
        {
            string original = File.ReadAllText(_path);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = id;
            monster.Element = MapElement.Grass;
            monster.MaxHp = 60; monster.Attack = 12; monster.Defence = 8;
            monster.EvolutionFront = new Sprite[5];
            monster.SkillProgression = new[] { BattleSkills.ForElement(monster.Element)[0].Id };
            monster.SkillUnlockLevels = new[] { 1 };
            return monster;
        }

        private MapDefinition Map(MonsterDefinition enemy, int level)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map); map.Id = "form-world"; map.EncounterPool = new[] { enemy };
            map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, Level = level,
                AllowReplay = true, WildEvolutionStageWeights = new[] { 1, 0, 0 }, NeighborNodeIds = new[] { "rest" } },
                new MapNodeDefinition { Id = "rest", NeighborNodeIds = new[] { "wild" } } };
            return map;
        }

        [Serializable] private sealed class SaveFixture
        {
            public int version;
            public int skillSeed = 41;
            public string[] completedNodes, storyFlags;
            public ExperienceCurveProfile experienceCurve;
            public ExperienceFixture[] monsterExperience;
            public FormFixture[] monsterForms;
            public GenerationFixture[] wildEncounterGenerations;
            public PendingFixture[] pendingProgression;
        }
        [Serializable] private sealed class ExperienceFixture { public string monsterId; public int experience; }
        [Serializable] private sealed class FormFixture { public string monsterId; public int stage, level; }
        [Serializable] private sealed class GenerationFixture { public string mapId, nodeId; public int generation; }
        [Serializable] private sealed class PendingFixture
        {
            public string monsterId;
            public int beforeExperience, afterExperience;
            public int[] evolutionStages;
            public SkillUnlockFixture[] skillUnlocks = Array.Empty<SkillUnlockFixture>();
        }
        [Serializable] private sealed class SkillUnlockFixture { public string skillId; public int slot; public bool revealed; }
    }
}
