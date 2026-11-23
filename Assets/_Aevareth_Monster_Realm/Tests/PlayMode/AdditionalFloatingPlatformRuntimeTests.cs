using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class AdditionalFloatingPlatformRuntimeTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryNewTrailCanBeJumpedBothWaysAndWalkedUnderWithTheSavedMotor()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a closed batch Editor with scoped test storage.");
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(map => !RealmAdventureContent.WorldIds.Contains(map.Id)).ToArray();
            Assert.That(maps.Length, Is.EqualTo(12));
            foreach (var map in maps)
            {
                string path = Root + "Scenes/Platformer/" + map.DisplayName + ".unity";
                yield return SceneManager.LoadSceneAsync(path, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
                var scene = SceneManager.GetSceneByPath(path);
                AsyncOperation unload;
                try
                {
                    var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    course.enabled = false;
                    course.GetComponentInChildren<PlatformerTouchControls>(true).enabled = false;
                    course.GetComponent<PlatformerRespawn>().enabled = false;
                    foreach (var listener in course.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    var motor = course.GetComponentInChildren<PlatformerMotor>(true);
                    motor.enabled = false;
                    var body = motor.GetComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.None;
                    var shape = body.GetComponent<Collider2D>();
                    course.gameObject.SetActive(true);
                    motor.SetInputEnabled(true);
                    var physics = scene.GetPhysicsScene2D();
                    Assert.That(physics.IsValid(), Is.True);
                    Physics2D.SyncTransforms();
                    float footOffset = shape.bounds.min.y - body.position.y;
                    var trails = course.transform.Find("Floating Platform Trails");
                    Assert.That(trails, Is.Not.Null);
                    int jumped = 0;
                    for (int cluster = 0; cluster < trails.childCount; cluster++)
                    {
                        var steps = trails.GetChild(cluster).GetComponentsInChildren<BoxCollider2D>(true)
                            .OrderBy(step => step.transform.position.x).ToArray();
                        string context = map.Id + "/" + trails.GetChild(cluster).name;
                        Place(steps[0].bounds.min.x - .8f, .03f);
                        for (int tick = 0; tick < 25; tick++) Simulate();
                        Assert.That(motor.Grounded, Is.True, context + " has a grounded approach.");
                        motor.SetMove(1f);
                        float exit = steps.Last().bounds.max.x + .8f;
                        for (int tick = 0; tick < 350 && body.position.x < exit; tick++)
                        {
                            Simulate();
                            Assert.That(shape.bounds.min.y, Is.EqualTo(0f).Within(.07f), context + " leaves the ground route open beneath its one-way platforms.");
                        }
                        Assert.That(body.position.x, Is.GreaterThanOrEqualTo(exit), context + " never blocks walking.");
                        foreach (bool reverse in new[] { false, true })
                        {
                            var route = reverse ? steps.Reverse().ToArray() : steps;
                            Place(route[0].bounds.center.x + (reverse ? .9f : -.9f), .03f);
                            for (int tick = 0; tick < 25; tick++) Simulate();
                            foreach (var target in route)
                            {
                                Assert.That(motor.Grounded, Is.True, context + "/" + target.name + "; reverse=" + reverse + "; body=" + body.position + "; velocity=" + body.linearVelocity + "; jumps start on real support.");
                                motor.RequestJump();
                                bool airborne = false, landed = false;
                                for (int tick = 0; tick < 150; tick++)
                                {
                                    float distance = target.bounds.center.x - body.position.x;
                                    motor.SetMove(Mathf.Abs(distance) < .05f ? 0f : Mathf.Sign(distance));
                                    Simulate();
                                    airborne |= !motor.Grounded;
                                    landed = airborne && motor.Grounded && Mathf.Abs(shape.bounds.min.y - target.bounds.max.y) < .08f &&
                                        body.position.x > target.bounds.min.x && body.position.x < target.bounds.max.x;
                                    if (landed) break;
                                }
                                Assert.That(landed, Is.True, context + "/" + target.name + "; reverse=" + reverse + "; body=" + body.position + "; feet=" + shape.bounds.min.y + "; target=" + target.bounds);
                                for (int tick = 0; tick < 60 && Mathf.Abs(target.bounds.center.x - body.position.x) > .05f; tick++)
                                {
                                    motor.SetMove(Mathf.Sign(target.bounds.center.x - body.position.x)); Simulate();
                                }
                                motor.ClearInput();
                                // Let the saved motor finish any automatic step hop before the next deliberate jump.
                                for (int tick = 0; tick < 60; tick++) Simulate();
                                Assert.That(motor.Grounded, Is.True, context + "/" + target.name + " settles on its landing.");
                                Assert.That(shape.bounds.min.y, Is.EqualTo(target.bounds.max.y).Within(.08f), context + "/" + target.name);
                                jumped++;
                                if (!reverse && target == steps.OrderByDescending(step => step.bounds.max.y).First() && cluster % 3 == 0)
                                    Capture(course, map.Id + "-trail-" + (cluster + 1));
                            }
                            motor.SetMove(reverse ? -1f : 1f);
                            for (int tick = 0; tick < 75; tick++) Simulate();
                            motor.ClearInput();
                            Assert.That(motor.Grounded, Is.True, context + " returns to the ground safely.");
                            Assert.That(shape.bounds.min.y, Is.EqualTo(0f).Within(.07f));
                        }
                        yield return null;
                    }
                    Assert.That(jumped, Is.EqualTo(92), map.Id + " traverses all 46 new platforms in both directions.");

                    void Place(float x, float y)
                    {
                        motor.ClearInput(); body.linearVelocity = Vector2.zero;
                        body.position = new Vector2(x, y - footOffset); body.transform.position = body.position;
                        Physics2D.SyncTransforms();
                    }

                    void Simulate()
                    {
                        motor.SendMessage("FixedUpdate");
                        Assert.That(physics.Simulate(Time.fixedDeltaTime), Is.True);
                    }
                }
                finally { unload = SceneManager.UnloadSceneAsync(scene); }
                yield return unload;
            }
        }

        private static void Capture(PlatformerAdventureView course, string name)
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PLATFORM_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(output)) return;
            Directory.CreateDirectory(output);
            var camera = course.CourseCamera;
            var originalTarget = camera.targetTexture;
            float originalAspect = camera.aspect;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(540, 960, 24);
            var image = new Texture2D(540, 960, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.aspect = 9f / 16f;
                camera.GetComponent<PlatformerCamera>().SnapToTarget();
                course.GetComponent<PlatformerParallax>().SendMessage("LateUpdate");
                var canvas = course.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 540, 960), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(output, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = originalTarget; camera.aspect = originalAspect;
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.Destroy(image);
            }
        }
    }
}
