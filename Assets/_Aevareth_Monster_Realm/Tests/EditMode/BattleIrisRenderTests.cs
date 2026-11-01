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
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleIrisRenderTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const int Width = 540, Height = 960;

        [Test]
        public void AuthoredIrisCoversAndRevealsTheBattleCamera()
        {
            ValidationSession.RequireSafeStorage();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False,
                    "Preserve unsaved scenes before running a scene-rendering fixture.");

            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            string directory = Environment.GetEnvironmentVariable("AEVARETH_IRIS_RENDER_DIR");
            bool retain = !string.IsNullOrWhiteSpace(directory);
            if (!retain) directory = Path.GetTempPath();
            string absoluteDirectory = Path.GetFullPath(directory);
            if ((absoluteDirectory + Path.DirectorySeparatorChar).StartsWith(
                Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Iris captures must remain outside Assets.");
            Directory.CreateDirectory(absoluteDirectory);
            string prefix = retain ? "iris" : "aevareth-iris-" + Guid.NewGuid().ToString("N");
            string[] paths = { Path.Combine(absoluteDirectory, prefix + "-open.png"),
                Path.Combine(absoluteDirectory, prefix + "-partial.png"), Path.Combine(absoluteDirectory, prefix + "-closed.png") };
            var images = new Texture2D[3];
            GameObject loader = null;
            Camera camera = null;
            RenderTexture previousTarget = null;
            RenderTexture previousActive = RenderTexture.active;
            float previousAspect = 1f;
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/Battle/Battle.unity", OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var battleCanvas = screen.GetComponent<Canvas>();
                camera = battleCanvas.worldCamera;
                Assert.That(camera, Is.Not.Null);
                previousTarget = camera.targetTexture;
                previousAspect = camera.aspect;
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
                Assert.That(map, Is.Not.Null); Assert.That(player, Is.Not.Null);
                screen.PreviewBattle(map, map.EncounterPool[0], player, true);
                var message = screen.GetComponentsInChildren<Text>(true).Single(text => text.name == "BattleMessage");
                message.text = "Choose one of 4 skills. Prisms use one item and your turn.";
                var battleView = screen.GetComponent<GildedBattleView>();
                Assert.That(battleView, Is.Not.Null);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Resources/Aevareth/UI/GildedLoading.prefab");
                Assert.That(prefab, Is.Not.Null);
                loader = Object.Instantiate(prefab);
                var overlay = loader.GetComponent<Canvas>();
                var overlayScaler = loader.GetComponent<CanvasScaler>();
                Assert.That(overlay, Is.Not.Null); Assert.That(overlayScaler, Is.Not.Null);
                overlay.renderMode = RenderMode.ScreenSpaceCamera;
                overlay.worldCamera = camera;
                overlay.planeDistance = Mathf.Max(camera.nearClipPlane + .1f, battleCanvas.planeDistance - .1f);
                overlay.overrideSorting = true;
                overlay.sortingOrder = Math.Max(battleCanvas.sortingOrder + 1, 32000);
                overlayScaler.enabled = false;
                var rootFade = loader.GetComponent<CanvasGroup>();
                if (rootFade != null) rootFade.alpha = 1f;
                var backdrop = loader.transform.Find("Loading Backdrop");
                var portrait = loader.transform.Find("Loading Portrait");
                Assert.That(backdrop, Is.Not.Null); Assert.That(portrait, Is.Not.Null);
                backdrop.gameObject.SetActive(false); portrait.gameObject.SetActive(false);
                var iris = loader.GetComponentInChildren<BattleIrisGraphic>(true);
                Assert.That(iris, Is.Not.Null, "The saved loading prefab must own the iris graphic.");
                iris.gameObject.SetActive(true);
                var irisFade = iris.GetComponent<CanvasGroup>();
                if (irisFade != null) irisFade.alpha = 1f;

                var builder = Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor");
                Assert.That(builder, Is.Not.Null);
                var render = builder.GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(render, Is.Not.Null);
                Action layout = () =>
                {
                    overlay.scaleFactor = battleCanvas.scaleFactor;
                    screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                    battleView.Apply();
                    Canvas.ForceUpdateCanvases();
                };
                float[] apertures = { 1f, .5f, 0f };
                for (int i = 0; i < apertures.Length; i++)
                {
                    iris.SetFrame(apertures[i], MapElementGraphic.ElementColor(MapElement.Fire));
                    render.Invoke(null, new object[] { battleCanvas, camera, Width, Height, paths[i], layout });
                    images[i] = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    Assert.That(images[i].LoadImage(File.ReadAllBytes(paths[i])), Is.True);
                    Assert.That(images[i].width, Is.EqualTo(Width)); Assert.That(images[i].height, Is.EqualTo(Height));
                }

                var sceneColors = new HashSet<int>();
                for (int y = 24; y < Height; y += 48)
                    for (int x = 16; x < Width; x += 32)
                    {
                        Color32 pixel = images[0].GetPixel(x, y);
                        sceneColors.Add((pixel.r << 16) | (pixel.g << 8) | pixel.b);
                    }
                Assert.That(sceneColors.Count, Is.GreaterThan(40), "The open iris must reveal the painted battle scene.");
                Assert.That(Difference(images[0].GetPixel(Width / 2, Height / 2), images[1].GetPixel(Width / 2, Height / 2)),
                    Is.LessThan(.04f), "The partially open iris should retain a clear center.");
                int[,] points = { { 8, 8 }, { Width - 9, 8 }, { 8, Height - 9 }, { Width - 9, Height - 9 } };
                Color covered = images[2].GetPixel(Width / 2, Height / 2);
                for (int i = 0; i < points.GetLength(0); i++)
                {
                    int x = points[i, 0], y = points[i, 1];
                    Assert.That(Difference(images[2].GetPixel(x, y), covered), Is.LessThan(.04f),
                        "The closed iris must cover every corner with the same opaque color.");
                    Assert.That(Difference(images[1].GetPixel(x, y), covered), Is.LessThan(.04f),
                        "The partial iris must darken the corners while its center remains open.");
                }
                Assert.That(Difference(images[0].GetPixel(Width / 2, Height / 2), covered), Is.GreaterThan(.1f),
                    "The fully closed iris must cover the visible center of the battle.");
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (camera != null) { camera.targetTexture = previousTarget; camera.aspect = previousAspect; }
                foreach (var image in images) if (image != null) Object.DestroyImmediate(image);
                if (loader != null) Object.DestroyImmediate(loader);
                if (!retain) foreach (var path in paths) if (File.Exists(path)) File.Delete(path);
                if (previousScenes.Any(setup => setup.isLoaded && !string.IsNullOrEmpty(setup.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static float Difference(Color a, Color b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
    }
}
