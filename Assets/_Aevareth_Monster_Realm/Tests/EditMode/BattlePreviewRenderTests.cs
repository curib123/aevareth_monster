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

namespace Aevareth.Tests.EditMode
{
    public sealed class BattlePreviewRenderTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const int Width = 540, Height = 960;

        [Test]
        public void BattleResultOpensAboveOtherBattleControls()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var result = (GameObject)new SerializedObject(screen).FindProperty("_resultPanel").objectReferenceValue;
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
                Assert.That(result, Is.Not.Null);
                Assert.That(result.transform.GetSiblingIndex(), Is.LessThan(result.transform.parent.childCount - 1));

                screen.PreviewBattle(map, map.EncounterPool[0], monster, true);
                screen.PreviewResultModal(monster, 2, true);

                Assert.That(result.activeSelf, Is.True);
                Assert.That(result.transform.GetSiblingIndex(), Is.EqualTo(result.transform.parent.childCount - 1));
                var resultCanvas = result.GetComponent<Canvas>();
                Assert.That(resultCanvas, Is.Not.Null);
                Assert.That(resultCanvas.overrideSorting, Is.True);
                Assert.That(resultCanvas.sortingOrder, Is.GreaterThan(screen.GetComponent<Canvas>().sortingOrder));
                Assert.That(result.GetComponent<UnityEngine.UI.GraphicRaycaster>(), Is.Not.Null);

                result.transform.SetAsFirstSibling();
                screen.PreviewCaptureResult(monster, 2, null);
                Assert.That(result.transform.GetSiblingIndex(), Is.EqualTo(result.transform.parent.childCount - 1));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(540, 960)]
        [TestCase(810, 1080)]
        public void NativeCapturePreviewRendersTheSavedCard(int width, int height)
        {
            ValidationSession.RequireSafeStorage();
            for (int i = 0; i < SceneManager.sceneCount; i++) Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False);
            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            string directory = Environment.GetEnvironmentVariable("AEVARETH_CAPTURE_RESULT_PREVIEW_DIR");
            bool retain = !string.IsNullOrEmpty(directory);
            if (!retain) directory = Path.GetTempPath();
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, retain ? "capture-" + width + "x" + height + ".png" : "capture-preview-" + Guid.NewGuid().ToString("N") + ".png");
            Texture2D readback = null;
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/Battle/Battle.unity", OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
                screen.PreviewBattle(map, monster, player, true);
                screen.PreviewCaptureResult(monster, 2, CommerceCatalog.Load().PrismFor(MapElement.Grass));
                var render = Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor").GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
                Action layout = () =>
                {
                    screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                    screen.PreviewCaptureResult(monster, 2, CommerceCatalog.Load().PrismFor(MapElement.Grass));
                    Canvas.ForceUpdateCanvases();
                    var card = screen.GetComponentsInChildren<RectTransform>(true).Single(rect => rect.name == "Battle Capture Result Card");
                    var corners = new Vector3[4];card.GetWorldCorners(corners);
                    Vector3 center = canvas.worldCamera.WorldToViewportPoint((corners[0] + corners[2]) * .5f);
                    Assert.That(center.x, Is.EqualTo(.5f).Within(.02f), "The capture card must remain centered at every aspect ratio.");
                };
                render.Invoke(null, new object[] { canvas, canvas.worldCamera, width, height, path, layout });
                readback = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Assert.That(readback.LoadImage(File.ReadAllBytes(path)), Is.True);
                Assert.That(readback.width, Is.EqualTo(width));Assert.That(readback.height, Is.EqualTo(height));
            }
            finally
            {
                if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
                if (!retain && File.Exists(path)) File.Delete(path);
                if (previousScenes.Any(setup => setup.isLoaded && !string.IsNullOrEmpty(setup.path))) EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [TestCase(true, "flampio")]
        [TestCase(false, "flampio")]
        [TestCase(true, "aquafin")]
        [TestCase(false, "aquafin")]
        public void NativeResultPreviewRendersExperienceAndOutcome(bool victory, string monsterId)
        {
            ValidationSession.RequireSafeStorage();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False);
            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            string directory = Environment.GetEnvironmentVariable("AEVARETH_RESULT_PREVIEW_DIR");
            bool retain = !string.IsNullOrEmpty(directory);
            if (!retain) directory = Path.GetTempPath();
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, retain ? (monsterId + (victory ? "-victory.png" : "-defeat.png")) : "result-preview-" + Guid.NewGuid().ToString("N") + ".png");
            Texture2D readback = null;
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/Battle/Battle.unity", OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + monsterId + ".asset");
                screen.PreviewBattle(map, map.EncounterPool[0], monster, true);
                screen.PreviewResultModal(monster, 2, victory);
                int halfway = (MonsterGrowth.ExperienceForLevel(2) + MonsterGrowth.ExperienceForLevel(3)) / 2;
                typeof(BattleScreen).GetMethod("SetResultExperience", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(screen, new object[] { halfway, 2 });
                var render = Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor").GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
                render.Invoke(null, new object[] { canvas, canvas.worldCamera, Width, Height, path, null });
                readback = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Assert.That(readback.LoadImage(File.ReadAllBytes(path)), Is.True);
                Assert.That(readback.width, Is.EqualTo(Width));
                Assert.That(readback.height, Is.EqualTo(Height));
                Assert.That(screen.GetComponentsInChildren<UnityEngine.UI.Text>(true).Single(t => t.name == "Result Current Level").text, Is.EqualTo("2"));
                Assert.That(screen.GetComponentsInChildren<UnityEngine.UI.Text>(true).Single(t => t.name == "Result Next Level").text, Is.EqualTo("3"));
            }
            finally
            {
                if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
                if (!retain && File.Exists(path)) File.Delete(path);
                if (previousScenes.Any(setup => setup.isLoaded && !string.IsNullOrEmpty(setup.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NativeBattlePreviewPaintsUnobscuredTerrainWithAndWithoutTheItemDrawer(bool itemsOpen)
        {
            ValidationSession.RequireSafeStorage();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False,
                    "Preserve any unsaved scene before running a scene-rendering fixture.");

            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            string path = Path.Combine(Path.GetTempPath(), "aevareth-battle-preview-" + Guid.NewGuid().ToString("N") + ".png");
            Texture2D readback = null;
            Camera camera = null;
            RenderTexture previousTarget = null;
            RenderTexture previousActive = RenderTexture.active;
            float previousAspect = 1f;
            try
            {
                // A normal scene gives the actual URP camera a supported rendering context.
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/Battle/Battle.unity", OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                camera = canvas.worldCamera;
                Assert.That(camera, Is.Not.Null);
                previousTarget = camera.targetTexture;
                previousAspect = camera.aspect;
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
                Assert.That(map, Is.Not.Null); Assert.That(map.BattleArt, Is.Not.Null); Assert.That(player, Is.Not.Null);
                var enemy = map.EncounterPool[0];
                screen.PreviewBattle(map, enemy, player, true);
                if (itemsOpen)
                {
                    var drawer = screen.GetComponent<BattleItemView>();
                    Assert.That(drawer, Is.Not.Null);
                    drawer.Preview(new WorldSession(), new BattleState(player, enemy, false, 0));
                    Assert.That(drawer.IsOpen, Is.True);
                }

                var builder = Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor");
                Assert.That(builder, Is.Not.Null);
                var render = builder.GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(render, Is.Not.Null);
                render.Invoke(null, new object[] { canvas, camera, Width, Height, path,
                    new Action(screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout) });

                readback = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Assert.That(readback.LoadImage(File.ReadAllBytes(path)), Is.True);
                Assert.That(readback.width, Is.EqualTo(Width)); Assert.That(readback.height, Is.EqualTo(Height));
                Color32[] pixels = readback.GetPixels32();
                var terrainColors = new HashSet<int>();
                // Texture coordinates start at the lower left. This narrow outer strip is above
                // the drawer and beside the header/creatures, so UI artwork cannot satisfy it.
                for (int y = Height * 55 / 100; y < Height * 85 / 100; y++)
                    for (int x = 10; x < 30; x++)
                    {
                        Color32 color = pixels[y * Width + x];
                        terrainColors.Add((color.r << 16) | (color.g << 8) | color.b);
                    }
                TestContext.WriteLine("Battle preview items=" + itemsOpen + "; unobscured terrain RGB colors=" + terrainColors.Count);
                Assert.That(terrainColors.Count, Is.GreaterThan(16),
                    "The native preview must show painted terrain in its unobscured edge. A flat navy clearing is not a battle painting.");
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (camera != null) { camera.targetTexture = previousTarget; camera.aspect = previousAspect; }
                if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
                if (File.Exists(path)) File.Delete(path);
                if (previousScenes.Any(setup => setup.isLoaded && !string.IsNullOrEmpty(setup.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
