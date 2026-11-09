using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Strips the parchment panel and caption from the Home Sleep and Rewards controls so only the icon remains (additive, idempotent, bindings untouched).</summary>
    public static class HomeIconOnlyControlsAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";

        [MenuItem("Tools/Aevareth/Project/Make Home Sleep And Rewards Icon Only")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var fields = new SerializedObject(hub);
                var sleep = fields.FindProperty("_sleepButton").objectReferenceValue as Button;
                var rewards = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Button>(true)).FirstOrDefault(b => b.name == "Home Rewards Button");
                if (sleep == null || rewards == null) throw new InvalidOperationException("The Home sleep or rewards control is missing.");
                Strip(sleep, "Sleep Icon", "Sleep Action", "Sleep Glyph");
                Strip(rewards, "Rewards Icon", "Rewards Label");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Home.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.HomeIconOnlyControlsAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();

        private static void Strip(Button button, string iconName, params string[] labelNames)
        {
            var icon = button.transform.Find(iconName)?.GetComponent<Image>();
            if (icon == null) throw new InvalidOperationException(button.name + " has no " + iconName + ".");
            var plate = button.GetComponent<Image>();
            if (plate != null)
            {
                plate.enabled = false;   // no panel; the button taps through the icon
                plate.raycastTarget = false;
            }
            icon.raycastTarget = true;
            button.targetGraphic = icon;
            CommerceUi.Region(icon.rectTransform, 0f, 0f, 1f, 1f);
            foreach (var name in labelNames)
            {
                var label = button.transform.Find(name)?.GetComponent<Text>();
                if (label != null) label.enabled = false;
            }
        }
    }
}
