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
                const int capturedLevel = 40;
                int stage = monster.GetEvolutionStage(capturedLevel);
                Assert.That(stage, Is.GreaterThan(1));
                screen.PreviewCaptureResult(monster, capturedLevel, null);
                var fields = new SerializedObject(screen);
                var captureName = (Text)fields.FindProperty("_captureResultMonsterName").objectReferenceValue;
                var captureArt = (Image)fields.FindProperty("_captureResultMonster").objectReferenceValue;
                Assert.That(captureName.text, Is.EqualTo(monster.GetFormName(stage).ToUpperInvariant()));
                Assert.That(captureArt.sprite, Is.SameAs(monster.GetFrontForStage(stage)));
                Assert.That(result.transform.GetSiblingIndex(), Is.EqualTo(result.transform.parent.childCount - 1));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void VictoryAndDefeatUseTheLargeStageAwareResultPortrait()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(go=>
                    go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                    Root+"Data/Adventure/Monsters/leafkit.asset");
                var sizing=MonsterStageSizing.Load();
                Assert.That(monster,Is.Not.Null);
                Assert.That(sizing,Is.Not.Null);
                var data=new SerializedObject(screen);
                var art=(Image)data.FindProperty("_resultMonsterArt").objectReferenceValue;
                var viewport=(RectTransform)data.FindProperty("_resultArtViewport").objectReferenceValue;
                float fit=data.FindProperty("_resultMonsterFit").floatValue;
                foreach (bool victory in new[]{true,false})
                {
                    float firstBody = FittedBodyAxis(1, victory);
                    float secondBody = FittedBodyAxis(GameBalance.Current.EvolutionTwo, victory);
                    Assert.That(secondBody / firstBody, Is.EqualTo(sizing.ForStage(2) / sizing.ForStage(1)).Within(.001f),
                        "Both result outcomes preserve evolution sizing across the appropriate facing.");
                }

                float FittedBodyAxis(int level, bool victory)
                {
                    screen.PreviewResultModal(monster, level, victory);
                    var sprite = art.sprite;
                    Assert.That(sprite, Is.Not.Null);
                    Assert.That(sprite, Is.SameAs(victory ? monster.GetFrontForLevel(level) : monster.GetBackForLevel(level)));
                    Assert.That(viewport.rect.width, Is.GreaterThan(0f));
                    Assert.That(viewport.rect.height, Is.GreaterThan(0f));
                    var theme = data.FindProperty("_resultArtTheme").objectReferenceValue as CommerceUiTheme;
                    Rect visible = sizing.VisibleBounds(sprite, theme != null ? theme.VisibleBounds(sprite) : new Rect(0, 0, 1, 1));
                    Vector2 limit = viewport.rect.size * fit;
                    Vector2 expected = sizing.FitSpriteSize(sprite, visible, limit, MonsterSizeContext.Result);
                    Assert.That(Vector2.Distance(art.rectTransform.sizeDelta, expected), Is.LessThan(.1f));
                    Vector2 body = Vector2.Scale(art.rectTransform.sizeDelta, visible.size);
                    Assert.That(body.x, Is.InRange(1f, limit.x + .1f));
                    Assert.That(body.y, Is.InRange(1f, limit.y + .1f));
                    return Mathf.Max(body.x, body.y);
                }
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

        [TestCase(true, "flampio", 540, 960)]
        [TestCase(false, "flampio", 540, 960)]
        [TestCase(true, "aquafin", 540, 1200)]
        [TestCase(false, "aquafin", 540, 1200)]
        [TestCase(true, "flampio", 660, 880)]
        [TestCase(false, "flampio", 660, 880)]
        public void NativeMinimalResultPreviewKeepsItsOutcomeAndControlsInsidePortraitBounds(bool victory, string monsterId, int width, int height)
        {
            ValidationSession.RequireSafeStorage();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False);
            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            string directory = Environment.GetEnvironmentVariable("AEVARETH_RESULT_PREVIEW_DIR");
            bool retain = !string.IsNullOrEmpty(directory);
            if (!retain) directory = Path.GetTempPath();
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, retain ? (monsterId + (victory ? "-victory-" : "-defeat-") + width + "x" + height + ".png") : "result-preview-" + Guid.NewGuid().ToString("N") + ".png");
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
                var data = new SerializedObject(screen);
                var result = (GameObject)data.FindProperty("_resultPanel").objectReferenceValue;
                var card = (RectTransform)((GameObject)data.FindProperty("_resultCard").objectReferenceValue).transform;
                Action layout = () =>
                {
                    screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                    screen.PreviewResultModal(monster, 2, victory);
                    typeof(BattleScreen).GetMethod("SetResultExperience", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(screen, new object[] { halfway, 2 });
                    foreach (var graphic in result.GetComponentsInChildren<Graphic>()) graphic.SetAllDirty();
                    Canvas.ForceUpdateCanvases();
                    AssertInside((RectTransform)result.transform, card);
                    foreach (var rect in card.GetComponentsInChildren<Button>().Select(button => (RectTransform)button.transform))
                        AssertInside(card, rect);
                    foreach (string field in new[] { "_resultFallbackTitle", "_resultMonsterName", "_resultArtViewport" })
                        AssertInside(card, ((Component)data.FindProperty(field).objectReferenceValue).GetComponent<RectTransform>());
                    var corners = new Vector3[4];card.GetWorldCorners(corners);
                    foreach (Vector3 corner in corners)
                    {
                        Vector3 point = canvas.worldCamera.WorldToViewportPoint(corner);
                        Assert.That(point.x, Is.InRange(0f, 1f), "The result stays inside the portrait screen.");
                        Assert.That(point.y, Is.InRange(0f, 1f), "The result stays inside the portrait screen.");
                    }
                    var action = (Button)data.FindProperty("_returnButton").objectReferenceValue;
                    Rect actionBounds = RelativeRect(card, (RectTransform)action.transform);
                    Assert.That(actionBounds.width, Is.GreaterThanOrEqualTo(card.rect.width * .8f), "The primary action uses the footer width.");
                    Assert.That(actionBounds.center.x, Is.EqualTo(card.rect.center.x).Within(2f));
                };
                var render = Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor").GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
                render.Invoke(null, new object[] { canvas, canvas.worldCamera, width, height, path, layout });
                readback = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Assert.That(readback.LoadImage(File.ReadAllBytes(path)), Is.True);
                Assert.That(readback.width, Is.EqualTo(width));
                Assert.That(readback.height, Is.EqualTo(height));
                var title = (Text)data.FindProperty("_resultFallbackTitle").objectReferenceValue;
                Assert.That(title.isActiveAndEnabled, Is.True);
                Assert.That(title.text, Is.EqualTo(victory ? "VICTORY" : "DEFEAT"));
                Assert.That(((Text)data.FindProperty("_resultCurrentLevel").objectReferenceValue).text, Is.EqualTo("Lv. 2"));
                Assert.That(((Text)data.FindProperty("_resultNextLevel").objectReferenceValue).text, Is.EqualTo("Lv. 3"));
                Assert.That(((RectTransform)data.FindProperty("_resultExperienceFill").objectReferenceValue).anchorMax.x,
                    Is.EqualTo(.5f).Within(.05f), "The result still presents earned XP progress.");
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

        private static Rect RelativeRect(RectTransform parent, RectTransform child)
        {
            var corners = new Vector3[4];child.GetWorldCorners(corners);
            var points = corners.Select(corner => (Vector2)parent.InverseTransformPoint(corner)).ToArray();
            return Rect.MinMaxRect(points.Min(point => point.x), points.Min(point => point.y),
                points.Max(point => point.x), points.Max(point => point.y));
        }

        private static void AssertInside(RectTransform parent, RectTransform child)
        {
            Rect bounds = RelativeRect(parent, child);
            Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(parent.rect.xMin - 1f), child.name);
            Assert.That(bounds.xMax, Is.LessThanOrEqualTo(parent.rect.xMax + 1f), child.name);
            Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(parent.rect.yMin - 1f), child.name);
            Assert.That(bounds.yMax, Is.LessThanOrEqualTo(parent.rect.yMax + 1f), child.name);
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
