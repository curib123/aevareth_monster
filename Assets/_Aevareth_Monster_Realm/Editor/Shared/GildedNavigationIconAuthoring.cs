using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Applies the saved icon-only navigation presentation without rebuilding screen actions.</summary>
    public static class GildedNavigationIconAuthoring
    {
        [MenuItem("Tools/Aevareth/Project/Author Icon Only Navigation")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string path in new[]
            {
                "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity",
                "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity"
            })
            {
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var docks = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CelestialNavigation>(true))
                        .Where(dock => new SerializedObject(dock).FindProperty("_gilded").boolValue).ToArray();
                    if (docks.Length == 0) throw new InvalidOperationException("The saved scene has no gilded navigation: " + path);
                    foreach (var dock in docks) GildedChromeBuilder.IconOnly(dock);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save icon-only navigation: " + path);
                }
                finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
            }
        }
    }
}
