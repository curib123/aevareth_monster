using System;
using System.Collections.Generic;
using System.Globalization;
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
        /// <summary>
        /// Read-only evidence: renders the saved battle composition and optional candidate tunings into contact sheets.
        /// Candidates are applied only to a disposable preview scene; the saved scene is never modified.
        /// AEVARETH_BATTLE_DEPTH_CANDIDATES: "label=playerX,playerY,enemyX,enemyY,nearScale,farScale;..." ("saved" uses the scene as-is).
        /// </summary>
        public static void CaptureBattleDepthCandidates()
        {
            string output = DepthEvidenceDirectory();
            string spec = Environment.GetEnvironmentVariable("AEVARETH_BATTLE_DEPTH_CANDIDATES");
            if (string.IsNullOrWhiteSpace(spec)) spec = "saved";
            string before = File.ReadAllText(ScenePath);
            foreach (string entry in spec.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = entry.Split('=');
                string label = parts[0].Trim();
                float[] values = parts.Length > 1
                    ? parts[1].Split(',').Select(value => float.Parse(value.Trim(), CultureInfo.InvariantCulture)).ToArray()
                    : null;
                if (values != null && values.Length != 6) throw new ArgumentException("Each candidate needs six values: " + entry);
                CaptureDepthSheet(Path.Combine(output, label + ".png"), values);
            }
            if (File.ReadAllText(ScenePath) != before) throw new InvalidOperationException("The saved battle scene must remain unchanged.");
            Debug.Log("BATTLE_DEPTH_CAPTURE_PASSED: " + output);
        }

        /// <summary>Renders native first- and final-stage fighters on every saved battle painting.</summary>
        public static void CaptureBattleWorlds()
        {
            string output = DepthEvidenceDirectory();
            string before = File.ReadAllText(ScenePath);
            var worlds = RealmAdventureCatalog.Load().Worlds.Where(map => map != null && map.BattleArt != null).ToArray();
            if (worlds.Length == 0 || worlds.Select(map => map.Id).Distinct(StringComparer.Ordinal).Count() != worlds.Length)
                throw new InvalidOperationException("Battle world previews need a catalog with unique map identifiers and paintings.");
            var frames = new List<WorldFrame>();
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var stage = screen.GetComponent<BattleStageLayout>();
                var camera = canvas.worldCamera;
                camera.scene = scene;
                var visuals = stage.GetComponentsInChildren<BattleMonsterVisual>(true);
                var nearVisual = visuals.Single(visual => visual.name == "Player Back Art");
                var farVisual = visuals.Single(visual => visual.name == "Enemy Front Art");
                var ambience = stage.GetComponent<BattleEnvironmentMotion>();
                foreach (var world in worlds)
                {
                    var pool = world.EncounterPool.Where(monster => monster != null).ToArray();
                    if (pool.Length == 0) throw new InvalidOperationException("The battle preview needs a native fighter in " + world.Id);
                    var first = pool[0];
                    var final = pool[pool.Length - 1];
                    int finalLevel = Enumerable.Range(1, MonsterGrowth.MaxLevel)
                        .First(level => final.GetEvolutionStage(level) == MonsterGrowth.MaxEvolutionStage);
                    int finalExperience = MonsterGrowth.ExperienceForLevel(finalLevel);
                    Capture(world, final, first, finalExperience, 1, 540, 960, "near-final");
                    Capture(world, first, final, 0, finalLevel, 540, 1200, "far-final");
                    if (world.Id == "verdant-reach" || world.Id == "emberfall-peaks")
                        Capture(world, first, pool[Math.Min(1, pool.Length - 1)], 0, 1, 540, 960, "both-first");
                }

                void Capture(MapDefinition world, MonsterDefinition player, MonsterDefinition enemy,
                    int experience, int enemyLevel, int width, int height, string suffix)
                {
                    string file = world.Id + "-" + suffix + ".png";
                    screen.PreviewBattle(world, enemy, player, false, experience, enemyLevel);
                    int playerStage = experience > 0 ? MonsterGrowth.MaxEvolutionStage : 1;
                    int enemyStage = enemyLevel > 1 ? MonsterGrowth.MaxEvolutionStage : 1;
                    if (screen.State.PlayerStage != playerStage || screen.State.EnemyStage != enemyStage)
                        throw new InvalidOperationException("The preview bound the wrong fighter stages for " + world.Id + "/" + suffix);
                    string path = Path.Combine(output, file);
                    Action layout = () =>
                    {
                        stage.RefreshItemDrawerLayout();
                        foreach (var visual in visuals) visual.Synchronize();
                        ambience?.PreviewAt(1.25f);
                        if (nearVisual.Renderer.sprite != player.GetCanonicalForStage(playerStage) ||
                            farVisual.Renderer.sprite != enemy.GetCanonicalForStage(enemyStage) || ambience.Element != world.Element)
                            throw new InvalidOperationException("The native renderer did not bind the expected world and forms for " + file);
                    };
                    // Prime the first URP preview camera so its initial SpriteAtlas upload cannot reach the evidence.
                    if (frames.Count == 0) StartupSceneBuilder.RenderPreview(canvas, camera, width, height, path, layout);
                    StartupSceneBuilder.RenderPreview(canvas, camera, width, height, path, layout);
                    frames.Add(new WorldFrame
                    {
                        mapId = world.Id, painting = AssetDatabase.GetAssetPath(world.BattleArt), file = file,
                        playerId = player.Id, enemyId = enemy.Id, playerStage = playerStage,
                        enemyStage = enemyStage, width = width, height = height,
                        playerGround = stage.PlayerGround, enemyGround = stage.EnemyGround
                    });
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if (File.ReadAllText(ScenePath) != before) throw new InvalidOperationException("The saved battle scene must remain unchanged.");
            File.WriteAllText(Path.Combine(output, "worlds.json"), JsonUtility.ToJson(new WorldEvidence { frames = frames.ToArray() }, true));
            Debug.Log($"BATTLE_WORLD_CAPTURE_PASSED: {worlds.Length} maps, {frames.Count} camera frames at {output}");
        }

        [Serializable] private sealed class WorldEvidence { public WorldFrame[] frames; }

        [Serializable] private sealed class WorldFrame
        {
            public string mapId, painting, file, playerId, enemyId;
            public int playerStage, enemyStage, width, height;
            public Vector2 playerGround, enemyGround;
        }

        private static string DepthEvidenceDirectory()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Use a closed graphics batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = Environment.GetEnvironmentVariable("AEVARETH_CATALOG_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Choose a fresh evidence directory.");
            output = Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if ((output + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase) ||
                Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Use a fresh evidence directory outside Assets.");
            Directory.CreateDirectory(output);
            return output;
        }

        private static void CaptureDepthSheet(string path, float[] candidate)
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            const int width = 540;
            int[] heights = { 960, 1200 };
            var pairs = new[]
            {
                new { World = "verdant-reach", Player = "flampio", PlayerLevel = 3, Enemy = "barkskip", EnemyLevel = 2 },
                new { World = "emberfall-peaks", Player = "aquafin", PlayerLevel = 100, Enemy = "pyrekit", EnemyLevel = 45 },
                new { World = "verdant-reach", Player = "rimeursa", PlayerLevel = 43, Enemy = "tuskroot", EnemyLevel = 85 },
            };
            int rowHeight = heights.Max();
            var sheet = new Texture2D(width * heights.Length, rowHeight * pairs.Length, TextureFormat.RGBA32, false);
            var clear = Enumerable.Repeat(new Color32(24, 24, 28, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(clear);
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<BattleScreen>(true)).Single();
                Canvas canvas = screen.GetComponent<Canvas>();
                Camera camera = canvas.worldCamera;
                camera.scene = scene;
                var stage = screen.GetComponent<BattleStageLayout>();
                var scaler = canvas.GetComponent<CanvasScaler>();
                if (candidate != null)
                {
                    var settings = new SerializedObject(stage);
                    settings.FindProperty("_referencePlayerContact").vector2Value = new Vector2(candidate[0], candidate[1]);
                    settings.FindProperty("_referenceEnemyContact").vector2Value = new Vector2(candidate[2], candidate[3]);
                    foreach (string name in new[] { "_nearCompanionSize" })
                        settings.FindProperty(name).vector2Value *= candidate[4];
                    foreach (string name in new[] { "_farCompanionSize", "_waterFarCompanionSize" })
                        settings.FindProperty(name).vector2Value *= candidate[5];
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
                for (int row = 0; row < pairs.Length; row++)
                for (int column = 0; column < heights.Length; column++)
                {
                    var pair = pairs[row];
                    int height = heights[column];
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/" + pair.World + ".asset");
                    var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(root + "Data/Adventure/Monsters/" + pair.Player + ".asset");
                    var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(root + "Data/Adventure/Monsters/" + pair.Enemy + ".asset");
                    if (map == null || player == null || enemy == null) throw new InvalidOperationException("Missing preview content for " + pair.Player + "/" + pair.Enemy);
                    screen.PreviewBattle(map, enemy, player, false, MonsterGrowth.ExperienceForLevel(pair.PlayerLevel), pair.EnemyLevel);
                    var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    var pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    var previousTarget = camera.targetTexture;
                    var previousActive = RenderTexture.active;
                    float previousAspect = camera.aspect, previousScale = canvas.scaleFactor;
                    bool previousScaler = scaler.enabled;
                    try
                    {
                        if (!target.Create()) throw new InvalidOperationException("Native preview target creation failed.");
                        camera.targetTexture = target; camera.aspect = (float)width / height; scaler.enabled = false;
                        canvas.scaleFactor = Mathf.Sqrt((float)width / scaler.referenceResolution.x * height / scaler.referenceResolution.y);
                        // The first pass settles sprites bound by the preview; only the second is kept.
                        for (int pass = 0; pass < 2; pass++)
                        {
                            Canvas.ForceUpdateCanvases();
                            canvas.GetComponent<PortraitFrame>()?.ApplyLayout();
                            stage.RefreshItemDrawerLayout();
                            foreach (var visual in stage.GetComponentsInChildren<BattleMonsterVisual>(true)) visual.Synchronize();
                            foreach (Text text in canvas.GetComponentsInChildren<Text>()) { text.cachedTextGenerator.Invalidate(); text.SetAllDirty(); }
                            Canvas.ForceUpdateCanvases();
                            if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                            else RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                        }
                        RenderTexture.active = target;
                        pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                        // Rows are drawn top to bottom; Texture2D origin is bottom left.
                        int y = (pairs.Length - 1 - row) * rowHeight + (rowHeight - height);
                        sheet.SetPixels(column * width, y, width, height, pixels.GetPixels());
                    }
                    finally
                    {
                        camera.targetTexture = previousTarget; RenderTexture.active = previousActive;
                        camera.aspect = previousAspect; canvas.scaleFactor = previousScale; scaler.enabled = previousScaler;
                        target.Release(); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(pixels);
                    }
                }
                sheet.Apply();
                File.WriteAllBytes(path, sheet.EncodeToPNG());
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }
    }
}
