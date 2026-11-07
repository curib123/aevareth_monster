#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Aevareth.EditorTools
{
    /// <summary>
    /// Conservative, review-first cleanup of unreferenced UI textures.
    /// Run in Unity: Tools > Aevareth > Audit Unused UI Textures.
    /// Unity's DeleteAsset also removes the corresponding .meta file.
    /// </summary>
    public sealed class UnusedUITextureAudit : EditorWindow
    {
        private readonly List<string> candidates = new List<string>();
        private readonly HashSet<string> selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Vector2 scroll;
        private string status = "Run Scan to calculate candidates. Commit or back up your project before deleting.";

        [MenuItem("Tools/Aevareth/Audit Unused UI Textures")]
        public static void ShowWindow()
        {
            GetWindow<UnusedUITextureAudit>("Unused UI Audit");
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Checks Unity asset dependencies and script references. Conservative: preserves Resources, Addressables/labels, StreamingAssets, editor and package assets. " +
                "This is NOT proof of actual runtime non-use. Inspect every candidate and test the Android build after deletion.",
                MessageType.Warning);

            if (GUILayout.Button("Scan Project (No Changes)", GUILayout.Height(32)))
                Scan();

            EditorGUILayout.LabelField(status, EditorStyles.wordWrappedLabel);
            if (candidates.Count == 0) return;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Select All Candidates"))
                {
                    selected.Clear();
                    foreach (var candidate in candidates) selected.Add(candidate);
                }
                if (GUILayout.Button("Deselect All")) selected.Clear();
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var path in candidates)
            {
                bool wasSelected = selected.Contains(path);
                bool nowSelected = EditorGUILayout.ToggleLeft(path, wasSelected);
                if (nowSelected) selected.Add(path);
                else selected.Remove(path);
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(selected.Count == 0))
            {
                if (GUILayout.Button("Delete Selected Assets (Requires Confirmation)", GUILayout.Height(32)))
                {
                    int count = selected.Count;
                    if (EditorUtility.DisplayDialog("Delete unused UI assets?",
                        "Delete " + count + " selected assets and their .meta files? This cannot be undone without version control. " +
                        "Review the selection and keep a Git backup. Dynamic runtime references may be invisible to the audit.",
                        "Delete Selected", "Cancel"))
                    {
                        var paths = selected.ToArray();
                        int deleted = 0;
                        foreach (var path in paths)
                            if (AssetDatabase.DeleteAsset(path)) deleted++;
                        AssetDatabase.SaveAssets();
                        Scan();
                        status = "Deleted " + deleted + " of " + paths.Length + " selected assets. Rebuild and test all game UI screens.";
                    }
                }
            }
        }

        private void Scan()
        {
            candidates.Clear();
            selected.Clear();
            status = "Scanning...";
            try
            {
                string[] paths = AssetDatabase.GetAllAssetPaths()
                    .Where(p => p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                // Keep any texture required by an asset, including scenes, prefabs,
                // ScriptableObjects, materials, sprite atlases, and their dependencies.
                // Prefer false negatives to deleting runtime content.
                var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var dependencyRoots = paths.Where(p => !IsTexture(p) && !p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).ToArray();
                const int chunk = 250;
                for (int i = 0; i < dependencyRoots.Length; i += chunk)
                {
                    foreach (string dependency in AssetDatabase.GetDependencies(
                        dependencyRoots.Skip(i).Take(chunk).ToArray(), true))
                        referenced.Add(dependency);
                }

                // A texture can also be referenced by another imported texture asset.
                // Keep anything used as a dependency, even when not serialized into a scene.
                string[] scripts = paths.Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToArray();
                var scriptTexts = new List<string>();
                foreach (string script in scripts)
                {
                    try { scriptTexts.Add(File.ReadAllText(script)); }
                    catch (Exception) { /* unreadable scripts are not actionable */ }
                }

                foreach (string path in paths)
                {
                    if (!IsUITexture(path) || IsProtected(path) || referenced.Contains(path)) continue;
                    if (AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(path)).Length > 0) continue;

                    // Dynamic code may use a texture path or filename in Resources,
                    // asset bundles, custom loaders or lookup dictionaries.
                    string filename = Path.GetFileNameWithoutExtension(path);
                    string unityPath = path.Substring("Assets/".Length);
                    if (scriptTexts.Any(s => s.IndexOf(filename, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             s.IndexOf(unityPath, StringComparison.OrdinalIgnoreCase) >= 0))
                        continue;

                    candidates.Add(path);
                }
                candidates.Sort(StringComparer.OrdinalIgnoreCase);
                status = "Found " + candidates.Count + " unreferenced UI texture candidate(s). Nothing has been deleted.";
            }
            catch (Exception error)
            {
                candidates.Clear();
                selected.Clear();
                status = "Audit failed; nothing deleted. " + error.Message;
                Debug.LogException(error);
            }
            Repaint();
        }

        private static bool IsTexture(string path)
        {
            Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
            return type != null && typeof(Texture).IsAssignableFrom(type);
        }

        private static bool IsUITexture(string path)
        {
            if (!IsTexture(path)) return false;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;
            string p = path.Replace('\\', '/').ToLowerInvariant();
            return importer.textureType == TextureImporterType.Sprite &&
                   (p.Contains("/ui/") || p.Contains("/gui/") || p.Contains("/hud/") ||
                    p.Contains("/icons/") || p.Contains("/buttons/") ||
                    p.Contains("/panels/") || p.Contains("/interface/"));
        }

        private static bool IsProtected(string path)
        {
            string p = "/" + path.Replace('\\', '/').ToLowerInvariant() + "/";
            return p.Contains("/resources/") || p.Contains("/streamingassets/") ||
                   p.Contains("/editor/") || p.Contains("/gizmos/") ||
                   p.Contains("/plugins/") || p.Contains("/addressable") ||
                   p.Contains("/assetbundles/") || p.Contains("/localization/");
        }
    }
}
#endif
