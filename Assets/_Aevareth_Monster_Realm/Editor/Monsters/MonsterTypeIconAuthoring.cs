using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static class MonsterTypeIconAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Prefabs =
        {
            "Prefabs/UI/Shared/MonsterHealthPanel.prefab",
            "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab",
            "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab",
            "Prefabs/UI/CommerceShell.prefab"
        };
        private static readonly string[] Scenes =
        {
            "Scenes/Home/Home.unity", "Scenes/World Map/World Map.unity",
            "Scenes/Battle/Battle.unity", "Scenes/Starter Selection/Starter Selection.unity"
        };

        [MenuItem("Tools/Aevareth/Project/Remove Monster Type Icons")]
        public static void Remove()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            foreach (string relativePath in Prefabs)
            {
                string path = Root + relativePath;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (RemoveIcons(new[] { root }) && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (string relativePath in Scenes)
            {
                string path = Root + relativePath;
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    bool changed = RemoveIcons(roots);
                    if (relativePath == "Scenes/Battle/Battle.unity")
                    {
                        var panels = roots.SelectMany(root => root.GetComponentsInChildren<MonsterHealthPanel>(true))
                            .Select(panel => PrefabUtility.GetNearestPrefabInstanceRoot(panel.gameObject))
                            .Where(instance => instance != null &&
                                PrefabUtility.GetPropertyModifications(instance)?.Any(modification => modification.target == null) == true)
                            .Distinct().ToArray();
                        if (panels.Length > 0)
                        {
                            PrefabUtility.RemoveUnusedOverrides(panels, InteractionMode.AutomatedAction);
                            changed = true;
                        }
                    }
                    if (!changed) continue;
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException("Could not save " + path);
                }
                finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            }
        }

        private static bool RemoveIcons(GameObject[] roots)
        {
            var icons = roots.SelectMany(root => root.GetComponentsInChildren<Image>(true))
                .Where(icon => icon.name == "Monster Type Icon" || icon.name == "Product Monster Type" ||
                    icon.name == "Detail Monster Type").ToArray();
            foreach (var icon in icons)
                if (icon.transform.childCount != 0 || icon.GetComponents<Component>().Length != 3 ||
                    PrefabUtility.GetCorrespondingObjectFromSource(icon) != null)
                    throw new InvalidOperationException("Review unexpected monster type icon: " + icon.name);
            foreach (var icon in icons) Object.DestroyImmediate(icon.gameObject);
            return icons.Length > 0;
        }
    }
}
