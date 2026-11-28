using System.Reflection;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerTreasureTests
    {
        private GameObject _ownerObject;
        private WorldMapScreen _owner;
        private WorldSession _session;
        private MapDefinition _map;

        [SetUp]
        public void SetUp()
        {
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "treasure-test";
            _map.Nodes = new[] {
                new MapNodeDefinition { Id = "entry", Title = "Entry" },
                new MapNodeDefinition { Id = "cache", Title = "Cache", Trigger = NodeTrigger.Treasure, RewardCoins = 90 },
                new MapNodeDefinition { Id = "locked", Title = "Locked", Trigger = NodeTrigger.Treasure, RequiredStoryFlag = "missing" }
            };
            _session = new WorldSession();
            _session.SelectMap(_map);
            Assert.That(_session.VisitNode(_map, "entry", 0), Is.EqualTo(NodeVisitResult.Empty));
            _ownerObject = new GameObject("Treasure owner");
            _ownerObject.SetActive(false);
            _owner = _ownerObject.AddComponent<WorldMapScreen>();
            Set(_owner, "_session", _session);
            Set(_owner, "_currentMap", _map);
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_ownerObject); Object.DestroyImmediate(_map); }

        [Test]
        public void VerdantCourseBindsAnimatedGameplayChestsToTheExistingHud()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                foreach (string id in new[] { "gameplay-chest-001", "gameplay-chest-002" })
                {
                    var point = points.Single(candidate => candidate.Matches("verdant-reach", id));
                    Assert.That(course.SupportsLocation("verdant-reach", id), Is.True);
                    Assert.That(point.RequiresTap, Is.True);
                    Assert.That(point.GetComponent<BoxCollider2D>().isTrigger, Is.True);
                    var fields = new SerializedObject(point);
                    var chest = fields.FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                    Assert.That(chest, Is.Not.Null);
                    Assert.That(fields.FindProperty("_checkpoint").objectReferenceValue, Is.Not.Null);
                    Assert.That(chest.GetComponentInChildren<Animator>(true).runtimeAnimatorController.animationClips.Length, Is.EqualTo(3));
                }
                Assert.That(course.transform.Find("Platformer HUD/Treasure Rewards"), Is.Null);
                Assert.That(course.transform.Find("Platformer HUD/Safe Controls/Feedback Notice"), Is.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void TreasureReportsOnlyTheRewardsActuallyCommittedAndNeverAwardsTwice()
        {
            Assert.That(Collect("cache", out bool first, out string title, out string rewards), Is.True);
            Assert.That(first, Is.True);
            Assert.That(title, Is.EqualTo("Cache"));
            Assert.That(rewards, Does.Contain("90").And.Contain("Vital Draught").And.Contain("Greater Vital Draught"));
            Assert.That(_session.Progress.HasCompleted(_map.Id, "cache"), Is.True);
            Assert.That(_session.Progress.Coins, Is.EqualTo(90));
            Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1));
            Assert.That(_session.Progress.GetItemCount(ItemIds.GreaterVitalDraught), Is.EqualTo(1));
            Assert.That(Collect("cache", out bool second, out _, out _), Is.True);
            Assert.That(second, Is.False);
            Assert.That(_session.Progress.Coins, Is.EqualTo(90));
            Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1));
        }

        [Test]
        public void ConfiguredChestItemsAreGrantedOnceAndReportedFromInventory()
        {
            var node = _map.Nodes[1];
            var enabled = typeof(MapNodeDefinition).GetField("UseCustomTreasureRewards");
            var items = typeof(MapNodeDefinition).GetField("TreasureRewards");
            Assert.That(enabled, Is.Not.Null, "Chest rewards should be editable on the map node.");
            Assert.That(items, Is.Not.Null);
            enabled.SetValue(node, true);
            items.SetValue(node, new[] { new ItemGrant { ItemId = ItemIds.EmpowerTonic, Count = 2 }, new ItemGrant { ItemId = ItemIds.Prism(MapElement.Grass), Count = 3 } });
            Assert.That(Collect("cache", out bool collected, out _, out string rewards), Is.True);
            Assert.That(collected, Is.True);
            Assert.That(_session.Progress.GetItemCount(ItemIds.EmpowerTonic), Is.EqualTo(2));
            Assert.That(_session.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)), Is.EqualTo(3));
            Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught), Is.Zero);
            Assert.That(rewards, Does.Contain("Empower Tonic").And.Contain("Prism"));
            Assert.That(Collect("cache", out collected, out _, out _), Is.True);
            Assert.That(collected, Is.False);
            Assert.That(_session.Progress.GetItemCount(ItemIds.EmpowerTonic), Is.EqualTo(2));
        }

        [Test]
        public void InvalidConfiguredChestDoesNotCompleteOrGrantCoins()
        {
            var node = _map.Nodes[1];
            var enabled = typeof(MapNodeDefinition).GetField("UseCustomTreasureRewards");
            var items = typeof(MapNodeDefinition).GetField("TreasureRewards");
            Assert.That(enabled, Is.Not.Null);
            enabled.SetValue(node, true);
            items.SetValue(node, new[] { new ItemGrant { ItemId = "missing-item", Count = 1 } });
            Assert.That(_session.CompleteNode(_map, node), Is.False);
            Assert.That(_session.Progress.HasCompleted(_map.Id, node.Id), Is.False);
            Assert.That(_session.Progress.Coins, Is.Zero);
        }

        [Test]
        public void CustomChestRejectsDuplicateItemsAndMoreThanTwoItemSlots()
        {
            var node = _map.Nodes[1];
            node.UseCustomTreasureRewards = true;
            node.TreasureRewards = new[] { new ItemGrant { ItemId = ItemIds.VitalDraught, Count = 1 },
                new ItemGrant { ItemId = ItemIds.VitalDraught, Count = 2 } };
            Assert.That(_session.CompleteNode(_map, node), Is.False);
            node.TreasureRewards = new[] { new ItemGrant { ItemId = ItemIds.VitalDraught, Count = 1 },
                new ItemGrant { ItemId = ItemIds.GreaterVitalDraught, Count = 1 },
                new ItemGrant { ItemId = ItemIds.EmpowerTonic, Count = 1 } };
            Assert.That(_session.CompleteNode(_map, node), Is.False);
            Assert.That(_session.Progress.Coins, Is.Zero);
        }

        [Test]
        public void LockedTreasureCannotOpenOrChangeRewards()
        {
            Assert.That(Collect("locked", out bool collected, out _, out _), Is.False);
            Assert.That(collected, Is.False);
            Assert.That(_session.Progress.HasCompleted(_map.Id, "locked"), Is.False);
            Assert.That(_session.Progress.Coins, Is.Zero);
        }

        [Test]
        public void FailedRewardSaveDoesNotPresentAChestAsCollected()
        {
            Assert.That(_session.TryBeginPlatformerTravel(_map, "cache"), Is.True);
            Assert.That(_session.ArriveAtNode(), Is.True);
            Set(_session, "_loadError", "Test save failure");
            Assert.That(Collect("cache", out bool collected, out _, out _), Is.False);
            Assert.That(collected, Is.False);
            Assert.That(_session.Progress.HasCompleted(_map.Id, "cache"), Is.False);
            Assert.That(_session.Progress.Coins, Is.Zero);
        }

        private bool Collect(string id, out bool collected, out string title, out string rewards)
        {
            var method = typeof(WorldMapScreen).GetMethod("TryCollectPlatformerTreasure");
            Assert.That(method, Is.Not.Null, "Platformer treasures need the existing saved reward authority.");
            var args = new object[] { id, false, null, null };
            bool result = (bool)method.Invoke(_owner, args);
            collected = (bool)args[1]; title = (string)args[2]; rewards = (string)args[3];
            return result;
        }

        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
