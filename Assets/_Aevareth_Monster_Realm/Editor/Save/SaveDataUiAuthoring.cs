using System;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring of the save dialog (Title scene) and the Settings Save Data block
    /// (shared commerce shell prefab). Never runs on import, startup or Play Mode entry, and each step
    /// is a no-op when the saved asset already owns the controls.
    /// </summary>
    public static class SaveDataUiAuthoring
    {
        private const string OnboardingScene = "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";

        [MenuItem("Tools/Aevareth/Save Data/Author Title Save Dialog")]
        public static void AuthorTitleDialog()
        {
            Require();
            var scene = EditorSceneManager.OpenScene(OnboardingScene, OpenSceneMode.Single);
            var screen = UnityEngine.Object.FindFirstObjectByType<OnboardingScreen>(FindObjectsInactive.Include);
            if (screen == null) throw new InvalidOperationException("The Onboarding scene has no OnboardingScreen.");
            var fields = new SerializedObject(screen);
            if (fields.FindProperty("_dialog").objectReferenceValue != null) { Debug.Log("The title save dialog is already authored."); return; }
            var begin = (Button)fields.FindProperty("_beginButton").objectReferenceValue;
            Font heading = begin != null ? begin.GetComponentInChildren<Text>(true)?.font : null;
            var parent = screen.GetComponent<RectTransform>();
            var dialog = SaveDialog.Author(parent, new SaveDialog.AuthorStyle { Heading = heading, Body = heading });
            fields.FindProperty("_dialog").objectReferenceValue = dialog;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Onboarding scene could not be saved.");
            Debug.Log("Authored the title save dialog in the Onboarding scene.");
        }

        [MenuItem("Tools/Aevareth/Save Data/Author Settings Save Data")]
        public static void AuthorSettingsSaveData()
        {
            Require();
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The commerce theme is missing.");
            var root = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                var settings = root.GetComponentInChildren<SharedSettingsView>(true);
                if (settings == null) throw new InvalidOperationException("The shared settings view is missing.");
                if (!settings.AuthorSaveData(theme)) { Debug.Log("Settings Save Data is already authored."); return; }
                EditorUtility.SetDirty(settings);
                if (PrefabUtility.SaveAsPrefabAsset(root, CommerceShellBuilder.PrefabPath) == null)
                    throw new InvalidOperationException("The commerce shell could not be saved.");
                Debug.Log("Authored Settings Save Data in the commerce shell prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.SaveDataUiAuthoring.AuthorAllBatch</summary>
        public static void AuthorAllBatch()
        {
            AuthorTitleDialog();
            AuthorSettingsSaveData();
        }

        private static void Require()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
        }
    }
}
