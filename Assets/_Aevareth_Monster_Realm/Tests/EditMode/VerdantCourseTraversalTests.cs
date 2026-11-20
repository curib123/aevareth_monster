using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantCourseTraversalTests
    {
        private const string CoursePath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        private GameObject _course;

        [SetUp]
        public void SetUp() => _course = PrefabUtility.LoadPrefabContents(CoursePath);

        [TearDown]
        public void TearDown() => PrefabUtility.UnloadPrefabContents(_course);

        [Test]
        public void GroundRunsUnbrokenBetweenTheResizedCourseWalls()
        {
            var first = _course.transform.Find("Platform 1").GetComponent<BoxCollider2D>();
            float surface = Top(first);
            var walls = _course.transform.Find("Course Boundaries");
            float west = Right(walls.Find("West Boundary").GetComponent<BoxCollider2D>());
            float east = Left(walls.Find("East Boundary").GetComponent<BoxCollider2D>());
            var intervals = _course.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(c => c.enabled && !c.isTrigger && Mathf.Abs(Top(c) - surface) < .05f)
                .Select(c => (Min: Left(c), Max: Right(c)))
                .OrderBy(i => i.Min).ToArray();
            float covered = west;
            foreach (var interval in intervals)
            {
                if (interval.Max < covered) continue;
                Assert.That(interval.Min, Is.LessThanOrEqualTo(covered + .05f), "Ground is missing before x=" + interval.Min);
                covered = Mathf.Max(covered, interval.Max);
            }
            Assert.That(covered, Is.GreaterThanOrEqualTo(east), "The course must reach its eastern wall without a jump.");
            var bounds = new SerializedObject(_course.GetComponentInChildren<PlatformerCamera>(true)).FindProperty("_bounds").rectValue;
            Assert.That(bounds.xMin, Is.EqualTo(Aevareth.Editor.ExplorationWorldBounds.West(-2.5f, 0)).Within(.01f));
            Assert.That(bounds.width, Is.EqualTo(Aevareth.Editor.ExplorationWorldBounds.Width(0)).Within(.01f));
            Assert.That(_course.transform.Find("Entry Spawn").position.x, Is.EqualTo(-2.5f).Within(.01f));
            var passage = _course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches("verdant-reach", "world-passage"));
            Assert.That(passage.transform.position.x, Is.InRange(west, east));
        }

        [Test]
        public void ExistingStoryPointsRetainTheirLocationsAndCheckpoints()
        {
            var points = _course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            Assert.That(points.Length, Is.GreaterThanOrEqualTo(62), "The existing main route is retained alongside the regional extension.");
            foreach (var point in points)
            {
                var fields = new SerializedObject(point);
                Assert.That(fields.FindProperty("_worldId").stringValue, Is.EqualTo("verdant-reach"));
                Assert.That(fields.FindProperty("_locationId").stringValue, Is.Not.Empty);
                Assert.That(fields.FindProperty("_checkpoint").objectReferenceValue, Is.Not.Null, point.name);
                Assert.That(fields.FindProperty("_player").objectReferenceValue, Is.Not.Null, point.name);
            }
            AssertPoint(points, "arrival", -2.5f, -2.5f);
            AssertPoint(points, "keeper", 8.1f, 10f);
            AssertPoint(points, "guardian", 282.9f, 281.6f);
            AssertPoint(points, "world-passage", 286.7f, 285.4f);
        }

        [Test]
        public void OptionalPlatformsRiseAndDescendWithoutCoveringStoryPoints()
        {
            var optional = _course.transform.Find("Optional Elevated Walks");
            Assert.That(optional, Is.Not.Null, "The course needs optional raised exploration.");
            var platforms = optional.GetComponentsInChildren<BoxCollider2D>(true)
                .OrderBy(c => c.transform.position.x).ToArray();
            Assert.That(platforms.Length, Is.GreaterThanOrEqualTo(3));
            float ground = Top(_course.transform.Find("Platform 1").GetComponent<BoxCollider2D>());
            var heights = platforms.Select(Top).ToArray();
            Assert.That(heights[1], Is.GreaterThan(heights[0] + .1f));
            Assert.That(heights[2], Is.LessThan(heights[1] - .1f));
            foreach (var platform in platforms)
            {
                Assert.That(platform.usedByEffector, Is.True, "Raised platforms must not block the ground route.");
                Assert.That(platform.GetComponent<PlatformEffector2D>(), Is.Not.Null);
                Assert.That(Top(platform), Is.GreaterThan(ground));
                foreach (var point in _course.GetComponentsInChildren<PlatformerStoryPoint>(true))
                {
                    var trigger = point.GetComponent<BoxCollider2D>();
                    Assert.That(Right(platform) + 2f < Left(trigger) || Left(platform) - 2f > Right(trigger),
                        Is.True, platform.name + " is too close to " + point.name);
                }
            }
        }

        private static void AssertPoint(PlatformerStoryPoint[] points, string id, float x, float checkpointX)
        {
            var point = points.Single(p => new SerializedObject(p).FindProperty("_locationId").stringValue == id);
            var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
            Assert.That(point.transform.position.x, Is.EqualTo(x).Within(.01f), id);
            Assert.That(checkpoint.position.x, Is.EqualTo(checkpointX).Within(.01f), id + " checkpoint");
        }

        private static float Left(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset - Vector2.right * (collider.size.x * .5f)).x;
        private static float Right(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset + Vector2.right * (collider.size.x * .5f)).x;
        private static float Top(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset + Vector2.up * (collider.size.y * .5f)).y;
    }
}
