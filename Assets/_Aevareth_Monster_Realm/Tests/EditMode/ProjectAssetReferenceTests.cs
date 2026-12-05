using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ProjectAssetReferenceTests
    {
        private const int AssetBatchSize = 128;

        [Test]
        public void SavedScenesAndPrefabsHaveNoMissingScripts()
        {
            var missing = new List<string>();
            int loaded = 0;
            foreach (string path in Directory.GetFiles("Assets/_Aevareth_Monster_Realm", "*.prefab", SearchOption.AllDirectories))
            {
                CheckScripts(AssetDatabase.LoadAssetAtPath<GameObject>(path), path, missing);
                if (++loaded % AssetBatchSize == 0) EditorUtility.UnloadUnusedAssetsImmediate();
            }
            foreach (string path in Directory.GetFiles("Assets/_Aevareth_Monster_Realm", "*.unity", SearchOption.AllDirectories))
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach (var root in scene.GetRootGameObjects()) CheckScripts(root, path, missing);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            Assert.That(missing, Is.Empty, string.Join("\n", missing.Take(30)));
        }

        private static void CheckScripts(GameObject root, string path, List<string> missing)
        {
            Assert.That(root, Is.Not.Null, path);
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) != 0)
                    missing.Add(path + " -> " + child.name);
        }

        [Test]
        public void SavedGameAssetsResolveTheirSerializedReferences()
        {
            var extensions = new HashSet<string> { ".unity", ".prefab", ".asset", ".mat", ".anim", ".controller", ".overrideController" };
            var expression = new Regex(@"\{fileID:\s*(-?\d+),\s*guid:\s*([a-fA-F0-9]{32}),\s*type:\s*\d+\}");
            var missing = new List<string>();
            var resolved = new Dictionary<string, HashSet<long>>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in Directory.GetFiles("Assets/_Aevareth_Monster_Realm", "*", SearchOption.AllDirectories))
            {
                if (!extensions.Contains(Path.GetExtension(path))) continue;
                string text = File.ReadAllText(path);
                var local = new HashSet<long>(Regex.Matches(text, @"(?m)^--- !u!\d+ &(-?\d+)")
                    .Cast<Match>().Select(match => long.Parse(match.Groups[1].Value)));
                foreach (Match match in Regex.Matches(text, @"\{fileID:\s*(-?\d+)\}"))
                {
                    long id = long.Parse(match.Groups[1].Value);
                    if (id != 0 && !local.Contains(id)) missing.Add(path.Replace('\\', '/') + " -> local:" + id);
                }
                foreach (Match match in expression.Matches(text))
                {
                    long fileId = long.Parse(match.Groups[1].Value);
                    string guid = match.Groups[2].Value;
                    if (fileId == 0) continue;
                    if (guid.StartsWith("0000000000000000", StringComparison.Ordinal)) continue;
                    if (!resolved.TryGetValue(guid, out var identifiers))
                    {
                        string asset = AssetDatabase.GUIDToAssetPath(guid);
                        identifiers = LocalIdentifiers(asset);
                        resolved.Add(guid, identifiers);
                        // The GUID cache stores IDs only. Release the staging textures and imported objects before loading the next batch.
                        if (resolved.Count % AssetBatchSize == 0) EditorUtility.UnloadUnusedAssetsImmediate();
                    }
                    if (!identifiers.Contains(fileId)) missing.Add(path.Replace('\\', '/') + " -> " + guid + ":" + fileId);
                }
            }
            TestContext.WriteLine("Registered packages: " + string.Join(", ", UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Select(package => package.name)));
            TestContext.WriteLine("Serialized GUIDs: " + resolved.Count + "; unresolved references: " + missing.Count);
            Assert.That(missing, Is.Empty, string.Join("\n", missing.Distinct().Take(30)));
        }

        private static HashSet<long> LocalIdentifiers(string path)
        {
            var identifiers = new HashSet<long>();
            if (string.IsNullOrEmpty(path)) return identifiers;
            var main = AssetDatabase.LoadMainAssetAtPath(path);
            if (main == null) return identifiers;
            // Unity's m_SourcePrefab points to the prefab asset with this reserved ID,
            // independently of its root GameObject's serialized document ID.
            if (main is GameObject && PrefabUtility.GetPrefabAssetType(main) != PrefabAssetType.NotAPrefab)
                identifiers.Add(100100000);
            // Native import IDs matter for sliced sprites: a valid texture GUID alone
            // cannot prove an animation or renderer still points to an existing slice.
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset != null && (!(asset is MonoScript script) || script.GetClass() != null) &&
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string _, out long id)) identifiers.Add(id);
            string extension = Path.GetExtension(path);
            if (extension == ".unity" || extension == ".prefab" || extension == ".asset" ||
                extension == ".anim" || extension == ".controller" || extension == ".overrideController")
                foreach (Match match in Regex.Matches(File.ReadAllText(path), @"(?m)^--- !u!\d+ &(-?\d+)"))
                    identifiers.Add(long.Parse(match.Groups[1].Value));
            return identifiers;
        }
    }
}
