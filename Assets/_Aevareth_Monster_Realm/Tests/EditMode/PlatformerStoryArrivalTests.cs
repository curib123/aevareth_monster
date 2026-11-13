using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerStoryArrivalTests
    {
        private static readonly int[] SuccessorIndexes = Enumerable.Range(1, RealmAdventureContent.WorldIds.Length - 1).ToArray();
        private Scene _scene;
        private WorldMapScreen _screen;
        private WorldSession _session;
        private MapDefinition _map;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            _screen = _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            _map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            _session = new WorldSession();
            _session.SelectMap(_map);
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_screen, _session);
            _screen.PreviewMap(_map);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded) EditorSceneManager.ClosePreviewScene(_scene);
        }

        private MonsterDefinition[] Monsters() =>
            AssetDatabase.FindAssets("t:MonsterDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

        private void StartAdventure()
        {
            Assert.That(_session.TryInitializeAdventure(RealmAdventureCatalog.Load(), CommerceCatalog.Load(), "leafkit", Monsters()), Is.True, _session.LastError);
            _session.SelectMap(_map);
        }

        /// <summary>Runs the body with an in-memory app root that owns the session, like the running game.</summary>
        private void WithAppRoot(System.Action body)
        {
            var existing = AppRoot.Instance;
            var appObject = new GameObject("In-memory app root");
            appObject.SetActive(false);
            var app = appObject.AddComponent<AppRoot>();
            typeof(AppRoot).GetField("_world", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, _session);
            var instanceSetter = typeof(AppRoot).GetProperty("Instance").GetSetMethod(true);
            instanceSetter.Invoke(null, new object[] { app });
            try { body(); }
            finally
            {
                instanceSetter.Invoke(null, new object[] { existing });
                Object.DestroyImmediate(appObject);
            }
        }

        private AdventureActivityView OpenActivityView() =>
            (AdventureActivityView)typeof(RealmAdventureHost).GetField("_activity", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(_screen.GetComponent<RealmAdventureHost>());

        [Test]
        public void ArrivalAtTheFirstStepUsesTheExistingDialogueAndProgressOwner()
        {
            StartAdventure();
            WithAppRoot(() =>
            {
                var first = FallingStarStory.Find("verdant-reach").Beats[0];
                Assert.That(_session.VisitNode(_map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
                Assert.That(_screen.TryEnterPlatformerLocation(first.NodeId), Is.True);
                Assert.That(_session.GetCurrentNode(_map).Id, Is.EqualTo(first.NodeId));
                Assert.That(_session.IsTravelling, Is.False);
                var activity = OpenActivityView();
                Assert.That(activity.IsOpen, Is.True);
                Assert.That(activity.ActivityId, Is.EqualTo(first.Id));
                Assert.That(_screen.TryEnterPlatformerLocation("arrival"), Is.False, "An open dialogue blocks another encounter.");
                activity.Close();
            });
        }

        [Test]
        public void ABlockedDestinationCannotMoveTheSavedLocationOrOpenAnEncounter()
        {
            var before = _session.GetCurrentNode(_map);
            int coins = _session.Progress.Coins;
            Assert.That(_screen.TryEnterPlatformerLocation("guardian"), Is.False);
            Assert.That(_session.GetCurrentNode(_map), Is.SameAs(before));
            Assert.That(_session.Progress.Coins, Is.EqualTo(coins));
            Assert.That(_session.IsTravelling, Is.False);
            Assert.That(_screen.PendingNode, Is.Null);
        }

        [Test]
        public void ASecondStepStaysInertUntilTheFirstIsDoneThenOpensItsOwnDialogue()
        {
            StartAdventure();
            WithAppRoot(() =>
            {
                var beats = FallingStarStory.Find("verdant-reach").Beats;
                var catalog = RealmAdventureCatalog.Load();
                Assert.That(_session.VisitNode(_map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
                Assert.That(_screen.TryEnterPlatformerLocation(beats[1].NodeId), Is.False, "A later step is inert, never a wall: nothing opens.");
                Assert.That(_session.GetCurrentNode(_map).Id, Is.EqualTo("arrival"), "A closed step never moves the player.");
                Assert.That(_screen.TryEnterPlatformerLocation(beats[0].NodeId), Is.True);
                var activity = OpenActivityView();
                Assert.That(activity.IsOpen && activity.ActivityId == beats[0].Id, Is.True);
                activity.Close();
                Assert.That(_session.TryResolveAdventureActivity(catalog, beats[0].Id, FallingStarStory.ContinueChoice, "leafkit", Monsters(),
                    System.Guid.NewGuid().ToString("N")), Is.True, _session.LastError);
                // The second step is now open: reachable, bound to its own activity and waiting for its dialogue.
                var second = _map.Nodes.Single(n => n.Id == beats[1].NodeId);
                Assert.That(_session.CanReachPlatformerLocation(_map, second, out string reason), Is.True, reason);
                Assert.That(_session.GetAdventureActivity(_map, second)?.Id, Is.EqualTo(beats[1].Id));
                Assert.That(ExplorationGuidance.HasUnfinishedInteraction(_session, _map, second), Is.True);
                Assert.That(ExplorationGuidance.Destination(_session, _map)?.Id, Is.EqualTo(beats[1].NodeId), "The arrow now points at the second step.");
            });
        }

        [Test]
        public void TheSevenStepsReachEveryCoursePointInOrderIncludingTheWalkBackLeft()
        {
            const string root = "Assets/_Aevareth_Monster_Realm";
            var catalog = RealmAdventureCatalog.Load();
            var monsters = Monsters();
            StartAdventure();
            Assert.That(_session.VisitNode(_map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
            var course = AssetDatabase.LoadAssetAtPath<GameObject>(root + "/Prefabs/VerdantCourse.prefab");
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            float previousX = float.NaN;
            int walkedBackLeft = 0;
            foreach (var beat in FallingStarStory.Find("verdant-reach").Beats)
            {
                var point = points.Single(p => p.Matches(_map.Id, beat.NodeId));
                float x = point.transform.localPosition.x;
                if (!float.IsNaN(previousX) && x < previousX) walkedBackLeft++;
                previousX = x;
                if (beat.NodeId == "guardian")
                {
                    // The quiet shrine just before the Guardian is walked through first, exactly as the arrow leads there.
                    Assert.That(ExplorationGuidance.Destination(_session, _map)?.Id, Is.EqualTo("shrine"));
                    Assert.That(_session.TryBeginPlatformerTravel(_map, "shrine"), Is.True, _session.LastError);
                    Assert.That(_session.ArriveAtNode(), Is.True, _session.LastError);
                    Assert.That(_session.VisitNode(_map, "shrine", 19), Is.EqualTo(NodeVisitResult.Empty));
                    Assert.That(_session.Progress.HasCompleted(_map.Id, "shrine"), Is.True);
                }
                Assert.That(_session.TryBeginPlatformerTravel(_map, beat.NodeId), Is.True, beat.Id + ": " + _session.LastError);
                Assert.That(_session.ArriveAtNode(), Is.True, _session.LastError);
                var node = _map.Nodes.Single(n => n.Id == beat.NodeId);
                var activity = _session.GetAdventureActivity(_map, node);
                Assert.That(activity, Is.Not.Null, beat.Id);
                Assert.That(activity.Id, Is.EqualTo(beat.Id));
                if (beat.Kind == StoryBeatKind.Battle)
                {
                    var visit = _session.VisitNode(_map, beat.NodeId, 19);
                    Assert.That(visit, Is.EqualTo(NodeVisitResult.Battle), beat.Id);
                    Assert.That(_session.TryBindEncounterCompanion("leafkit", "leafkit", monsters), Is.True, _session.LastError);
                    Assert.That(_session.ResolveEncounter(true, false), Is.True, _session.LastError);
                }
                else
                    Assert.That(_session.TryResolveAdventureActivity(catalog, beat.Id, FallingStarStory.ContinueChoice, "leafkit", monsters,
                        System.Guid.NewGuid().ToString("N")), Is.True, beat.Id + ": " + _session.LastError);
                Assert.That(_session.IsAdventureComplete(beat.Id), Is.True, beat.Id);
            }
            Assert.That(walkedBackLeft, Is.GreaterThanOrEqualTo(1), "The story sends the player back left at least once.");
            Assert.That(_session.Progress.HasCompleted(_map.Id, "guardian"), Is.True);
            Assert.That(_session.IsWorldCompleted(_map), Is.True);
            Assert.That(_session.TryBeginPlatformerTravel(_map, "world-passage"), Is.True, _session.LastError);
            Assert.That(_session.ArriveAtNode(), Is.True, _session.LastError);
            Assert.That(_session.VisitNode(_map, "world-passage", 19), Is.EqualTo(NodeVisitResult.Portal));
            Assert.That(_map.Nodes.Single(n => n.Id == "world-passage").TargetWorldId, Is.EqualTo("tideglass-coast"));
        }

        [Test]
        public void EveryWorldsMainStoryAndRequiredQuestLocationsUseItsOwnRegisteredCourse()
        {
            const string root = "Assets/_Aevareth_Monster_Realm";
            var catalog = RealmAdventureCatalog.Load();
            var entries = new SerializedObject(_screen).FindProperty("_courseScenes");
            foreach (string worldId in RealmAdventureContent.WorldIds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "/Data/Adventure/Maps/" + worldId + ".asset");
                var matches = Enumerable.Range(0, entries.arraySize).Select(entries.GetArrayElementAtIndex)
                    .Where(entry => entry.FindPropertyRelative("Map").objectReferenceValue == map).ToArray();
                Assert.That(matches.Length, Is.EqualTo(1), worldId);
                var course = matches.Single().FindPropertyRelative("Template").objectReferenceValue as PlatformerAdventureView;
                Assert.That(course, Is.Not.Null, worldId);
                var chapter = catalog.Chapters.Single(candidate => candidate.MapId == worldId);
                var requiredIds = chapter.MainActivityIds.Concat(catalog.Quests
                    .Where(quest => quest.MapId == worldId && !quest.Optional).SelectMany(quest => quest.ActivityIds)).Distinct();
                foreach (string activityId in requiredIds)
                {
                    var activity = catalog.FindActivity(activityId);
                    Assert.That(activity, Is.Not.Null, activityId);
                    Assert.That(activity.MapId, Is.EqualTo(worldId), activityId);
                    var node = map.Nodes.Single(candidate => candidate.Id == activity.NodeId);
                    Assert.That(node.AdventureId, Is.EqualTo(activityId), activityId);
                    Assert.That(course.SupportsLocation(worldId, node.Id), Is.True, activityId + " needs an authored physical stop.");
                }
            }
        }

        [TestCaseSource(nameof(SuccessorIndexes))]
        public void CompleteCoursesDoNotBypassTheirPredecessorsStoryAndGuardian(int worldIndex)
        {
            const string root = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";
            var previous = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + RealmAdventureContent.WorldIds[worldIndex - 1] + ".asset");
            var next = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + RealmAdventureContent.WorldIds[worldIndex] + ".asset");
            Assert.That(next.RequiredWorldId, Is.EqualTo(previous.Id));
            Assert.That(next.RequiredWorldNodeId, Is.EqualTo("guardian"));
            var catalog = RealmAdventureCatalog.Load();
            var chapter = catalog.Chapters.Single(candidate => candidate.MapId == previous.Id);
            var requiredIds = chapter.MainActivityIds.Concat(catalog.Quests.Where(quest => quest.MapId == previous.Id && !quest.Optional)
                .SelectMany(quest => quest.ActivityIds)).Distinct().ToArray();
            Assert.That(requiredIds, Is.Not.Empty, previous.Id);
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aevareth-platformer-gate-" + System.Guid.NewGuid().ToString("N") + ".json");
            void Save(bool guardian, bool story)
            {
                var completedActivities = story ? requiredIds : requiredIds.Where(id => id != requiredIds.Last());
                var flags = new[] { AdventureFlags.Initialized }.Concat(PostgameRules.FinalStoryFlags)
                    .Concat(completedActivities.Select(AdventureFlags.Done));
                System.IO.File.WriteAllText(path, "{\"version\":13,\"currentMapId\":\"" + previous.Id + "\",\"completedNodes\":[" +
                    (guardian ? "\"" + previous.Id + "/guardian\"" : string.Empty) + "],\"storyFlags\":[" +
                    string.Join(",", flags.Select(flag => "\"" + flag + "\"")) + "]}");
                _session = new WorldSession(path);
                typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_screen, _session);
            }
            try
            {
                foreach (bool guardian in new[] { false, true })
                {
                    Save(guardian, !guardian);
                    string before = System.IO.File.ReadAllText(path);
                    Assert.That(_screen.CanEnterPlatformerWorld(next), Is.True, "A complete course is available independently of earned story access.");
                    Assert.That(_session.IsWorldCompleted(previous), Is.False, previous.Id);
                    Assert.That(_session.IsWorldUnlocked(next), Is.False, next.Id);
                    Assert.That(_session.TryBeginPlatformerTravel(next, "arrival"), Is.False, next.Id);
                    Assert.That(_session.TryEnterWorld(next), Is.False, next.Id);
                    Assert.That(_session.Progress.CurrentMapId, Is.EqualTo(previous.Id));
                    Assert.That(_session.Progress.GetCurrentNodeId(next.Id), Is.Empty);
                    Assert.That(System.IO.File.ReadAllText(path), Is.EqualTo(before), "Blocked course entry must preserve the save.");
                }
                Save(true, true);
                Assert.That(_session.IsWorldCompleted(previous), Is.True, previous.Id);
                Assert.That(_session.IsWorldUnlocked(next), Is.True, next.Id);
                Assert.That(_session.TryEnterWorld(next), Is.True, _session.LastError);
                Assert.That(_session.TryBeginPlatformerTravel(next, "arrival"), Is.True, _session.LastError);
                Assert.That(_session.ArriveAtNode(), Is.True, _session.LastError);
                Assert.That(new WorldSession(path).Progress.CurrentMapId, Is.EqualTo(next.Id));
                Assert.That(new WorldSession(path).Progress.GetCurrentNodeId(next.Id), Is.EqualTo("arrival"));
            }
            finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        }

        [Test]
        public void LaterMainStoryStopCannotChangeCheckpointBeforeTheEarlierActivity()
        {
            const string root = "Assets/_Aevareth_Monster_Realm";
            var catalog = RealmAdventureCatalog.Load();
            var chapter = catalog.Chapters.Single(c => c.MapId == "verdant-reach");
            var later = catalog.FindActivity(chapter.MainActivityIds[1]);
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { root + "/Data/Adventure/Monsters" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id = chapter.MapId;
                var arrival = new MapNodeDefinition { Id = "arrival" };
                var skipped = new MapNodeDefinition { Id = later.NodeId, AdventureId = later.Id };
                map.Nodes = new[] { arrival, skipped };
                var session = new WorldSession();
                Assert.That(session.TryInitializeAdventure(catalog, CommerceCatalog.Load(), "leafkit", monsters), Is.True, session.LastError);
                session.SelectMap(map);
                Assert.That(session.CanReachPlatformerLocation(map, skipped, out var reason), Is.False);
                Assert.That(reason, Does.Contain("first"));
                Assert.That(session.TryBeginPlatformerTravel(map, skipped.Id), Is.False);
                Assert.That(session.GetCurrentNode(map), Is.SameAs(arrival));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void PhysicalArrivalDoesNotRequireAnObsoleteMapEdge()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "platformer-test";
            var entry = new MapNodeDefinition { Id = "entry", Title = "Entry", NeighborNodeIds = new[] { "trail" }, AllowReplay = false };
            var trail = new MapNodeDefinition { Id = "trail", Title = "Trail", NeighborNodeIds = new[] { "entry", "destination" }, AllowReplay = false };
            var destination = new MapNodeDefinition { Id = "destination", Title = "Destination", NeighborNodeIds = new[] { "trail" }, PrerequisiteNodeIds = new[] { "entry" }, AllowReplay = false };
            map.Nodes = new[] { entry, trail, destination };
            try
            {
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, "entry", 0), Is.EqualTo(NodeVisitResult.Empty));
                typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_screen, session);
                typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_screen, map);
                Assert.That(session.CanTravelTo(map, destination, out _), Is.False, "The legacy map still requires its adjacent edges.");
                destination.RequiredStoryFlag = "missing";
                Assert.That(_screen.TryEnterPlatformerLocation("destination"), Is.False);
                Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
                destination.RequiredStoryFlag = null;
                Assert.That(session.TryBeginTravel(map, "trail"), Is.True);
                Assert.That(_screen.TryEnterPlatformerLocation("destination"), Is.False, "A reserved trip still blocks another arrival.");
                session.CancelTravel();
                Assert.That(_screen.TryEnterPlatformerLocation("destination"), Is.True);
                Assert.That(session.GetCurrentNode(map), Is.SameAs(destination));
                Assert.That(session.Progress.HasCompleted(map.Id, "trail"), Is.False);
                Assert.That(session.Progress.HasCompleted(map.Id, "destination"), Is.True);
            }
            finally { Object.DestroyImmediate(map); }
        }
    }
}
