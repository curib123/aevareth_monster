using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerWayfindingRouteTests
    {
        private const string Course = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        private const string SavedScene = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";

        [Test]
        public void VerdantCourseUsesRealPrefabAnchorsForEveryAuthoredQuestRoute()
        {
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
                Assert.That(guide, Is.Not.Null);
                var routes = (IEnumerable)Field(guide, "_routes");
                var observed = new HashSet<string>(StringComparer.Ordinal);
                int count = 0;
                foreach (var route in routes)
                {
                    string location = (string)Field(route, "LocationId", BindingFlags.Public | BindingFlags.Instance);
                    var waypoints = (Transform[])Field(route, "Waypoints", BindingFlags.Public | BindingFlags.Instance);
                    Assert.That(observed.Add(location), Is.True, "Duplicate guide route: " + location);
                    Assert.That(waypoints, Is.Not.Null.And.Not.Empty, location);
                    float previousX = float.NegativeInfinity;
                    foreach (var waypoint in waypoints)
                    {
                        Assert.That(waypoint, Is.Not.Null, location);
                        Assert.That(waypoint.IsChildOf(course.transform), Is.True, location);
                        Assert.That(waypoint.GetComponent<BoxCollider2D>(), Is.Not.Null, location);
                        Assert.That(waypoint.position.x, Is.GreaterThan(previousX), "Route must be ordered eastward: " + location);
                        previousX = waypoint.position.x;
                    }
                    count++;
                }
                Assert.That(count, Is.EqualTo(12));
                Assert.That(observed, Does.Contain("wild-canopy"));
                Assert.That(observed, Does.Contain("lorekeeper"));
                Assert.That(observed, Does.Contain("wild-ruins"));
                Assert.That(observed, Does.Contain("secret-kodorei-canopy"));
                Assert.That(observed, Does.Contain("roaming-wild-2"));
                Assert.That(observed, Does.Contain("exploration-cache-4"));
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [Test]
        public void WaypointSelectionRecoversFromFallAndSavedUpperCheckpoint()
        {
            var anchors = new[]
            {
                new GameObject("Entrance").transform,
                new GameObject("Middle").transform,
                new GameObject("Summit").transform
            };
            try
            {
                anchors[0].position = new Vector2(10f, 1f);
                anchors[1].position = new Vector2(13f, 1.8f);
                anchors[2].position = new Vector2(16f, 2.6f);

                Assert.That(PlatformerQuestGuide.SuggestNextWaypoint(
                    new Vector2(0f, .35f), anchors, -1, 1.15f, .75f), Is.EqualTo(0),
                    "Start at the safe route entrance.");
                Assert.That(PlatformerQuestGuide.SuggestNextWaypoint(
                    new Vector2(10f, 1.15f), anchors, -1, 1.15f, .75f), Is.EqualTo(1),
                    "Reaching the first ledge shows the next jump.");
                Assert.That(PlatformerQuestGuide.SuggestNextWaypoint(
                    new Vector2(16f, 2.75f), anchors, -1, 1.15f, .75f), Is.EqualTo(3),
                    "Restore a saved checkpoint without retracing old jumps.");
                Assert.That(PlatformerQuestGuide.SuggestNextWaypoint(
                    new Vector2(16f, .35f), anchors, 2, 1.15f, .75f), Is.EqualTo(0),
                    "A fall must point to the climb entrance, never a stranded high ledge.");
            }
            finally
            {
                foreach (var anchor in anchors)
                    UnityEngine.Object.DestroyImmediate(anchor.gameObject);
            }
        }

        [Test]
        public void SavedSceneCanResolveItsRealVerticalGuideAndStoryCheckpoints()
        {
            Scene scene = EditorSceneManager.OpenScene(SavedScene, OpenSceneMode.Additive);
            try
            {
                var course = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true))
                    .Single();
                var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
                Assert.That(guide, Is.Not.Null);
                Assert.That(Field(course, "_questGuide"), Is.SameAs(guide));
                foreach (string location in new[] { "wild-canopy", "lorekeeper", "wild-ruins",
                    "secret-kodorei-canopy", "roaming-wild-2", "exploration-cache-4" })
                {
                    var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                        .Single(p => p.Matches("verdant-reach", location));
                    Assert.That(point.GuidePosition.y, Is.GreaterThan(1f), location);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static object Field(object instance, string name,
            BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance) =>
            instance.GetType().GetField(name, flags).GetValue(instance);
    }
}
