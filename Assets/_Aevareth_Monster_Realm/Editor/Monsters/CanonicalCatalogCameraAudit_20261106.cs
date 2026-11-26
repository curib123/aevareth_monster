using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    // Temporary explicit validation helper. Remove after preserving its source and evidence outside Assets.
    public static class CanonicalCatalogCameraAudit_20261106
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string BattlePath = Root + "Scenes/Battle/Battle.unity";
        private static readonly Vector2Int Thumbnail = new Vector2Int(360, 640);

        [Serializable] private sealed class Frame
        {
            public string Monster, Element, Type, Sprite, Image, Error;
            public int Stage, Level, LockedEvolutionStage, PreviewVisualSlot, Width, Height, EnemyPixels, PlayerPixels, EnemyHudPixels, PlayerHudPixels;
            public bool IsolatedPreviewClone, EnemyFlipX, PlayerFlipX;
            public Rect EnemyBounds, PlayerBounds, EnemyHudBounds, PlayerHudBounds;
            public float StageScale;
        }
        [Serializable] private sealed class Evidence
        {
            public string Unity, Session, Scene, SceneShaBefore, SceneShaAfter, Scope;
            public int Families, CatalogForms, FullPortraitFrames, FailedFrames;
            public List<Frame> Frames = new List<Frame>();
            public List<string> Galleries = new List<string>();
        }

        public static void Capture()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an explicit AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Native camera evidence requires graphics; omit -nographics.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_CATALOG_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set AEVARETH_CATALOG_CAPTURE_DIR to a fresh directory outside Assets.");
            output = Path.GetFullPath(output);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Capture evidence must remain outside Assets.");
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Use a fresh empty capture directory.");
            var families = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(monster => monster.Element).ThenBy(monster => monster.Id).ToArray();
            var production = ElementalWorldContent.ReadProductionMonsters();
            var stageCounts = production.ToDictionary(entry => entry.id, entry => entry.finalStage, StringComparer.Ordinal);
            Require(new HashSet<string>(stageCounts.Keys).SetEquals(families.Select(monster => monster.Id)) &&
                families.All(monster => monster.EvolutionFront.Length == stageCounts[monster.Id] &&
                monster.EvolutionFront.All(sprite => sprite != null) && monster.BattlePresentation.Length == stageCounts[monster.Id] &&
                monster.BattlePresentation.All(form => form.IsValid)), "Import all canonical forms and valid presentation metadata first.");
            var sizing = MonsterStageSizing.Load();
            Require(sizing != null && sizing.IsValid(out _), "The original authored MonsterStageSizing must be valid.");
            foreach (var monster in families)
                for (int i = 0; i < monster.EvolutionFront.Length; i++)
                    Require(sizing.TryGetForm(monster.EvolutionFront[i], out MonsterDefinition owner, out int stage) &&
                        owner == monster && stage == i + 1, "Every canonical form must retain its original family/stage sizing mapping.");
            var sourceHashes = families.ToDictionary(monster => AssetDatabase.GetAssetPath(monster), monster => Sha(AssetDatabase.GetAssetPath(monster)));
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var primaryMaps = maps.GroupBy(map => map.Element).ToDictionary(group => group.Key, group => group.First());
            var familyWorlds = production.Where(entry => !string.IsNullOrEmpty(entry.worldId) || !string.IsNullOrEmpty(entry.guardianWorldId))
                .ToDictionary(entry => entry.id, entry => maps.Single(map => map.Id ==
                    (string.IsNullOrEmpty(entry.guardianWorldId) ? entry.worldId : entry.guardianWorldId)));
            int elementCount = families.Where(monster => monster.Type == MonsterType.Common).Select(monster => monster.Element).Distinct().Count();
            Directory.CreateDirectory(output);
            var evidence = new Evidence { Unity = Application.unityVersion, Session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"),
                Scene = BattlePath, SceneShaBefore = Sha(BattlePath), Families = families.Length,
                Scope = "Saved Battle preview scene; all forms on BOTH sides at 360x640; per-element 540x960 and 540x1200. " +
                    "Original SpriteRenderers, camera, HUD, per-stage metadata and sizing. Restricted early forms use disposable definition clones with copied visual arrays; only the clone's locked visual slot is aliased. Type and gameplay lock remain unchanged. " +
                    "Idle camera/pixel/layout evidence; no turns, skills, persistence, Android, device, animation or artistic-quality certification." };
            var scene = EditorSceneManager.OpenPreviewScene(BattlePath);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                Canvas canvas = screen.GetComponent<Canvas>();
                Camera camera = canvas.worldCamera;
                var layout = screen.GetComponent<BattleStageLayout>();
                Require(camera != null && layout != null, "The saved battle camera and stage layout must remain bound.");
                camera.scene = scene;
                Image enemy = Reference<Image>(layout, "_enemyArt"), player = Reference<Image>(layout, "_playerArt");
                BattleMonsterVisual enemyVisual = Reference<BattleMonsterVisual>(layout, "_enemyVisual");
                BattleMonsterVisual playerVisual = Reference<BattleMonsterVisual>(layout, "_playerVisual");
                Require(enemyVisual.Renderer != null && playerVisual.Renderer != null, "Author and SAVE canonical Battle renderers before capture.");
                var enemyHud = Reference<MonsterHealthPanel>(screen, "_enemyHealthPanel");
                var playerHud = Reference<MonsterHealthPanel>(screen, "_playerHealthPanel");
                var representativeElements = new HashSet<MapElement>();
                foreach (MonsterDefinition original in families)
                for (int form = 1; form <= original.EvolutionFront.Length; form++)
                {
                    MonsterDefinition preview = original;
                    int level = Enumerable.Range(1, MonsterGrowth.MaxLevel).FirstOrDefault(value => original.GetEvolutionStage(value) == form);
                    bool clone = level == 0;
                    if (clone)
                    {
                        preview = Object.Instantiate(original);
                        preview.hideFlags = HideFlags.HideAndDontSave;
                        // Keep Guardian classification/lock and its correct HUD badge. Alias only a copied
                        // visual slot on this disposable clone; sprite-keyed sizing still uses the real early form.
                        int lockedSlot = original.GetEvolutionStage(1) - 1;
                        preview.EvolutionFront = (Sprite[])original.EvolutionFront.Clone();
                        preview.BattlePresentation = (MonsterBattlePresentation[])original.BattlePresentation.Clone();
                        preview.EvolutionFront[lockedSlot] = original.EvolutionFront[form - 1];
                        preview.BattlePresentation[lockedSlot] = original.BattlePresentation[form - 1];
                        preview.Front = preview.Back = original.EvolutionFront[form - 1];
                        if (original.EvolutionBack != null && original.EvolutionBack.Length > lockedSlot)
                        {
                            preview.EvolutionBack = (Sprite[])original.EvolutionBack.Clone();
                            preview.EvolutionBack[lockedSlot] = original.EvolutionFront[form - 1];
                        }
                        level = 1;
                    }
                    try
                    {
                        var map = familyWorlds.TryGetValue(original.Id, out var habitat) ? habitat : primaryMaps[original.Element];
                        screen.PreviewBattle(map, preview, preview, true, MonsterGrowth.ExperienceForLevel(level), level);
                        CaptureOne(Thumbnail, "catalog", original, preview, form, level, clone);
                        evidence.CatalogForms++;
                        if (form == original.EvolutionFront.Length && original.Type == MonsterType.Common && representativeElements.Add(original.Element))
                        {
                            CaptureOne(new Vector2Int(540, 960), "portrait", original, preview, form, level, clone);
                            CaptureOne(new Vector2Int(540, 1200), "tall-portrait", original, preview, form, level, clone);
                            evidence.FullPortraitFrames += 2;
                        }
                    }
                    finally { if (clone) Object.DestroyImmediate(preview); }
                    if (evidence.CatalogForms % 10 == 0)
                    {
                        WriteEvidence();
                        Debug.Log("AEVARETH_CATALOG_CAMERA_PROGRESS forms=" + evidence.CatalogForms + " failedFrames=" + evidence.FailedFrames);
                    }
                }
                Require(representativeElements.Count == elementCount, "Full portrait evidence must cover every Common element.");
                foreach (var group in evidence.Frames.Where(frame => frame.Width == Thumbnail.x && string.IsNullOrEmpty(frame.Error)).GroupBy(frame => frame.Element))
                {
                    string gallery = Path.Combine(output, "gallery-" + group.Key + ".png");
                    ContactGallery(group.Select(frame => frame.Image).ToArray(), gallery);
                    evidence.Galleries.Add(gallery);
                }

                void CaptureOne(Vector2Int size, string suffix, MonsterDefinition original, MonsterDefinition preview, int form, int level, bool clone)
                {
                    var frame = new Frame { Monster = original.Id, Element = original.Element.ToString(), Type = original.Type.ToString(), Stage = form, Level = level,
                        LockedEvolutionStage = original.LockedEvolutionStage, PreviewVisualSlot = preview.GetEvolutionStage(level),
                        Sprite = AssetDatabase.GetAssetPath(original.EvolutionFront[form - 1]), Width = size.x, Height = size.y,
                        IsolatedPreviewClone = clone, StageScale = sizing.ForStage(original, form),
                        Image = Path.Combine(output, original.Id + "-stage-" + form + "-" + suffix + ".png") };
                    evidence.Frames.Add(frame);
                    try { RenderFrame(canvas, camera, layout, enemy, player, enemyVisual, playerVisual, enemyHud, playerHud, preview, original.EvolutionFront[form - 1], level, frame); }
                    catch (Exception error) { frame.Error = error.ToString(); evidence.FailedFrames++; Debug.LogWarning("CATALOG_CAMERA_FRAME_FAILED " + original.Id + "/" + form + ": " + error.Message); }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                evidence.SceneShaAfter = Sha(BattlePath);
                WriteEvidence();
            }
            Require(evidence.SceneShaBefore == evidence.SceneShaAfter && sourceHashes.All(pair => Sha(pair.Key) == pair.Value), "Capture changed a production scene or definition file.");
            Require(evidence.CatalogForms == stageCounts.Values.Sum() && evidence.FullPortraitFrames == elementCount * 2 && evidence.FailedFrames == 0,
                "Native catalog camera validation failed; inspect evidence.json for exact form failures.");
            Debug.Log($"AEVARETH_CATALOG_CAMERA_CAPTURE_PASSED forms={evidence.CatalogForms} sides={evidence.CatalogForms * 2} fullPortraitFrames={evidence.FullPortraitFrames} output={output}");
            void WriteEvidence() => File.WriteAllText(Path.Combine(output, "evidence.json"), JsonUtility.ToJson(evidence, true));
        }

        private static void RenderFrame(Canvas canvas, Camera camera, BattleStageLayout layout, Image enemy, Image player,
            BattleMonsterVisual enemyVisual, BattleMonsterVisual playerVisual, MonsterHealthPanel enemyHud, MonsterHealthPanel playerHud,
            MonsterDefinition preview, Sprite sprite, int level, Frame frame)
        {
            var scaler = canvas.GetComponent<CanvasScaler>();
            bool oldScaler = scaler.enabled;
            float oldScale = canvas.scaleFactor, oldAspect = camera.aspect;
            int oldMask = camera.cullingMask, enemyLayer = enemyVisual.Renderer.gameObject.layer, playerLayer = playerVisual.Renderer.gameObject.layer;
            RenderTexture oldTarget = camera.targetTexture, oldActive = RenderTexture.active;
            var target = new RenderTexture(frame.Width, frame.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var readback = new Texture2D(frame.Width, frame.Height, TextureFormat.RGBA32, false);
            try
            {
                Require(target.Create(), "Render target creation failed.");
                Require(!canvas.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Any(item => item.gameObject != enemyVisual.Renderer.gameObject && item.gameObject != playerVisual.Renderer.gameObject &&
                        (item.gameObject.layer == 30 || item.gameObject.layer == 31)), "Pixel isolation needs otherwise empty temporary layers 30 and 31.");
                enemyVisual.Renderer.gameObject.layer = 30; playerVisual.Renderer.gameObject.layer = 31;
                camera.cullingMask = oldMask | (1 << 30) | (1 << 31);
                camera.targetTexture = target; camera.aspect = frame.Width / (float)frame.Height;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(frame.Width / scaler.referenceResolution.x * frame.Height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases(); canvas.GetComponent<PortraitFrame>()?.ApplyLayout(); layout.RefreshItemDrawerLayout();
                foreach (Text text in canvas.GetComponentsInChildren<Text>()) { text.cachedTextGenerator.Invalidate(); text.SetAllDirty(); }
                Canvas.ForceUpdateCanvases(); enemyVisual.Synchronize(); playerVisual.Synchronize();
                Require(enemy.sprite == sprite && player.sprite == sprite && enemyVisual.Renderer.sprite == sprite && playerVisual.Renderer.sprite == sprite,
                    "Saved canonical SpriteRenderers must actually bind this exact form on both sides.");
                Require(enemyVisual.Renderer.enabled && playerVisual.Renderer.enabled, "Both canonical renderers must be enabled.");
                frame.EnemyFlipX = enemyVisual.Renderer.flipX; frame.PlayerFlipX = playerVisual.Renderer.flipX;
                Require(frame.EnemyFlipX == preview.ShouldFlipForLevel(level, false) && frame.PlayerFlipX == preview.ShouldFlipForLevel(level, true) &&
                    !enemyVisual.Renderer.flipY && !playerVisual.Renderer.flipY && enemy.rectTransform.localScale.x > 0 && player.rectTransform.localScale.x > 0,
                    "Facing must be canonical SpriteRenderer.flipX, without negative UI scale or vertical flip.");
                var sizing = MonsterStageSizing.Load();
                Rect visible = sizing.VisibleBounds(sprite, new Rect(0, 0, 1, 1));
                frame.EnemyBounds = Project(camera, enemy.rectTransform, visible, enemyVisual);
                frame.PlayerBounds = Project(camera, player.rectTransform, visible, playerVisual);
                frame.EnemyHudBounds = Project(camera, (RectTransform)enemyHud.transform, new Rect(0, 0, 1, 1));
                frame.PlayerHudBounds = Project(camera, (RectTransform)playerHud.transform, new Rect(0, 0, 1, 1));
                foreach (Rect bounds in new[] { frame.EnemyBounds, frame.PlayerBounds, frame.EnemyHudBounds, frame.PlayerHudBounds })
                    Require(bounds.width > 0 && bounds.height > 0 && bounds.xMin >= -.005f && bounds.yMin >= -.005f && bounds.xMax <= 1.005f && bounds.yMax <= 1.005f,
                        "Visible silhouette or health HUD is cropped outside the portrait camera.");
                foreach (MonsterHealthPanel hud in new[] { enemyHud, playerHud })
                    foreach (Text text in new[] { hud.NameLabel, hud.LevelLabel, hud.HealthLabel })
                        Require(text != null && text.isActiveAndEnabled && text.color.a > .01f && !string.IsNullOrWhiteSpace(text.text) && text.cachedTextGenerator.vertexCount > 0,
                            "Authored name, level and HP labels must have visible generated geometry.");
                Color32[] full = Read();
                File.WriteAllBytes(frame.Image, readback.EncodeToPNG());
                camera.cullingMask &= ~(1 << 30);
                frame.EnemyPixels = Changed(full, Read(), frame.EnemyBounds);
                camera.cullingMask |= 1 << 30; camera.cullingMask &= ~(1 << 31);
                frame.PlayerPixels = Changed(full, Read(), frame.PlayerBounds);
                camera.cullingMask |= 1 << 31;
                enemyHud.gameObject.SetActive(false); playerHud.gameObject.SetActive(false);
                Color32[] noHud = Read();
                frame.EnemyHudPixels = Changed(full, noHud, frame.EnemyHudBounds);
                frame.PlayerHudPixels = Changed(full, noHud, frame.PlayerHudBounds);
                enemyHud.gameObject.SetActive(true); playerHud.gameObject.SetActive(true);
                Require(frame.EnemyPixels > 24 && frame.PlayerPixels > 24, "Each real SpriteRenderer must change actual camera pixels.");
                Require(frame.EnemyHudPixels > 16 && frame.PlayerHudPixels > 16, "Both authored health HUD panels must actually change camera pixels.");

                Color32[] Read()
                {
                    Canvas.ForceUpdateCanvases();
                    if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                    else RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, frame.Width, frame.Height), 0, 0); readback.Apply();
                    return readback.GetPixels32();
                }
                int Changed(Color32[] baseline, Color32[] candidate, Rect viewport)
                {
                    int count = 0, x0 = Mathf.Clamp(Mathf.FloorToInt(viewport.xMin * frame.Width), 0, frame.Width - 1),
                        x1 = Mathf.Clamp(Mathf.CeilToInt(viewport.xMax * frame.Width), 1, frame.Width),
                        y0 = Mathf.Clamp(Mathf.FloorToInt(viewport.yMin * frame.Height), 0, frame.Height - 1),
                        y1 = Mathf.Clamp(Mathf.CeilToInt(viewport.yMax * frame.Height), 1, frame.Height);
                    for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
                    { var a = baseline[y * frame.Width + x]; var b = candidate[y * frame.Width + x]; if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 6) count++; }
                    return count;
                }
            }
            finally
            {
                enemyVisual.Synchronize(); playerVisual.Synchronize(); enemyHud.gameObject.SetActive(true); playerHud.gameObject.SetActive(true);
                camera.cullingMask = oldMask; enemyVisual.Renderer.gameObject.layer = enemyLayer; playerVisual.Renderer.gameObject.layer = playerLayer;
                RenderTexture.active = oldActive; camera.targetTexture = oldTarget; camera.aspect = oldAspect;
                canvas.scaleFactor = oldScale; scaler.enabled = oldScaler;
                target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(readback);
            }
        }

        private static Rect Project(Camera camera, RectTransform rect, Rect normalized, BattleMonsterVisual visual = null)
        {
            Vector2 lower = Vector2.one * float.PositiveInfinity, upper = Vector2.one * float.NegativeInfinity;
            foreach (Vector2 point in new[] { normalized.min, normalized.max, new Vector2(normalized.xMin, normalized.yMax), new Vector2(normalized.xMax, normalized.yMin) })
            {
                Vector2 facing = visual != null ? visual.FacingPoint(point) : point;
                Vector3 local = rect.rect.min + Vector2.Scale(facing, rect.rect.size);
                Vector3 projected = camera.WorldToViewportPoint(rect.TransformPoint(local));
                Require(projected.z > 0, "Visible geometry must be in front of the saved camera.");
                lower = Vector2.Min(lower, projected); upper = Vector2.Max(upper, projected);
            }
            return Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y);
        }

        private static void ContactGallery(string[] paths, string output)
        {
            int columns = Math.Min(8, paths.Length);
            while (((paths.Length + columns - 1) / columns) * Thumbnail.y <= columns * Thumbnail.x) columns--;
            int rows = (paths.Length + columns - 1) / columns, width = columns * Thumbnail.x, height = rows * Thumbnail.y;
            Require(height > width, "Contact galleries remain portrait.");
            var sheet = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[width * height];
                for (int i = 0; i < paths.Length; i++)
                {
                    var frame = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        Require(frame.LoadImage(File.ReadAllBytes(paths[i]), false) && frame.width == Thumbnail.x && frame.height == Thumbnail.y, "Gallery requires native thumbnail captures.");
                        Color32[] source = frame.GetPixels32();
                        int x = i % columns * Thumbnail.x, y = (rows - 1 - i / columns) * Thumbnail.y;
                        for (int row = 0; row < Thumbnail.y; row++) Array.Copy(source, row * Thumbnail.x, pixels, (y + row) * width + x, Thumbnail.x);
                    }
                    finally { Object.DestroyImmediate(frame); }
                }
                sheet.SetPixels32(pixels); sheet.Apply(); File.WriteAllBytes(output, sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); }
        }
        private static T Reference<T>(Object owner, string field) where T : Object =>
            new SerializedObject(owner).FindProperty(field)?.objectReferenceValue as T ?? throw new InvalidOperationException("Missing saved binding: " + field);
        private static string Sha(string path) { using (var algorithm = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
