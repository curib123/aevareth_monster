using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionRosterTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-roster-tests-" + Guid.NewGuid().ToString("N"));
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
        public void NewJourneyUsesItsStarterWithoutWritingWorldProgress()
        {
            MonsterDefinition starter = Monster("leafkit");
            var session = new WorldSession(_savePath);

            Assert.That(session.GetOwnedMonsters(starter.Id, new[] { starter }), Is.EqualTo(new[] { starter }));
            Assert.That(session.GetActiveMonster(starter.Id, new[] { starter }), Is.SameAs(starter));
            Assert.That(session.Progress.ActiveMonsterId, Is.Empty);
            Assert.That(File.Exists(_savePath), Is.False);
        }

        [TestCase("{\"version\":3}")]
        [TestCase("{\"version\":3,\"activeMonsterId\":null}")]
        public void SchemaThreeWithoutAnExplicitSelectionUsesTheStarterWithoutRewriting(string document)
        {
            File.WriteAllText(_savePath, document);
            MonsterDefinition starter = Monster("leafkit");
            var session = new WorldSession(_savePath);

            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.GetActiveMonster(starter.Id, new[] { starter }), Is.SameAs(starter));
            Assert.That(session.Progress.ActiveMonsterId, Is.Empty);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
        }

        [Test]
        public void RosterListsStarterThenUniqueKnownHealthyCapturesWithoutDiscardingUnknownIds()
        {
            WriteSave(2, "", "\"aquafin\",\"future-species\",\"aquafin\",\"leafkit\",\"invalid\"");
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition capture = Monster("aquafin");
            MonsterDefinition invalid = Monster("invalid", 0);
            var catalog = new[] { null, invalid, capture, Monster("aquafin"), starter, Monster("unowned") };
            string original = File.ReadAllText(_savePath);
            var session = new WorldSession(_savePath);

            Assert.That(session.GetOwnedMonsters(starter.Id, catalog), Is.EqualTo(new[] { starter, capture }));
            Assert.That(session.Progress.CapturedMonsterIds, Does.Contain("future-species"));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
        }

        [Test]
        public void InvalidCatalogEntriesDoNotHideALaterValidDefinitionWithTheSameId()
        {
            MonsterDefinition invalid = Monster("leafkit", 60, 0);
            MonsterDefinition starter = Monster("leafkit");
            var session = new WorldSession();

            Assert.That(session.GetOwnedMonsters(starter.Id, new[] { invalid, starter }), Is.EqualTo(new[] { starter }));
            Assert.That(session.GetActiveMonster(starter.Id, new[] { invalid, starter }), Is.SameAs(starter));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("unknown")]
        [TestCase("unowned")]
        [TestCase("invalid")]
        [TestCase("LEAFKIT")]
        public void UnknownUnownedOrInvalidSelectionDoesNotCreateOrChangeASave(string requested)
        {
            MonsterDefinition starter = Monster("leafkit");
            var catalog = new[] { starter, Monster("unowned"), Monster("invalid", 60, 0) };
            WriteSave(3, starter.Id, "\"invalid\"");
            string original = File.ReadAllText(_savePath);
            var session = new WorldSession(_savePath);

            Assert.That(session.TrySetActiveMonster(requested, starter.Id, catalog), Is.False);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(starter.Id));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
        }

        [Test]
        public void SelectingCapturedCompanionSurvivesReloadWithoutChangingCharacterProfile()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition capture = Monster("aquafin");
            var catalog = new[] { starter, capture };
            string profilePath = Path.Combine(_directory, "journey-profile.json");
            File.WriteAllText(profilePath, "existing character identity and starter");
            WriteSave(2, "", "\"aquafin\",\"future-species\"");
            var session = new WorldSession(_savePath);

            Assert.That(session.TrySetActiveMonster(capture.Id, starter.Id, catalog), Is.True);

            var loaded = new WorldSession(_savePath);
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo(capture.Id));
            Assert.That(loaded.GetActiveMonster(starter.Id, catalog), Is.SameAs(capture));
            Assert.That(loaded.Progress.CapturedMonsterIds, Is.EquivalentTo(new[] { "aquafin", "future-species" }));
            Assert.That(File.ReadAllText(profilePath), Is.EqualTo("existing character identity and starter"));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void LegacyLoadIsReadOnlyAndSelectionUpgradePreservesAvailableWorldProgress(int version)
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition capture = Monster("aquafin");
            WriteSave(version, "", "\"aquafin\",\"future-species\"");
            string original = File.ReadAllText(_savePath);
            var session = new WorldSession(_savePath);

            Assert.That(session.GetActiveMonster(starter.Id, new[] { starter, capture }), Is.SameAs(starter));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
            Assert.That(session.TrySetActiveMonster(capture.Id, starter.Id, new[] { starter, capture }), Is.True);

            var loaded = new WorldSession(_savePath);
            Assert.That(JsonUtility.FromJson<SaveHeader>(File.ReadAllText(_savePath)).version, Is.EqualTo(WorldSession.CurrentSaveVersion));
            Assert.That(loaded.Progress.CurrentMapId, Is.EqualTo("meadow"));
            Assert.That(loaded.Progress.HasCompleted("meadow", "guide"), Is.True);
            Assert.That(loaded.Progress.HasStoryFlag("guide-met"), Is.True);
            Assert.That(loaded.Progress.CapturedMonsterIds, Does.Contain("future-species"));
            Assert.That(loaded.Progress.Coins, Is.EqualTo(version == 2 ? 47 : 0));
            Assert.That(loaded.Progress.GetCurrentNodeId("meadow"), Is.EqualTo(version == 2 ? "guide" : ""));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo(capture.Id));
        }

        [Test]
        public void FailedSelectionSaveKeepsPreviousCompanionAndCanBeRetried()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition capture = Monster("aquafin");
            var catalog = new[] { starter, capture };
            WriteSave(3, starter.Id, "\"aquafin\"");
            var session = new WorldSession(_savePath);
            File.Delete(_savePath);
            Directory.CreateDirectory(_savePath);

            Assert.That(session.TrySetActiveMonster(capture.Id, starter.Id, catalog), Is.False);
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(starter.Id));
            Assert.That(session.GetActiveMonster(starter.Id, catalog), Is.SameAs(starter));
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Progress.CapturedMonsterIds, Does.Contain(capture.Id));

            Directory.Delete(_savePath);
            Assert.That(session.TrySetActiveMonster(capture.Id, starter.Id, catalog), Is.True);
            Assert.That(new WorldSession(_savePath).Progress.ActiveMonsterId, Is.EqualTo(capture.Id));
            Assert.That(session.LastError, Is.Empty);
        }

        [Test]
        public void ActiveCompanionCannotChangeDuringTravelOrAPendingEncounter()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition capture = Monster("aquafin");
            var catalog = new[] { starter, capture };
            WriteSave(3, starter.Id, "\"aquafin\"");
            var session = new WorldSession(_savePath);
            MapDefinition map = Map(capture);
            string original = File.ReadAllText(_savePath);
            // The saved guide position is the wild entry; travel reserves its neighboring trail.
            Assert.That(session.TryBeginTravel(map, "trail"), Is.True);
            Assert.That(session.TrySetActiveMonster(capture.Id, starter.Id, catalog), Is.False);
            Assert.That(session.IsTravelling, Is.True);
            session.CancelTravel();
            Assert.That(session.VisitNode(map, "guide", 0), Is.EqualTo(NodeVisitResult.Battle));
            EncounterContext encounter = session.Encounter;

            Assert.That(session.TrySetActiveMonster(capture.Id, starter.Id, catalog), Is.False);
            Assert.That(session.Encounter, Is.SameAs(encounter));
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(starter.Id));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
            session.CancelEncounter();
            Assert.That(session.TrySetActiveMonster(capture.Id, starter.Id, catalog), Is.True);
        }

        [TestCase("unknown")]
        [TestCase("unowned")]
        [TestCase("invalid")]
        [TestCase("leafkit")]
        public void UnavailableSelectionFallsBackAfterProfileOrCatalogChangesWithoutRewritingTheSave(string selected)
        {
            MonsterDefinition starter = Monster("flampio");
            MonsterDefinition capture = Monster("aquafin");
            WriteSave(3, selected, "\"aquafin\",\"future-species\",\"invalid\"");
            string original = File.ReadAllText(_savePath);
            var session = new WorldSession(_savePath);
            var catalog = new[] { Monster("leafkit"), starter, capture, Monster("unowned"), Monster("invalid", 0) };

            Assert.That(session.GetActiveMonster(starter.Id, catalog), Is.SameAs(starter));
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(selected));
            Assert.That(session.Progress.CapturedMonsterIds, Does.Contain("future-species"));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
        }

        [Test]
        public void CapturedPreviousStarterRemainsSelectableAfterTheJourneyStarterChanges()
        {
            MonsterDefinition previous = Monster("leafkit");
            MonsterDefinition current = Monster("flampio");
            WriteSave(3, previous.Id, "\"leafkit\"");
            var session = new WorldSession(_savePath);

            Assert.That(session.GetOwnedMonsters(current.Id, new[] { previous, current }), Is.EqualTo(new[] { current, previous }));
            Assert.That(session.GetActiveMonster(current.Id, new[] { previous, current }), Is.SameAs(previous));
        }

        [Test]
        public void MissingCatalogOrInvalidStarterDoesNotGrantAnUnselectedCaptureAsTheFallback()
        {
            MonsterDefinition capture = Monster("aquafin");
            WriteSave(3, "", "\"aquafin\"");
            var session = new WorldSession(_savePath);

            Assert.That(session.GetOwnedMonsters("leafkit", null), Is.Empty);
            Assert.That(session.GetActiveMonster("leafkit", null), Is.Null);
            Assert.That(session.GetActiveMonster("missing", new[] { capture }), Is.Null);
            Assert.That(session.GetActiveMonster("leafkit", new[] { capture, Monster("leafkit", 0) }), Is.Null);
            Assert.That(session.TrySetActiveMonster(capture.Id, "leafkit", null), Is.False);
            Assert.That(session.TrySetActiveMonster(capture.Id, "missing", new[] { capture }), Is.True);
            Assert.That(session.GetActiveMonster("missing", new[] { capture }), Is.SameAs(capture));
        }

        [Test]
        public void EncounterResolutionPreservesTheActiveSelectionWhenCopyingProgress()
        {
            MonsterDefinition starter = Monster("leafkit");
            MonsterDefinition capture = Monster("aquafin");
            WriteSave(3, capture.Id, "\"aquafin\"");
            var session = new WorldSession(_savePath);
            MapDefinition map = Map(Monster("rillkit"));
            Assert.That(session.VisitNode(map, "guide", 0), Is.EqualTo(NodeVisitResult.Battle));

            Assert.That(session.ResolveEncounter(true, true), Is.True);

            var loaded = new WorldSession(_savePath);
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo(capture.Id));
            Assert.That(loaded.GetActiveMonster(starter.Id, new[] { starter, capture }), Is.SameAs(capture));
            Assert.That(loaded.Progress.CapturedMonsterIds, Is.EquivalentTo(new[] { "aquafin", "rillkit" }));
        }

        [TestCase("{ interrupted save")]
        [TestCase("{\"version\":2147483647,\"activeMonsterId\":\"aquafin\"}")]
        [TestCase("{\"version\":3,\"coins\":-1}")]
        [TestCase("{\"version\":3,\"currentNodes\":[{\"mapId\":\"meadow\",\"nodeId\":\"\"}]}")]
        [TestCase("{\"version\":3,\"activeMonsterId\":\"   \"}")]
        [TestCase("{\"version\":3,\"activeMonsterId\":\"leaf\\nkit\"}")]
        public void MalformedOrFutureWorldSaveCannotBeOverwrittenByCompanionSelection(string document)
        {
            File.WriteAllText(_savePath, document);
            MonsterDefinition starter = Monster("leafkit");
            var session = new WorldSession(_savePath);

            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.TrySetActiveMonster(starter.Id, starter.Id, new[] { starter }), Is.False);
            Assert.That(session.Save(), Is.False);
            Assert.That(session.Progress.ActiveMonsterId, Is.Empty);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
        }

        private void WriteSave(int version, string active, string captures)
        {
            File.WriteAllText(_savePath, "{\"version\":" + version + ",\"currentMapId\":\"meadow\"," +
                "\"completedNodes\":[\"meadow/guide\"],\"storyFlags\":[\"guide-met\"]," +
                "\"capturedMonsterIds\":[" + captures + "],\"coins\":47," +
                "\"currentNodes\":[{\"mapId\":\"meadow\",\"nodeId\":\"guide\"}]," +
                "\"activeMonsterId\":\"" + active + "\"}");
        }

        private MapDefinition Map(MonsterDefinition enemy)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map);
            map.Id = "meadow";
            map.EncounterPool = new[] { enemy };
            map.Nodes = new[]
            {
                new MapNodeDefinition
                {
                    Id = "guide", Trigger = NodeTrigger.Wild, AllowReplay = true,
                    NeighborNodeIds = new[] { "trail" }
                },
                new MapNodeDefinition { Id = "trail", NeighborNodeIds = new[] { "guide" } }
            };
            return map;
        }

        private MonsterDefinition Monster(string id, int hp = 60, int attack = 12)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = id;
            monster.DisplayName = id;
            monster.MaxHp = hp;
            monster.Attack = attack;
            return monster;
        }

        [Serializable]
        private sealed class SaveHeader
        {
            public int version;
        }
    }
}
