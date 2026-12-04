using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator CaptureWayfarerCourseAndPauseAtPortraitSizes()
        {
            yield return OpenMap();
            var course = SceneComponent<PlatformerAdventureView>();
            var camera = course.CourseCamera;
            var canvas = course.GetComponentsInChildren<Canvas>(true).Single(c => c.name == "Platformer HUD");
            var scaler = canvas.GetComponent<CanvasScaler>();
            var pause = CoursePauseButton("Pause Button");
            var backdrop = CoursePauseButton("Backdrop");
            var objective = course.GetComponentInChildren<PlatformerObjectivePanel>(true);
            Assert.That(objective, Is.Not.Null);
            Assert.That(objective.GetComponentsInChildren<Text>(true).Any(t => !string.IsNullOrWhiteSpace(t.text)), Is.True,
                "The captured HUD must be bound to the active world.");
            var screen = CurrentMapScreen();
            yield return WaitFor(() => screen.CanProcessPlatformerStory, "The course should be ready for guidance.");
            Assert.That(screen.TryGetPlatformerGuideLocation(out string world, out string location), Is.True);
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(world, location));
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = CampaignPlayerBody(motor);
            bool wasEnabled = motor.enabled, wasSimulated = body.simulated;

            RenderMode mode = canvas.renderMode;
            Camera worldCamera = canvas.worldCamera;
            float planeDistance = canvas.planeDistance, scale = canvas.scaleFactor, aspect = camera.aspect;
            bool scalerEnabled = scaler.enabled;
            RenderTexture target = camera.targetTexture;
            float timeScale = Time.timeScale;
            try
            {
                string directory = Environment.GetEnvironmentVariable("AEVARETH_WAYFARER_CAPTURE_DIR")
                    ?? Path.Combine(Application.dataPath, "../Logs/WayfarerPreview");
                Directory.CreateDirectory(directory);
                // Stand just left of the objective so the camera frames the quest marker. Actors read the Transform.
                motor.enabled = false;
                body.simulated = false;
                Vector2 stand = point.GuidePosition + Vector2.left * 1.8f;
                body.position = stand;
                body.transform.position = new Vector3(stand.x, stand.y, body.transform.position.z);
                camera.GetComponent<PlatformerCamera>().SnapToTarget();
                yield return WaitFor(() => guide.MarkedLocationId == location && guide.Marker.IsShowing,
                    "The golden quest marker should show above the objective.");
                var distance = guide.GetComponentsInChildren<Text>(true).Single(text => text.name == "Objective Distance");
                yield return WaitFor(() => distance.isActiveAndEnabled && distance.text == "2 m",
                    "The portrait capture should show the objective distance.");
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = .5f;
                foreach (int height in new[] { 960, 1200, 1296 }) // 9:16, 9:20, 9:24
                    RenderWayfarerPreview(course, canvas, camera, height, Path.Combine(directory, "course-540x" + height + ".png"));

                pause.onClick.Invoke();
                Assert.That(course.IsPauseOpen, Is.True);
                yield return null;
                Assert.That(distance.enabled, Is.False, "Pause should hide the distance readout.");
                foreach (int height in new[] { 960, 1200, 1296 })
                    RenderWayfarerPreview(course, canvas, camera, height, Path.Combine(directory, "pause-540x" + height + ".png"));
            }
            finally
            {
                if (course != null && course.IsPauseOpen) backdrop.onClick.Invoke();
                motor.enabled = wasEnabled;
                body.simulated = wasSimulated;
                Time.timeScale = timeScale;
                camera.targetTexture = target;
                camera.aspect = aspect;
                canvas.renderMode = mode;
                canvas.worldCamera = worldCamera;
                canvas.planeDistance = planeDistance;
                canvas.scaleFactor = scale;
                scaler.enabled = scalerEnabled;
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void RenderWayfarerPreview(PlatformerAdventureView course, Canvas canvas, Camera camera, int height, string path)
        {
            var target = new RenderTexture(540, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                Assert.That(target.Create(), Is.True, "The portrait preview requires a graphics device.");
                camera.targetTexture = target;
                camera.aspect = 540f / height;
                Canvas.ForceUpdateCanvases();
                foreach (var safe in canvas.GetComponentsInChildren<AevarethSafeArea>(true))
                    safe.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                foreach (var text in canvas.GetComponentsInChildren<Text>(true))
                {
                    text.cachedTextGenerator.Invalidate();
                    text.SetAllDirty();
                }
                Canvas.ForceUpdateCanvases();
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else
                {
                    var type = Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline+SingleCameraRequest, Unity.RenderPipelines.Universal.Runtime", true);
                    var request = Activator.CreateInstance(type);
                    type.GetField("destination").SetValue(request, target);
                    var submit = typeof(RenderPipeline).GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .Single(m => m.Name == "SubmitRenderRequest" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
                    submit.MakeGenericMethod(type).Invoke(null, new[] { (object)camera, request });
                }
                RenderTexture.active = target;
                image = new Texture2D(540, height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, 540, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                TestContext.WriteLine("WAYFARER_CAMERA_PREVIEW " + path + " pause=" + course.IsPauseOpen);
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
}
