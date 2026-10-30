using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicitly repairs derived monster crops and framing with protected validation storage.</summary>
    public static class MonsterPresentationBoundsBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Art = Root + "Art/Monsters/";
        [Serializable] private sealed class SpriteSource { public string Path, Name; }
        [Serializable] private sealed class CropChange { public string Path, Sprite; public Rect Before, After; public string[] Identities; }
        [Serializable] private sealed class Receipt
        {
            public int ActiveViews, MeasuredSprites, UpdatedBindings;
            public bool IdentitiesPreserved;
            public CropChange[] Crops;
            public string[] UpdatedFiles;
        }

        [MenuItem("Tools/Aevareth/Monsters/Refresh Artwork Framing (Validation Only)")]
        public static void Refresh()
        {
            string output = Guard();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var files = new HashSet<string>(StringComparer.Ordinal);
            var crops = new List<CropChange>();
            var cache = new Dictionary<string, Rect>(StringComparer.Ordinal);
            int bindings = 0;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var sources = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                    .SelectMany(m => new[] { m.Front, m.Back }.Concat(m.EvolutionFront).Concat(m.EvolutionBack))
                    .Where(s => s != null).Distinct()
                    .Select(s => new SpriteSource { Path = AssetDatabase.GetAssetPath(s), Name = s.name }).ToArray();
                if (sources.Any(s => !s.Path.StartsWith(Art, StringComparison.Ordinal)))
                    throw new InvalidOperationException("Monster views must retain their canonical source files.");
                var factories = new SpriteDataProviderFactories(); factories.Init();
                foreach (var group in sources.GroupBy(s => s.Path))
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(group.Key);
                    var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                    provider.InitSpriteEditorDataProvider();
                    var rects = provider.GetSpriteRects();
                    var changes = new List<CropChange>();
                    Rect visible = SourceAlphaBounds(group.Key);
                    foreach (var source in group)
                    {
                        var rect = rects.Single(r => r.name == source.Name);
                        Rect expanded = Rect.MinMaxRect(Mathf.Min(rect.rect.xMin, visible.xMin), Mathf.Min(rect.rect.yMin, visible.yMin),
                            Mathf.Max(rect.rect.xMax, visible.xMax), Mathf.Max(rect.rect.yMax, visible.yMax));
                        if (rect.rect == expanded) continue;
                        changes.Add(new CropChange { Path = group.Key, Sprite = source.Name, Before = rect.rect, After = expanded });
                        rect.rect = expanded;
                    }
                    if (changes.Count == 0) continue;
                    string[] identities = Identities(group.Key, provider);
                    Backup(group.Key + ".meta", output);
                    // Writing complete SpriteRects also normalizes unrelated pivots and the root sprite ID.
                    var fields = new SerializedObject(importer);
                    var entries = fields.FindProperty("m_SpriteSheet.m_Sprites");
                    foreach (var change in changes)
                    {
                        bool found = false;
                        for (int i = 0; i < entries.arraySize; i++)
                        {
                            var entry = entries.GetArrayElementAtIndex(i);
                            if (entry.FindPropertyRelative("m_Name").stringValue != change.Sprite) continue;
                            entry.FindPropertyRelative("m_Rect").rectValue = change.After; found = true; break;
                        }
                        if (!found) throw new InvalidOperationException("Missing retained sprite: " + change.Sprite);
                    }
                    fields.ApplyModifiedPropertiesWithoutUndo(); importer.SaveAndReimport();
                    var after = factories.GetSpriteEditorDataProviderFromObject(AssetImporter.GetAtPath(group.Key));
                    after.InitSpriteEditorDataProvider();
                    if (!identities.SequenceEqual(Identities(group.Key, after)))
                        throw new InvalidOperationException("Sprite identities changed during crop repair: " + group.Key);
                    foreach (var change in changes) { change.Identities = identities; crops.Add(change); }
                    files.Add(group.Key + ".meta");
                }

                var theme = AssetDatabase.LoadAssetAtPath<Aevareth.UI.CommerceUiTheme>(Root + "Resources/Aevareth/UI/CommerceUiTheme.asset");
                Backup(AssetDatabase.GetAssetPath(theme), output);
                int themed = Update(theme, "MonsterSprites", "MonsterVisibleRects", cache);
                if (themed > 0) { AssetDatabase.SaveAssetIfDirty(theme); files.Add(AssetDatabase.GetAssetPath(theme)); bindings += themed; }
                foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath))
                {
                    if (!File.ReadAllText(path).Contains("_visibleRects:")) continue;
                    Backup(path, output);
                    var prefab = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        int updated = UpdateTree(prefab, cache);
                        if (updated > 0) { PrefabUtility.SaveAsPrefabAsset(prefab, path); files.Add(path); bindings += updated; }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(prefab); }
                }
                foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath))
                {
                    if (!File.ReadAllText(path).Contains("_visibleRects:")) continue;
                    Backup(path, output);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    int updated = scene.GetRootGameObjects().Sum(g => UpdateTree(g, cache));
                    if (updated > 0) { EditorSceneManager.SaveScene(scene); files.Add(path); bindings += updated; }
                }
                File.WriteAllText(Path.Combine(output, "monster-framing.json"), JsonUtility.ToJson(new Receipt {
                    ActiveViews = sources.Length, MeasuredSprites = cache.Count, UpdatedBindings = bindings,
                    IdentitiesPreserved = true, Crops = crops.ToArray(), UpdatedFiles = files.OrderBy(p => p, StringComparer.Ordinal).ToArray()
                }, true));
                Debug.Log("MONSTER_FRAMING_REPAIRED views=" + sources.Length + " crops=" + crops.Count + " bindings=" + bindings);
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

        private static string Guard()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd(Path.DirectorySeparatorChar);
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                (!JourneySavePaths.IsTestSession &&
                 (project.Equals(Path.GetFullPath("C:/Users/studi/aevareth_monster"), StringComparison.OrdinalIgnoreCase) ||
                  PlayerSettings.companyName != "CodexValidation" || PlayerSettings.productName != "AevarethExplorationValidated")))
                throw new InvalidOperationException("Refresh monster framing only while idle with protected validation storage.");
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve the modified scene before authoring.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_MONSTER_FRAMING_OUTPUT");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set external AEVARETH_MONSTER_FRAMING_OUTPUT.");
            output = Path.GetFullPath(output);
            if ((output + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                (output + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath("C:/Users/studi/aevareth_monster/Assets") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(output, "monster-framing.json"))) throw new InvalidOperationException("Use a fresh evidence directory outside Assets.");
            Directory.CreateDirectory(output); return output;
        }

        private static void Backup(string path, string output)
        {
            string target = Path.Combine(output, "before", path);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            if (!File.Exists(target)) File.Copy(path, target);
        }

        private static string[] Identities(string path, ISpriteEditorDataProvider provider)
        {
            var identities = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Select(s => {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(s, out string guid, out long id); return s.name + "=" + guid + ":" + id;
            }).Concat(provider.GetSpriteRects().Select(r => r.name + ".spriteID=" + r.spriteID));
            return identities.OrderBy(s => s, StringComparer.Ordinal).ToArray();
        }

        private static Rect SourceAlphaBounds(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path), false)) throw new InvalidOperationException("Cannot decode " + path);
                Color32[] pixels = texture.GetPixels32(); int left = texture.width, right = -1, bottom = texture.height, top = -1;
                for (int y = 0; y < texture.height; y++) for (int x = 0; x < texture.width; x++)
                {
                    if (pixels[y * texture.width + x].a < 32) continue;
                    left = Mathf.Min(left, x); right = Mathf.Max(right, x); bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y);
                }
                if (right < left) throw new InvalidOperationException("Monster artwork is empty: " + path);
                return Rect.MinMaxRect(left, bottom, right + 1, top + 1);
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static int UpdateTree(GameObject root, Dictionary<string, Rect> cache)
        {
            int updated = 0;
            foreach (var owner in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (owner == null) continue;
                var fields = new SerializedObject(owner);
                if (fields.FindProperty("_visibleRects") == null) continue;
                updated += Update(owner, fields.FindProperty("_sprites") != null ? "_sprites" : "_groundSprites", "_visibleRects", cache);
            }
            return updated;
        }

        private static int Update(Object owner, string spriteField, string rectField, Dictionary<string, Rect> cache)
        {
            var fields = new SerializedObject(owner);
            var sprites = fields.FindProperty(spriteField); var rects = fields.FindProperty(rectField);
            if (sprites == null || rects == null || sprites.arraySize != rects.arraySize)
                throw new InvalidOperationException("Unpaired authored sprite bounds: " + owner.name);
            int updated = 0;
            for (int i = 0; i < sprites.arraySize; i++)
            {
                var sprite = sprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                if (sprite == null || !AssetDatabase.GetAssetPath(sprite).StartsWith(Art, StringComparison.Ordinal)) continue;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id);
                string key = guid + ":" + id;
                if (!cache.TryGetValue(key, out Rect visible)) { visible = FantasyUiStyle.VisibleRect(sprite); cache.Add(key, visible); }
                if (rects.GetArrayElementAtIndex(i).rectValue == visible) continue;
                rects.GetArrayElementAtIndex(i).rectValue = visible; updated++;
            }
            if (updated > 0) fields.ApplyModifiedPropertiesWithoutUndo();
            return updated;
        }
    }
}
