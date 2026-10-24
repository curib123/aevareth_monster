using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionProgressionTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-progression-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _savePath = Path.Combine(_directory, "world-progress.json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_savePath)) Directory.Delete(_savePath);
            foreach (string path in Directory.GetFiles(_directory)) File.Delete(path);
            Directory.Delete(_directory);
        }

        [Test]
        public void NewSpeciesAndMissingIdsStartAtLevelOneWithoutSaving()
        {
            var session = new WorldSession(_savePath);

            Assert.That(session.Progress.GetMonsterExperience("leafkit"), Is.Zero);
            Assert.That(session.Progress.GetMonsterExperience(null), Is.Zero);
            Assert.That(session.Progress.GetMonsterLevel("leafkit"), Is.EqualTo(1));
            Assert.That(session.Progress.GetMonsterLevel(string.Empty), Is.EqualTo(1));
            Assert.That(session.Progress.MonsterExperience, Is.Empty);
            Assert.That(File.Exists(_savePath), Is.False);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void LegacyLoadDoesNotRewriteAndUpgradePreservesExistingProgress(int version)
        {
            string document = "{\"version\":" + version + ",\"currentMapId\":\"meadow\"," +
                "\"completedNodes\":[\"meadow/guide\"],\"storyFlags\":[\"guide-met\"]," +
                "\"capturedMonsterIds\":[\"future-species\"],\"coins\":47," +
                "\"currentNodes\":[{\"mapId\":\"meadow\",\"nodeId\":\"guide\"}]," +
                "\"activeMonsterId\":\"future-species\"}";
            File.WriteAllText(_savePath, document);
            var session = new WorldSession(_savePath);

            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetMonsterExperience("future-species"), Is.Zero);
            Assert.That(session.Progress.GetMonsterLevel("future-species"), Is.EqualTo(1));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            Assert.That(session.Save(), Is.True);

            Assert.That(JsonUtility.FromJson<SaveHeader>(File.ReadAllText(_savePath)).version, Is.EqualTo(11));
            var loaded = new WorldSession(_savePath);
            Assert.That(loaded.Progress.CurrentMapId, Is.EqualTo("meadow"));
            Assert.That(loaded.Progress.HasCompleted("meadow", "guide"), Is.True);
            Assert.That(loaded.Progress.HasStoryFlag("guide-met"), Is.True);
            Assert.That(loaded.Progress.CapturedMonsterIds, Does.Contain("future-species"));
            Assert.That(loaded.Progress.Coins, Is.EqualTo(version >= 2 ? 47 : 0));
            Assert.That(loaded.Progress.GetCurrentNodeId("meadow"), Is.EqualTo(version >= 2 ? "guide" : ""));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo(version >= 3 ? "future-species" : ""));
        }

        [TestCase("{\"version\":4}")]
        [TestCase("{\"version\":4,\"monsterExperience\":null}")]
        public void SchemaFourWithoutExperienceUsesLevelOneWithoutRewriting(string document)
        {
            File.WriteAllText(_savePath, document);
            var session = new WorldSession(_savePath);

            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetMonsterLevel("leafkit"), Is.EqualTo(1));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
        }

        [Test]
        public void UnknownExperienceRecordsSurviveCopiesAndRoundTripWithoutGrantingOwnership()
        {
            WriteSave("{\"monsterId\":\"future-species\",\"experience\":321}");
            string document = File.ReadAllText(_savePath);
            var session = new WorldSession(_savePath);
            MonsterDefinition starter = Monster("leafkit");

            Assert.That(session.Progress.GetMonsterExperience("future-species"), Is.EqualTo(321));
            Assert.That(session.GetOwnedMonsters(starter.Id, new[] { starter, Monster("future-species") }),
                Is.EqualTo(new[] { starter }));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            Assert.That(session.TrySetActiveMonster(starter.Id, starter.Id, new[] { starter }), Is.True);

            var loaded = new WorldSession(_savePath);
            Assert.That(loaded.Progress.GetMonsterExperience("future-species"), Is.EqualTo(321));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo(starter.Id));
            Assert.That(loaded.Progress.MonsterExperience.Count, Is.EqualTo(1));
        }

        [TestCase("null")]
        [TestCase("{}")]
        [TestCase("{\"monsterId\":null,\"experience\":0}")]
        [TestCase("{\"monsterId\":\"\",\"experience\":0}")]
        [TestCase("{\"monsterId\":\"   \",\"experience\":0}")]
        [TestCase("{\"monsterId\":\"leaf\\nkit\",\"experience\":0}")]
        [TestCase("{\"monsterId\":\"leafkit\",\"experience\":-1}")]
        [TestCase("{\"monsterId\":\"leafkit\",\"experience\":0},{\"monsterId\":\"leafkit\",\"experience\":1}")]
        public void InvalidExperienceRecordsBlockWritesAndPreserveTheOriginalDocument(string records)
        {
            WriteSave(records);
            AssertProtectedDocument();
        }

        [Test]
        public void ExperienceAboveTheLevelOneHundredCapProtectsTheOriginalDocument()
        {
            WriteSave("{\"monsterId\":\"leafkit\",\"experience\":" + (MonsterGrowth.MaxExperience + 1) + "}");
            AssertProtectedDocument();
        }

        [Test]
        public void ExperienceAboveTheFormerLevelTwentyCeilingRemainsValidAcrossUpgrade()
        {
            int experience = MonsterGrowth.ExperienceForLevel(20) + 1;
            WriteSave("{\"monsterId\":\"leafkit\",\"experience\":" + experience + "}");
            string document = File.ReadAllText(_savePath);
            var session = new WorldSession(_savePath);
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetMonsterExperience("leafkit"), Is.EqualTo(experience));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            Assert.That(session.Save(), Is.True);
            Assert.That(new WorldSession(_savePath).Progress.GetMonsterExperience("leafkit"), Is.EqualTo(experience));
        }

        [TestCase("{ interrupted save")]
        [TestCase("{\"version\":12,\"monsterExperience\":[{\"monsterId\":\"future\",\"experience\":0}]}")]
        [TestCase("{\"version\":4,\"activeMonsterId\":\"leaf\\nkit\"}")]
        public void CorruptFutureAndInvalidVersionFourSelectionCannotBeOverwritten(string document)
        {
            File.WriteAllText(_savePath, document);
            AssertProtectedDocument();
        }

        [Test]
        public void BindingRequiresAPendingEncounterAndAnOwnedHealthyCatalogCompanion()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition enemy = Monster("aquafin");
            var session = new WorldSession(_savePath);
            var catalog = new[] { starter, enemy, Monster("invalid", 0) };
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, catalog), Is.False);
            Begin(session, Map(enemy));

            Assert.That(session.TryBindEncounterCompanion(null, starter.Id, catalog), Is.False);
            Assert.That(session.TryBindEncounterCompanion(enemy.Id, starter.Id, catalog), Is.False);
            Assert.That(session.TryBindEncounterCompanion("invalid", "invalid", catalog), Is.False);
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, null), Is.False);
            Assert.That(session.Encounter.CompanionId, Is.Empty);
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, catalog), Is.True);
            Assert.That(session.Encounter.CompanionId, Is.EqualTo(starter.Id));
            Assert.That(session.Progress.MonsterExperience, Is.Empty);
            Assert.That(File.Exists(_savePath), Is.False);
        }

        [Test]
        public void BindingIsIdempotentAndCannotSwitchTheParticipantOrRewriteTheSave()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition captured = Monster("aquafin");
            WriteSave("", "aquafin", "aquafin");
            string document = File.ReadAllText(_savePath);
            var session = new WorldSession(_savePath);
            Begin(session, Map(Monster("rillkit")));
            var catalog = new[] { starter, captured };

            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, catalog), Is.True);
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, catalog), Is.True);
            Assert.That(session.TryBindEncounterCompanion(captured.Id, starter.Id, catalog), Is.False);
            Assert.That(session.Encounter.CompanionId, Is.EqualTo(starter.Id));
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(captured.Id));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.EqualTo(MonsterGrowth.RewardExperience(5, false, false)));
            Assert.That(session.Progress.GetMonsterExperience(captured.Id), Is.Zero);
        }

        [TestCase(NodeTrigger.Wild)]
        [TestCase(NodeTrigger.Trainer)]
        [TestCase(NodeTrigger.Boss)]
        public void EveryVictoryAwardsTheParticipantButReplayCoinsAreGrantedOnce(NodeTrigger trigger)
        {
            int reward = MonsterGrowth.RewardExperience(5, trigger != NodeTrigger.Wild, trigger == NodeTrigger.Boss);
            MonsterDefinition starter = Monster("leafkit");
            MapDefinition map = Map(Monster("aquafin"), 5, trigger);
            var session = new WorldSession(_savePath);
            for (int visit = 1; visit <= 2; visit++)
            {
                if (visit > 1 && trigger == NodeTrigger.Wild)
                {
                    Assert.That(session.TryBeginTravel(map, "rest"), Is.True);
                    Assert.That(session.ArriveAtNode(), Is.True);
                    Assert.That(session.TryBeginTravel(map, "battle"), Is.True);
                    Assert.That(session.ArriveAtNode(), Is.True);
                }
                Begin(session, map);
                Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);
                Assert.That(session.ResolveEncounter(true, false), Is.True);
                Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.EqualTo(visit * reward));
                Assert.That(session.Progress.Coins, Is.EqualTo(11));
                Assert.That(session.Progress.HasCompleted(map.Id, "battle"), Is.True);
            }
            Assert.That(new WorldSession(_savePath).Progress.GetMonsterExperience(starter.Id), Is.EqualTo(2 * reward));
            Assert.That(session.ResolveEncounter(true, false), Is.False);
            Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.EqualTo(2 * reward));
        }

        [Test]
        public void DefeatCancellationAndLegacyUnboundVictoryDoNotAwardParticipantExperience()
        {
            MonsterDefinition starter = Monster("leafkit");
            MapDefinition map = Map(Monster("aquafin"));
            var session = new WorldSession(_savePath);
            Begin(session, map);
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);
            Assert.That(session.ResolveEncounter(false, false), Is.True);
            Assert.That(session.LastBattleProgression, Is.Empty);
            Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.Zero);
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(session.Progress.HasCompleted(map.Id, "battle"), Is.False);

            Begin(session, map);
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);
            session.CancelEncounter();
            Assert.That(session.ResolveEncounter(true, false), Is.False);
            Assert.That(session.LastBattleProgression, Is.Empty);
            Begin(session, map);
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(session.Progress.MonsterExperience, Is.Empty);
            Assert.That(session.LastBattleProgression, Is.Empty, "An unbound legacy victory has no eligible participant.");
            Assert.That(session.Progress.Coins, Is.EqualTo(11));
        }

        [Test]
        public void FailedResolutionPreservesAllProgressAndBoundEncounterUntilExactlyOneSuccessfulRetry()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition enemy = Monster("aquafin");
            MapDefinition map = Map(enemy);
            var session = new WorldSession(_savePath);
            Begin(session, map);
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);
            EncounterContext encounter = session.Encounter;
            WorldProgress progress = session.Progress;
            Directory.CreateDirectory(_savePath);

            Assert.That(session.ResolveEncounter(true, true), Is.False);
            Assert.That(session.LastBattleProgression, Is.Empty, "Failed writes cannot publish an earned reward for animation.");
            Assert.That(session.Progress, Is.SameAs(progress));
            Assert.That(session.Encounter, Is.SameAs(encounter));
            Assert.That(session.Encounter.CompanionId, Is.EqualTo(starter.Id));
            Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.Zero);
            Assert.That(session.Progress.GetMonsterExperience(enemy.Id), Is.Zero);
            Assert.That(session.Progress.CapturedMonsterIds, Is.Empty);
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(session.Progress.HasCompleted(map.Id, "battle"), Is.False);
            Assert.That(session.LastError, Is.Not.Empty);

            Directory.Delete(_savePath);
            Assert.That(session.ResolveEncounter(true, true), Is.True);
            Assert.That(session.Encounter, Is.Null);
            Assert.That(session.LastBattleProgression, Has.Count.EqualTo(1));
            Assert.That(session.LastBattleProgression[0].MonsterId, Is.EqualTo(starter.Id), "Capture initialization is not participant EXP.");
            Assert.That(session.LastBattleProgression[0].EarnedExperience, Is.EqualTo(MonsterGrowth.RewardExperience(5, false, false)));
            Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.EqualTo(MonsterGrowth.RewardExperience(5, false, false)));
            Assert.That(session.Progress.GetMonsterExperience(enemy.Id), Is.EqualTo(MonsterGrowth.ExperienceForLevel(5)));
            Assert.That(session.Progress.CapturedMonsterIds, Is.EqualTo(new[] { enemy.Id }));
            Assert.That(session.Progress.Coins, Is.EqualTo(11));
            Assert.That(session.Progress.HasCompleted(map.Id, "battle"), Is.True);
            Assert.That(session.ResolveEncounter(true, true), Is.False);
            Assert.That(session.LastBattleProgression, Has.Count.EqualTo(1), "Retrying a committed result cannot append a duplicate receipt.");
            Assert.That(new WorldSession(_savePath).Progress.GetMonsterExperience(starter.Id), Is.EqualTo(MonsterGrowth.RewardExperience(5, false, false)));
            Assert.That(Directory.GetFiles(_directory, "*.tmp-*").Length, Is.Zero);
        }

        [TestCase(1, 1)]
        [TestCase(5, 5)]
        [TestCase(99, 99)]
        [TestCase(150, 100)]
        public void NewCaptureStartsAtTheEncounterLevelClampedToTheCap(int encounterLevel, int expectedLevel)
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition enemy = Monster("aquafin");
            var session = new WorldSession(_savePath);
            Begin(session, Map(enemy, encounterLevel));
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);

            Assert.That(session.ResolveEncounter(true, true), Is.True);

            var loaded = new WorldSession(_savePath);
            Assert.That(loaded.Progress.GetMonsterLevel(enemy.Id), Is.EqualTo(expectedLevel));
            Assert.That(loaded.Progress.GetMonsterExperience(enemy.Id), Is.EqualTo(MonsterGrowth.ExperienceForLevel(expectedLevel)));
        }

        [TestCase(0)]
        [TestCase(15)]
        [TestCase(2000)]
        public void DuplicateCaptureNeverResetsOrBoostsItsExistingExperience(int experience)
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition enemy = Monster("aquafin");
            WriteSave("{\"monsterId\":\"aquafin\",\"experience\":" + experience + "}", enemy.Id);
            var session = new WorldSession(_savePath);
            Begin(session, Map(enemy, 15));
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);

            Assert.That(session.ResolveEncounter(true, true), Is.True);

            Assert.That(session.Progress.GetMonsterExperience(enemy.Id), Is.EqualTo(experience));
            Assert.That(session.Progress.CapturedMonsterIds, Is.EqualTo(new[] { enemy.Id }));
        }

        [Test]
        public void LegacyDuplicateCaptureWithNoExperienceRecordRemainsLevelOne()
        {
            WriteSave("", "aquafin");
            var session = new WorldSession(_savePath);
            Begin(session, Map(Monster("aquafin"), 15));

            Assert.That(session.ResolveEncounter(true, true), Is.True);

            Assert.That(session.Progress.GetMonsterExperience("aquafin"), Is.Zero);
            Assert.That(session.Progress.GetMonsterLevel("aquafin"), Is.EqualTo(1));
        }

        [Test]
        public void CapturingTheParticipantStarterPreservesOnlyItsEarnedVictoryExperience()
        {
            MonsterDefinition starter = Monster("leafkit");
            var session = new WorldSession(_savePath);
            Begin(session, Map(starter, 15));
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);

            Assert.That(session.ResolveEncounter(true, true), Is.True);

            Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.EqualTo(MonsterGrowth.RewardExperience(15, false, false)));
            Assert.That(session.Progress.CapturedMonsterIds, Does.Contain(starter.Id));
        }

        [Test]
        public void CapturingTheCurrentStarterWhileAnotherSpeciesParticipatesDoesNotBoostTheStarter()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition participant = Monster("aquafin");
            WriteSave("", participant.Id);
            var session = new WorldSession(_savePath);
            Begin(session, Map(starter, 15));
            Assert.That(session.TryBindEncounterCompanion(participant.Id, starter.Id, new[] { starter, participant }), Is.True);

            Assert.That(session.ResolveEncounter(true, true), Is.True);

            Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.Zero);
            Assert.That(session.Progress.GetMonsterExperience(participant.Id), Is.EqualTo(MonsterGrowth.RewardExperience(15, false, false)));
        }

        [TestCase(0)]
        [TestCase(15)]
        public void PreviouslyTrainedSpeciesRetainsExperienceWhenFirstCapturedAfterAStarterChange(int experience)
        {
            MonsterDefinition starter = Monster("flampio");
            MonsterDefinition formerStarter = Monster("leafkit");
            WriteSave("{\"monsterId\":\"leafkit\",\"experience\":" + experience + "}");
            var session = new WorldSession(_savePath);
            Begin(session, Map(formerStarter, 15));
            Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);

            Assert.That(session.ResolveEncounter(true, true), Is.True);

            Assert.That(session.Progress.GetMonsterExperience(formerStarter.Id), Is.EqualTo(experience));
            Assert.That(session.Progress.CapturedMonsterIds, Does.Contain(formerStarter.Id));
        }

        [Test]
        public void RepeatedVictoriesAtTheExperienceCapRemainSuccessfulAndDoNotOverflow()
        {
            MonsterDefinition starter = Monster("leafkit");
            WriteSave("{\"monsterId\":\"leafkit\",\"experience\":" + (MonsterGrowth.MaxExperience - 1) + "}");
            var session = new WorldSession(_savePath);
            MapDefinition map = Map(Monster("aquafin"), int.MaxValue, NodeTrigger.Boss);
            for (int visit = 0; visit < 2; visit++)
            {
                Begin(session, map);
                Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, new[] { starter }), Is.True);
                Assert.That(session.ResolveEncounter(true, false), Is.True);
                Assert.That(session.Progress.GetMonsterExperience(starter.Id), Is.EqualTo(MonsterGrowth.MaxExperience));
                Assert.That(session.Progress.GetMonsterLevel(starter.Id), Is.EqualTo(MonsterGrowth.MaxLevel));
            }
            Assert.That(new WorldSession(_savePath).Progress.GetMonsterExperience(starter.Id), Is.EqualTo(MonsterGrowth.MaxExperience));
        }

        private void AssertProtectedDocument()
        {
            string document = File.ReadAllText(_savePath);
            MonsterDefinition starter = Monster("leafkit");
            var session = new WorldSession(_savePath);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Progress.MonsterExperience, Is.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(session.TrySetActiveMonster(starter.Id, starter.Id, new[] { starter }), Is.False);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
        }

        private void WriteSave(string records, string capturedId = null, string activeId = "")
        {
            File.WriteAllText(_savePath, "{\"version\":4,\"capturedMonsterIds\":[" +
                (capturedId == null ? "" : "\"" + capturedId + "\"") + "],\"activeMonsterId\":\"" + activeId +
                "\",\"monsterExperience\":[" + records + "]}");
        }

        private static void Begin(WorldSession session, MapDefinition map)
        {
            Assert.That(session.VisitNode(map, "battle", 0), Is.EqualTo(NodeVisitResult.Battle));
        }

        private MapDefinition Map(MonsterDefinition enemy, int level = 5, NodeTrigger trigger = NodeTrigger.Wild)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map);
            map.Id = "meadow";
            map.EncounterPool = new[] { enemy };
            map.Nodes = new[]
            {
                new MapNodeDefinition
                {
                    Id = "battle", Trigger = trigger, Level = level, TrainerMonster = enemy,
                    AllowReplay = true, RewardCoins = 11, NeighborNodeIds = new[] { "rest" }
                },
                new MapNodeDefinition { Id = "rest", NeighborNodeIds = new[] { "battle" } }
            };
            return map;
        }

        private MonsterDefinition Monster(string id, int hp = 60)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = id;
            monster.DisplayName = id;
            monster.MaxHp = hp;
            return monster;
        }

        [Serializable]
        private sealed class SaveHeader
        {
            public int version;
        }
    }
}
