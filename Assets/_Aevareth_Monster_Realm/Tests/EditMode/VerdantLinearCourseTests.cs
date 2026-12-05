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
    /// <summary>The current beginner route and its interactions use grounded checkpoints on the saved course.</summary>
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
                string opening = GameBalance.Current.OpeningEnemyNodeId;
                const string NextWild = "gameplay-wild-002";
                var first = points.Single(point => point.Matches(World, opening));
                var second = points.Single(point => point.Matches(World, NextWild));
                var firstCheckpoint = new SerializedObject(first).FindProperty("_checkpoint").objectReferenceValue as Transform;
                float distance = first.transform.position.x - spawn.position.x + second.transform.position.x - firstCheckpoint.position.x;
                float speed = course.GetComponentInChildren<PlatformerMotor>(true).MoveSpeed;
                Assert.That(first.transform.position.x - spawn.position.x, Is.GreaterThanOrEqualTo(6f), "Leave room to learn the movement controls before a battle.");
                Assert.That(second.transform.position.x - first.transform.position.x, Is.GreaterThanOrEqualTo(4f), "The two automatic encounter triggers need separate approaches.");
                Assert.That(distance / speed, Is.LessThanOrEqualTo(6f), "The opening hunt should not start with a long empty walk.");
                foreach (var point in new[] { first, second })
                {
                    var checkpoint = new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue as Transform;
                    var visual = course.GetComponentsInChildren<Transform>(true).Single(value => value.name == "Course Visual - " + (point == first ? opening : NextWild));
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
        public void EveryPublishedVerdantEncounterAndRewardHasAGroundedCheckpoint()
        {
            var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var map = RealmAdventureCatalog.Load().Worlds.Single(item => item.Id == World);
                var locations = map.Nodes.Where(node => !node.IsRetired && (node.StandaloneGameplay || node.StandaloneWildEncounter ||
                    node.PostgameGameplay || node.Id == map.GuardianChallengeNodeId)).ToArray();
                Assert.That(locations.Count(node => node.Trigger == NodeTrigger.Treasure), Is.GreaterThanOrEqualTo(2));
                foreach (var node in locations)
                {
                    var point = points.Single(item => item.Matches(World, node.Id));
                    Assert.That(point.transform.position.y, Is.LessThanOrEqualTo(VerdantLinearCourseAuthoring.GroundStoryY + .05f), point.name + " must not be raised.");
                    var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                    Assert.That(checkpoint, Is.Not.Null, node.Id);
                    Assert.That(checkpoint.position.y, Is.EqualTo(VerdantLinearCourseAuthoring.GroundCheckpointY).Within(.05f), node.Id);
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
                var map = RealmAdventureCatalog.Load().Worlds.Single(item => item.Id == World);
                var moved = map.Nodes.Where(node => !node.IsRetired && (node.StandaloneGameplay || node.PostgameGameplay) &&
                    (node.Trigger == NodeTrigger.Treasure || node.RequiresCapture)).Select(node => node.Id).ToArray();
                Assert.That(moved, Does.Contain("postgame-divine-001"));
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
                var hidden = points.Single(p => p.Matches(World, "postgame-divine-001")).GetComponent<BoxCollider2D>();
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
