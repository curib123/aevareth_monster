using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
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
    }
}
