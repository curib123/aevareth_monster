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
