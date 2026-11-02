using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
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

        [MenuItem("Tools/Aevareth/Monsters/Append Monster Presentation Bounds")]
        public static void AppendMonsterPresentationBounds()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));

            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            if (monsters.Length < 80 || monsters.Any(m => m == null || m.Front == null || m.Back == null ||
                m.EvolutionFront == null || m.EvolutionBack == null || m.EvolutionFront.Any(s => s == null) || m.EvolutionBack.Any(s => s == null)))
                throw new InvalidOperationException("The complete imported monster catalog is required.");
            var front = monsters.SelectMany(m => new[] { m.Front }.Concat(m.EvolutionFront)).Distinct().ToArray();
            var both = front.Concat(monsters.SelectMany(m => new[] { m.Back }.Concat(m.EvolutionBack))).Distinct().ToArray();
            string[] scenes = { Root + "Scenes/Home/Home.unity", Root + "Scenes/World Map/World Map.unity", Root + "Scenes/Battle/Battle.unity" };
            string[] prefabs = { Root + "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab", Root + "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab" };
            string themePath = Root + "Resources/Aevareth/UI/CommerceUiTheme.asset";
            var theme = AssetDatabase.LoadAssetAtPath<Aevareth.UI.CommerceUiTheme>(themePath);
            if (theme == null || EditorUtility.IsDirty(theme) || scenes.Any(path => SceneManager.GetSceneByPath(path).isLoaded) ||
                prefabs.Any(path => AssetDatabase.LoadAssetAtPath<GameObject>(path) == null || EditorUtility.IsDirty(AssetDatabase.LoadAssetAtPath<GameObject>(path))))
                throw new InvalidOperationException("Close the target scenes and save the existing theme and prefabs before authoring.");

            string[] paths = scenes.Concat(prefabs).Concat(new[] { themePath }).ToArray();
            var backups = paths.ToDictionary(path => path, File.ReadAllBytes, StringComparer.Ordinal);
            string backup = Path.Combine("docs/gpt-plans/monster-authoring-backups", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + "-presentation-bounds");
            foreach (string path in paths) Backup(path, backup);
            var measured = new Dictionary<Sprite, Rect>();
            var opened = new List<Scene>();
            try
            {
                if (Append(theme, "MonsterSprites", "MonsterVisibleRects", both, measured) > 0) AssetDatabase.SaveAssetIfDirty(theme);
                foreach (string path in prefabs)
                {
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        var panels = root.GetComponentsInChildren<Aevareth.UI.MonsterCardPanel>(true);
                        if (panels.Length != 1) throw new InvalidOperationException("Expected one authored card in " + path);
                        if (Append(panels[0], "_sprites", "_visibleRects", both, measured) > 0 && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                            throw new InvalidOperationException("Could not save " + path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
                foreach (string path in scenes)
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened.Add(scene);
                    var roots = scene.GetRootGameObjects();
                    var codices = roots.SelectMany(r => r.GetComponentsInChildren<Aevareth.UI.MonsterCodexView>(true)).ToArray();
                    var hubs = roots.SelectMany(r => r.GetComponentsInChildren<Aevareth.UI.HomeHubScreen>(true)).ToArray();
                    var stages = roots.SelectMany(r => r.GetComponentsInChildren<Aevareth.UI.BattleStageLayout>(true)).ToArray();
                    var cards = roots.SelectMany(r => r.GetComponentsInChildren<Aevareth.UI.MonsterCardPanel>(true)).ToArray();
                    var restPanels = roots.SelectMany(r => r.GetComponentsInChildren<Aevareth.UI.MonsterRestCard>(true))
                        .Select(r => new SerializedObject(r).FindProperty("_panel").objectReferenceValue as Aevareth.UI.MonsterCardPanel).ToArray();
                    bool home = path == scenes[0], world = path == scenes[1];
                    if (codices.Length != (home || world ? 1 : 0) || hubs.Length != (home ? 1 : 0) ||
                        stages.Length != (home || world ? 0 : 1) || (home && (restPanels.Length != 1 || restPanels[0] == null)) ||
                        ((home || world) && cards.Length < 1))
                        throw new InvalidOperationException("Unexpected monster presentation owners in " + path);
                    int changed = 0;
                    foreach (var owner in codices.Cast<UnityEngine.Object>().Concat(hubs).Concat(stages))
                        changed += Append(owner, "_sprites", "_visibleRects", both, measured);
                    foreach (var card in cards)
                        changed += Append(card, "_sprites", "_visibleRects", restPanels.Contains(card) ? both : front, measured);
                    if (changed > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
                    }
                    EditorSceneManager.CloseScene(scene, true); opened.Remove(scene);
                }
                // Loading prefabs can change unrelated presentation fields through edit-time callbacks.
                var merged = paths.ToDictionary(path => path,
                    path => MergeAuthoredBounds(backups[path], File.ReadAllBytes(path)), StringComparer.Ordinal);
                foreach (string path in paths) File.WriteAllBytes(path, merged[path]);
                foreach (string path in paths)
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
            catch
            {
                foreach (var scene in opened.AsEnumerable().Reverse()) if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                foreach (var pair in backups) File.WriteAllBytes(pair.Key, pair.Value);
                EditorUtility.ClearDirty(theme);
                foreach (string path in paths) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                throw;
            }
            Debug.Log("Appended missing monster presentation bounds. Recovery snapshot: " + backup);
        }

        private static byte[] MergeAuthoredBounds(byte[] beforeBytes, byte[] authoredBytes)
        {
            var utf8 = new UTF8Encoding(false, true);
            string before = utf8.GetString(beforeBytes), authored = utf8.GetString(authoredBytes);
            var documentPattern = new Regex(@"(?m)^--- !u!(\d+) &(-?\d+)(?: stripped)?\r?\n");
            var fieldPattern = new Regex(@"(?m)^  (_sprites|_visibleRects|MonsterSprites|MonsterVisibleRects):[ \t]*\r?\n((?:(?!^  [A-Za-z_]\w*:|^--- )[^\r\n]*(?:\r?\n|\z))*)");
            var oldHeaders = documentPattern.Matches(before).Cast<Match>().ToArray();
            var newHeaders = documentPattern.Matches(authored).Cast<Match>().ToArray();
            if (oldHeaders.Length == 0 || oldHeaders.Length != newHeaders.Length)
                throw new InvalidOperationException("The authored asset changed its Unity documents.");
            string Key(Match header) => header.Groups[1].Value + ":" + header.Groups[2].Value;
            var newDocs = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < newHeaders.Length; i++)
            {
                int end = i + 1 < newHeaders.Length ? newHeaders[i + 1].Index : authored.Length;
                if (!newDocs.TryAdd(Key(newHeaders[i]), authored.Substring(newHeaders[i].Index, end - newHeaders[i].Index)))
                    throw new InvalidOperationException("The authored asset contains duplicate Unity document identities.");
            }
            var result = new StringBuilder(before.Substring(0, oldHeaders[0].Index));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < oldHeaders.Length; i++)
            {
                int end = i + 1 < oldHeaders.Length ? oldHeaders[i + 1].Index : before.Length;
                string key = Key(oldHeaders[i]);
                if (!seen.Add(key) || !newDocs.TryGetValue(key, out string newDoc))
                    throw new InvalidOperationException("The authored asset changed its Unity document identities.");
                string oldDoc = before.Substring(oldHeaders[i].Index, end - oldHeaders[i].Index);
                var oldFields = fieldPattern.Matches(oldDoc).Cast<Match>().ToDictionary(m => m.Groups[1].Value, StringComparer.Ordinal);
                var newFields = fieldPattern.Matches(newDoc).Cast<Match>().ToDictionary(m => m.Groups[1].Value, StringComparer.Ordinal);
                if (!oldFields.Keys.OrderBy(k => k).SequenceEqual(newFields.Keys.OrderBy(k => k)))
                    throw new InvalidOperationException("The authored framing fields changed in document " + key);
                var replacements = new List<(int index, int length, string value)>();
                foreach (var pair in new[] { (sprite: "_sprites", rect: "_visibleRects"), (sprite: "MonsterSprites", rect: "MonsterVisibleRects") })
                {
                    if (!oldFields.ContainsKey(pair.sprite) && !oldFields.ContainsKey(pair.rect)) continue;
                    if (!oldFields.ContainsKey(pair.sprite) || !oldFields.ContainsKey(pair.rect))
                        throw new InvalidOperationException("Unpaired framing fields in document " + key);
                    foreach (var fields in new[] { oldFields, newFields })
                        if (Regex.Matches(fields[pair.sprite].Groups[2].Value, @"(?m)^  - ").Count !=
                            Regex.Matches(fields[pair.rect].Groups[2].Value, @"(?m)^  - ").Count)
                            throw new InvalidOperationException("Unpaired framing entries in document " + key);
                    foreach (string field in new[] { pair.sprite, pair.rect })
                    {
                        Group old = oldFields[field].Groups[2]; string value = newFields[field].Groups[2].Value;
                        if (!value.StartsWith(old.Value, StringComparison.Ordinal))
                            throw new InvalidOperationException("Existing framing changed in document " + key);
                        if (value != old.Value) replacements.Add((old.Index, old.Length, value));
                    }
                }
                foreach (var change in replacements.OrderByDescending(change => change.index))
                    oldDoc = oldDoc.Remove(change.index, change.length).Insert(change.index, change.value);
                result.Append(oldDoc);
            }
            return utf8.GetBytes(result.ToString());
        }

        private static int Append(Object owner, string spriteField, string rectField, Sprite[] desired, Dictionary<Sprite, Rect> measured)
        {
            var fields = new SerializedObject(owner);
            var sprites = fields.FindProperty(spriteField); var rects = fields.FindProperty(rectField);
            if (sprites == null || rects == null || sprites.arraySize != rects.arraySize)
                throw new InvalidOperationException("Unpaired authored sprite bounds: " + owner.name);
            var known = new HashSet<Sprite>();
            for (int i = 0; i < sprites.arraySize; i++)
            {
                var sprite = sprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                if (sprite == null || !known.Add(sprite)) throw new InvalidOperationException("Missing or duplicated authored sprite: " + owner.name);
            }
            int count = 0;
            foreach (var sprite in desired)
            {
                if (!known.Add(sprite)) continue;
                if (!measured.TryGetValue(sprite, out Rect rect)) measured.Add(sprite, rect = FantasyUiStyle.VisibleRect(sprite));
                int index = sprites.arraySize;
                sprites.InsertArrayElementAtIndex(index); rects.InsertArrayElementAtIndex(index);
                sprites.GetArrayElementAtIndex(index).objectReferenceValue = sprite;
                rects.GetArrayElementAtIndex(index).rectValue = rect;
                count++;
            }
            if (count > 0)
            {
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (owner is Component component) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
            return count;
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
