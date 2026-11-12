using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// The thrown capture Prism must reach the battle camera, not merely be active in the hierarchy.
    /// A separately sorted overlay canvas is culled by its own GameObject layer, so every overlay in the
    /// battle hierarchy must sit on a layer the battle camera renders.
    /// </summary>
    public sealed class BattleCapturePrismVisibilityTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string BattlePath = Root + "Scenes/Battle/Battle.unity";
        private const int Width = 540, Height = 960;

        [Test]
        public void EveryBattleOverlayAndRendererIsOnALayerTheBattleCameraRenders()
        {
            var scene = EditorSceneManager.OpenPreviewScene(BattlePath);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
                Camera camera = canvas.worldCamera;
                Assert.That(camera, Is.Not.Null, "The battle canvas renders through its own camera.");
                foreach (var nested in screen.GetComponentsInChildren<Canvas>(true))
                    Assert.That(camera.cullingMask & (1 << nested.gameObject.layer), Is.Not.Zero,
                        PathOf(nested.transform) + " is a separately sorted canvas on a layer the battle camera culls.");
                foreach (var renderer in screen.GetComponentsInChildren<Renderer>(true))
                    Assert.That(camera.cullingMask & (1 << renderer.gameObject.layer), Is.Not.Zero,
                        PathOf(renderer.transform) + " draws on a layer the battle camera culls.");

                var pulse = (Image)new SerializedObject(screen).FindProperty("_itemPulse").objectReferenceValue;
                Assert.That(pulse, Is.Not.Null, "The capture Prism and item pulses use the authored effect image.");
                var overlay = pulse.GetComponent<Canvas>();
                Assert.That(overlay != null && overlay.overrideSorting, Is.True, "The Prism keeps its own overlay order above both fighters.");
                Assert.That(pulse.gameObject.layer, Is.EqualTo(canvas.gameObject.layer), "The Prism shares the battle canvas layer.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void ThrownPrismOfEveryElementIsVisibleToTheBattleCameraInFlightAndOverTheTarget()
        {
            Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null),
                "Camera evidence needs a graphics device; run this batch Editor without -nographics.");
            ValidationSession.RequireSafeStorage();
            for (int i = 0; i < SceneManager.sceneCount; i++) Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False);
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            string directory = Environment.GetEnvironmentVariable("AEVARETH_PRISM_CAPTURE_DIR");
            bool retain = !string.IsNullOrEmpty(directory);
            if (!retain) directory = Path.Combine(Path.GetTempPath(), "aevareth-prism-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var textures = new List<Texture2D>();
            try
            {
                var scene = EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var data = new SerializedObject(screen);
                var pulse = (Image)data.FindProperty("_itemPulse").objectReferenceValue;
                var enemyArt = (Image)data.FindProperty("_enemyArt").objectReferenceValue;
                var playerArt = (Image)data.FindProperty("_playerArt").objectReferenceValue;
                float prismSize = data.FindProperty("_capturePrismSize").floatValue;
                var layout = screen.GetComponent<BattleStageLayout>();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
                var catalog = CommerceCatalog.Load();
                Assert.That(pulse, Is.Not.Null); Assert.That(enemyArt, Is.Not.Null); Assert.That(playerArt, Is.Not.Null);
                Assert.That(catalog, Is.Not.Null);
                var render = Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor")
                    .GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
                screen.PreviewBattle(map, enemy, player, false);

                Rect pixels = default;
                Action Stage(ItemDefinition prism, bool overTarget) => () =>
                {
                    layout.RefreshItemDrawerLayout();
                    pulse.gameObject.SetActive(prism != null);
                    if (prism == null) return;
                    // The same arena-space placement BattleScreen.AnimateCapture applies to the thrown Prism.
                    Vector2 from = layout.VisualCenter(playerArt), target = layout.VisualCenter(enemyArt);
                    Vector2 point = overTarget ? target + Vector2.up * 95f : Vector2.Lerp(from, target, .5f) + Vector2.up * 125f;
                    var arena = (RectTransform)enemyArt.transform.parent;
                    pulse.sprite = prism.Icon;
                    pulse.color = Color.white;
                    pulse.rectTransform.sizeDelta = Vector2.one * Mathf.Max(32f, prismSize);
                    pulse.rectTransform.localScale = Vector3.one;
                    pulse.rectTransform.localRotation = Quaternion.identity;
                    pulse.rectTransform.position = arena.TransformPoint(arena.rect.min + point);
                    Canvas.ForceUpdateCanvases();
                    var corners = new Vector3[4];
                    pulse.rectTransform.GetWorldCorners(corners);
                    Vector3 min = canvas.worldCamera.WorldToViewportPoint(corners[0]);
                    Vector3 max = canvas.worldCamera.WorldToViewportPoint(corners[2]);
                    pixels = Rect.MinMaxRect(min.x * Width, min.y * Height, max.x * Width, max.y * Height);
                };
                Texture2D Capture(string name, Action staging)
                {
                    string path = Path.Combine(directory, name + ".png");
                    render.Invoke(null, new object[] { canvas, canvas.worldCamera, Width, Height, path, staging });
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    textures.Add(texture);
                    Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True);
                    return texture;
                }

                var baseline = Capture("battle-without-prism", Stage(null, false));
                foreach (MapElement element in Elements.All)
                {
                    var prism = catalog.PrismFor(element);
                    Assert.That(prism, Is.Not.Null, element + " Prism is in the catalog.");
                    Assert.That(prism.Icon, Is.Not.Null, element + " Prism has its artwork.");
                    foreach (bool overTarget in new[] { false, true })
                    {
                        var frame = Capture("prism-" + element.ToString().ToLowerInvariant() + (overTarget ? "-over-target" : "-in-flight"), Stage(prism, overTarget));
                        Assert.That(pulse.sprite, Is.SameAs(prism.Icon), "The selected Prism's own artwork is thrown.");
                        Assert.That(pixels.width, Is.GreaterThan(16f), element + " Prism projects to a visible size.");
                        Assert.That(pixels.xMin, Is.GreaterThanOrEqualTo(0f)); Assert.That(pixels.xMax, Is.LessThanOrEqualTo(Width));
                        Assert.That(pixels.yMin, Is.GreaterThanOrEqualTo(0f)); Assert.That(pixels.yMax, Is.LessThanOrEqualTo(Height));
                        float changed = ChangedFraction(baseline, frame, pixels);
                        Assert.That(changed, Is.GreaterThan(.12f), element + " Prism " + (overTarget ? "over its target" : "in flight") +
                            " must change the rendered battle frame; only " + changed.ToString("P1") + " of its area changed.");
                    }
                }
            }
            finally
            {
                foreach (var texture in textures) if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
                if (!retain && Directory.Exists(directory)) Directory.Delete(directory, true);
                if (previous.Any(setup => setup.isLoaded && !string.IsNullOrEmpty(setup.path))) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static float ChangedFraction(Texture2D before, Texture2D after, Rect area)
        {
            int xMin = Mathf.Clamp(Mathf.FloorToInt(area.xMin), 0, before.width - 1), xMax = Mathf.Clamp(Mathf.CeilToInt(area.xMax), 0, before.width);
            int yMin = Mathf.Clamp(Mathf.FloorToInt(area.yMin), 0, before.height - 1), yMax = Mathf.Clamp(Mathf.CeilToInt(area.yMax), 0, before.height);
            int total = 0, changed = 0;
            for (int y = yMin; y < yMax; y++)
                for (int x = xMin; x < xMax; x++)
                {
                    Color a = before.GetPixel(x, y), b = after.GetPixel(x, y);
                    total++;
                    if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > .12f) changed++;
                }
            return total == 0 ? 0f : changed / (float)total;
        }

        private static string PathOf(Transform transform)
        {
            string path = transform.name;
            for (var parent = transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
            return path;
        }
    }
}
