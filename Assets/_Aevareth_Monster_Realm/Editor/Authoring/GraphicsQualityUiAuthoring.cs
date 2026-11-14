using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit, additive authoring of the Graphics Quality block in the shared Settings page. Never runs on import or Play Mode.</summary>
    public static class GraphicsQualityUiAuthoring
    {
        [MenuItem("Tools/Aevareth/Settings/Author Graphics Quality")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The commerce theme is missing.");
            var root = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                var settings = root.GetComponentInChildren<SharedSettingsView>(true);
                if (settings == null) throw new InvalidOperationException("The shared settings view is missing.");
                bool block = settings.AuthorGraphicsQuality(theme);
                bool markers = settings.AuthorGraphicsQualityMarkers(theme);
                if (!block && !markers) { Debug.Log("Graphics Quality is already authored."); return; }
                EditorUtility.SetDirty(settings);
                if (PrefabUtility.SaveAsPrefabAsset(root, CommerceShellBuilder.PrefabPath) == null)
                    throw new InvalidOperationException("The commerce shell could not be saved.");
                Debug.Log("Authored Graphics Quality in the commerce shell prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
