using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The beginner story and its rewards stay on the road. Four optional wildlife overlooks have walkable approaches.</summary>
    public sealed class VerdantLinearCourseTests
    {
        private const string World = "verdant-reach";

        [Test]
        public void OpeningHuntNeedsAtMostSixSecondsOfWalkingAndKeepsActorsAndCheckpointsAligned()
        {
            var scene = EditorSceneManager.OpenPreviewScene(VerdantLinearCourseAuthoring.ScenePath);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var arrival = points.Single(point => point.Matches(World, "arrival"));
                Assert.That(new SerializedObject(course).FindProperty("_arrivalAtCheckpoint").boolValue, Is.True);
                var spawn = new SerializedObject(arrival).FindProperty("_checkpoint").objectReferenceValue as Transform;
                Assert.That(spawn, Is.Not.Null);
                var first = points.Single(point => point.Matches(World, "gameplay-wild-001"));
                var second = points.Single(point => point.Matches(World, "gameplay-wild-002"));
                var firstCheckpoint = new SerializedObject(first).FindProperty("_checkpoint").objectReferenceValue as Transform;
                float distance = first.transform.position.x - spawn.position.x + second.transform.position.x - firstCheckpoint.position.x;
                float speed = course.GetComponentInChildren<PlatformerMotor>(true).MoveSpeed;
                Assert.That(first.transform.position.x - spawn.position.x, Is.GreaterThanOrEqualTo(6f), "Leave room to learn the movement controls before a battle.");
                Assert.That(second.transform.position.x - first.transform.position.x, Is.GreaterThanOrEqualTo(4f), "The two automatic encounter triggers need separate approaches.");
                Assert.That(distance / speed, Is.LessThanOrEqualTo(6f), "The opening hunt should not start with a long empty walk.");
                foreach (var point in new[] { first, second })
                {
                    var checkpoint = new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue as Transform;
                    var visual = course.GetComponentsInChildren<Transform>(true).Single(value => value.name == "Course Visual - " + (point == first ? "gameplay-wild-001" : "gameplay-wild-002"));
                    Assert.That(checkpoint.position.x, Is.EqualTo(point.transform.position.x - 1.4f).Within(.01f));
                    Assert.That(visual.position.x, Is.EqualTo(point.transform.position.x + .5f).Within(.01f));
                    Assert.That(checkpoint.position.y, Is.EqualTo(VerdantLinearCourseAuthoring.GroundCheckpointY).Within(.01f));
                    var box = point.GetComponent<BoxCollider2D>();
                    foreach (var other in points.Where(value => value != point))
                    {
                        var otherBox = other.GetComponent<BoxCollider2D>();
                        float gap = Mathf.Abs(other.transform.position.x - point.transform.position.x) - (box.size.x + otherBox.size.x) * .5f;
                        Assert.That(gap, Is.GreaterThanOrEqualTo(-.001f), point.name + " overlaps " + other.name);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void RaisedPlatformsVinesAndWalksAreSceneryOnly()
        {
            var course = PrefabUtility.LoadPrefabContents(VerdantLinearCourseAuthoring.CoursePath);
            try
            {
                foreach (string name in VerdantLinearCourseAuthoring.PrefabScenery)
                {
                    var group = course.transform.Find(name);
                    Assert.That(group, Is.Not.Null, name + " stays in the course as design.");
                    Assert.That(group.GetComponentsInChildren<SpriteRenderer>(true).Length, Is.GreaterThan(0), name + " keeps its artwork.");
                    AssertInert(group);
                }
                Assert.That(course.transform.Find("Ground Bridges"), Is.Not.Null);
                Assert.That(course.transform.Find("Entry Spawn").position.x, Is.EqualTo(-2.5f).Within(.01f));
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [Test]
        public void EveryStoryCheckpointAndRewardIsOnTheRoadAndFourOptionalHabitatShelvesAreReachable()
        {
            var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                string[] habitats = { "roaming-wild-5", "roaming-wild-6", "roaming-wild-7", "roaming-wild-8" };
                foreach (string name in VerdantLinearCourseAuthoring.SceneScenery)
                    foreach (Transform branch in view.transform.Find(name))
                        if (!habitats.Any(id => branch.name == "Discovery - " + id)) AssertInert(branch);
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                Assert.That(points.Length, Is.GreaterThanOrEqualTo(62), "Story, capture and guardian bindings are preserved.");
                foreach (var point in points)
                {
                    if (habitats.Any(id => point.Matches(World, id))) continue;
                    Assert.That(point.transform.position.y, Is.LessThanOrEqualTo(VerdantLinearCourseAuthoring.GroundStoryY + .05f), point.name + " must not be raised.");
                    var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                    if (checkpoint != null)
                        Assert.That(checkpoint.position.y, Is.LessThanOrEqualTo(VerdantLinearCourseAuthoring.GroundCheckpointY + .05f), point.name + " checkpoint must be on the road.");
                }
                foreach (string location in new[] { "exploration-cache-3", "exploration-cache-4", "roaming-wild-2", "roaming-wild-3", "roaming-wild-4", "secret-kodorei-canopy" })
                    Assert.That(points.Count(p => p.Matches(World, location)), Is.EqualTo(1), location);
                foreach (string id in habitats)
                {
                    var branch = view.transform.Find("Exploration Adventure/Discovery - " + id);
                    var approaches = branch.GetComponentsInChildren<BoxCollider2D>(true)
                        .Where(c => c.name.StartsWith("Ascent ")).OrderBy(c => c.transform.position.y).ToList();
                    Assert.That(approaches, Is.Not.Empty, id);
                    approaches.Add(branch.Find("Discovery Shelf").GetComponent<BoxCollider2D>());
                    var point = points.Single(p => p.Matches(World, id));
                    var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                    float previousTop = VerdantLinearCourseAuthoring.GroundCheckpointY - .03f;
                    float left = float.NegativeInfinity, right = float.PositiveInfinity;
                    foreach (var box in approaches)
                    {
                        Assert.That(box.enabled && !box.isTrigger && box.usedByEffector, Is.True, id + "/" + box.name);
                        var lower = box.transform.TransformPoint(box.offset - box.size * .5f);
                        var upper = box.transform.TransformPoint(box.offset + box.size * .5f);
                        Assert.That(upper.y - previousTop, Is.InRange(-.01f, .61f), id + " ascent rise");
                        Assert.That(Mathf.Max(lower.x - right, left - upper.x), Is.LessThanOrEqualTo(PlatformerRoutePlanner.Reach.Default.Gap), id + " jump gap");
                        previousTop = upper.y; left = lower.x; right = upper.x;
                    }
                    Assert.That(checkpoint.position.x, Is.InRange(left, right), id);
                    Assert.That(checkpoint.position.y, Is.EqualTo(previousTop + .03f).Within(.02f), id);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void MovedRewardsAndHiddenMonsterDoNotOverlapAnotherStoryTrigger()
        {
            var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var moved = VerdantLinearCourseAuthoring.SceneSlots.Select(s => s.Location).Concat(new[] { "secret-kodorei-canopy" });
                foreach (string location in moved)
                {
                    var point = points.Single(p => p.Matches(World, location));
                    var box = point.GetComponent<BoxCollider2D>();
                    foreach (var other in points.Where(p => p != point))
                    {
                        var otherBox = other.GetComponent<BoxCollider2D>();
                        float gap = Mathf.Abs(other.transform.position.x - point.transform.position.x) - (box.size.x + otherBox.size.x) * .5f;
                        Assert.That(gap, Is.GreaterThanOrEqualTo(-.001f), location + " overlaps " + other.name);
                    }
                }
                var hidden = points.Single(p => p.Matches(World, "secret-kodorei-canopy")).GetComponent<BoxCollider2D>();
                Assert.That(hidden.isTrigger, Is.True);
                float bottom = hidden.transform.position.y + hidden.offset.y - hidden.size.y * .5f;
                Assert.That(bottom, Is.LessThan(VerdantLinearCourseAuthoring.GroundCheckpointY), "Walking the road reaches the hidden monster.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void TheGuidePointsStraightAlongTheRoadWithoutLedgeChains()
        {
            var course = PrefabUtility.LoadPrefabContents(VerdantLinearCourseAuthoring.CoursePath);
            try
            {
                var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
                Assert.That(guide, Is.Not.Null);
                Assert.That(new SerializedObject(guide).FindProperty("_routes").arraySize, Is.Zero);
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void AssertInert(Transform group)
        {
            Assert.That(group, Is.Not.Null);
            foreach (var collider in group.GetComponentsInChildren<Collider2D>(true)) Assert.That(collider.enabled, Is.False, collider.name + " must not be standable.");
            foreach (var effector in group.GetComponentsInChildren<PlatformEffector2D>(true)) Assert.That(effector.enabled, Is.False, effector.name);
            foreach (var ladder in group.GetComponentsInChildren<PlatformerLadder>(true)) Assert.That(ladder.enabled, Is.False, ladder.name + " must not be climbable.");
        }
    }
}
