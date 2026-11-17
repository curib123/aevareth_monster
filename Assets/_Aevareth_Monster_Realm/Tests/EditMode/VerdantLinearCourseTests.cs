using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantLinearCourseTests
    {
        [Test]
        public void ConnectedTerracesSupportEveryRetainedCheckpointAndStoryLocation()
        {
            using (var opened = ExplorationWorldAudit.OpenCourse.Open("verdant-reach")) Check(opened.Root, "verdant-reach");
        }

        public static void Check(GameObject course, string world)
        {
            var route = course.transform.Find(PlatformerWorldSceneAuthoring.ElevationRouteName);
            Assert.That(route, Is.Not.Null, world);
            var tiles = route.GetComponentsInChildren<BoxCollider2D>(true).Where(b => !b.isTrigger && b.enabled).OrderBy(b => b.transform.position.x).ToArray();
            float Top(BoxCollider2D b) => b.transform.position.y + b.size.y * .5f;
            Assert.That(tiles.Select(Top).Distinct().Count(), Is.GreaterThan(3), world);
            for (int i = 1; i < tiles.Length; i++)
            {
                Assert.That(tiles[i].transform.position.x - tiles[i].size.x * .5f,
                    Is.LessThanOrEqualTo(tiles[i - 1].transform.position.x + tiles[i - 1].size.x * .5f + .01f), "No terrain gaps.");
                Assert.That(Mathf.Abs(Top(tiles[i]) - Top(tiles[i - 1])), Is.LessThanOrEqualTo(.501f), "Safe bidirectional steps.");
            }
            foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>(true))
            {
                var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                Assert.That(checkpoint, Is.Not.Null, point.name);
                Assert.That(tiles.Any(b => Mathf.Abs(b.transform.position.x - checkpoint.position.x) < b.size.x * .5f &&
                    Mathf.Abs(Top(b) + .03f - checkpoint.position.y) < .02f), Is.True, point.name + " checkpoint must rest on its terrace.");
            }
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + world + ".asset");
            foreach (var node in map.Nodes)
                Assert.That(course.GetComponentsInChildren<PlatformerStoryPoint>(true).Any(p => p.Matches(world, node.Id)), Is.True, node.Id);
        }
    }
}
