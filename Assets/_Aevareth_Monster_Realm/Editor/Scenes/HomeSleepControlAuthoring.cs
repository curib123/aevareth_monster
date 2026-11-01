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
    /// <summary>Adds the active companion's sleep control without rebuilding Home.</summary>
    public static class HomeSleepControlAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";

        [MenuItem("Tools/Aevareth/Project/Author Home Sleep Control")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var data = new SerializedObject(hub);
                var container = data.FindProperty("_hub").objectReferenceValue as RectTransform;
                var hero = data.FindProperty("_hero").objectReferenceValue as Image;
                var chrome = data.FindProperty("_chrome");
                if (container == null || hero == null || chrome == null)
                    throw new InvalidOperationException("The existing Home presentation is incomplete.");
                var existing = container.Find("Home Sleep Toggle");
                if (existing != null)
                {
                    var existingButton = existing.GetComponent<Button>();
                    var existingAction = existing.Find("Sleep Action")?.GetComponent<Text>();
                    if (existingButton != null && existingAction != null &&
                        data.FindProperty("_sleepButton").objectReferenceValue == existingButton &&
                        data.FindProperty("_sleepAction").objectReferenceValue == existingAction) return;
                    throw new InvalidOperationException("The existing sleep control has different bindings; preserve it for review.");
                }

                var go = new GameObject("Home Sleep Toggle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                Undo.RegisterCreatedObjectUndo(go, "Author Home Sleep Control");
                go.layer = container.gameObject.layer;
                go.transform.SetParent(container, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, .70f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(-91f, 0f);
                rect.sizeDelta = new Vector2(148f, 118f);
                var background = go.GetComponent<Image>();
                GildedArtBuilder.StyleSurface(background, "ButtonBorder", true);
                background.raycastTarget = true;
                var button = go.GetComponent<Button>();
                button.targetGraphic = background;
                button.transition = Selectable.Transition.ColorTint;
                Text glyph = AddLabel("Sleep Glyph", go.transform, "Zz", 43, .40f, .92f);
                glyph.fontStyle = FontStyle.Bold;
                Text action = AddLabel("Sleep Action", go.transform, "Sleep", 23, .08f, .40f);
                data.FindProperty("_sleepButton").objectReferenceValue = button;
                data.FindProperty("_sleepAction").objectReferenceValue = action;
                int index = chrome.arraySize;
                chrome.InsertArrayElementAtIndex(index);
                chrome.GetArrayElementAtIndex(index).objectReferenceValue = button;
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Home sleep control.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static Text AddLabel(string name, Transform parent, string text, int size, float bottom, float top)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(.05f, bottom); rect.anchorMax = new Vector2(.95f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = go.GetComponent<Text>();
            label.font = GildedArtBuilder.Heading;
            label.text = text; label.fontSize = size; label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(.96f, .89f, .68f); label.raycastTarget = false;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 16; label.resizeTextMaxSize = size;
            return label;
        }
    }
}
