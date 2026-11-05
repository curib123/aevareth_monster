using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class RandomTreasureRewardTests
    {
        private readonly List<Object> _objects = new List<Object>();
        private string _folder, _path;

        [SetUp] public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethRandomTreasure", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder); _path = Path.Combine(_folder, "world.json");
            File.WriteAllText(_path, "{\"version\":12,\"coins\":0,\"skillSeed\":41}");
        }

        [TearDown] public void TearDown()
        {
            foreach (var item in _objects) if (item != null) Object.DestroyImmediate(item);
            _objects.Clear();
            string allowed = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "AevarethRandomTreasure")) + Path.DirectorySeparatorChar;
            Assert.That(Path.GetFullPath(_folder).StartsWith(allowed, StringComparison.OrdinalIgnoreCase), Is.True);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test] public void ConfiguredNativePrismAndCoinsCommitOnceAcrossReloadAndWorlds()
        {
            var table = Table(37, 37, 1, Entry(null, true, 1, 2, 2));
            var fire = Map("fire-cache", MapElement.Fire, table);
            var water = Map("water-cache", MapElement.Water, table);
            var session = new WorldSession(_path);
            Assert.That(session.CompleteNode(fire, fire.Nodes[0]), Is.True, session.LastError);
            Assert.That(session.Progress.Coins, Is.EqualTo(37));
            Assert.That(session.Progress.GetItemCount("prism-fire"), Is.EqualTo(2));
            session = new WorldSession(_path);
            Assert.That(session.CompleteNode(fire, fire.Nodes[0]), Is.True, session.LastError);
            Assert.That(session.CompleteNode(water, water.Nodes[0]), Is.True, session.LastError);
            Assert.That(session.Progress.Coins, Is.EqualTo(74));
            Assert.That(session.Progress.GetItemCount("prism-fire"), Is.EqualTo(2));
            Assert.That(session.Progress.GetItemCount("prism-water"), Is.EqualTo(2));
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.Zero);
        }

        [Test] public void RewardRollIsStableForSavedIdentityAndVariesBetweenSaveSeeds()
        {
            var table = Table(20, 70, 1, Entry(ItemIds.VitalDraught, false, 2, 1, 2), Entry(null, true, 1, 1, 1));
            var map = Map("stable-cache", MapElement.Grass, table);
            var outcomes = new HashSet<string>();
            for (int seed = 1; seed <= 24; seed++)
            {
                string original = "{\"version\":12,\"coins\":0,\"skillSeed\":" + seed + "}";
                File.WriteAllText(_path, original);
                var first = new WorldSession(_path);
                Assert.That(first.CompleteNode(map, map.Nodes[0]), Is.True, first.LastError);
                string result = Outcome(first); outcomes.Add(result);
                Assert.That(first.Progress.Coins, Is.InRange(20, 70));
                Assert.That(first.Progress.GetItemCount(ItemIds.VitalDraught) + first.Progress.GetItemCount("prism-land"), Is.InRange(1, 2));
                File.WriteAllText(_path, original);
                var retry = new WorldSession(_path);
                Assert.That(retry.CompleteNode(map, map.Nodes[0]), Is.True, retry.LastError);
                Assert.That(Outcome(retry), Is.EqualTo(result), "Reloading the unclaimed save must not reroll a chest.");
            }
            Assert.That(outcomes.Count, Is.GreaterThan(5));
        }

        [Test] public void InvalidRandomRewardDoesNotCommitAnyPartOfTheClaim()
        {
            var map = Map("invalid-cache", MapElement.Fire, Table(37, 37, 1, Entry("missing-item", false, 1, 1, 1)));
            var session = new WorldSession(_path);
            Assert.That(session.CompleteNode(map, map.Nodes[0]), Is.False);
            Assert.That(session.Progress.HasCompleted(map.Id, "cache"), Is.False);
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(new WorldSession(_path).Progress.HasCompleted(map.Id, "cache"), Is.False);
        }

        [Test, Platform("Win")] public void FailedReplacementKeepsTheClaimUnpublishedAndRetryUsesTheSameRoll()
        {
            var map = Map("retry-cache", MapElement.Grass, Table(20, 70, 1, Entry(ItemIds.VitalDraught, false, 1, 1, 2)));
            var session = new WorldSession(_path); var original = session.Progress; byte[] saved = File.ReadAllBytes(_path);
            string comparisonPath = Path.Combine(_folder, "comparison.json"); File.WriteAllBytes(comparisonPath, saved);
            var comparison = new WorldSession(comparisonPath);
            Assert.That(comparison.CompleteNode(map, map.Nodes[0]), Is.True, comparison.LastError);
            using (var locked = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Assert.That(session.CompleteNode(map, map.Nodes[0]), Is.False);
                Assert.That(session.Progress, Is.SameAs(original));
                Assert.That(session.Progress.HasCompleted(map.Id, "cache"), Is.False);
                Assert.That(session.Progress.Coins, Is.Zero);
                Assert.That(File.ReadAllBytes(_path), Is.EqualTo(saved));
            }
            Assert.That(session.CompleteNode(map, map.Nodes[0]), Is.True, session.LastError);
            Assert.That(Outcome(session), Is.EqualTo(Outcome(comparison)));
        }

        [Test] public void InvalidWeightsRangesAndDuplicateEntriesAreRejected()
        {
            var map = Map("invalid-table", MapElement.Grass, null);
            foreach (var table in new[] {
                Table(80, 20, 1, Entry(ItemIds.VitalDraught, false, 1, 1, 1)),
                Table(20, 80, 1, Entry(ItemIds.VitalDraught, false, 0, 1, 1)),
                Table(20, 80, 1, Entry(ItemIds.VitalDraught, false, 1, 3, 1)),
                Table(20, 80, 1, Entry(ItemIds.VitalDraught, false, 1, 1, 1), Entry(ItemIds.VitalDraught, false, 2, 1, 1)) })
            {
                typeof(MapNodeDefinition).GetField("RandomTreasureRewards").SetValue(map.Nodes[0], table);
                Assert.That(new WorldSession().CompleteNode(map, map.Nodes[0]), Is.False);
            }
        }

        [Test] public void FullPrismStackKeepsExistingOverflowCoinPolicy()
        {
            File.WriteAllText(_path, "{\"version\":12,\"coins\":0,\"skillSeed\":41,\"inventory\":[{\"itemId\":\"prism-fire\",\"count\":2147483647}]}");
            var map = Map("overflow-cache", MapElement.Fire, Table(37, 37, 1, Entry(null, true, 1, 2, 2)));
            var session = new WorldSession(_path);
            Assert.That(session.CompleteNode(map, map.Nodes[0]), Is.True, session.LastError);
            Assert.That(session.Progress.Coins, Is.EqualTo(97));
            Assert.That(session.Progress.GetItemCount("prism-fire"), Is.EqualTo(int.MaxValue));
        }

        [Test] public void CompletedChestRemainsVisibleWithItsTriggerDisabled()
        {
            var map = Map("visible-cache", MapElement.Grass, null);
            var session = new WorldSession(); session.SelectMap(map);
            Assert.That(session.CompleteNode(map, map.Nodes[0]), Is.True);
            var go = Keep(new GameObject("Chest owner")); go.SetActive(false);
            var owner = go.AddComponent<WorldMapScreen>();
            SetPrivate(owner, "_session", session); SetPrivate(owner, "_currentMap", map);
            Assert.That(owner.TryGetPlatformerActorState(map.Id, "cache", out bool visible, out bool triggerNeeded), Is.True);
            Assert.That(visible, Is.True, "Collected chest artwork must retain the authored opened pose.");
            Assert.That(triggerNeeded, Is.False);
        }

        [Test] public void AuthoredRewardIconsResetWhenOrdinaryDialogueReopens()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/StoryDialogue.prefab");
            Assert.That(prefab, Is.Not.Null);
            var go = Keep(Object.Instantiate(prefab)); var view = go.GetComponent<StoryDialogueView>();
            var open = typeof(StoryDialogueView).GetMethod("OpenRewards");
            Assert.That(open, Is.Not.Null, "The shared dialogue owner needs an authored icon reward mode.");
            var icon = CommerceCatalog.Load().FindItem(ItemIds.VitalDraught).Icon;
            open.Invoke(view, new object[] { "Cache", "+37 coins\nVital Draught ×1", new[] { icon }, new[] { "×1" } });
            Assert.That(view.IsOpen, Is.True);
            var fields = new SerializedObject(view);
            var root = fields.FindProperty("_rewardRoot").objectReferenceValue as GameObject;
            Assert.That(root, Is.Not.Null); Assert.That(root.activeSelf, Is.True);
            Assert.That(root.GetComponentsInChildren<Image>().Length, Is.GreaterThanOrEqualTo(1));
            view.Close(); view.Open(new[] { new DialogueLine { Speaker = "Lira", Text = "Welcome." } }, null);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(view.CurrentText, Is.EqualTo("Welcome."));
        }

        [Test] public void ChestStoryBonusKeepsCompleteReceiptWhenItExceedsAuthoredIconSlots()
        {
            var map = Map("story-bonus-cache", MapElement.Fire, Table(37, 37, 1, Entry(null, true, 1, 2, 2)));
            map.Nodes[0].GrantedStoryFlag = "lanterns-beacon-restored";
            var session = new WorldSession(_path); session.SelectMap(map);
            var ownerObject = Keep(new GameObject("Chest owner")); ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            SetPrivate(owner, "_session", session); SetPrivate(owner, "_currentMap", map);
            var collect = typeof(WorldMapScreen).GetMethod("TryCollectPlatformerTreasureIcons", BindingFlags.Instance | BindingFlags.NonPublic);
            var args = new object[] { "cache", false, null, null, null, null };
            Assert.That(collect.Invoke(owner, args), Is.True);
            Assert.That(args[1], Is.True);
            var icons = (Sprite[])args[4]; var labels = (string[])args[5];
            Assert.That(icons.Length, Is.EqualTo(4), "The existing story reward contributes two additional inventory items.");
            var view = Keep(Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue"))).GetComponent<StoryDialogueView>();
            Assert.DoesNotThrow(() => view.OpenRewards((string)args[2], (string)args[3], icons, labels));
            Assert.That(view.IsOpen, Is.True);
            Assert.That(view.CurrentText, Does.Contain("37 coins").And.Contain("Fire Prism").And.Contain("Empower Tonic").And.Contain("Weakening Vial"));
            var root = typeof(StoryDialogueView).GetField("_rewardRoot", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view) as GameObject;
            Assert.That(root.activeSelf, Is.False);
            Assert.That(new WorldSession(_path).Progress.GetItemCount("prism-fire"), Is.EqualTo(2));
        }

        [TestCase("payload")]
        [TestCase("length")]
        [TestCase("icon-array")]
        [TestCase("label-array")]
        [TestCase("icon-socket")]
        [TestCase("label-socket")]
        public void MalformedRewardSocketsOrPayloadKeepTheTextReceiptAvailable(string malformed)
        {
            var view = Keep(Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue"))).GetComponent<StoryDialogueView>();
            Sprite[] icons = { CommerceCatalog.Load().FindItem(ItemIds.VitalDraught).Icon }; string[] labels = { "One draught" };
            if (malformed == "payload") icons = null;
            if (malformed == "length") labels = Array.Empty<string>();
            if (malformed == "icon-array") SetPrivate(view, "_rewardIcons", null);
            if (malformed == "label-array") SetPrivate(view, "_rewardLabels", null);
            if (malformed == "icon-socket") SetPrivate(view, "_rewardIcons", new Image[3]);
            if (malformed == "label-socket") SetPrivate(view, "_rewardLabels", new Text[3]);
            Assert.DoesNotThrow(() => view.OpenRewards("Cache", "Vital Draught ×1", icons, labels));
            Assert.That(view.IsOpen, Is.True); Assert.That(view.CurrentText, Is.EqualTo("Vital Draught ×1"));
            var root = typeof(StoryDialogueView).GetField("_rewardRoot", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view) as GameObject;
            Assert.That(root.activeSelf, Is.False);
        }

        private object Entry(string item, bool native, int weight, int min, int max)
        {
            var type = typeof(MapNodeDefinition).Assembly.GetType("Aevareth.Adventure.TreasureRewardEntry");
            Assert.That(type, Is.Not.Null, "Weighted chest entries are not implemented yet.");
            var entry = Activator.CreateInstance(type);
            Set(entry, "ItemId", item); Set(entry, "UseWorldPrism", native); Set(entry, "Weight", weight);
            Set(entry, "MinimumCount", min); Set(entry, "MaximumCount", max); return entry;
        }
        private ScriptableObject Table(int min, int max, int rolls, params object[] entries)
        {
            var type = typeof(MapNodeDefinition).Assembly.GetType("Aevareth.Adventure.TreasureRewardTable");
            Assert.That(type, Is.Not.Null, "Configurable random treasure rewards are not implemented yet.");
            var table = Keep(ScriptableObject.CreateInstance(type));
            Set(table, "MinimumCoins", min); Set(table, "MaximumCoins", max); Set(table, "ItemRolls", rolls);
            var array = Array.CreateInstance(type.GetField("Entries").FieldType.GetElementType(), entries.Length);
            for (int i = 0; i < entries.Length; i++) array.SetValue(entries[i], i);
            Set(table, "Entries", array); return table;
        }
        private MapDefinition Map(string id, MapElement element, ScriptableObject table)
        {
            var map = Keep(ScriptableObject.CreateInstance<MapDefinition>()); map.Id = id; map.Element = element;
            map.Nodes = new[] { new MapNodeDefinition { Id = "cache", Title = "Cache", Trigger = NodeTrigger.Treasure, AllowReplay = false } };
            if (table != null)
            {
                var field = typeof(MapNodeDefinition).GetField("RandomTreasureRewards");
                Assert.That(field, Is.Not.Null); field.SetValue(map.Nodes[0], table);
            }
            return map;
        }
        private T Keep<T>(T value) where T : Object { _objects.Add(value); return value; }
        private static string Outcome(WorldSession session) => session.Progress.Coins + ":" + session.Progress.GetItemCount(ItemIds.VitalDraught) + ":" + session.Progress.GetItemCount("prism-land");
        private static void Set(object value, string name, object field) => value.GetType().GetField(name).SetValue(value, field);
        private static void SetPrivate(object value, string name, object field) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(value, field);
    }
}
