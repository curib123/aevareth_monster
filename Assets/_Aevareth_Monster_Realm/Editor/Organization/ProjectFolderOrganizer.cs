using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Explicitly verifies retained asset identities and applies their retirement labels.</summary>
    public static class ProjectFolderOrganizer
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string ManifestPath = Root + "/Editor/Organization/folder-organization.json";
        private const string ObsoleteLabel = "aevareth-obsolete";

        [Serializable] private sealed class Manifest
        {
            public Retirement[] obsolete = Array.Empty<Retirement>();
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
            if (manifest == null || manifest.obsolete == null)
                throw new InvalidOperationException("The retained-asset register could not be read.");
            // Validate the whole register before changing any label.
            foreach (var entry in manifest.obsolete)
            {
                string path = Root + "/" + entry.asset;
                string replacement = Root + "/" + entry.replacement;
                RequireGamePath(path);
                RequireGamePath(replacement);
                if (AssetDatabase.GUIDToAssetPath(entry.guid) != path ||
                    AssetDatabase.LoadMainAssetAtPath(path) == null || AssetDatabase.LoadMainAssetAtPath(replacement) == null ||
                    string.IsNullOrWhiteSpace(entry.reason) || string.IsNullOrWhiteSpace(entry.retainedFor))
                    throw new InvalidOperationException("Retirement requires the original GUID, a replacement, reason and retention condition: " + entry.asset);
            }
            foreach (var entry in manifest.obsolete)
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(Root + "/" + entry.asset);
                var labels = AssetDatabase.GetLabels(asset);
                if (!labels.Contains(ObsoleteLabel)) AssetDatabase.SetLabels(asset, labels.Concat(new[] { ObsoleteLabel }).ToArray());
            }
            Debug.Log("AEVARETH_FOLDER_ORGANIZATION_COMPLETE: " + manifest.obsolete.Length + " retirement entries verified; canonical folders unchanged.");
        }

        private static void RequireGamePath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(Root + "/", StringComparison.Ordinal) ||
                path.Contains('\\') || path.Split('/').Any(part => part == ".." || part == "." || part.Length == 0) ||
                path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Keep assets and their metadata inside the game root: " + path);
        }

        private static void Guard()
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Apply retirement labels explicitly outside Play Mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before applying retirement labels.");
            }
        }
    }
}
