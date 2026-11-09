#if UNITY_EDITOR
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>One-time scene migration. Never constructs UI in player builds.</summary>
    public static class SaveDataUiAuthoring
    {
        private const string Home = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";

        [MenuItem("Aevareth/Save Data/Author Settings Save Buttons")]
        public static void Author()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("Author the Settings UI only outside Play Mode.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.OpenScene(Home, OpenSceneMode.Single);
            int modified = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var panel in root.GetComponentsInChildren<AevarethSettingsPanel>(true))
                    if (panel.AuthorSaveButtons()) modified++;
            if (modified == 0)
            {
                Debug.LogWarning("No configured Settings panel found; no UI was changed.");
                return;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Authored Save Data buttons for " + modified + " Settings panel(s) in Home scene.");
        }
    }
}
#endif
