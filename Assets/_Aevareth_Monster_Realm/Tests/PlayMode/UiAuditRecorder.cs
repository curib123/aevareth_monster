using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Optional settled native evidence; opt-in realm shapes temporarily compose the same live canvas and restore it.</summary>
    internal static partial class UiAuditRecorder
    {
        private static int _sequence;
        private static readonly string Run = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");

        [Serializable] private sealed class BoundsData
        {
            public float x, y, width, height;
            public BoundsData(Rect rect) { x = rect.x; y = rect.y; width = rect.width; height = rect.height; }
        }

        [Serializable] private sealed class Item
        {
            public string kind, path, canvas, text;
            public BoundsData bounds, visibleBounds;
            public bool interactable, visible, bestFit;
            public float opacity, canvasScale;
            public int fontSize, minFontSize, maxFontSize;
        }

        [Serializable] private sealed class Snapshot
        {
            public string test, checkpoint, scene, selected, utc, captureStatus, imageNote, evidenceKind, restorationStatus;
            public int sourceGameViewWidth, sourceGameViewHeight;
            public bool fullRenderTargetSafeArea;
            public int width, height, frame, imageWidth, imageHeight;
            public BoundsData safeArea;
            public Item[] items;
        }

        public static IEnumerator Capture(string checkpoint)
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_UI_AUDIT_DIR");
            if (string.IsNullOrWhiteSpace(directory)) yield break;
            Snapshot snapshot = null;
            string imagePath = null, jsonPath = null, failure = null;
            try
            {
                directory = Path.GetFullPath(directory);
                string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
                if ((directory + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("UI audit evidence must be outside Assets.");
                Directory.CreateDirectory(directory);
                snapshot = ReadSnapshot(checkpoint);
                string stem = Run + "-" + (++_sequence).ToString("D4") + "-" + FilePart(TestContext.CurrentContext.Test.Name, 60) +
                    "-" + FilePart(checkpoint, 48) + "-" + snapshot.width + "x" + snapshot.height;
                imagePath = Path.Combine(directory, stem + ".png");
                jsonPath = Path.Combine(directory, stem + ".json");
                snapshot.captureStatus = "requested";
                // Geometry is frozen before requesting the next framebuffer capture.
                File.WriteAllText(jsonPath, JsonUtility.ToJson(snapshot, true));
                ScreenCapture.CaptureScreenshot(imagePath);
            }
            catch (Exception exception) { failure = exception.GetType().Name + ": " + exception.Message; }
            if (failure != null)
            {
                TestContext.WriteLine("UI_AUDIT_SKIPPED " + checkpoint + ": " + failure);
                yield break;
            }

            byte[] png = null;
            float deadline = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < deadline)
            {
                try { if (File.Exists(imagePath)) png = File.ReadAllBytes(imagePath); }
                catch (IOException) { png = null; }
                if (CompletePng(png)) break;
                yield return null;
            }
            snapshot.captureStatus = CompletePng(png) ? "saved" : "missing-or-incomplete";
            if (snapshot.captureStatus == "saved") InspectImage(snapshot, png);
            else snapshot.imageNote = "ScreenCapture did not finish within three seconds; geometry was retained.";
            try { File.WriteAllText(jsonPath, JsonUtility.ToJson(snapshot, true)); }
            catch (Exception exception) { TestContext.WriteLine("UI_AUDIT_METADATA_ERROR " + jsonPath + ": " + exception.Message); }
            TestContext.WriteLine("UI_AUDIT " + snapshot.captureStatus + " " + imagePath + " " + snapshot.imageNote);
            if (Environment.GetEnvironmentVariable("AEVARETH_UI_AUDIT_REALM_SHAPES") == "1") CaptureRealmShapes(directory, checkpoint);
        }

        private static Snapshot ReadSnapshot(string checkpoint)
        {
            Scene scene = SceneManager.GetActiveScene();
            var items = new List<Item>();
            foreach (Text text in Resources.FindObjectsOfTypeAll<Text>().Where(item => item.gameObject.scene == scene && item.isActiveAndEnabled))
            {
                Item item = ReadItem(text, "Text");
                item.text = text.text;
                item.fontSize = text.fontSize; item.minFontSize = text.resizeTextMinSize; item.maxFontSize = text.resizeTextMaxSize;
                item.bestFit = text.resizeTextForBestFit; item.opacity *= text.color.a;
                item.visible &= item.opacity > .001f;
                items.Add(item);
            }
            foreach (Selectable selectable in Resources.FindObjectsOfTypeAll<Selectable>().Where(item => item.gameObject.scene == scene && item.isActiveAndEnabled))
            {
                Item item = ReadItem(selectable, selectable.GetType().Name);
                item.interactable = selectable.IsInteractable();
                items.Add(item);
            }
            return new Snapshot
            {
                test = TestContext.CurrentContext.Test.FullName, checkpoint = checkpoint, scene = scene.path,
                selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                    ? ObjectPath(EventSystem.current.currentSelectedGameObject.transform) : string.Empty,
                utc = DateTime.UtcNow.ToString("O"), width = Screen.width, height = Screen.height, frame = Time.frameCount,
                safeArea = new BoundsData(Screen.safeArea), items = items.ToArray()
            };
        }

        private static Item ReadItem(Component component, string kind)
        {
            Canvas canvas = component.GetComponentInParent<Canvas>();
            if (canvas != null) canvas = canvas.rootCanvas;
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Rect bounds = ScreenBounds((RectTransform)component.transform, camera);
            Rect visible = Intersection(bounds, _renderViewport ?? new Rect(0, 0, Screen.width, Screen.height));
            float opacity = 1f;
            for (Transform ancestor = component.transform; ancestor != null; ancestor = ancestor.parent)
            {
                CanvasGroup group = ancestor.GetComponent<CanvasGroup>();
                if (group != null) opacity *= group.alpha;
                RectMask2D rectMask = ancestor.GetComponent<RectMask2D>();
                Mask mask = ancestor.GetComponent<Mask>();
                if ((rectMask != null && rectMask.isActiveAndEnabled) || (mask != null && mask.isActiveAndEnabled))
                    visible = Intersection(visible, ScreenBounds((RectTransform)ancestor, camera));
            }
            return new Item
            {
                kind = kind, path = ObjectPath(component.transform), canvas = canvas != null ? ObjectPath(canvas.transform) : string.Empty,
                bounds = new BoundsData(bounds), visibleBounds = new BoundsData(visible), opacity = opacity,
                visible = visible.width > 0 && visible.height > 0 && opacity > .001f, canvasScale = canvas != null ? canvas.scaleFactor : 1f
            };
        }

        private static Rect ScreenBounds(RectTransform rect, Camera camera)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = -min;
            foreach (Vector3 corner in corners)
            {
                Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect Intersection(Rect a, Rect b)
        {
            float left = Mathf.Max(a.xMin, b.xMin), bottom = Mathf.Max(a.yMin, b.yMin);
            return new Rect(left, bottom, Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - left),
                Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - bottom));
        }

        private static string ObjectPath(Transform transform)
        {
            var names = new Stack<string>();
            for (Transform item = transform; item != null; item = item.parent) names.Push(item.name);
            return string.Join("/", names);
        }

        private static string FilePart(string value, int length)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            string result = new string((value ?? "capture").Select(character => invalid.Contains(character) ? '_' : character).ToArray());
            return result.Length <= length ? result : result.Substring(0, length);
        }

        private static bool CompletePng(byte[] bytes) => bytes != null && bytes.Length > 24 &&
            bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71 &&
            bytes[bytes.Length - 8] == 73 && bytes[bytes.Length - 7] == 69 && bytes[bytes.Length - 6] == 78 && bytes[bytes.Length - 5] == 68;

        private static void InspectImage(Snapshot snapshot, byte[] png)
        {
            Texture2D image = null;
            try
            {
                image = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!ImageConversion.LoadImage(image, png, false)) { snapshot.captureStatus = "invalid-image"; return; }
                snapshot.imageWidth = image.width; snapshot.imageHeight = image.height;
                bool black = true;
                for (int y = 0; y < 16 && black; y++)
                for (int x = 0; x < 16; x++)
                {
                    Color pixel = image.GetPixel((image.width - 1) * x / 15, (image.height - 1) * y / 15);
                    if (Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b)) > 3f / 255f) { black = false; break; }
                }
                snapshot.imageNote = black ? "Black framebuffer at all 256 sampled points; inspect capture support." : "Non-black framebuffer sampled.";
                if (black) snapshot.captureStatus = "black-image";
            }
            catch (Exception exception) { snapshot.imageNote = "Image inspection failed: " + exception.Message; }
            finally { if (image != null) Object.Destroy(image); }
        }
    }
}
