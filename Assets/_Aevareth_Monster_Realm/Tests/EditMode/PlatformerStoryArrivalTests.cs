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
        private Scene _scene;
        private WorldMapScreen _screen;
        private WorldSession _session;
        private MapDefinition _map;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            _screen = _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            _map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            _session = new WorldSession();
            _session.SelectMap(_map);
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_screen, _session);
            _screen.PreviewMap(_map);
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.CloseScene(_scene, true);

        [Test]
        public void ArrivalAtTheKeeperUsesTheExistingDialogueAndProgressOwner()
        {
            Assert.That(_session.VisitNode(_map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(_screen.TryEnterPlatformerLocation("keeper"), Is.True);
            Assert.That(_session.GetCurrentNode(_map).Id, Is.EqualTo("keeper"));
            Assert.That(_session.IsTravelling, Is.False);
            Assert.That(_screen.PendingNode.Id, Is.EqualTo("keeper"));
            Assert.That(_screen.GetComponentInChildren<StoryDialogueView>(true).IsOpen, Is.True);
            Assert.That(_screen.TryEnterPlatformerLocation("arrival"), Is.False, "An open dialogue blocks another encounter.");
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
        public void EvidenceLocationOpensTheAuthoredAdventureDialogue()
        {
            var existing = AppRoot.Instance;
            var appObject = new GameObject("In-memory app root");
            appObject.SetActive(false);
            var app = appObject.AddComponent<AppRoot>();
            typeof(AppRoot).GetField("_world", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, _session);
            var instanceSetter = typeof(AppRoot).GetProperty("Instance").GetSetMethod(true);
            instanceSetter.Invoke(null, new object[] { app });
            try
            {
                Assert.That(_session.VisitNode(_map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
                Assert.That(_session.TryBeginTravel(_map, "keeper"), Is.True);
                Assert.That(_session.ArriveAtNode(), Is.True);
                Assert.That(_session.CompleteNode(_map, _map.Nodes.Single(n => n.Id == "keeper")), Is.True);
                Assert.That(_screen.TryEnterPlatformerLocation("trail-keeper-path-brook-1"), Is.True);
                var host = _screen.GetComponent<RealmAdventureHost>();
                Assert.That(host, Is.Not.Null);
                var activity = (AdventureActivityView)typeof(RealmAdventureHost).GetField("_activity", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(host);
                Assert.That(activity.IsOpen, Is.True);
                Assert.That(activity.ActivityId, Is.EqualTo("verdant-reach-main-1"));
                Assert.That(_session.GetCurrentNode(_map).Id, Is.EqualTo("trail-keeper-path-brook-1"));
                activity.Close();
            }
            finally
            {
                instanceSetter.Invoke(null, new object[] { existing });
                Object.DestroyImmediate(appObject);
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
