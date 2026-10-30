#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class VerdantAmbientRuntimeTests
    {
        [UnityTest]
        public IEnumerator AuthoredAtmosphereStartsAndRespectsItsParticleBudgets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantAtmosphere.prefab");
            Assert.That(prefab, Is.Not.Null);
            var instance = Object.Instantiate(prefab);
            try
            {
                var systems = instance.GetComponentsInChildren<ParticleSystem>();
                Assert.That(systems.Length, Is.EqualTo(2));
                yield return null;
                foreach (var system in systems)
                {
                    Assert.That(system.isPlaying, Is.True, system.name);
                    system.Simulate(9f, true, true);
                    Assert.That(system.particleCount, Is.GreaterThan(0), system.name);
                    Assert.That(system.particleCount, Is.LessThanOrEqualTo(system.main.maxParticles), system.name);
                }
                Assert.That(systems.Sum(s => s.main.maxParticles), Is.LessThanOrEqualTo(32));
            }
            finally { Object.Destroy(instance); }
        }

        [UnityTest]
        public IEnumerator CapturePortraitAtmosphereAtTheStartMiddleAndEnd()
        {
            var coursePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var atmospherePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantAtmosphere.prefab");
            Assert.That(coursePrefab, Is.Not.Null);
            Assert.That(atmospherePrefab, Is.Not.Null);
            var course = Object.Instantiate(coursePrefab);
            var previous = RenderTexture.active;
            var target = new RenderTexture(540, 960, 24);
            try
            {
                var camera = course.GetComponentInChildren<PlatformerCamera>().GetComponent<Camera>();
                var atmosphere = Object.Instantiate(atmospherePrefab, camera.transform);
                atmosphere.transform.localPosition = new Vector3(0f, 0f, 10f);
                var canvas = course.GetComponentsInChildren<Canvas>().Single(c => c.name == "Platformer HUD");
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                canvas.GetComponent<CanvasScaler>().enabled = false;
                canvas.scaleFactor = .5f;
                Assert.That(target.Create(), Is.True);
                camera.targetTexture = target;
                camera.aspect = 540f / 960f;
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                var output = Path.Combine(Application.dataPath, "../docs/gpt-plans/current-world-verification");
                Directory.CreateDirectory(output);
                foreach (var shot in new[] { (X: -2.5f, Name: "start"), (X: 150f, Name: "middle"), (X: 282f, Name: "end") })
                {
                    var position = new Vector2(shot.X, body.position.y);
                    body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
                    body.position = position;
                    body.linearVelocity = Vector2.zero;
                    Physics2D.SyncTransforms();
                    camera.GetComponent<PlatformerCamera>().SnapToTarget();
                    yield return null;
                    foreach (var system in atmosphere.GetComponentsInChildren<ParticleSystem>()) system.Simulate(9f, true, true);
                    Canvas.ForceUpdateCanvases();
                    if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                    else
                    {
                        var type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline+SingleCameraRequest, Unity.RenderPipelines.Universal.Runtime", true);
                        var request = System.Activator.CreateInstance(type);
                        type.GetField("destination").SetValue(request, target);
                        var submit = typeof(RenderPipeline).GetMethods(BindingFlags.Public | BindingFlags.Static)
                            .Single(m => m.Name == "SubmitRenderRequest" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
                        submit.MakeGenericMethod(type).Invoke(null, new[] { (object)camera, request });
                    }
                    RenderTexture.active = target;
                    var image = new Texture2D(540, 960, TextureFormat.RGBA32, false);
                    image.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(output, "atmosphere-" + shot.Name + ".png"), image.EncodeToPNG());
                    Object.Destroy(image);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(course);
            }
        }
    }
}
#endif
