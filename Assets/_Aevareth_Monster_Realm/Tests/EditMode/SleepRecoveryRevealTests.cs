using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Sprites;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The sleeping silhouette-to-colour reveal: its HP-driven state, its per-vertex mapping and its rendered result.</summary>
    public sealed class SleepRecoveryRevealTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string MaterialPath = Root + "Art/VFX/Sleep/MonsterRecoveryReveal.mat";
        private readonly List<Object> _objects = new List<Object>();

        [TearDown] public void DestroyFixtures()
        {
            foreach (var item in _objects) if (item != null) Object.DestroyImmediate(item);
            _objects.Clear();
        }

        // ---------------------------------------------------------------- state

        [Test] public void RevealSnapsOnFirstSightThenEasesTowardTheRealHpWithoutOvershooting()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", true, 25, 100, 0f, false, true);
            Assert.That(sleep.Reveal, Is.EqualTo(.25f), "A first sight shows the current recovery immediately.");
            sleep.Observe("a", true, 50, 100, .5f, false, true);
            Assert.That(sleep.RevealTarget, Is.EqualTo(.5f));
            Assert.That(sleep.Reveal, Is.EqualTo(.25f), "The drawn reveal eases rather than jumping.");
            sleep.Tick(.1f, false);
            Assert.That(sleep.Reveal, Is.GreaterThan(.25f).And.LessThan(.5f));
            for (int i = 0; i < 60; i++) { sleep.Tick(.05f, false); Assert.That(sleep.Reveal, Is.LessThanOrEqualTo(.5f), "Never claims more HP than real."); }
            Assert.That(sleep.Reveal, Is.EqualTo(.5f).Within(.002f));
            sleep.Observe("a", true, 80, 100, 1f, true, true);
            sleep.Tick(.016f, true);
            Assert.That(sleep.Reveal, Is.EqualTo(.8f), "Reduced Motion shows the new recovery immediately.");
        }

        [TestCase(0, 0f)] [TestCase(25, .25f)] [TestCase(50, .5f)] [TestCase(75, .75f)] [TestCase(100, 1f)]
        public void RevealEqualsCurrentHpOverMaximum(int hp, float expected)
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", true, hp, 100, 0f, false, true);
            Assert.That(sleep.Reveal, Is.EqualTo(expected));
        }

        [Test] public void RecoveryEventsReportTheActualHpGainedOncePerVisibleEvent()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", true, 10, 100, 0f, false, true);
            sleep.Observe("a", true, 15, 100, 1f, false, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out _, out _), Is.False, "Ticks inside the pulse gap are collected, not repeated.");
            sleep.Observe("a", true, 30, 100, SleepPresentation.PulseGapSeconds + 1f, false, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out int gained, out bool recovered), Is.True);
            Assert.That(gained, Is.EqualTo(20), "The event reports all real HP gained since the previous one.");
            Assert.That(recovered, Is.False);
            Assert.That(sleep.TryTakeRecoveryEvent(out _, out _), Is.False, "An event is consumed once.");
            sleep.Observe("a", true, 30, 100, SleepPresentation.PulseGapSeconds + 8f, false, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out _, out _), Is.False, "A refresh without an HP change never adds feedback.");
            sleep.Observe("a", false, 100, 100, SleepPresentation.PulseGapSeconds + 9f, false, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out gained, out recovered), Is.True);
            Assert.That(gained, Is.EqualTo(70)); Assert.That(recovered, Is.True, "Full recovery is announced once, while still asleep.");
            sleep.Observe("a", false, 100, 100, SleepPresentation.PulseGapSeconds + 30f, false, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out _, out _), Is.False);
        }

        [Test] public void ANewRestAndHiddenViewsStartFreshCounts()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", false, 40, 100, 0f, false, true);
            sleep.Observe("a", true, 40, 100, 1f, false, true);
            sleep.Observe("a", true, 60, 100, SleepPresentation.PulseGapSeconds + 2f, false, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out int gained, out _), Is.True);
            Assert.That(gained, Is.EqualTo(20), "Counted from the moment the rest began.");
            sleep.Observe("a", true, 90, 100, SleepPresentation.PulseGapSeconds * 3f, false, false);
            Assert.That(sleep.TryTakeRecoveryEvent(out _, out _), Is.False, "A hidden view raises no feedback.");
            sleep.Observe("a", true, 95, 100, SleepPresentation.PulseGapSeconds * 5f, false, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out gained, out _), Is.True);
            Assert.That(gained, Is.EqualTo(5), "Only HP gained while the view was visible is shown.");
        }

        // ---------------------------------------------------------------- mesh and material

        [Test] public void EveryVertexCarriesItsHeightWithinTheVisibleBodyAndTheRecoveryValues()
        {
            var sprite = Front("leafkit", 1);
            var (image, reveal) = Portrait(sprite, true);
            var visible = Visible(sprite);
            reveal.Present(1f, .5f, .3f, visible);
            Vector4 outer = DataUtility.GetOuterUV(sprite);
            var vertices = new VertexHelper();
            foreach (var uv in new[] { new Vector2(outer.x, outer.y), new Vector2(outer.x, outer.w), new Vector2(outer.z, outer.w), new Vector2(outer.z, outer.y) })
                vertices.AddVert(Vector3.zero, Color.white, uv);
            reveal.ModifyMesh(vertices);
            Vector4 padding = DataUtility.GetPadding(sprite);
            float bottom = padding.y / sprite.rect.height, top = 1f - padding.w / sprite.rect.height;
            var vertex = new UIVertex();
            vertices.PopulateUIVertex(ref vertex, 0);
            Assert.That(vertex.uv1.x, Is.EqualTo((bottom - visible.yMin) / visible.height).Within(1e-4f), "The sprite's bottom edge sits at or below the visible feet.");
            Assert.That(vertex.uv1.x, Is.LessThanOrEqualTo(1e-4f));
            Assert.That(vertex.uv1.y, Is.EqualTo(.5f)); Assert.That(vertex.uv1.z, Is.EqualTo(.3f).Within(1e-4f)); Assert.That(vertex.uv1.w, Is.EqualTo(1f));
            vertices.PopulateUIVertex(ref vertex, 1);
            Assert.That(vertex.uv1.x, Is.EqualTo((top - visible.yMin) / visible.height).Within(1e-4f), "The reveal spans the visible silhouette, not the padding.");
            Assert.That(vertex.uv1.x, Is.GreaterThanOrEqualTo(1f - 1e-4f));
            vertices.Dispose();
            Assert.That(image.material, Is.SameAs(reveal.SharedMaterial), "Asleep: the shared reveal material draws the portrait.");
            reveal.Present(0f, .5f, 0f, visible);
            Assert.That(image.material, Is.SameAs(image.defaultMaterial), "Awake: the original UI material returns.");
        }

        [Test] public void ACanvasWithoutTheRecoveryChannelKeepsTheOriginalArtwork()
        {
            var sprite = Front("leafkit", 1);
            var (image, reveal) = Portrait(sprite, false);
            LogAssertWarning();
            reveal.Present(1f, .2f, 0f, Visible(sprite));
            Assert.That(image.material, Is.SameAs(image.defaultMaterial), "Without TexCoord1 the effect stands aside instead of drawing wrong colours.");
        }

        private static void LogAssertWarning() =>
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("TexCoord1"));

        // ---------------------------------------------------------------- authored Home bindings

        [Test] public void HomeHeroAndRestCardTemplateShareOneRevealMaterialAndAuthoredOverlays()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.That(material, Is.Not.Null);
            Assert.That(material.shader.name, Is.EqualTo("Aevareth/UI/Monster Recovery Reveal"));
            var glow = AssetDatabase.LoadAssetAtPath<Sprite>(Aevareth.Editor.HomeTutorialAuthoring.GlowSpritePath);
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(Aevareth.Editor.HomeTutorialAuthoring.HomeScenePath);
            try
            {
                var canvasObject = scene.GetRootGameObjects().Single(o => o.name == "Home Canvas");
                Assert.That(canvasObject.GetComponent<Canvas>().additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1,
                    Is.Not.EqualTo(AdditionalCanvasShaderChannels.None), "The Home canvas carries the per-vertex recovery data.");
                var hub = new SerializedObject(canvasObject.GetComponentInChildren<HomeHubScreen>(true));
                AssertOverlay((Image)hub.FindProperty("_hero").objectReferenceValue, (Text)hub.FindProperty("_heroSleepZzz").objectReferenceValue,
                    (MonsterRecoveryReveal)hub.FindProperty("_heroReveal").objectReferenceValue, (SleepRecoveryFx)hub.FindProperty("_heroFx").objectReferenceValue, material, glow);
                var collection = canvasObject.GetComponentInChildren<MonsterRestCollection>(true);
                var template = (MonsterRestCard)new SerializedObject(collection).FindProperty("_template").objectReferenceValue;
                var card = new SerializedObject(template);
                var panel = (MonsterCardPanel)card.FindProperty("_panel").objectReferenceValue;
                var portrait = panel != null && panel.Portrait != null ? panel.Portrait : (Image)card.FindProperty("_portrait").objectReferenceValue;
                AssertOverlay(portrait, (Text)card.FindProperty("_zzz").objectReferenceValue,
                    (MonsterRecoveryReveal)card.FindProperty("_reveal").objectReferenceValue, (SleepRecoveryFx)card.FindProperty("_fx").objectReferenceValue, material, glow);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AssertOverlay(Image portrait, Text anchor, MonsterRecoveryReveal reveal, SleepRecoveryFx fx, Material material, Sprite glow)
        {
            Assert.That(portrait, Is.Not.Null); Assert.That(anchor, Is.Not.Null);
            Assert.That(reveal, Is.Not.Null, portrait.name + " has its recovery reveal.");
            Assert.That(reveal.gameObject, Is.SameAs(portrait.gameObject), "The reveal draws the portrait itself, so it follows its rotation and breathing.");
            Assert.That(reveal.SharedMaterial, Is.SameAs(material), "Every portrait shares the one authored material.");
            Assert.That(portrait.material, Is.SameAs(portrait.defaultMaterial), "At rest the saved portrait keeps the original UI material.");
            Assert.That(portrait.GetComponentInParent<Canvas>(true).additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1,
                Is.Not.EqualTo(AdditionalCanvasShaderChannels.None), portrait.name + "'s nearest canvas carries the recovery data.");
            Assert.That(fx, Is.Not.Null, portrait.name + " has its authored sleep overlay.");
            Assert.That(fx.transform.IsChildOf(portrait.transform), Is.True);
            var fields = new SerializedObject(fx);
            Assert.That(fields.FindProperty("_zs").arraySize, Is.EqualTo(3));
            Assert.That(fields.FindProperty("_motes").arraySize, Is.GreaterThanOrEqualTo(6));
            Assert.That(fields.FindProperty("_burst").arraySize, Is.GreaterThanOrEqualTo(8));
            foreach (string name in new[] { "_area", "_halo", "_gain", "_recovered" })
                Assert.That(fields.FindProperty(name).objectReferenceValue, Is.Not.Null, portrait.name + " overlay binds " + name);
            for (int i = 0; i < 3; i++)
                Assert.That(((Text)fields.FindProperty("_zs").GetArrayElementAtIndex(i).objectReferenceValue).transform.parent, Is.SameAs(anchor.transform));
            foreach (var graphic in fx.GetComponentsInChildren<Graphic>(true).Concat(anchor.GetComponentsInChildren<Graphic>(true)))
            {
                Assert.That(graphic.raycastTarget, Is.False, graphic.name + " never blocks taps on the card or hero.");
                Assert.That(graphic.gameObject.layer, Is.EqualTo(portrait.gameObject.layer), graphic.name + " renders on the portrait's layer.");
                if (graphic is Image image) Assert.That(image.sprite, Is.SameAs(glow), image.name + " reuses the shared glow sprite; no new textures.");
            }
            Assert.That(((Text)fields.FindProperty("_recovered").objectReferenceValue).text, Is.EqualTo("Fully recovered!"));
        }

        // ---------------------------------------------------------------- rendered result

        [Test] public void RenderedRevealDarkensOnlyTheUnrecoveredBodyAcrossFamiliesAndStages()
        {
            Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "Camera evidence needs a graphics device; run without -nographics.");
            ValidationSession.RequireSafeStorage();
            string directory = Environment.GetEnvironmentVariable("AEVARETH_SLEEP_REVEAL_DIR");
            bool retain = !string.IsNullOrEmpty(directory);
            if (!retain) directory = Path.Combine(Path.GetTempPath(), "aevareth-sleep-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var render = Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor").GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
            var cases = new[] { ("leafkit", 1, true), ("flampio", 3, false), ("aquafin", 5, true), ("duskmink", 2, false), ("oakwarden", 1, true) };
            try
            {
                foreach (var (id, stage, front) in cases)
                {
                    var monster = Monster(id);
                    Assert.That(monster.EvolutionFront.Length, Is.GreaterThanOrEqualTo(stage), id);
                    var sprite = !front && monster.EvolutionBack != null && monster.EvolutionBack.Length >= stage && monster.EvolutionBack[stage - 1] != null
                        ? monster.EvolutionBack[stage - 1] : monster.EvolutionFront[stage - 1];
                    Assert.That(sprite, Is.Not.Null, id);
                    var visible = Visible(sprite);
                    var (camera, canvas, image, reveal) = Stage(sprite);
                    Texture2D Shot(string name, float amount, float value)
                    {
                        string path = Path.Combine(directory, id + "-" + name + ".png");
                        render.Invoke(null, new object[] { canvas, camera, 256, 256, path, (Action)(() => reveal.Present(amount, value, 0f, visible)) });
                        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false); _objects.Add(texture);
                        Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True);
                        return texture;
                    }
                    var original = Shot("awake", 0f, 1f);
                    var none = Shot("reveal-000", 1f, 0f);
                    var half = Shot("reveal-050", 1f, .5f);
                    var full = Shot("reveal-100", 1f, 1f);
                    Rect body = BodyPixels(image, visible, camera, 256);
                    var lower = Band(body, .05f, .40f);
                    var upper = Band(body, .60f, .95f);
                    // The silhouette is near-black with a little interior shading, so its luminance stays low even for dark monsters.
                    float baseLower = Luma(original, original, lower), baseUpper = Luma(original, original, upper);
                    // (A linear-space composition measured .223 here: a mid grey, not a silhouette.)
                    float Dark(float baseLuma) => Mathf.Min(.21f, baseLuma * .45f + .03f);
                    Assert.That(Luma(none, original, lower), Is.LessThan(Dark(baseLower)), id + ": at 0% HP the whole body is a silhouette.");
                    Assert.That(Luma(none, original, upper), Is.LessThan(Dark(baseUpper)), id);
                    Assert.That(Difference(half, original, lower), Is.LessThan(.04f), id + ": at 50% HP the lower body keeps its original colours.");
                    Assert.That(Luma(half, original, upper), Is.LessThan(Dark(baseUpper)), id + ": at 50% HP the upper body stays a silhouette.");
                    Assert.That(Difference(full, original, lower), Is.LessThan(.03f), id + ": at 100% HP the monster is fully restored.");
                    Assert.That(Difference(full, original, upper), Is.LessThan(.03f), id);
                    foreach (var item in new Object[] { camera.gameObject, canvas.gameObject }) Object.DestroyImmediate(item);
                }
            }
            finally { if (!retain && Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        // ---------------------------------------------------------------- helpers

        private (Camera, Canvas, Image, MonsterRecoveryReveal) Stage(Sprite sprite)
        {
            var cameraObject = new GameObject("Sleep Reveal Camera", typeof(Camera)); _objects.Add(cameraObject);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.5f, .5f, .5f, 1f);
            camera.cullingMask = 1 << 5; camera.transform.position = new Vector3(5000f, 5000f, -10f);
            var canvasObject = new GameObject("Sleep Reveal Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); _objects.Add(canvasObject);
            canvasObject.layer = 5;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 5f;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
            canvasObject.GetComponent<CanvasScaler>().referenceResolution = new Vector2(256f, 256f);
            var (image, reveal) = Attach(sprite, canvasObject.transform);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(220f, 220f);
            return (camera, canvas, image, reveal);
        }

        private (Image, MonsterRecoveryReveal) Portrait(Sprite sprite, bool channel)
        {
            var canvasObject = new GameObject("Reveal Canvas", typeof(RectTransform), typeof(Canvas)); _objects.Add(canvasObject);
            if (channel) canvasObject.GetComponent<Canvas>().additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
            return Attach(sprite, canvasObject.transform);
        }

        private (Image, MonsterRecoveryReveal) Attach(Sprite sprite, Transform parent)
        {
            var go = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = 5; go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>(); image.sprite = sprite; image.preserveAspect = true;
            var reveal = go.AddComponent<MonsterRecoveryReveal>();
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.That(material, Is.Not.Null, "The shared reveal material is authored.");
            reveal.Configure(material);
            return (image, reveal);
        }

        private static MonsterDefinition Monster(string id) =>
            AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + id + ".asset");

        private static Sprite Front(string id, int level) => Monster(id).GetFrontForLevel(level);

        private static Rect Visible(Sprite sprite)
        {
            var theme = CommerceUiTheme.Load();
            var fallback = theme != null ? theme.VisibleBounds(sprite) : new Rect(0, 0, 1, 1);
            var sizing = MonsterStageSizing.Load();
            return sizing != null ? sizing.VisibleBounds(sprite, fallback) : fallback;
        }

        /// <summary>The visible body's pixel rectangle inside the rendered frame (the image keeps the sprite's aspect).</summary>
        private static Rect BodyPixels(Image image, Rect visible, Camera camera, int size)
        {
            var rect = image.rectTransform;
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Vector3 a = camera.WorldToViewportPoint(corners[0]), b = camera.WorldToViewportPoint(corners[2]);
            Rect drawn = Rect.MinMaxRect(a.x * size, a.y * size, b.x * size, b.y * size);
            Sprite sprite = image.sprite;
            float aspect = sprite.rect.width / sprite.rect.height, drawnAspect = drawn.width / drawn.height;
            if (aspect > drawnAspect) { float h = drawn.width / aspect; drawn = new Rect(drawn.x, drawn.center.y - h * .5f, drawn.width, h); }
            else { float w = drawn.height * aspect; drawn = new Rect(drawn.center.x - w * .5f, drawn.y, w, drawn.height); }
            return Rect.MinMaxRect(drawn.x + visible.xMin * drawn.width, drawn.y + visible.yMin * drawn.height,
                drawn.x + visible.xMax * drawn.width, drawn.y + visible.yMax * drawn.height);
        }

        private static RectInt Band(Rect body, float from, float to) => new RectInt(Mathf.FloorToInt(body.xMin), Mathf.FloorToInt(body.yMin + body.height * from),
            Mathf.Max(1, Mathf.CeilToInt(body.width)), Mathf.Max(1, Mathf.CeilToInt(body.height * (to - from))));

        // Mean luminance of the monster's own pixels (those that differ from the grey background in the original frame).
        private static float Luma(Texture2D frame, Texture2D original, RectInt band)
        {
            double sum = 0; int count = 0;
            ForBody(original, band, (x, y) => { Color c = frame.GetPixel(x, y); sum += .299 * c.r + .587 * c.g + .114 * c.b; count++; });
            Assert.That(count, Is.GreaterThan(20), "The band covers enough of the monster's body.");
            return (float)(sum / count);
        }

        private static float Difference(Texture2D frame, Texture2D original, RectInt band)
        {
            double sum = 0; int count = 0;
            ForBody(original, band, (x, y) =>
            {
                Color a = frame.GetPixel(x, y), b = original.GetPixel(x, y);
                sum += (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3f; count++;
            });
            return count == 0 ? 0f : (float)(sum / count);
        }

        private static void ForBody(Texture2D original, RectInt band, Action<int, int> visit)
        {
            for (int y = Mathf.Max(0, band.yMin); y < Mathf.Min(original.height, band.yMax); y++)
                for (int x = Mathf.Max(0, band.xMin); x < Mathf.Min(original.width, band.xMax); x++)
                {
                    Color c = original.GetPixel(x, y);
                    if (Mathf.Abs(c.r - .5f) + Mathf.Abs(c.g - .5f) + Mathf.Abs(c.b - .5f) > .12f) visit(x, y);
                }
        }
    }
}
