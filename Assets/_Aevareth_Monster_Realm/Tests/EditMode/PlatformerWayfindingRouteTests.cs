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
        public void VerdantIsOneLinearRoadSoTheGuidePointsStraightAtEachLocation()
        {
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
                Assert.That(guide, Is.Not.Null);
                var routes = (IEnumerable)Field(guide, "_routes");
                Assert.That(routes.Cast<object>().Count(), Is.Zero,
                    "Verdant has no ledge chains: the medallion points directly at the next location on the road.");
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
        public void SavedSceneGuidesEveryHiddenAndRewardLocationAlongTheGroundRoad()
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
                foreach (string location in new[] { "gameplay-wild-006", "gameplay-guide-001", "gameplay-trainer-001",
                    "postgame-divine-001", "gameplay-chest-001", "gameplay-chest-002" })
                {
                    var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                        .Single(p => p.Matches("verdant-reach", location));
                    Assert.That(point.GuidePosition.y, Is.InRange(0f, 2.6f), location + " must be on the horizontal road.");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static object Field(object instance, string name,
            BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance) =>
            instance.GetType().GetField(name, flags).GetValue(instance);
    }
}
