using System;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Checks serialized travel, story and collection placement after the Verdant vertical redesign.</summary>
    public sealed class VerdantVerticalStoryIntegrationTests
    {
        private const string CoursePath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";

        [Test]
        public void RequiredCanopyAdventureUsesSixRealElevatedPlatformCheckpoints()
        {
            var course = PrefabUtility.LoadPrefabContents(CoursePath);
            try
            {
                var route = course.transform.Find("Branching Vertical Exploration");
                Assert.That(route, Is.Not.Null);
                var steps = new[]
                {
                    ("trail-path-bridge-wild-canopy-1", "Guardian Canopy Approach 1"),
                    ("wild-canopy", "Guardian Canopy Approach 2"),
                    ("trail-wild-canopy-lorekeeper-1", "Guardian Canopy Approach 3"),
                    ("lorekeeper", "Guardian Canopy Approach 4"),
                    ("trail-wild-ruins-lorekeeper-1", "Guardian Canopy Approach 5"),
                    ("wild-ruins", "Guardian Canopy Approach 6"),
                };
                foreach (var (location, step) in steps)
                {
                    var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                        .Single(p => p.Matches("verdant-reach", location));
                    var checkpoint = (Transform)new SerializedObject(point)
                        .FindProperty("_checkpoint").objectReferenceValue;
                    Assert.That(checkpoint, Is.Not.Null, location);
                    var floor = route.Find(step);
                    Assert.That(floor, Is.Not.Null, step);
                    var collider = floor.GetComponent<BoxCollider2D>();
                    Assert.That(collider, Is.Not.Null, step);
                    float top = collider.transform.TransformPoint(
                        collider.offset + Vector2.up * (collider.size.y * .5f)).y;
                    Assert.That(checkpoint.position.y, Is.EqualTo(top + .03f).Within(.05f), location + " checkpoint feet");
                    Assert.That(point.transform.position.y, Is.EqualTo(top + 2.2f).Within(.05f), location + " story trigger");
                    Assert.That(checkpoint.position.x, Is.InRange(collider.bounds.min.x, collider.bounds.max.x),
                        location + " checkpoint must rest on an authored ledge");
                }
                // Existing onboarding and world-unlock checkpoints must never be replaced by this optional course extension.
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                Assert.That(points.Single(p => p.Matches("verdant-reach", "arrival")).transform.position.x,
                    Is.EqualTo(-2.5f).Within(.01f));
                Assert.That(points.Single(p => p.Matches("verdant-reach", "guardian")).transform.position.x,
                    Is.EqualTo(282.9f).Within(.01f));
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [Test]
        public void TreasureAndWildEncountersOccupyElevatedBranchesInSavedScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var root = scene.GetRootGameObjects()
                    .SelectMany(go => go.GetComponentsInChildren<PlatformerAdventureView>(true))
                    .Single();
                var course = root.transform;
                var branch = course.Find("Branching Vertical Exploration");
                Assert.That(branch, Is.Not.Null, "The saved scene must inherit its authored prefab.");
                var expectations = new[]
                {
                    ("exploration-cache-3", "Mossfall Overlook 2"),
                    ("exploration-cache-4", "High Canopy Crossing 4"),
                    ("roaming-wild-2", "Hidden Fern Galleries 4"),
                    ("roaming-wild-3", "Mossfall Overlook 5"),
                    ("roaming-wild-4", "Rootstep Terraces 4"),
                };
                foreach (var (location, platform) in expectations)
                {
                    var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                        .Single(p => p.Matches("verdant-reach", location));
                    var checkpoint = (Transform)new SerializedObject(point)
                        .FindProperty("_checkpoint").objectReferenceValue;
                    Assert.That(checkpoint, Is.Not.Null, location);
                    var floor = branch.Find(platform).GetComponent<BoxCollider2D>();
                    float top = floor.transform.TransformPoint(
                        floor.offset + Vector2.up * (floor.size.y * .5f)).y;
                    Assert.That(checkpoint.position.y, Is.EqualTo(top + .03f).Within(.05f), location);
                    Assert.That(point.transform.position.y, Is.EqualTo(top + 2.2f).Within(.05f), location);
                    Assert.That(checkpoint.position.x, Is.InRange(floor.bounds.min.x, floor.bounds.max.x), location);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
