using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Wild monsters, trainers, guardians and canon NPCs trigger on contact; only chests, passages and non-canon NPCs are tapped.</summary>
    public sealed class AutomaticEncounterTriggerTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase(NodeTrigger.Wild, false, false)]
        [TestCase(NodeTrigger.Trainer, false, false)]
        [TestCase(NodeTrigger.Boss, false, false)]
        [TestCase(NodeTrigger.Boss, true, false)]
        [TestCase(NodeTrigger.Npc, true, false)]
        [TestCase(NodeTrigger.Npc, false, true)]
        [TestCase(NodeTrigger.Treasure, false, true)]
        [TestCase(NodeTrigger.Portal, false, false)]
        public void OnlyChestsAndNonCanonNpcsWaitForATap(NodeTrigger trigger, bool story, bool expected) =>
            Assert.That(new MapNodeDefinition { Trigger = trigger, IsStory = story }.RequiresTap, Is.EqualTo(expected));

        private static IEnumerable<string> Courses() =>
            AssetDatabase.FindAssets("t:Scene", new[] { Root + "Scenes/Platformer" })
                .Concat(AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" }))
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith(".unity") || path.EndsWith("Course.prefab"))
                .OrderBy(path => path);

        [TestCaseSource(nameof(Courses))]
        public void SavedStoryPointsTriggerOnContactUnlessTheirNodeNeedsATap(string path)
        {
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToDictionary(map => map.Id);
            var wrong = new List<string>();
            int checkedPoints = 0;

            void Check(IEnumerable<PlatformerStoryPoint> points)
            {
                foreach (var point in points)
                {
                    var fields = new SerializedObject(point);
                    // Passages, chests and Legendary reveals keep their own deliberate-tap rules.
                    if (fields.FindProperty("_passage").boolValue || fields.FindProperty("_chest").objectReferenceValue != null ||
                        fields.FindProperty("_legendaryReveal").objectReferenceValue != null) continue;
                    if (!maps.TryGetValue(fields.FindProperty("_worldId").stringValue, out var map)) continue;
                    var node = map.Nodes.FirstOrDefault(item => item.Id == fields.FindProperty("_locationId").stringValue);
                    if (node == null) continue;
                    checkedPoints++;
                    if (point.RequiresTap != node.RequiresTap) wrong.Add(map.Id + "/" + node.Id + " (" + node.Trigger + ")");
                }
            }

            if (path.EndsWith(".unity"))
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try { Check(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerStoryPoint>(true))); }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            else Check(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<PlatformerStoryPoint>(true));

            Assert.That(wrong, Is.Empty, path + " has story points whose tap requirement disagrees with their node.");
            Assert.That(checkedPoints, Is.GreaterThan(0), path + " must contain story points bound to map nodes.");
        }
    }
}
