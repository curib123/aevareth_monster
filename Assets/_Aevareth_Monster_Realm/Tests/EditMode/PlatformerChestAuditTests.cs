using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Saved chest props are single, bound to one treasure location and have their opening animation.</summary>
    public sealed class PlatformerChestAuditTests
    {
        private static readonly string[] Courses =
        {
            "VerdantCourse", "TideglassPlaceholder", "EmberfallPeaksCourse", "ZephyrHeightsCourse", "StormforgeReachCourse",
            "FrostveilExpanseCourse", "DawnspireSanctuaryCourse", "UmbralHollowCourse", "VenomfenMarshCourse", "AstralReverieCourse"
        };

        [TestCaseSource(nameof(Courses))]
        public void EveryChestIsOnePropWithOneTreasurePointAndItsAnimation(string name)
        {
            var course = PrefabUtility.LoadPrefabContents("Assets/_Aevareth_Monster_Realm/Prefabs/" + name + ".prefab");
            try
            {
                var chests = course.GetComponentsInChildren<PlatformerTreasureChest>(true);
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var owners = new Dictionary<PlatformerTreasureChest, List<string>>();
                foreach (var point in points)
                {
                    var chest = new SerializedObject(point).FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                    if (chest == null) continue;
                    if (!owners.TryGetValue(chest, out var list)) owners[chest] = list = new List<string>();
                    list.Add(point.name);
                }
                Assert.That(chests.Length, Is.GreaterThan(0), name);
                foreach (var chest in chests)
                {
                    Assert.That(owners.ContainsKey(chest), Is.True, name + ": chest '" + chest.name + "' has no story point, so it can never open.");
                    Assert.That(owners[chest].Count, Is.EqualTo(1), name + ": chest '" + chest.name + "' is shared by " + string.Join(", ", owners[chest]));
                    var animator = new SerializedObject(chest).FindProperty("_animator").objectReferenceValue as Animator;
                    Assert.That(animator, Is.Not.Null, name + ": " + chest.name + " needs its Animator.");
                    Assert.That(animator.runtimeAnimatorController, Is.Not.Null, name + ": " + chest.name + " needs its controller.");
                }
                // A duplicate prop would sit almost on top of another chest.
                for (int i = 0; i < chests.Length; i++)
                    for (int j = i + 1; j < chests.Length; j++)
                        Assert.That(Vector2.Distance(chests[i].transform.position, chests[j].transform.position), Is.GreaterThan(2f),
                            name + ": " + chests[i].name + " and " + chests[j].name + " look duplicated.");
                var renderers = course.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.sprite != null && r.sprite.name == "ChestClosed").ToArray();
                Assert.That(renderers.Length, Is.EqualTo(chests.Length), name + " has a stray chest sprite.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [TestCaseSource(nameof(Courses))]
        public void ChestStoryPointsAreTreasureLocationsOfTheirWorld(string name)
        {
            var course = PrefabUtility.LoadPrefabContents("Assets/_Aevareth_Monster_Realm/Prefabs/" + name + ".prefab");
            try
            {
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>(true))
                {
                    var fields = new SerializedObject(point);
                    if (fields.FindProperty("_chest").objectReferenceValue == null) continue;
                    string world = fields.FindProperty("_worldId").stringValue, location = fields.FindProperty("_locationId").stringValue;
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + world + ".asset");
                    var node = map.Nodes.SingleOrDefault(n => n != null && n.Id == location);
                    Assert.That(node, Is.Not.Null, name + "/" + location);
                    Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Treasure), name + "/" + location + " is not a treasure location.");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }
    }
}
