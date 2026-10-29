#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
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
                foreach (int height in new[] { 960, 1200 })
                {
                    var target = new RenderTexture(540, height, 24);
                    Texture2D image = null;
                    try
                    {
                        Assert.That(target.Create(), Is.True);
                        camera.targetTexture = target;
                        camera.aspect = 540f / height;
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
                        File.WriteAllBytes(Path.Combine(Application.dataPath, "../Logs/VerdantCoursePreview-" + height + ".png"), image.EncodeToPNG());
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
        public IEnumerator TouchControlsMoveThePlayerAcrossTheFirstGap()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            var events = new GameObject("Test EventSystem").AddComponent<EventSystem>();
            try
            {
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                var platforms = course.GetComponentsInChildren<BoxCollider2D>().OrderBy(c => c.bounds.center.x).ToArray();
                var buttons = course.GetComponentsInChildren<PlatformerTouchButton>();
                var right = buttons.Single(b => b.name == "Right");
                var jump = buttons.Single(b => b.name == "Jump");
                var pointer = new PointerEventData(events) { pointerId = 1 };
                var jumpPointer = new PointerEventData(events) { pointerId = 2 };
                Physics2D.SyncTransforms();
                body.position = new Vector2(platforms[0].bounds.max.x - 1.1f, platforms[0].bounds.max.y + .02f);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                right.OnPointerDown(pointer);
                jump.OnPointerDown(jumpPointer);
                yield return null;
                for (int i = 0; i < 30; i++) yield return new WaitForFixedUpdate();
                right.OnPointerUp(pointer);
                jump.OnPointerUp(jumpPointer);
                yield return null;
                for (int i = 0; i < 15; i++) yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.GreaterThan(platforms[1].bounds.min.x));
                Assert.That(body.position.y, Is.EqualTo(platforms[1].bounds.max.y).Within(.1f));
            }
            finally { Object.Destroy(course); Object.Destroy(events.gameObject); }
        }
    }
}
#endif
