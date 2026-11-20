#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>The real chibi motor, running and jumping into each wall of each saved course scene, stays inside the course.</summary>
    public sealed class ExplorationWorldBoundsTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static IEnumerable<string> Worlds => RealmAdventureContent.WorldIds;

        [UnityTest, Timeout(120000)]
        public IEnumerator ChibiCannotLeaveTheCourseAndTheCameraStaysInside([ValueSource(nameof(Worlds))] string id)
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Run native course checks with AEVARETH_TEST_SESSION.");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
            string path = Root + "Scenes/Platformer/" + map.DisplayName + ".unity";
            var load = EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            while (!load.isDone) yield return null;
            var scene = SceneManager.GetSceneByPath(path);
            var ownerObject = new GameObject("Course fixture owner");
            ownerObject.SetActive(false);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                view.gameObject.SetActive(false);
                view.GetComponentInChildren<PlatformerTouchControls>(true).enabled = false;
                view.Bind(ownerObject.AddComponent<WorldMapScreen>());
                view.gameObject.SetActive(true);
                var motor = view.GetComponentInChildren<PlatformerMotor>(true);
                var body = motor.GetComponent<Rigidbody2D>();
                var shape = body.GetComponent<Collider2D>();
                var camera = view.CourseCamera;
                var follow = camera.GetComponent<PlatformerCamera>();
                var bounds = (Rect)typeof(PlatformerCamera).GetField("_bounds", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(follow);
                var walls = view.transform.Find("Course Boundaries");
                float westFace = walls.Find("West Boundary").GetComponent<Collider2D>().bounds.max.x;
                float eastFace = walls.Find("East Boundary").GetComponent<Collider2D>().bounds.min.x;
                float ground = view.transform.Find("Entry Spawn").position.y;
                motor.SetInputEnabled(true);

                foreach (int direction in new[] { -1, 1 })
                {
                    float face = direction < 0 ? westFace : eastFace;
                    body.position = new Vector2(face - direction * 6f, ground + .05f);
                    body.linearVelocity = Vector2.zero;
                    for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                    motor.SetMove(direction);
                    motor.SetRunning(true);
                    float lowest = float.PositiveInfinity;
                    for (int tick = 0; tick < 250; tick++)
                    {
                        if (tick % 25 == 0) motor.RequestJump();
                        yield return new WaitForFixedUpdate();
                        lowest = Mathf.Min(lowest, body.position.y);
                        Assert.That(direction < 0 ? shape.bounds.min.x : shape.bounds.max.x,
                            direction < 0 ? Is.GreaterThanOrEqualTo(face - .05f) : Is.LessThanOrEqualTo(face + .05f), id + " escaped at tick " + tick);
                    }
                    motor.SetMove(0);
                    motor.SetRunning(false);
                    Assert.That(Mathf.Abs(body.position.x - face), Is.LessThan(1.5f), id + " never reached the wall");
                    Assert.That(lowest, Is.GreaterThan(ground - .5f), id + " fell instead of standing on the ground");
                    follow.SnapToTarget();
                    float half = camera.orthographicSize * camera.aspect;
                    Assert.That(camera.transform.position.x - half, Is.GreaterThanOrEqualTo(bounds.xMin - .01f), id + " camera");
                    Assert.That(camera.transform.position.x + half, Is.LessThanOrEqualTo(bounds.xMax + .01f), id + " camera");
                }
            }
            finally
            {
                Object.Destroy(ownerObject);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
