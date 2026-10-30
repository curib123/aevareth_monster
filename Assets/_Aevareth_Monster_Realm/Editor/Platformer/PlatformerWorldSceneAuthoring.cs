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
    /// <summary>Explicit, narrow authoring of the existing World Map and course assets.</summary>
    public static class PlatformerWorldSceneAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private const string CoursePath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        private static readonly string[] TopDownRoots =
        {
            "Full Screen Exploration", "Map Header Sky Environment", "Map Route Viewport",
            "Map Header Readability", "Map Footer Readability", "Aevareth Map Brand", "Region Header",
            "Journey Profile HUD", "Map Bottom Navigation", "Map Journey Caption", "Map Templates"
        };
        private static readonly string[] TopDownAssets =
        {
            "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/AevarethExplorationNode.prefab",
            "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/ExplorationNodeStyle.asset"
        };

        internal static void RequireIdleCleanScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Wait for an idle Edit Mode Editor before authoring the World Map.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the World Map.");
        }

        [MenuItem("Tools/Aevareth/Project/Remove Top Down Adventure Presentation")]
        public static void RemoveTopDownAdventure()
        {
            RequireIdleCleanScenes();
            RequireNoOtherAssetDependencies(true);
            StoryDialogueBuilder.AuthorPlatformerTutorialInstructions();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var course = roots.SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                if (new SerializedObject(owner).FindProperty("_verdantCourse").objectReferenceValue != course ||
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(course.gameObject) != CoursePath)
                    throw new InvalidOperationException("Preserve the existing Verdant course binding before removing the old presentation.");
                var content = owner.transform.Find("Portrait Content");
                if (content == null) throw new InvalidOperationException("The authored World Map Portrait Content is missing.");

                foreach (var child in content.Cast<Transform>().Where(child => TopDownRoots.Contains(child.name)).ToArray())
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                // This component lived on retained Portrait Content, outside the removed screen trees.
                foreach (var component in content.GetComponents<MonoBehaviour>().Where(component => component != null && component.GetType().Name == "MapAdventureHud").ToArray())
                    UnityEngine.Object.DestroyImmediate(component);

                AuthorCourseHomeButton();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The World Map scene could not be saved.");
                RequireNoOtherAssetDependencies(false);
                foreach (var path in TopDownAssets)
                    if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets)) && !AssetDatabase.DeleteAsset(path))
                        throw new InvalidOperationException("The unused top down presentation asset could not be removed: " + path);
                Debug.Log("Removed the top down adventure presentation; retained Atlas, shared overlays and the existing Verdant course.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void RequireNoOtherAssetDependencies(bool allowOldScene)
        {
            var consumers = AssetDatabase.GetAllAssetPaths()
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && !AssetDatabase.IsValidFolder(path) &&
                    !TopDownAssets.Contains(path) && (!allowOldScene || path != ScenePath))
                .Where(path => AssetDatabase.GetDependencies(path, false).Any(dependency => TopDownAssets.Contains(dependency)))
                .ToArray();
            if (consumers.Length != 0)
                throw new InvalidOperationException("Keep the old presentation assets while other saved assets reference them: " + string.Join(", ", consumers));
        }

        [MenuItem("Tools/Aevareth/Rename Verdant Locations Button To Home")]
        public static void RenameCourseHomeButton()
        {
            RequireIdleCleanScenes();
            AuthorCourseHomeButton();
        }

        private static void AuthorCourseHomeButton()
        {
            var course = PrefabUtility.LoadPrefabContents(CoursePath);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                if (view == null) throw new InvalidOperationException("The Verdant course presenter is missing.");
                var fields = new SerializedObject(view);
                var home = fields.FindProperty("_homeButton");
                var button = home?.objectReferenceValue as Button;
                var controls = course.transform.Find("Platformer HUD/Safe Controls");
                if (button == null || button.transform.parent != controls)
                    throw new InvalidOperationException("The authored course Home button binding is missing.");
                var label = button.GetComponentInChildren<Text>(true);
                if (label == null) throw new InvalidOperationException("The authored course Home label is missing.");
                button.name = "PlatformerHomeButton";
                label.text = "Home";
                home.objectReferenceValue = button;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(course, CoursePath) == null)
                    throw new InvalidOperationException("The course Home navigation could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Connect Verdant Platformer")]
        public static void ConnectCourse()
        {
            RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var course = roots.SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                BindCourse(owner, course);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The World Map scene could not be saved.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void BindCourse(WorldMapScreen owner, PlatformerAdventureView course)
        {
            var ownerFields = new SerializedObject(owner);
            var courseFields = new SerializedObject(course);
            ownerFields.FindProperty("_verdantCourse").objectReferenceValue = course;
            courseFields.FindProperty("_owner").objectReferenceValue = owner;
            ownerFields.ApplyModifiedPropertiesWithoutUndo();
            courseFields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(course);
        }

        [MenuItem("Tools/Aevareth/Place Inactive Verdant Course")]
        public static void PlaceCourse()
        {
            RequireIdleCleanScenes();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoursePath);
            if (prefab == null) throw new InvalidOperationException("The Verdant course prefab is missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var existing = roots.SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).ToArray();
                if (existing.Length != 0)
                {
                    if (existing.Length == 1 && !existing[0].gameObject.activeSelf &&
                        new SerializedObject(existing[0]).FindProperty("_owner").objectReferenceValue == owner) return;
                    throw new InvalidOperationException("The World Map scene already contains a different platformer course.");
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(instance, "Place inactive Verdant course");
                instance.SetActive(false);
                var view = instance.GetComponent<PlatformerAdventureView>();
                if (view == null) throw new InvalidOperationException("The course has no adventure presenter.");
                BindCourse(owner, view);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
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
