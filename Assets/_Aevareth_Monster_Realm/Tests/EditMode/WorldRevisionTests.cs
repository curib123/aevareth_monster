using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WorldRevisionTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory, _path;

        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-world-revision-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world.json");
        }

        [TearDown] public void TearDown()
        {
            foreach (ScriptableObject asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [Test]
        public void BattleReturnPositionIsScopedAndConsumedOnceWithoutChangingSave()
        {
            var session = new WorldSession(_path);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var remember = typeof(WorldSession).GetMethod("RememberBattleReturnPosition", flags);
            var consume = typeof(WorldSession).GetMethod("TryConsumeBattleReturnPosition", flags);
            Assert.That(remember, Is.Not.Null); Assert.That(consume, Is.Not.Null);
            remember.Invoke(session, new object[] { "world", "location", new Vector2(3f, 4f) });
            object[] wrong = { "world", "other", Vector2.zero };
            Assert.That(consume.Invoke(session, wrong), Is.False);
            object[] stale = { "world", "location", Vector2.zero };
            Assert.That(consume.Invoke(session, stale), Is.False, "A mismatched course must discard the previous position.");
            remember.Invoke(session, new object[] { "world", "location", new Vector2(3f, 4f) });
            object[] match = { "world", "location", Vector2.zero };
            Assert.That(consume.Invoke(session, match), Is.True);
            Assert.That((Vector2)match[2], Is.EqualTo(new Vector2(3f, 4f)));
            Assert.That(consume.Invoke(session, match), Is.False, "The return position is one-shot.");
            Assert.That(File.Exists(_path), Is.False);
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void OlderSavesLoadFacingForwardWithoutRewritingAndUpgradeOnSave(int version)
        {
            string original = "{\"version\":" + version + ",\"currentMapId\":\"forest\",\"capturedMonsterIds\":[\"unknown-species\"]}";
            File.WriteAllText(_path, original);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetFacing("forest"), Is.EqualTo(NodeFacing.Forward));
            Assert.That(session.Progress.DepletedWildNodes, Is.Empty);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            Assert.That(session.Save(), Is.True);
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.LoadedSaveVersion, Is.EqualTo(WorldSession.CurrentSaveVersion));
            Assert.That(reloaded.Progress.HasSeenMonster("unknown-species"), Is.True);
        }

        [TestCase("{\"version\":2147483647}")]
        [TestCase("{\"version\":6,\"currentNodes\":[{\"mapId\":\"forest\",\"nodeId\":\"entry\",\"facing\":-1}]}")]
        [TestCase("{\"version\":6,\"currentNodes\":[{\"mapId\":\"forest\",\"nodeId\":\"entry\",\"facing\":4}]}")]
        [TestCase("{\"version\":6,\"depletedWildNodes\":[\"broken-key\"]}")]
        [TestCase("{\"version\":6,\"depletedWildNodes\":[\"forest/wild\",\"forest/wild\"]}")]
        public void InvalidFacingDepletionAndFutureSavesStayProtected(string document)
        {
            File.WriteAllText(_path, document);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(document));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1));
        }

        [Test]
        public void ArrivalAndTurningPersistFacingAndBattleResolutionKeepsTheExactPosition()
        {
            MapDefinition map = Map();
            var session = new WorldSession(_path);
            session.SelectMap(map);
            Assert.That(session.TryBeginTravel(map, "wild"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            Assert.That(session.Progress.GetFacing(map.Id), Is.EqualTo(NodeFacing.Right));
            Assert.That(session.TrySetFacing(map, NodeFacing.Backward), Is.True);
            Move(session, map, "wild");
            Assert.That(session.Progress.GetFacing(map.Id), Is.EqualTo(NodeFacing.Backward),
                "A no-op reservation at the current node cannot reset the saved facing.");
            Assert.That(session.VisitNode(map, "wild", 7), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.ResolveEncounter(false, false), Is.True);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.GetCurrentNode(map).Id, Is.EqualTo("wild"));
            Assert.That(loaded.Progress.GetFacing(map.Id), Is.EqualTo(NodeFacing.Backward));
        }

        [TestCase(false)] [TestCase(true)]
        public void WildVictoryOrCaptureStaysDepletedThroughReloadUntilActualDeparture(bool captured)
        {
            MapDefinition map = Map();
            var session = new WorldSession(_path);
            Move(session, map, "wild");
            MonsterDefinition preview = session.GetWildPreview(map, map.Nodes[1], 19);
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
            Assert.That(session.VisitNode(map, "wild", 19), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Encounter.Enemy, Is.SameAs(preview));
            Assert.That(session.ResolveEncounter(true, captured), Is.True);
            int coins = session.Progress.Coins;
            session = new WorldSession(_path);
            Assert.That(session.Progress.IsWildDepleted(map.Id, "wild"), Is.True);
            Assert.That(session.GetWildPreview(map, map.Nodes[1], 19), Is.Null);
            Assert.That(session.VisitNode(map, "wild", 19), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(session.Encounter, Is.Null);
            Assert.That(session.TryBeginTravel(map, "entry"), Is.True);
            session.CancelTravel();
            Assert.That(session.Progress.IsWildDepleted(map.Id, "wild"), Is.True, "Cancelled movement cannot respawn a creature.");
            Move(session, map, "entry");
            Move(session, map, "wild");
            Assert.That(session.Progress.IsWildDepleted(map.Id, "wild"), Is.False);
            Assert.That(session.VisitNode(map, "wild", 19), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(session.Progress.Coins, Is.EqualTo(coins+GameBalance.Current.RepeatCoins(false,false)), "Departure permits a new wild win stipend, not another first-clear reward.");
        }

        [Test]
        public void FailedResultCannotCommitWildDepletionAndCanRetryExactlyOnce()
        {
            MapDefinition map = Map();
            var session = new WorldSession(_path);
            Move(session, map, "wild");
            session.VisitNode(map, "wild", 1);
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(session.ResolveEncounter(true, true), Is.False);
            Assert.That(session.Progress.IsWildDepleted(map.Id, "wild"), Is.False);
            Assert.That(session.Encounter, Is.Not.Null);
            Directory.Delete(_path);
            Assert.That(session.ResolveEncounter(true, true), Is.True);
            Assert.That(session.Progress.IsWildDepleted(map.Id, "wild"), Is.True);
            Assert.That(session.ResolveEncounter(true, true), Is.False);
        }

        [Test]
        public void ImplicitEntryBattlePersistsItsPositionAndNoOpTravelCannotRespawnIt()
        {
            MapDefinition map = Map();
            map.Nodes = new[] { map.Nodes[1], map.Nodes[0] };
            var session = new WorldSession(_path);
            Assert.That(session.VisitNode(map, "wild", 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            session = new WorldSession(_path);
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo("wild"));
            Move(session, map, "wild");
            Assert.That(session.Progress.IsWildDepleted(map.Id, "wild"), Is.True);
            Assert.That(session.VisitNode(map, "wild", 1), Is.EqualTo(NodeVisitResult.Empty));
        }

        [Test]
        public void FailedFacingWriteDoesNotMoveOrTurnTheSavedPlayer()
        {
            MapDefinition map = Map();
            var session = new WorldSession(_path);
            session.SelectMap(map);
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(session.TrySetFacing(map, NodeFacing.Left), Is.False);
            Assert.That(session.Progress.GetFacing(map.Id), Is.EqualTo(NodeFacing.Forward));
            Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("entry"));
        }

        [Test]
        public void ArchivalWorldFallbackIsAtomicAndRetainsAllArchivalRecords()
        {
            File.WriteAllText(_path, "{\"version\":6,\"currentMapId\":\"emberfall-peaks\",\"coins\":87," +
                "\"completedNodes\":[\"emberfall-peaks/guardian\"],\"storyFlags\":[\"old-fire-story\"]," +
                "\"capturedMonsterIds\":[\"pyrekit\"],\"seenMonsterIds\":[\"future-species\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"pyrekit\",\"experience\":321}]," +
                "\"currentNodes\":[{\"mapId\":\"emberfall-peaks\",\"nodeId\":\"guardian\",\"facing\":2}]}" );
            var session = new WorldSession(_path);
            MapDefinition forest = Map();
            string original = File.ReadAllText(_path);
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(session.EnsurePlayableWorld(new[] { forest }), Is.False);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo("emberfall-peaks"));
            Directory.Delete(_path);
            File.WriteAllText(_path, original);
            Assert.That(session.EnsurePlayableWorld(new[] { forest }), Is.True);
            WorldProgress saved = new WorldSession(_path).Progress;
            Assert.That(saved.CurrentMapId, Is.EqualTo(forest.Id));
            Assert.That(saved.GetCurrentNodeId("emberfall-peaks"), Is.EqualTo("guardian"));
            Assert.That(saved.GetFacing("emberfall-peaks"), Is.EqualTo(NodeFacing.Left));
            Assert.That(saved.HasCompleted("emberfall-peaks", "guardian"), Is.True);
            Assert.That(saved.HasStoryFlag("old-fire-story"), Is.True);
            Assert.That(saved.GetMonsterExperience("pyrekit"), Is.EqualTo(251));
            Assert.That(saved.HasSeenMonster("future-species"), Is.True);
            Assert.That(saved.Coins, Is.EqualTo(87));
        }

        [Test]
        public void ReturningNpcConsumesEachPhaseAndOnlyReappearsWhenItsGlobalRequirementIsMet()
        {
            MapDefinition map = Map();
            MapNodeDefinition npc = map.Nodes[0];
            npc.Trigger = NodeTrigger.Npc;
            npc.IsStory = true;
            npc.AllowReplay = false;
            npc.StoryPhases = new[] {
                new NodeStoryPhase { Id = "first", Dialogue = "Find the echo pearl", GrantedStoryFlag = "heard" },
                new NodeStoryPhase { Id = "return", Dialogue = "The hidden root opens", RequiredStoryFlags = new[] { "pearl" }, GrantedStoryFlag = "root-open" }
            };
            var session = new WorldSession(_path);
            Assert.That(session.VisitNode(map, npc.Id, 0), Is.EqualTo(NodeVisitResult.Dialogue));
            Assert.That(session.GetNodeDialogue(map, npc), Is.EqualTo("Find the echo pearl"));
            Assert.That(session.CompleteNode(map, npc), Is.True);
            Assert.That(session.HasNodeEvent(map, npc), Is.False);
            Assert.That(session.VisitNode(map, npc.Id, 0), Is.EqualTo(NodeVisitResult.Empty));
            map.Nodes[1].GrantedStoryFlag = "pearl";
            Assert.That(session.CompleteNode(map, map.Nodes[1]), Is.True);
            Assert.That(session.HasNodeEvent(map, npc), Is.True);
            Assert.That(session.GetNodeDialogue(map, npc), Is.EqualTo("The hidden root opens"));
            Assert.That(session.CompleteNode(map, npc), Is.True);
            Assert.That(session.Progress.HasStoryFlag("root-open"), Is.True);
            Assert.That(session.HasNodeEvent(map, npc), Is.False);
            Assert.That(new WorldSession(_path).Progress.HasStoryFlag("root-open"), Is.True);
        }

        [Test]
        public void FourDirectionalQueriesFollowReciprocalBranchesWithoutChangingProgress()
        {
            MapDefinition map = Map();
            var left = new MapNodeDefinition { Id = "left", FieldPosition = new Vector2(.05f,.3f), NeighborNodeIds = new[] { "entry" } };
            var up = new MapNodeDefinition { Id = "up", FieldPosition = new Vector2(.2f,.5f), NeighborNodeIds = new[] { "entry" } };
            var down = new MapNodeDefinition { Id = "down", FieldPosition = new Vector2(.2f,.1f), NeighborNodeIds = new[] { "entry" } };
            map.Nodes[0].NeighborNodeIds = new[] { "wild", "left", "up", "down" };
            map.Nodes = new[] { map.Nodes[0], map.Nodes[1], left, up, down };
            var session = new WorldSession(_path);
            NodeFacing[] facings = { NodeFacing.Right, NodeFacing.Left, NodeFacing.Forward, NodeFacing.Backward };
            string[] ids = { "wild", "left", "up", "down" };
            for (int i = 0; i < facings.Length; i++)
            {
                Assert.That(session.CanTravelInDirection(map, facings[i], out MapNodeDefinition target, out string reason), Is.True);
                Assert.That(target.Id, Is.EqualTo(ids[i]));
                Assert.That(reason, Is.Empty);
            }
            Assert.That(File.Exists(_path), Is.False);
            Assert.That(session.Progress.CurrentMapId, Is.Empty);
        }

        [Test]
        public void FailedQuestPhaseCompletionKeepsTheDialogueAndGlobalFlagsUnconsumed()
        {
            MapDefinition map = Map();
            MapNodeDefinition npc = map.Nodes[0];
            npc.Trigger = NodeTrigger.Npc;
            npc.StoryPhases = new[] { new NodeStoryPhase { Id = "start", GrantedStoryFlag = "quest-started", Dialogue = "The heart is failing" } };
            var session = new WorldSession(_path);
            Directory.CreateDirectory(_path);
            Assert.That(session.CompleteNode(map, npc), Is.False);
            Assert.That(session.Progress.HasStoryFlag("quest-started"), Is.False);
            Assert.That(session.Progress.HasCompleted(map.Id, npc.Id), Is.False);
            Assert.That(session.GetActiveStoryPhase(map, npc).Id, Is.EqualTo("start"));
            Directory.Delete(_path);
            Assert.That(session.CompleteNode(map, npc), Is.True);
            Assert.That(session.Progress.HasStoryFlag("quest-started"), Is.True);
            Assert.That(session.HasNodeEvent(map, npc), Is.False);
        }

        [Test]
        public void StoryTrainerVictoryConsumesItsCurrentPhaseAlongsideTheResult()
        {
            MapDefinition map = Map();
            MapNodeDefinition trainer = map.Nodes[0];
            trainer.Trigger = NodeTrigger.Trainer;
            trainer.TrainerMonster = map.EncounterPool[0];
            trainer.StoryPhases = new[] { new NodeStoryPhase { Id = "trial", GrantedStoryFlag = "trial-passed" } };
            var session = new WorldSession(_path);
            Assert.That(session.VisitNode(map, trainer.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(session.Progress.HasStoryFlag("trial-passed"), Is.True);
            Assert.That(session.HasNodeEvent(map, trainer), Is.False);
            Assert.That(session.VisitNode(map, trainer.Id, 1), Is.EqualTo(NodeVisitResult.Empty));
        }

        [Test]
        public void PortalTransferIsAtomicAndRestoresTheOtherWorldsSavedPositionAndFacing()
        {
            MapDefinition forest = Map(), coast = Map();
            coast.Id = "coast";
            MapNodeDefinition portal = forest.Nodes[0];
            portal.Trigger = NodeTrigger.Portal;
            portal.TargetWorldId = coast.Id;
            var session = new WorldSession(_path);
            session.SelectMap(coast);
            Move(session, coast, "wild");
            Assert.That(session.TrySetFacing(coast, NodeFacing.Left), Is.True);
            session.SelectMap(forest);
            string original = File.ReadAllText(_path);
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(session.TryUsePortal(forest, portal, coast), Is.False);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(forest.Id));
            Assert.That(session.Progress.HasCompleted(forest.Id, portal.Id), Is.False);
            Directory.Delete(_path);
            File.WriteAllText(_path, original);
            Assert.That(session.TryUsePortal(forest, portal, coast), Is.True);
            WorldProgress saved = new WorldSession(_path).Progress;
            Assert.That(saved.CurrentMapId, Is.EqualTo(coast.Id));
            Assert.That(saved.GetCurrentNodeId(coast.Id), Is.EqualTo("wild"));
            Assert.That(saved.GetFacing(coast.Id), Is.EqualTo(NodeFacing.Left));
            Assert.That(saved.GetCurrentNodeId(forest.Id), Is.EqualTo(portal.Id));
        }

        [Test]
        public void PlatformerPassageRequiresTheCurrentWorldAndAnUnlockedDestination()
        {
            MapDefinition forest = Map(), coast = Map();
            coast.Id = "coast";
            coast.RequiredWorldId = forest.Id;
            coast.RequiredWorldNodeId = "entry";
            var portal = forest.Nodes[1];
            portal.Trigger = NodeTrigger.Portal;
            portal.TargetWorldId = coast.Id;
            var session = new WorldSession(_path);
            session.SelectMap(forest);

            string original = File.ReadAllText(_path);
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            Assert.That(session.LastError, Does.Contain("unlock this world"));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));

            Assert.That(session.CompleteNode(forest, forest.Nodes[0]), Is.True);
            portal.RequiredStoryFlag = "road-open";
            original = File.ReadAllText(_path);
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));

            portal.RequiredStoryFlag = null;
            session.SelectMap(coast);
            original = File.ReadAllText(_path);
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test]
        public void PlatformerPassageCommitsTheLandingAndSourceMilestonesTogetherAndCanBeUsedAgain()
        {
            MapDefinition forest = Map(), coast = Map();
            coast.Id = "coast";
            var portal = forest.Nodes[1];
            portal.Trigger = NodeTrigger.Portal;
            portal.TargetWorldId = coast.Id;
            portal.TargetNodeId = "wild";
            portal.GrantedStoryFlag = "portal-opened";
            portal.StoryPhases = new[] { new NodeStoryPhase { Id = "crossing", GrantedStoryFlag = "portal-crossed" } };
            var returnPortal = coast.Nodes[0];
            returnPortal.Trigger = NodeTrigger.Portal;
            returnPortal.TargetWorldId = forest.Id;
            var session = new WorldSession(_path);
            session.SelectMap(coast);
            Assert.That(session.TrySetFacing(coast, NodeFacing.Left), Is.True);
            session.SelectMap(forest);
            string original = File.ReadAllText(_path);

            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(forest.Id));
            Assert.That(session.Progress.GetCurrentNodeId(forest.Id), Is.EqualTo("entry"));
            Assert.That(session.Progress.GetCurrentNodeId(coast.Id), Is.EqualTo("entry"));
            Assert.That(session.Progress.HasCompleted(forest.Id, portal.Id), Is.False);
            Assert.That(session.Progress.HasStoryFlag("portal-opened"), Is.False);
            Assert.That(session.Progress.HasStoryFlag("portal-crossed"), Is.False);

            Directory.Delete(_path);
            File.WriteAllText(_path, original);
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.True, session.LastError);
            session = new WorldSession(_path);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(coast.Id));
            Assert.That(session.Progress.GetCurrentNodeId(forest.Id), Is.EqualTo(portal.Id));
            Assert.That(session.Progress.GetCurrentNodeId(coast.Id), Is.EqualTo(portal.TargetNodeId));
            Assert.That(session.Progress.GetFacing(forest.Id), Is.EqualTo(NodeFacing.Right));
            Assert.That(session.Progress.GetFacing(coast.Id), Is.EqualTo(NodeFacing.Left));
            Assert.That(session.Progress.HasStoryFlag("portal-opened"), Is.True);
            Assert.That(session.Progress.HasStoryFlag("portal-crossed"), Is.True);
            Assert.That(session.Progress.Coins, Is.EqualTo(portal.RewardCoins));

            Assert.That(UsePlatformerPassage(session, coast, returnPortal, forest), Is.True, session.LastError);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(forest.Id));
            Assert.That(session.Progress.GetCurrentNodeId(forest.Id), Is.EqualTo(portal.Id));
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.True, session.LastError);
            Assert.That(session.Progress.Coins, Is.EqualTo(portal.RewardCoins), "Repeated passage travel should preserve the one-time reward.");
        }

        [Test]
        public void PlatformerPassageRefusesSuspendedBattlesWithoutWritingTheSave()
        {
            var forest = Map();
            var coast = Map();
            coast.Id = "coast";
            var portal = forest.Nodes[0];
            portal.Trigger = NodeTrigger.Portal;
            portal.TargetWorldId = coast.Id;
            var hero = coast.EncounterPool[0];
            hero.Id = "starter";
            hero.SkillProgression = new[] { BattleSkills.ForElement(hero.Element)[0].Id };
            var session = new WorldSession(_path);
            session.SelectMap(forest);
            Assert.That(session.TryBeginTravel(forest, "wild"), Is.True, session.LastError);
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
            Assert.That(session.VisitNode(forest, "wild", 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            var enemy = forest.EncounterPool[0];
            enemy.SkillProgression = new[] { BattleSkills.ForElement(enemy.Element)[0].Id };
            session.CreateBattle(hero.Id, new[] { hero, enemy }, 1);
            session.CancelEncounter();
            Assert.That(session.Encounter, Is.Null);
            Assert.That(session.HasPendingBattle, Is.True);
            string original = File.ReadAllText(_path);

            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            Assert.That(session.LastError, Does.Contain("encounter"));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [TestCase(null)]
        [TestCase("entry")]
        public void PlatformerPassagePreservesAnUnmappedSavedCheckpoint(string explicitLanding)
        {
            var forest = Map();
            var coast = Map();
            coast.Id = "coast";
            var portal = forest.Nodes[0];
            portal.Trigger = NodeTrigger.Portal;
            portal.TargetWorldId = coast.Id;
            portal.TargetNodeId = explicitLanding;
            const string original = "{\"version\":15,\"currentMapId\":\"forest\",\"currentNodes\":[{\"mapId\":\"coast\",\"nodeId\":\"archived-landing\"}]}";
            File.WriteAllText(_path, original);
            var session = new WorldSession(_path);
            Assert.That(session.Progress.GetCurrentNodeId(coast.Id), Is.EqualTo("archived-landing"));
            Assert.That(UsePlatformerPassage(session, forest, portal, coast), Is.False);
            Assert.That(session.LastError, Does.Contain("arrival checkpoint"));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        private static bool UsePlatformerPassage(WorldSession session, MapDefinition source,
            MapNodeDefinition portal, MapDefinition destination)
        {
            var method = typeof(WorldSession).GetMethod("TryUsePortal", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, new[] { typeof(MapDefinition), typeof(MapNodeDefinition), typeof(MapDefinition), typeof(bool) }, null);
            return (bool)method.Invoke(session, new object[] { source, portal, destination, true });
        }

        private MapDefinition Map()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>(); _assets.Add(map);
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>(); _assets.Add(enemy);
            enemy.Id = "leafkit";
            map.Id = "forest";
            map.FieldSize = new Vector2(1080, 2160);
            map.EncounterPool = new[] { enemy };
            map.Nodes = new[] {
                new MapNodeDefinition { Id = "entry", FieldPosition = new Vector2(.2f,.3f), NeighborNodeIds = new[] { "wild" } },
                new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, FieldPosition = new Vector2(.6f,.3f), NeighborNodeIds = new[] { "entry" }, RewardCoins = 40 }
            };
            return map;
        }

        private static void Move(WorldSession session, MapDefinition map, string id)
        {
            Assert.That(session.TryBeginTravel(map, id), Is.True, session.LastError);
            Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
        }
    }
}
