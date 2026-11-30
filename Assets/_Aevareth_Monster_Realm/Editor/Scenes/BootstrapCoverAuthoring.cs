using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>
    /// Authors the Gilded loading cover into the Bootstrap scene, so the first frame after the splash is the cover instead of a
    /// blank screen while the shared one loads. Additive and idempotent: it never rebuilds the scene.
    /// Batch: -executeMethod Aevareth.Editor.BootstrapCoverAuthoring.Author
    /// </summary>
    public static class BootstrapCoverAuthoring
    {
        public const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Bootstrap/Bootstrap.unity";
        public const string CoverPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/GildedLoading.prefab";

        [MenuItem("Tools/Aevareth/Project/Author Bootstrap Loading Cover")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoverPath);
            if (prefab == null) throw new InvalidOperationException("The loading cover prefab is missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var bootstrap = scene.GetRootGameObjects().Select(root => root.GetComponent<BootstrapController>()).Single(found => found != null);
                var fields = new SerializedObject(bootstrap);
                var slot = fields.FindProperty("_cover");
                if (slot.objectReferenceValue != null) return;
                var cover = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                slot.objectReferenceValue = cover.GetComponent<GildedLoadingScreen>();
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Bootstrap.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
