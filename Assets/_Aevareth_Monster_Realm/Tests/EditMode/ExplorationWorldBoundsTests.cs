using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Each saved course scene is sized to the campaign curve and closed at both edges.</summary>
    public sealed class ExplorationWorldBoundsTests
    {
        private static IEnumerable<string> Worlds => RealmAdventureContent.WorldIds;

        [Test]
        public void WorldsGrowGentlyFromTheSmallestVerdantToABoundedFinale()
        {
            float verdant = ExplorationWorldBounds.Width(0);
            for (int i = 1; i < RealmAdventureContent.WorldIds.Length; i++)
            {
                float previous = ExplorationWorldBounds.Width(i - 1), width = ExplorationWorldBounds.Width(i);
                Assert.That(width, Is.GreaterThan(previous), RealmAdventureContent.WorldIds[i]);
                Assert.That(width / previous, Is.LessThanOrEqualTo(1.16f), RealmAdventureContent.WorldIds[i]);
            }
            Assert.That(ExplorationWorldBounds.Width(RealmAdventureContent.WorldIds.Length - 1), Is.LessThanOrEqualTo(400f).And.LessThan(verdant * 2.5f));
        }

        [TestCaseSource(nameof(Worlds))]
        public void SavedCourseFitsItsSpanAndIsClosedAtBothEdges(string id)
        {
            int world = System.Array.IndexOf(RealmAdventureContent.WorldIds, id);
            var scene = EditorSceneManager.OpenPreviewScene(ExplorationWorldBounds.ScenePath(world));
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var spawn = view.transform.Find("Entry Spawn");
                float width = ExplorationWorldBounds.Width(world), west = ExplorationWorldBounds.West(spawn.position.x, world), east = west + width;
                var bounds = new SerializedObject(view.GetComponentInChildren<PlatformerCamera>(true)).FindProperty("_bounds").rectValue;
                Assert.That(bounds.xMin, Is.EqualTo(west).Within(.01f));
                Assert.That(bounds.width, Is.EqualTo(width).Within(.01f));
                Assert.That(view.CourseWidth, Is.EqualTo(width).Within(.01f));

                // Tall solid walls just inside each edge, each behind a cliff of the world's own art.
                float westFace = west + ExplorationWorldBounds.EdgeInset, eastFace = east - ExplorationWorldBounds.EdgeInset;
                foreach (var (name, face, cliff) in new[] { ("West Boundary", westFace, "West Cliff"), ("East Boundary", eastFace, "East Cliff") })
                {
                    var wall = view.transform.Find("Course Boundaries/" + name).GetComponent<BoxCollider2D>();
                    var b = ExplorationWorldBounds.Extent(wall.transform, wall);
                    Assert.That(wall.enabled && !wall.isTrigger, Is.True, name);
                    Assert.That(name == "West Boundary" ? b.max.x : b.min.x, Is.EqualTo(face).Within(.01f), name);
                    Assert.That(b.min.y, Is.LessThanOrEqualTo(bounds.yMin), name);
                    Assert.That(b.max.y, Is.GreaterThanOrEqualTo(bounds.yMax + 20f), name);
                    Assert.That(view.transform.Find("Course Boundaries/" + cliff).GetComponent<SpriteRenderer>().sprite, Is.Not.Null, cliff);
                }

                // Unbroken ground under the whole walkable span.
                var floor = view.GetComponentsInChildren<Collider2D>(true)
                    .Where(c => c.enabled && !c.isTrigger && c.GetComponentInParent<PlatformerMotor>(true) == null)
                    .Select(c => ExplorationWorldBounds.Extent(c.transform, c))
                    .Where(b => Mathf.Abs(b.max.y - spawn.position.y) < .5f).OrderBy(b => b.min.x).ToArray();
                float covered = westFace;
                foreach (var b in floor)
                    if (b.min.x <= covered + .05f) covered = Mathf.Max(covered, b.max.x);
                Assert.That(covered, Is.GreaterThanOrEqualTo(eastFace), id + " ground breaks at x=" + covered);

                // Every trigger the course still runs on lies between the walls, and nothing lies wholly beyond the span.
                foreach (var point in view.GetComponentsInChildren<PlatformerStoryPoint>(true))
                {
                    var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                    Assert.That(point.transform.position.x, Is.InRange(westFace, eastFace), point.name);
                    Assert.That(checkpoint.position.x, Is.InRange(westFace, eastFace), point.name);
                }
                Assert.That(spawn.position.x, Is.InRange(westFace, eastFace));
                Assert.That(ExplorationWorldBounds.Outside(view, west, east).Select(go => go.name), Is.Empty);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
