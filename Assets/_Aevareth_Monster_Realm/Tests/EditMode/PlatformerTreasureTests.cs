using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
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
        public void RewardCardAuthorsInventorySpritesForEachRewardKind()
        {
            var course = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var panel = course.GetComponentInChildren<PlatformerRewardPanel>(true);
            var slots = panel.transform.Find("Reward Card/Reward Slots");
            Assert.That(slots, Is.Not.Null, "The reward card needs authored item slots.");
            var catalog = CommerceCatalog.Load();
            foreach (var kind in new[] { "Coins", "Vital Draught", "Greater Vital Draught" })
            {
                var slot = slots.Find(kind);
                Assert.That(slot, Is.Not.Null, kind);
                Assert.That(slot.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null, kind);
                Assert.That(slot.Find("Amount").GetComponent<Text>(), Is.Not.Null, kind);
            }
            var inventoryIcon = catalog.FindItem(ItemIds.VitalDraught).Icon;
            var coin = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Items/item_currency.png");
            Assert.That(slots.Find("Coins/Icon").GetComponent<Image>().sprite, Is.SameAs(coin));
            Assert.That(slots.Find("Vital Draught/Icon").GetComponent<Image>().sprite, Is.SameAs(inventoryIcon));
            Assert.That(slots.Find("Greater Vital Draught/Icon").GetComponent<Image>().sprite,
                Is.SameAs(catalog.FindItem(ItemIds.GreaterVitalDraught).Icon));
        }

        [Test]
        public void CourseAuthorsAnAnimatedChestAndRewardPanelForTheExistingTreasure()
        {
            var course = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var chest = course.transform.Find("Foxfire Chest");
            Assert.That(chest, Is.Not.Null);
            Assert.That(chest.GetComponent<BoxCollider2D>().isTrigger, Is.True);
            var point = chest.GetComponent<PlatformerStoryPoint>();
            Assert.That(point.Matches("verdant-reach", "treasure-hollow"), Is.True);
            var fields = new SerializedObject(point);
            Assert.That(fields.FindProperty("_chest").objectReferenceValue, Is.EqualTo(chest.GetComponent<PlatformerTreasureChest>()));
            Assert.That(fields.FindProperty("_checkpoint").objectReferenceValue, Is.Not.Null);
            var animator = chest.GetComponentInChildren<Animator>();
            Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
            Assert.That(animator.runtimeAnimatorController.animationClips.Length, Is.EqualTo(3));
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var panel = (PlatformerRewardPanel)view.FindProperty("_rewardPanel").objectReferenceValue;
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.gameObject.activeSelf, Is.False);
            Assert.That(panel.transform.IsChildOf(course.transform.Find("Platformer HUD/Safe Controls")), Is.False,
                "The movement controls hide themselves while the reward is open.");
            Assert.That(panel.GetComponent<AevarethSafeArea>(), Is.Not.Null);
            var panelFields = new SerializedObject(panel);
            foreach (string name in new[] { "_title", "_rewards", "_continue", "_cardAnimator" })
                Assert.That(panelFields.FindProperty(name).objectReferenceValue, Is.Not.Null, name);
            var rewardLabel = (UnityEngine.UI.Text)panelFields.FindProperty("_rewards").objectReferenceValue;
            Assert.That(rewardLabel.color.grayscale, Is.GreaterThan(.8f), "Rewards must be readable on the dark card.");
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
