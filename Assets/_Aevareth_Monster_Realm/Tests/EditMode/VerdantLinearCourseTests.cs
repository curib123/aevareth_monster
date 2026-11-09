using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Verdant Reach is one linear horizontal road; raised platforms are scenery and nothing is placed on them.</summary>
    public sealed class VerdantLinearCourseTests
    {
        private const string World = "verdant-reach";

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
        public void EveryStoryTriggerCheckpointAndRewardSitsOnTheGroundRoad()
        {
            var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                foreach (string name in VerdantLinearCourseAuthoring.SceneScenery)
                    AssertInert(view.transform.Find(name));
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                Assert.That(points.Length, Is.GreaterThanOrEqualTo(62), "Story, capture and guardian bindings are preserved.");
                foreach (var point in points)
                {
                    Assert.That(point.transform.position.y, Is.LessThanOrEqualTo(VerdantLinearCourseAuthoring.GroundStoryY + .05f), point.name + " must not be raised.");
                    var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                    if (checkpoint != null)
                        Assert.That(checkpoint.position.y, Is.LessThanOrEqualTo(VerdantLinearCourseAuthoring.GroundCheckpointY + .05f), point.name + " checkpoint must be on the road.");
                }
                foreach (string location in new[] { "exploration-cache-3", "exploration-cache-4", "roaming-wild-2", "roaming-wild-3", "roaming-wild-4", "secret-kodorei-canopy" })
                    Assert.That(points.Count(p => p.Matches(World, location)), Is.EqualTo(1), location);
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
