using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
    public sealed class ParallaxBottomRuntimeTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static T Read<T>(object target, string field) => (T)target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        [UnityTest, Timeout(300000)]
        public IEnumerator AdditionalWorldBasesReachEveryPortraitBottomDuringTravelAndCameraHeightChanges()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a closed, scoped batch Editor.");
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
                    foreach (var motor in course.GetComponentsInChildren<PlatformerMotor>(true)) motor.enabled = false;
                    foreach (var body in course.GetComponentsInChildren<Rigidbody2D>(true)) body.simulated = false;
                    foreach (var respawn in course.GetComponentsInChildren<PlatformerRespawn>(true)) respawn.enabled = false;
                    foreach (var listener in course.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    course.gameObject.SetActive(true);
                    var camera = course.CourseCamera;
                    var follow = camera.GetComponent<PlatformerCamera>();
                    var parallax = course.GetComponent<PlatformerParallax>();
                    var layers = Read<PlatformerParallax.Layer[]>(parallax, "_layers");
                    var bounds = Read<Rect>(follow, "_bounds");
                    yield return null;
                    foreach (int height in new[] { 960, 1170, 1260, 1350, 1440 })
                    {
                        camera.aspect = 540f / height;
                        follow.SnapToTarget(); follow.enabled = false;
                        float halfY = camera.orthographicSize, halfX = halfY * camera.aspect;
                        var xs = new[] { bounds.center.x, bounds.xMax - halfX, bounds.xMin + halfX, bounds.center.x };
                        var ys = new[] { camera.transform.position.y, Mathf.Min(bounds.yMin + halfY, bounds.center.y),
                            Mathf.Max(bounds.yMax - halfY, bounds.center.y) };
                        for (int x = 0; x < xs.Length; x++)
                        for (int y = 0; y < ys.Length; y++)
                        {
                            camera.transform.position = new Vector3(xs[x], ys[y], camera.transform.position.z);
                            parallax.SendMessage("LateUpdate");
                            foreach (string name in new[] { "Middle", "Foreground" })
                            {
                                var tiles = layers.Select(layer => layer.Transform.GetComponent<SpriteRenderer>())
                                    .Where(tile => tile.sprite.name == name).OrderBy(tile => tile.bounds.min.x).ToArray();
                                Assert.That(tiles.Length, Is.EqualTo(3), map.Id);
                                Assert.That(tiles[0].bounds.min.x, Is.LessThanOrEqualTo(xs[x] - halfX), map.Id + " left edge");
                                Assert.That(tiles[2].bounds.max.x, Is.GreaterThanOrEqualTo(xs[x] + halfX), map.Id + " right edge");
                                foreach (var tile in tiles)
                                {
                                    var blend = tile.transform.Find(PlatformerParallax.BottomBlendName)?.GetComponent<SpriteRenderer>();
                                    Assert.That(blend, Is.Not.Null, map.Id + " " + name + " must finish its cut edge.");
                                    Assert.That(blend.bounds.min.y, Is.LessThanOrEqualTo(ys[y] - halfY), map.Id + " " + name + " reaches the screen bottom at 540x" + height);
                                    Assert.That(blend.flipX, Is.EqualTo(tile.flipX), map.Id + " keeps mirrored seams after wrapping.");
                                }
                            }
                            if (x == 0 && y == 1 && (height == 960 || height == 1440))
                                CaptureAndCheckBottom(course, height, map.Id);
                        }
                    }
                }
                finally { unload = SceneManager.UnloadSceneAsync(scene); }
                yield return unload;
            }
        }

        private static void CaptureAndCheckBottom(PlatformerAdventureView course, int height, string worldId)
        {
            var camera = course.CourseCamera;
            var canvas = course.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            var target = RenderTexture.GetTemporary(540, height, 24);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            var previousClear = camera.clearFlags;
            var previousColor = camera.backgroundColor;
            var renderers = course.GetComponentsInChildren<Renderer>(true);
            var enabled = renderers.Select(renderer => renderer.enabled).ToArray();
            bool canvasEnabled = canvas.enabled;
            var image = new Texture2D(540, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                Render();
                string output = Environment.GetEnvironmentVariable("AEVARETH_BOTTOM_CAPTURE_DIR");
                if (!string.IsNullOrWhiteSpace(output))
                {
                    Directory.CreateDirectory(output);
                    File.WriteAllBytes(Path.Combine(output, worldId + "-540x" + height + ".png"), image.EncodeToPNG());
                }
                // Isolate the foreground base so the far painting cannot conceal a floating cut edge.
                canvas.enabled = false;
                foreach (var renderer in renderers)
                {
                    var parent = renderer.transform.parent;
                    renderer.enabled = renderer is SpriteRenderer sprite && (sprite.sprite?.name == "Foreground" ||
                        renderer.name == PlatformerParallax.BottomBlendName && parent.GetComponent<SpriteRenderer>()?.sprite?.name == "Foreground");
                }
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.magenta; Render(); var first = image.GetPixels32();
                camera.backgroundColor = Color.green; Render(); var second = image.GetPixels32();
                int exposed = 0;
                for (int i = 0; i < 540 * height / 8; i++)
                    if (Mathf.Abs(first[i].r - second[i].r) > 8 || Mathf.Abs(first[i].g - second[i].g) > 8) exposed++;
                Assert.That(exposed, Is.Zero, worldId + " foreground must fill the bottom edge without sky showing through.");
            }
            finally
            {
                for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = enabled[i];
                canvas.enabled = canvasEnabled;
                camera.targetTexture = previousTarget; camera.clearFlags = previousClear; camera.backgroundColor = previousColor;
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.Destroy(image);
            }

            void Render()
            {
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 540, height), 0, 0); image.Apply();
            }
        }
    }
}
