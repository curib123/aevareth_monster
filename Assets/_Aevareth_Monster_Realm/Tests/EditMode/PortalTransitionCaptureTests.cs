using System;
using System.IO;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Opt-in camera previews of the passage transition (set AEVARETH_PORTAL_CAPTURE_DIR and run with graphics).</summary>
    public sealed class PortalTransitionCaptureTests
    {
        private const int Width = 360, Height = 640;

        [TestCase(MapElement.Water)] [TestCase(MapElement.Fire)] [TestCase(MapElement.Grass)]
        public void RecordTheVortexFrames(MapElement element)
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_PORTAL_CAPTURE_DIR");
            if (string.IsNullOrEmpty(directory) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Set AEVARETH_PORTAL_CAPTURE_DIR and run with graphics to record the transition.");
            directory = Path.Combine(Path.GetFullPath(directory), element.ToString());
            Directory.CreateDirectory(directory);
            var created = new System.Collections.Generic.List<UnityEngine.Object>();
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            try
            {
                var cameraObject = new GameObject("Portal capture camera", typeof(Camera));
                created.Add(cameraObject);
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true; camera.orthographicSize = 5f; camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.1f, .12f, .16f); camera.targetTexture = target;
                camera.transform.position = new Vector3(0f, 0f, -10f);

                // A colourful stand-in for the course, so the overlay is judged against real art.
                var backdropObject = new GameObject("Portal capture backdrop", typeof(Canvas), typeof(CanvasScaler), typeof(RawImage));
                created.Add(backdropObject);
                var backdropCanvas = backdropObject.GetComponent<Canvas>();
                backdropCanvas.renderMode = RenderMode.ScreenSpaceCamera; backdropCanvas.worldCamera = camera; backdropCanvas.planeDistance = 5f;
                var raw = backdropObject.GetComponent<RawImage>();
                var art = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Aevareth_Monster_Realm/Art/AppIcon/app-icon-source.png");
                raw.texture = art; raw.uvRect = new Rect(.2f, 0f, .5625f, 1f);
                if (art == null) raw.color = new Color(.35f, .55f, .3f);

                var prefab = Resources.Load<GameObject>("Aevareth/UI/PortalTransition");
                Assert.That(prefab, Is.Not.Null, "Author the overlay first.");
                var overlay = UnityEngine.Object.Instantiate(prefab);
                created.Add(overlay);
                var canvas = overlay.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f; canvas.sortingOrder = 50;
                var presenter = overlay.GetComponent<PortalTransitionPresenter>();
                presenter.SetElement(MapElementGraphic.ElementColor(element));
                Vector2 portal = new Vector2(-150f, -250f), arrival = new Vector2(40f, -120f);
                var steps = new[]
                {
                    ("01-close-12", true, .12f, portal), ("02-close-30", true, .30f, portal), ("03-close-50", true, .50f, portal),
                    ("04-close-70", true, .70f, portal), ("05-close-88", true, .88f, portal), ("06-covered", true, 1f, portal),
                    ("07-open-12", false, .12f, arrival), ("08-open-30", false, .30f, arrival), ("09-open-50", false, .50f, arrival),
                    ("10-open-70", false, .70f, arrival), ("11-open-88", false, .88f, arrival)
                };
                foreach (var (name, closing, progress, center) in steps)
                {
                    presenter.ShowPreview(closing, progress, center);
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    image.Apply();
                    RenderTexture.active = previous;
                    File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
                }
                TestContext.WriteLine("PORTAL_CAPTURE " + directory);
            }
            finally
            {
                camera_cleanup(created);
                UnityEngine.Object.DestroyImmediate(image);
                target.Release(); UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void camera_cleanup(System.Collections.Generic.List<UnityEngine.Object> created)
        {
            foreach (var item in created) if (item != null) UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
