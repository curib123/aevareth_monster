using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Explicit source-only migration; never authors or saves scenes, prefabs or gameplay data.</summary>
    public static class ProjectFolderOrganizer
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string ManifestPath = Root + "/Editor/Organization/folder-organization.json";
        private const string ObsoleteLabel = "aevareth-obsolete";

        [Serializable] private sealed class Manifest
        {
            public Route[] routes = Array.Empty<Route>();
            public Retirement[] obsolete = Array.Empty<Retirement>();
        }

        [Serializable] private sealed class Route
        {
            public string sourceFolder = "", destinationFolder = "";
            public string[] owners = Array.Empty<string>();
        }

        [Serializable] private sealed class Retirement
        {
            public string asset = "", guid = "", replacement = "", reason = "", retainedFor = "";
        }

        [MenuItem("Tools/Aevareth/Project/Organize Folders")]
        public static void Organize()
        {
            Guard();
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            var sources = new List<string>();
            var destinations = new List<string>();
            foreach (string folder in manifest.routes.Select(route => route.sourceFolder).Distinct())
            {
                RequireGamePath(Root + "/" + folder);
                foreach (string source in Directory.GetFiles(Root + "/" + folder, "*.cs").OrderBy(path => path, StringComparer.Ordinal))
                {
                    string owner = Path.GetFileName(source).Split('.')[0];
                    var matches = manifest.routes.Where(route => route.sourceFolder == folder && route.owners.Contains(owner)).ToArray();
                    if (matches.Length != 1)
                        throw new InvalidOperationException("Give each loose script exactly one folder owner: " + source);
                    sources.Add(source.Replace('\\', '/'));
                    destinations.Add(Root + "/" + matches[0].destinationFolder + "/" + Path.GetFileName(source));
                }
            }

            // Check retirement identities and replacements before changing any paths or labels.
            foreach (var entry in manifest.obsolete)
            {
                RequireGamePath(Root + "/" + entry.asset);
                RequireGamePath(Root + "/" + entry.replacement);
                string current = AssetDatabase.GUIDToAssetPath(entry.guid);
                int index = sources.IndexOf(current);
                string projected = index >= 0 ? destinations[index] : current;
                int replacementIndex = destinations.IndexOf(Root + "/" + entry.replacement);
                string replacement = replacementIndex >= 0 ? sources[replacementIndex] : Root + "/" + entry.replacement;
                if (projected != Root + "/" + entry.asset || !File.Exists(current) || !File.Exists(replacement) ||
                    string.IsNullOrWhiteSpace(entry.reason) || string.IsNullOrWhiteSpace(entry.retainedFor))
                    throw new InvalidOperationException("Retirement requires the original GUID, a replacement, reason and retention condition: " + entry.asset);
            }

            MoveAssets(sources.ToArray(), destinations.ToArray());
            foreach (string folder in manifest.routes.Select(route => Root + "/" + route.destinationFolder).Distinct())
                NormalizeFolderCase(folder);
            foreach (var entry in manifest.obsolete)
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(Root + "/" + entry.asset);
                var labels = AssetDatabase.GetLabels(asset);
                if (!labels.Contains(ObsoleteLabel)) AssetDatabase.SetLabels(asset, labels.Concat(new[] { ObsoleteLabel }).ToArray());
            }
            Debug.Log("AEVARETH_FOLDER_ORGANIZATION_COMPLETE: " + sources.Count + " source files moved; " + manifest.obsolete.Length + " retirement entries verified.");
        }

        public static void MoveAssets(string[] sources, string[] destinations)
        {
            Guard();
            if (sources == null || destinations == null || sources.Length != destinations.Length)
                throw new InvalidOperationException("Every source needs one destination.");
            var sourceSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var destinationSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pending = new List<int>();
            for (int i = 0; i < sources.Length; i++)
            {
                RequireGamePath(sources[i]);
                RequireGamePath(destinations[i]);
                if (!sourceSet.Add(sources[i]) || !destinationSet.Add(destinations[i]))
                    throw new InvalidOperationException("Duplicate source or destination in the folder plan.");
                if (!File.Exists(sources[i]))
                    throw new InvalidOperationException("Missing source asset: " + sources[i]);
                if (File.Exists(destinations[i]) || Directory.Exists(destinations[i]) || File.Exists(destinations[i] + ".meta"))
                    throw new InvalidOperationException("Preserve the existing destination: " + destinations[i]);
                if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(sources[i])))
                    throw new InvalidOperationException("Import the source and its original metadata first: " + sources[i]);
                pending.Add(i);
            }
            if (destinations.Any(destination => sourceSet.Contains(destination)))
                throw new InvalidOperationException("A destination cannot also be a source in the same plan.");

            foreach (int index in pending)
                EnsureFolder(Path.GetDirectoryName(destinations[index]).Replace('\\', '/'));
            var moved = new List<int>();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (int index in pending)
                {
                    string error = AssetDatabase.MoveAsset(sources[index], destinations[index]);
                    if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
                    moved.Add(index);
                }
            }
            catch
            {
                for (int i = moved.Count - 1; i >= 0; i--)
                {
                    int index = moved[i];
                    string error = AssetDatabase.MoveAsset(destinations[index], sources[index]);
                    if (!string.IsNullOrEmpty(error)) Debug.LogError("Folder rollback needs attention: " + error);
                }
                throw;
            }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (int index in pending)
                NormalizeFolderCase(Path.GetDirectoryName(destinations[index]).Replace('\\', '/'));
        }

        private static void NormalizeFolderCase(string folder)
        {
            RequireGamePath(folder);
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            if (!Directory.Exists(parent)) return;
            string actual = Directory.GetDirectories(parent).Select(path => path.Replace('\\', '/'))
                .FirstOrDefault(path => string.Equals(path, folder, StringComparison.OrdinalIgnoreCase));
            if (actual == null || actual == folder) return;
            // Unity on Windows can borrow casing from a sibling such as SkillStatus when creating Skills.
            string temporary = AssetDatabase.GenerateUniqueAssetPath(parent + "/__AevarethFolderCase");
            string error = AssetDatabase.MoveAsset(actual, temporary);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            error = AssetDatabase.MoveAsset(temporary, folder);
            if (string.IsNullOrEmpty(error)) return;
            string rollback = AssetDatabase.MoveAsset(temporary, actual);
            if (!string.IsNullOrEmpty(rollback)) Debug.LogError("Folder case rollback needs attention: " + rollback);
            throw new InvalidOperationException(error);
        }

        private static void RequireGamePath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(Root + "/", StringComparison.Ordinal) ||
                path.Contains('\\') || path.Split('/').Any(part => part == ".." || part == "." || part.Length == 0) ||
                path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Keep assets and their metadata inside the game root: " + path);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(folder))))
                throw new InvalidOperationException("Could not create folder: " + folder);
        }

        private static void Guard()
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Organize folders explicitly outside Play Mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before organizing folders.");
            }
        }
    }
}
