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
    /// <summary>Adds the inactive authored course to the existing World Map scene.</summary>
    public static class PlatformerWorldSceneAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private const string CoursePath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";

        [MenuItem("Tools/Aevareth/Connect Verdant Walking Route")]
        public static void ConnectCourse()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before connecting the course.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before connecting the course.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var course = roots.SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var field = roots.SelectMany(root => root.GetComponentsInChildren<AdventureFieldView>(true)).Single();
                var ownerFields = new SerializedObject(owner);
                var fieldFields = new SerializedObject(field);
                if (ownerFields.FindProperty("_verdantCourse").objectReferenceValue != null ||
                    fieldFields.FindProperty("_walkButton").objectReferenceValue != null || field.transform.Find("FieldWalkButton") != null)
                    throw new InvalidOperationException("The walking route is already connected; edit it in the Inspector.");
                ownerFields.FindProperty("_verdantCourse").objectReferenceValue = course;
                ownerFields.ApplyModifiedPropertiesWithoutUndo();
                var button = CreateWalkButton(field.transform);
                fieldFields.FindProperty("_walkButton").objectReferenceValue = button;
                fieldFields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The World Map scene could not be saved.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static Button CreateWalkButton(Transform parent)
        {
            var artwork = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Buttons/button_secondary.png");
            if (artwork == null) throw new InvalidOperationException("The walking button artwork is missing.");
            var go = new GameObject("FieldWalkButton", typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(26f, -170f);
            rect.sizeDelta = new Vector2(240f, 90f);
            var image = go.GetComponent<Image>(); image.sprite = artwork; image.type = Image.Type.Sliced;
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.layer = 5; label.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var text = label.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = "Walk"; text.fontSize = 36; text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(.98f, .88f, .68f); text.raycastTarget = false;
            return go.GetComponent<Button>();
        }

        [MenuItem("Tools/Aevareth/Place Inactive Verdant Course")]
        public static void PlaceCourse()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before changing the World Map scene.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before placing the course.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoursePath);
            if (prefab == null) throw new InvalidOperationException("The Verdant course prefab is missing.");

            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened)
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var roots = scene.GetRootGameObjects();
                var owners = roots.SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).ToArray();
                if (owners.Length != 1) throw new InvalidOperationException("The World Map scene needs exactly one adventure owner.");
                var existing = roots.SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).ToArray();
                if (existing.Length != 0)
                {
                    if (existing.Length == 1 && !existing[0].gameObject.activeSelf &&
                        new SerializedObject(existing[0]).FindProperty("_owner").objectReferenceValue == owners[0]) return;
                    throw new InvalidOperationException("The World Map scene already contains a different platformer course.");
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(instance, "Place inactive Verdant course");
                instance.SetActive(false);
                var view = instance.GetComponent<PlatformerAdventureView>();
                if (view == null) throw new InvalidOperationException("The course has no adventure presenter.");
                var fields = new SerializedObject(view);
                fields.FindProperty("_owner").objectReferenceValue = owners[0];
                fields.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                PrefabUtility.RecordPrefabInstancePropertyModifications(view);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The World Map scene could not be saved.");
                Debug.Log("Placed inactive Verdant course in " + ScenePath);
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
