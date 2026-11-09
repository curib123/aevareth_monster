using System;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring: adds <see cref="AevarethSafeAreaColorSync"/> to each screen scene's
    /// main camera so the area outside the safe area matches the screen. Never runs on import, startup or
    /// Play Mode entry, and is a no-op for cameras that already own the component.
    /// </summary>
    public static class SafeAreaColorSyncAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Scenes/";
        private static readonly string[] Scenes =
        {
            "Onboarding/Onboarding", "Character Creation/Character Creation", "Starter Selection/Starter Selection",
            "Home/Home", "World Map/World Map", "Battle/Battle"
        };

        [MenuItem("Tools/Aevareth/UI/Author Safe Area Color Sync")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string name in Scenes)
            {
                string path = Root + name + ".unity";
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
                if (camera == null) throw new InvalidOperationException(path + " has no camera.");
                if (camera.GetComponent<AevarethSafeAreaColorSync>() != null) { Debug.Log(path + " already owns the sync."); continue; }
                var sync = camera.gameObject.AddComponent<AevarethSafeAreaColorSync>();
                var fields = new SerializedObject(sync);
                fields.FindProperty("_camera").objectReferenceValue = camera;
                fields.FindProperty("_fallback").colorValue = camera.backgroundColor;
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(path + " could not be saved.");
                Debug.Log("Authored the safe-area colour sync in " + path);
            }
        }
    }
}
