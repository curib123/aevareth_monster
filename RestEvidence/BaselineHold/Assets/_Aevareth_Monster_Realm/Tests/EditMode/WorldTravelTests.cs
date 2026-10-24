using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WorldTravelTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-travel-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _savePath = Path.Combine(_directory, "world-progress.json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_savePath))
                Directory.Delete(_savePath);
            foreach (string path in Directory.GetFiles(_directory))
                File.Delete(path);
            Directory.Delete(_directory);
        }

        [Test]
        public void FirstValidNodeIsAReadOnlyFallbackAndCanBeSelectedWithoutANeighborEdge()
        {
            var entry = Node("entry");
            MapDefinition map = Map("meadow", null, Node(string.Empty), entry, Node("trail"));
            var session = new WorldSession(_savePath);

            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.Empty);
            Assert.That(session.Progress.CurrentMapId, Is.Empty);
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(session.CanTravelTo(map, entry, out string reason), Is.True);
            Assert.That(reason, Is.Empty);
            Assert.That(File.Exists(_savePath), Is.False,
                "Resolving a starting position must not write a save before the player moves.");
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void TravelRequiresAnExplicitNeighborEdgeInBothDirections(bool outgoing, bool incoming)
        {
            var entry = Node("entry", outgoing ? new[] { "trail" } : Array.Empty<string>());
            var trail = Node("trail", incoming ? new[] { "entry" } : Array.Empty<string>());
            MapDefinition map = Map("meadow", entry, trail);
            var session = new WorldSession(_savePath);

            Assert.That(session.CanTravelTo(map, trail, out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty, "Blocked routes need a reason the map can display.");
            Assert.That(session.TryBeginTravel(map, trail.Id), Is.False);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.IsTravelling, Is.False);
            Assert.That(session.TravelTarget, Is.Null);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(File.Exists(_savePath), Is.False);
        }

        [Test]
        public void UnmetUnlockRequirementsBlockAnAdjacentDestinationWithAReason()
        {
            var entry = Node("entry", "gate");
            var gate = Node("gate", "entry");
            gate.RequiredStoryFlag = "guide-met";
            gate.PrerequisiteNodeIds = new[] { "guide" };
            MapDefinition map = Map("meadow", entry, gate, Node("guide"));
            var session = new WorldSession(_savePath);

            Assert.That(session.CanTravelTo(map, gate, out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
            Assert.That(reason, Does.Contain("guide"));
            Assert.That(reason, Does.Contain("region story"));
            Assert.That(reason, Does.Not.Contain("guide-met"));
            Assert.That(session.TryBeginTravel(map, gate.Id), Is.False);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.TravelTarget, Is.Null);
            Assert.That(session.Progress.CompletedNodes, Is.Empty);
        }

        [Test]
        public void StoryUnlockReasonNamesTheGrantingLocationWithoutExposingItsInternalFlag()
        {
            var guide = Node("guide");
            guide.Title = "Keeper's Welcome";
            guide.GrantedStoryFlag = "meadow-keeper-met";
            var gate = Node("gate");
            gate.RequiredStoryFlag = "meadow-keeper-met";
            MapDefinition map = Map("meadow", Node("entry"), guide, gate);
            var session = new WorldSession();

            string reason = session.GetLockedReason(map, gate);

            Assert.That(reason, Does.Contain("Keeper's Welcome"));
            Assert.That(reason, Does.Not.Contain("meadow-keeper-met"));
            Assert.That(session.IsUnlocked(map, gate), Is.False);
            Assert.That(session.CompleteNode(map, guide), Is.True);
            Assert.That(session.GetLockedReason(map, gate), Is.Empty);
            Assert.That(session.IsUnlocked(map, gate), Is.True);
        }

        [Test]
        public void CompletedDestinationsRemainReachableForBacktrackingEvenWhenLockedAndNotReplayable()
        {
            WriteVersionOneSave("meadow", "\"meadow/gate\"");
            var entry = Node("entry", "gate");
            var gate = Node("gate", "entry");
            gate.RequiredStoryFlag = "missing-flag";
            gate.PrerequisiteNodeIds = new[] { "missing-prerequisite" };
            gate.AllowReplay = false;
            MapDefinition map = Map("meadow", entry, gate);
            var session = new WorldSession(_savePath);

            Assert.That(session.IsUnlocked(map, gate), Is.False);
            Assert.That(session.Progress.HasCompleted(map.Id, gate.Id), Is.True);
            Assert.That(session.CanTravelTo(map, gate, out string reason), Is.True);
            Assert.That(reason, Is.Empty);
            Assert.That(session.TryBeginTravel(map, gate.Id), Is.True);
            Assert.That(session.TravelTarget, Is.SameAs(gate));
        }

        [Test]
        public void TravelReservationIsTransientAndBlocksVisitsAndReplacementTravel()
        {
            var entry = Node("entry", "trail", "other");
            var trail = Node("trail", "entry");
            var other = Node("other", "entry");
            MapDefinition map = Map("meadow", entry, trail, other);
            var session = new WorldSession(_savePath);

            Assert.That(session.TryBeginTravel(map, trail.Id), Is.True);

            Assert.That(session.IsTravelling, Is.True);
            Assert.That(session.TravelTarget, Is.SameAs(trail));
            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.Empty);
            Assert.That(session.Progress.CurrentMapId, Is.Empty);
            Assert.That(session.CanTravelTo(map, other, out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
            Assert.That(session.TryBeginTravel(map, other.Id), Is.False);
            Assert.That(session.TravelTarget, Is.SameAs(trail), "A second request must retain the reserved destination.");
            Assert.That(session.VisitNode(map, entry.Id, 0), Is.EqualTo(NodeVisitResult.Locked));
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Progress.CompletedNodes, Is.Empty);
            Assert.That(session.Encounter, Is.Null);
            Assert.That(File.Exists(_savePath), Is.False,
                "A reserved move must not commit its position or trigger the destination early.");
        }

        [Test]
        public void PendingEncounterBlocksMovementUntilItIsCanceled()
        {
            var wild = Node("wild", "trail");
            wild.Trigger = NodeTrigger.Wild;
            var trail = Node("trail", "wild");
            MapDefinition map = Map("meadow", wild, trail);
            map.EncounterPool = new[] { Monster("mossling") };
            var session = new WorldSession(_savePath);
            Assert.That(session.VisitNode(map, wild.Id, 0), Is.EqualTo(NodeVisitResult.Battle));
            EncounterContext encounter = session.Encounter;

            Assert.That(session.CanTravelTo(map, trail, out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
            Assert.That(session.TryBeginTravel(map, trail.Id), Is.False);
            Assert.That(session.IsTravelling, Is.False);
            Assert.That(session.TravelTarget, Is.Null);
            Assert.That(session.Encounter, Is.SameAs(encounter));

            session.CancelEncounter();

            Assert.That(session.TryBeginTravel(map, trail.Id), Is.True);
            Assert.That(session.TravelTarget, Is.SameAs(trail));
        }

        [Test]
        public void ArrivalPersistsSeparatePositionsForEachMapWithoutCompletingTheirNodes()
        {
            var meadowEntry = Node("entry", "trail");
            var meadowTrail = Node("trail", "entry");
            meadowTrail.RewardCoins = 25;
            MapDefinition meadow = Map("meadow", meadowEntry, meadowTrail);
            var coastEntry = Node("entry", "harbor");
            var harbor = Node("harbor", "entry");
            MapDefinition coast = Map("coast", coastEntry, harbor);
            var session = new WorldSession(_savePath);

            Assert.That(session.TryBeginTravel(meadow, meadowTrail.Id), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            Assert.That(session.IsTravelling, Is.False);
            Assert.That(session.TravelTarget, Is.Null);
            Assert.That(session.GetCurrentNode(meadow), Is.SameAs(meadowTrail));
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(meadow.Id));
            Assert.That(session.TryBeginTravel(coast, harbor.Id), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);

            var reloaded = new WorldSession(_savePath);
            Assert.That(reloaded.Progress.GetCurrentNodeId(meadow.Id), Is.EqualTo(meadowTrail.Id));
            Assert.That(reloaded.Progress.GetCurrentNodeId(coast.Id), Is.EqualTo(harbor.Id));
            Assert.That(reloaded.GetCurrentNode(meadow), Is.SameAs(meadowTrail));
            Assert.That(reloaded.GetCurrentNode(coast), Is.SameAs(harbor));
            Assert.That(reloaded.Progress.CurrentMapId, Is.EqualTo(coast.Id));
            Assert.That(reloaded.Progress.CompletedNodes, Is.Empty,
                "Arrival sets position; visiting or resolving a node grants completion.");
            Assert.That(reloaded.Progress.Coins, Is.Zero);
            Assert.That(reloaded.IsTravelling, Is.False);
            Assert.That(reloaded.TravelTarget, Is.Null);
        }

        [Test]
        public void CancelingTravelLeavesTheSavedPositionAndDocumentUnchanged()
        {
            var entry = Node("entry", "trail");
            var trail = Node("trail", "entry");
            MapDefinition map = Map("meadow", entry, trail);
            var session = new WorldSession(_savePath);
            Assert.That(session.TryBeginTravel(map, entry.Id), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            string original = File.ReadAllText(_savePath);
            Assert.That(session.TryBeginTravel(map, trail.Id), Is.True);

            session.CancelTravel();

            Assert.That(session.IsTravelling, Is.False);
            Assert.That(session.TravelTarget, Is.Null);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(entry.Id));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
            Assert.That(session.ArriveAtNode(), Is.False, "A canceled reservation cannot later arrive.");
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
            Assert.That(session.CanTravelTo(map, trail, out _), Is.True);
        }

        [Test]
        public void FailedArrivalKeepsThePreviousPositionAndClearsItsReservation()
        {
            var entry = Node("entry", "trail");
            var trail = Node("trail", "entry");
            MapDefinition map = Map("meadow", entry, trail);
            var session = new WorldSession(_savePath);
            Assert.That(session.TryBeginTravel(map, entry.Id), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            string original = File.ReadAllText(_savePath);
            string preservedPath = _savePath + ".preserved";
            File.Move(_savePath, preservedPath);
            Directory.CreateDirectory(_savePath);
            Assert.That(session.TryBeginTravel(map, trail.Id), Is.True);

            Assert.That(session.ArriveAtNode(), Is.False);

            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.IsTravelling, Is.False);
            Assert.That(session.TravelTarget, Is.Null);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(entry.Id));
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(map.Id));
            Assert.That(File.ReadAllText(preservedPath), Is.EqualTo(original));
            Directory.Delete(_savePath);
            File.Move(preservedPath, _savePath);
            Assert.That(new WorldSession(_savePath).Progress.GetCurrentNodeId(map.Id), Is.EqualTo(entry.Id));
            Assert.That(session.TryBeginTravel(map, trail.Id), Is.True,
                "Clearing a failed reservation must allow the player to retry the route.");
        }

        [Test]
        public void RemovedSavedNodeFallsBackToTheFirstValidNodeWithoutRewritingTheSave()
        {
            var entry = Node("entry", "removed");
            var removed = Node("removed", "entry");
            MapDefinition map = Map("meadow", entry, removed);
            var session = new WorldSession(_savePath);
            Assert.That(session.TryBeginTravel(map, removed.Id), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            string original = File.ReadAllText(_savePath);
            DateTime originalWrite = File.GetLastWriteTimeUtc(_savePath);
            map.Nodes = new[] { null, Node(string.Empty), entry };
            var reloaded = new WorldSession(_savePath);

            Assert.That(reloaded.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(reloaded.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(removed.Id));
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
            Assert.That(File.GetLastWriteTimeUtc(_savePath), Is.EqualTo(originalWrite));
        }

        [Test]
        public void VersionOneSaveMigratesInMemoryAndRetainsAllProgressWithoutRewritingItsDocument()
        {
            WriteVersionOneSave("meadow", "\"meadow/guide\"", "\"guide-met\"", "\"mossling\"");
            string original = File.ReadAllText(_savePath);
            DateTime originalWrite = File.GetLastWriteTimeUtc(_savePath);
            var entry = Node("entry");
            MapDefinition map = Map("meadow", null, Node(string.Empty), entry);

            var session = new WorldSession(_savePath);

            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo("meadow"));
            Assert.That(session.Progress.HasCompleted("meadow", "guide"), Is.True);
            Assert.That(session.Progress.HasStoryFlag("guide-met"), Is.True);
            Assert.That(session.Progress.CapturedMonsterIds, Is.EquivalentTo(new[] { "mossling" }));
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.Empty);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(session.IsTravelling, Is.False);
            Assert.That(session.TravelTarget, Is.Null);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(original));
            Assert.That(File.GetLastWriteTimeUtc(_savePath), Is.EqualTo(originalWrite));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1),
                "Reading a legacy save must not create replacement or backup documents.");
        }

        private void WriteVersionOneSave(string mapId, string completed = "", string flags = "", string captured = "")
        {
            File.WriteAllText(_savePath, "{\"version\":1,\"currentMapId\":\"" + mapId +
                "\",\"completedNodes\":[" + completed + "],\"storyFlags\":[" + flags +
                "],\"capturedMonsterIds\":[" + captured + "]}");
        }

        private MapDefinition Map(string id, params MapNodeDefinition[] nodes)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map);
            map.Id = id;
            map.DisplayName = id;
            map.Nodes = nodes;
            return map;
        }

        private static MapNodeDefinition Node(string id, params string[] neighbors)
        {
            return new MapNodeDefinition { Id = id, Title = id, NeighborNodeIds = neighbors };
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = id;
            monster.DisplayName = id;
            monster.MaxHp = 60;
            monster.Attack = 12;
            return monster;
        }
    }
}
