using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class BattleGroundPerspectiveAuthoring
    {
        public static void AuthorAndCaptureReferenceComparison()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Use a closed graphics batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = Environment.GetEnvironmentVariable("AEVARETH_CATALOG_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Choose a fresh evidence directory.");
            output = Path.GetFullPath(output);
            string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            if ((output + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase) ||
                Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Use a fresh evidence directory outside Assets.");
            CaptureReferencePairs(Path.Combine(output, "before"), true);
            AuthorReferenceComposition();
            CaptureReferencePairs(Path.Combine(output, "after"), false);
            Debug.Log("REFERENCE_BATTLE_COMPARISON_PASSED: two mixed evolution pairs, both portrait aspects, before and after saved authoring: " + output);
        }

        private static void CaptureReferencePairs(string output, bool legacyPreview)
        {
            Directory.CreateDirectory(output);
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<BattleScreen>(true)).Single();
                Canvas canvas = screen.GetComponent<Canvas>();
                Camera camera = canvas.worldCamera;
                camera.scene = scene;
                var stage = screen.GetComponent<BattleStageLayout>();
                var scaler = canvas.GetComponent<CanvasScaler>();
                if (legacyPreview)
                {
                    // Reproduce the committed baseline only in this disposable preview.
                    var settings = new SerializedObject(stage);
                    settings.FindProperty("_referenceComposition").boolValue = false;
                    settings.FindProperty("_nearCompanionSize").vector2Value = new Vector2(455f, 430f);
                    settings.FindProperty("_farCompanionSize").vector2Value = new Vector2(365f, 325f);
                    settings.FindProperty("_waterFarCompanionSize").vector2Value = new Vector2(350f, 320f);
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach (var pair in new[]
                {
                    new { Name = "fire-water-near", World = "emberfall-peaks", Player = "aquafin", PlayerLevel = 100, Enemy = "pyrekit", EnemyLevel = 45 },
                    new { Name = "grass-ice-near", World = "verdant-reach", Player = "rimeursa", PlayerLevel = 43, Enemy = "barkskip", EnemyLevel = 7 }
                })
                foreach (int height in new[] { 960, 1200 })
                {
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/" + pair.World + ".asset");
                    var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(root + "Data/Adventure/Monsters/" + pair.Player + ".asset");
                    var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(root + "Data/Adventure/Monsters/" + pair.Enemy + ".asset");
                    screen.PreviewBattle(map, enemy, player, false, MonsterGrowth.ExperienceForLevel(pair.PlayerLevel), pair.EnemyLevel);
                    var target = new RenderTexture(540, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    var pixels = new Texture2D(540, height, TextureFormat.RGBA32, false);
                    var previousTarget = camera.targetTexture;
                    var previousActive = RenderTexture.active;
                    float previousAspect = camera.aspect, previousScale = canvas.scaleFactor;
                    bool previousScaler = scaler.enabled;
                    try
                    {
                        if (!target.Create()) throw new InvalidOperationException("Native preview target creation failed.");
                        camera.targetTexture = target; camera.aspect = 540f / height; scaler.enabled = false;
                        canvas.scaleFactor = Mathf.Sqrt(540f / scaler.referenceResolution.x * height / scaler.referenceResolution.y);
                        Canvas.ForceUpdateCanvases();
                        canvas.GetComponent<PortraitFrame>()?.ApplyLayout();
                        stage.RefreshItemDrawerLayout();
                        foreach (var visual in stage.GetComponentsInChildren<BattleMonsterVisual>(true)) visual.Synchronize();
                        foreach (Text text in canvas.GetComponentsInChildren<Text>()) { text.cachedTextGenerator.Invalidate(); text.SetAllDirty(); }
                        Canvas.ForceUpdateCanvases();
                        if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                        else RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                        RenderTexture.active = target;
                        pixels.ReadPixels(new Rect(0, 0, 540, height), 0, 0); pixels.Apply();
                        Color32[] colors = pixels.GetPixels32();
                        Color32 first = colors[0];
                        if (colors.Count(color => Mathf.Abs(color.r - first.r) + Mathf.Abs(color.g - first.g) + Mathf.Abs(color.b - first.b) > 12) < colors.Length / 20)
                            throw new InvalidOperationException("The native camera preview is empty; retain this failed evidence.");
                        File.WriteAllBytes(Path.Combine(output, pair.Name + "-540x" + height + ".png"), pixels.EncodeToPNG());
                    }
                    finally
                    {
                        camera.targetTexture = previousTarget; RenderTexture.active = previousActive;
                        camera.aspect = previousAspect; canvas.scaleFactor = previousScale; scaler.enabled = previousScaler;
                        target.Release(); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(pixels);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
