#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class VerdantCourseTests
    {
        [UnityTest]
        public IEnumerator UnauthoredSavedLocationDoesNotMoveThePlayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "verdant-reach";
            map.Nodes = new[] { new MapNodeDefinition { Id = "not-yet-authored" } };
            var session = new WorldSession();
            session.SelectMap(map);
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
            typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, map);
            var course = Object.Instantiate(prefab);
            try
            {
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                var position = body.position;
                var view = course.GetComponent<PlatformerAdventureView>();
                view.Bind(owner);
                Assert.That(view.TryRestoreSavedLocation(), Is.False);
                Assert.That(body.position, Is.EqualTo(position));
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("not-yet-authored"));
                yield return null;
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(map); }
        }

        [UnityTest]
        public IEnumerator CapturePortraitCoursePreview()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            var previous = RenderTexture.active;
            try
            {
                var camera = course.GetComponentInChildren<Camera>();
                var canvas = course.GetComponentsInChildren<Canvas>().Single(c => c.name == "Platformer HUD");
                var scaler = canvas.GetComponent<CanvasScaler>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = .5f;
                var shots = new[] { (Height: 960, X: -22.4f, Name: "western-exploration"),
                    (Height: 960, X: -2.5f, Name: "960"),
                    (Height: 1200, X: -2.5f, Name: "1200"), (Height: 960, X: 7f, Name: "keeper"),
                    (Height: 960, X: 11f, Name: "ranger-evidence"), (Height: 960, X: 36f, Name: "ranger-route"),
                    (Height: 960, X: 79.6f, Name: "first-road-witness"), (Height: 960, X: 102.4f, Name: "willow"),
                    (Height: 960, X: 144.2f, Name: "fernbrook"), (Height: 960, X: 153.7f, Name: "emerald-falls"),
                    (Height: 960, X: 178.4f, Name: "hollow"), (Height: 960, X: 273.4f, Name: "shrine"),
                    (Height: 960, X: 282.9f, Name: "guardian"), (Height: 960, X: 286.7f, Name: "passage") };
                foreach (var shot in shots)
                {
                    int height = shot.Height;
                    var target = new RenderTexture(540, height, 24);
                    Texture2D image = null;
                    try
                    {
                        Assert.That(target.Create(), Is.True);
                        camera.targetTexture = target;
                        camera.aspect = 540f / height;
                        var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                        var position = new Vector2(shot.X, body.position.y);
                        body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
                        body.position = position;
                        body.linearVelocity = Vector2.zero;
                        Physics2D.SyncTransforms();
                        yield return null;
                        course.GetComponentInChildren<PlatformerCamera>().SnapToTarget();
                        yield return null;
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
                        image = new Texture2D(540, height, TextureFormat.RGBA32, false);
                        image.ReadPixels(new Rect(0, 0, 540, height), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Path.Combine(Application.dataPath, "../Logs/VerdantCoursePreview-" + shot.Name + ".png"), image.EncodeToPNG());
                    }
                    finally
                    {
                        camera.targetTexture = null;
                        RenderTexture.active = previous;
                        if (image != null) Object.Destroy(image);
                        target.Release();
                        Object.Destroy(target);
                    }
                }
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(course);
            }
        }

        [UnityTest]
        public IEnumerator FallingBelowTheCourseReturnsThePlayerToTheEntry()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                Vector2 entry = body.position;
                body.position = new Vector2(12f, -20f);
                body.linearVelocity = Vector2.down * 8f;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.EqualTo(entry.x).Within(.1f));
                Assert.That(body.position.y, Is.GreaterThan(-1f));
                Assert.That(body.linearVelocity.y, Is.GreaterThan(-2f));
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator PlayerWalksAcrossEveryFormerGapWithoutJumpingOrFalling()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                var platforms = Enumerable.Range(1, 31)
                    .Select(i => course.transform.Find("Platform " + i).GetComponent<BoxCollider2D>()).ToArray();
                Physics2D.SyncTransforms();
                for (int gap = 0; gap < platforms.Length - 1; gap++)
                {
                    float midpoint = (platforms[gap].bounds.max.x + platforms[gap + 1].bounds.min.x) * .5f;
                    float ground = platforms[gap].bounds.max.y;
                    motor.SetMove(0f);
                    body.position = new Vector2(midpoint - 1.5f, ground + .02f);
                    body.linearVelocity = Vector2.zero;
                    Physics2D.SyncTransforms();
                    for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                    motor.SetMove(1f);
                    float goal = midpoint + 1f;
                    int steps = Mathf.CeilToInt(2f / Time.fixedDeltaTime);
                    for (int i = 0; i < steps && body.position.x <= goal; i++)
                    {
                        yield return new WaitForFixedUpdate();
                        Assert.That(body.position.y, Is.EqualTo(ground).Within(.1f), "Gap " + gap);
                    }
                    Assert.That(body.position.x, Is.GreaterThan(goal), "Gap " + gap);
                }
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator PlayerWalksUnderWesternPlatformsWithoutJumpingOrFalling()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                Physics2D.SyncTransforms();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                body.position = new Vector2(-25f, ground + .02f);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                motor.SetMove(1f);
                int steps = Mathf.CeilToInt(2.25f / Time.fixedDeltaTime);
                for (int i = 0; i < steps && body.position.x <= -20f; i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(ground).Within(.1f), "The western path must stay level.");
                }
                Assert.That(body.position.x, Is.GreaterThan(-20f), "The raised platforms must not block ground-level walking.");
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator PlayerWalksWestUnderWesternPlatformsWithoutJumpingOrFalling()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                Physics2D.SyncTransforms();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                body.position = new Vector2(-20f, ground + .02f);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                motor.SetMove(-1f);
                int steps = Mathf.CeilToInt(2.25f / Time.fixedDeltaTime);
                for (int i = 0; i < steps && body.position.x >= -25f; i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(ground).Within(.1f), "The western path must stay level.");
                }
                Assert.That(body.position.x, Is.LessThan(-25f), "The raised platforms must not block walking west.");
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator WesternPlatformDoesNotAllowAnExtraJumpFromUnderneath()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                Physics2D.SyncTransforms();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                body.position = new Vector2(-22.4f, ground + .25f);
                body.linearVelocity = Vector2.down;
                Physics2D.SyncTransforms();
                motor.RequestJump();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.y, Is.LessThanOrEqualTo(.05f), "An overlapping ledge must not grant an airborne jump.");
            }
            finally { Object.Destroy(course); }
        }
    }
}
#endif
