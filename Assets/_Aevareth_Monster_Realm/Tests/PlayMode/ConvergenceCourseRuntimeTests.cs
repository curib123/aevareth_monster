#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class ConvergenceCourseRuntimeTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/";

        [UnityTest, Timeout(300000)]
        public IEnumerator SavedCoursesCanBeWalkedBothWaysAndKeepPortraitSceneryCovered()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a closed, scoped batch Editor.");
            var verifiedFeathers = new HashSet<Sprite>();
            foreach (string name in new[] { "Psionic Crystal Nexus", "Eclipse Eternum", "Aevareth Origin Realm" })
            {
                string path = Root + name + ".unity";
                yield return SceneManager.LoadSceneAsync(path, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
                var scene = SceneManager.GetSceneByPath(path);
                AsyncOperation unload;
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    view.enabled = false;
                    view.GetComponentInChildren<PlatformerTouchControls>(true).enabled = false;
                    view.GetComponent<PlatformerRespawn>().enabled = false;
                    foreach (var listener in view.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    var motor = view.GetComponentInChildren<PlatformerMotor>(true);
                    motor.enabled = false;
                    var body = motor.GetComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.None;
                    var shape = body.GetComponent<Collider2D>();
                    view.gameObject.SetActive(true);
                    motor.SetInputEnabled(true);
                    var physics = scene.GetPhysicsScene2D();
                    Assert.That(physics.IsValid(), Is.True);
                    Physics2D.SyncTransforms();
                    var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true).OrderBy(point => point.GuidePosition.x).ToArray();
                    Assert.That(points.Length, Is.GreaterThanOrEqualTo(4));
                    Assert.That(points[0].RestoreCheckpoint(), Is.True);
                    for (int tick = 0; tick < 30; tick++) Simulate();
                    Assert.That(motor.Grounded, Is.True, name + " starts on saved checkpoint support.");
                    foreach (bool reverse in new[] { false, true })
                    {
                        var route = reverse ? points.Reverse().ToArray() : points;
                        foreach (var point in route)
                        {
                            int ticks = 0;
                            while (Mathf.Abs(point.GuidePosition.x - body.position.x) > .12f && ticks++ < 10000)
                            {
                                motor.SetMove(Mathf.Sign(point.GuidePosition.x - body.position.x));
                                Simulate();
                                Assert.That(shape.bounds.min.y, Is.GreaterThan(-.3f), name + " has continuous supporting ground.");
                                if (ticks % 200 == 0) yield return null;
                            }
                            Assert.That(Mathf.Abs(point.GuidePosition.x - body.position.x), Is.LessThanOrEqualTo(.12f),
                                name + "/" + point.name + "; reverse=" + reverse + "; body=" + body.position);
                            motor.ClearInput();
                            for (int tick = 0; tick < 20; tick++) Simulate();
                            Assert.That(motor.Grounded, Is.True, name + "/" + point.name + " settles on real support.");
                        }
                    }
                    motor.RequestJump();
                    Simulate(); Simulate();
                    Assert.That(body.linearVelocity.y, Is.GreaterThan(0f), name + " keeps its native jump.");
                    motor.ClearInput();
                    for (int tick = 0; tick < 100; tick++) Simulate();
                    Assert.That(motor.Grounded, Is.True);

                    var camera = view.CourseCamera;
                    var follow = camera.GetComponent<PlatformerCamera>();
                    var bounds = Read<Rect>(follow, "_bounds");
                    var parallax = view.GetComponent<PlatformerParallax>();
                    var layers = Read<PlatformerParallax.Layer[]>(parallax, "_layers");
                    Assert.That(layers.Length, Is.EqualTo(9), name + " keeps three saved scenery depths.");
                    foreach (float aspect in new[] { 9f / 16f, 9f / 20f, 9f / 24f })
                    {
                        camera.aspect = aspect;
                        follow.SnapToTarget(); follow.enabled = false;
                        float halfY = camera.orthographicSize, halfX = halfY * aspect;
                        foreach (float x in new[] { bounds.xMin + halfX, bounds.xMax - halfX, bounds.center.x })
                        foreach (float y in new[] { Mathf.Min(bounds.yMin + halfY, bounds.center.y), Mathf.Max(bounds.yMax - halfY, bounds.center.y) })
                        {
                            camera.transform.position = new Vector3(x, y, camera.transform.position.z);
                            parallax.SendMessage("LateUpdate");
                            foreach (var depth in layers.GroupBy(layer => layer.Factor.x))
                            {
                                var tiles = depth.Select(layer => layer.Transform.GetComponent<SpriteRenderer>()).OrderBy(tile => tile.bounds.min.x).ToArray();
                                Assert.That(tiles.Length, Is.EqualTo(3));
                                Assert.That(tiles.All(tile => tile.sprite != null), Is.True);
                                Assert.That(tiles[0].bounds.min.x, Is.LessThanOrEqualTo(x - halfX + .02f), name + " west scenery at " + aspect);
                                Assert.That(tiles[2].bounds.max.x, Is.GreaterThanOrEqualTo(x + halfX - .02f), name + " east scenery at " + aspect);
                                for (int i = 1; i < tiles.Length; i++)
                                    Assert.That(tiles[i].bounds.min.x, Is.LessThanOrEqualTo(tiles[i - 1].bounds.max.x + .03f), name + " has no scenery gaps.");
                                if (tiles[0].sprite.name == "Far")
                                {
                                    Assert.That(tiles[0].bounds.min.y, Is.LessThanOrEqualTo(y - halfY + .06f), name + " far scenery reaches below the lens.");
                                    Assert.That(tiles[0].bounds.max.y, Is.GreaterThanOrEqualTo(y + halfY - .06f), name + " far scenery reaches above the lens.");
                                }
                                foreach (var tile in tiles)
                                {
                                    var blend = tile.transform.Find(PlatformerParallax.BottomBlendName)?.GetComponent<SpriteRenderer>();
                                    if (blend == null) continue;
                                    Assert.That(blend.sprite, Is.Not.Null);
                                    Assert.That(blend.flipX, Is.EqualTo(tile.flipX));
                                    Assert.That(blend.bounds.max.y, Is.GreaterThanOrEqualTo(tile.bounds.min.y), name + " joins its scenery strip.");
                                    Assert.That(blend.bounds.min.y, Is.LessThan(tile.bounds.min.y), name + " extends below its scenery strip.");
                                    // Eclipse reuses Umbral's feathered foreground over its full-height far painting.
                                    if (name == "Eclipse Eternum" && tile.sprite.name == "Foreground")
                                    {
                                        if (verifiedFeathers.Add(blend.sprite)) AssertTransparentFeather(blend.sprite);
                                    }
                                    else Assert.That(blend.bounds.min.y, Is.LessThanOrEqualTo(y - halfY + .02f),
                                        name + " finishes the scenery's lower cut edge.");
                                }
                            }
                        }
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

        private static void AssertTransparentFeather(Sprite blend)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(ImageConversion.LoadImage(image, File.ReadAllBytes(AssetDatabase.GetAssetPath(blend))), Is.True);
                var pixels = image.GetPixels32();
                Assert.That(pixels.Take(image.width * 4).All(pixel => pixel.a <= 2), Is.True,
                    "The foreground has a transparent bottom under its last painted rows.");
                Assert.That(pixels.Skip(pixels.Length - image.width).Any(pixel => pixel.a >= 128), Is.True,
                    "The feather starts with painted pixels from the foreground strip.");
            }
            finally { Object.Destroy(image); }
        }

        private static T Read<T>(object target, string field) => (T)target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }
}
#endif
