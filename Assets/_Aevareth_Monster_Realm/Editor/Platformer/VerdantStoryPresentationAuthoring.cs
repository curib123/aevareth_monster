using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Wires the existing course characters to their authored story points in the World Map scene.</summary>
    public static class VerdantStoryPresentationAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";

        [MenuItem("Tools/Aevareth/Bind Verdant Story Presentation")]
        public static void Bind()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scenes first.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var course = roots.SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                if (course.GetComponent<PlatformerStoryPresentation>() != null)
                    throw new InvalidOperationException("The course presentation is already bound; edit its references in the Inspector.");
                var presenter = Undo.AddComponent<PlatformerStoryPresentation>(course.gameObject);
                var fields = new SerializedObject(presenter);
                fields.FindProperty("_owner").objectReferenceValue = owner;
                fields.FindProperty("_player").objectReferenceValue = course.GetComponentInChildren<PlatformerMotor>(true).transform;
                var actors = fields.FindProperty("_actors");
                void Add(string visualName, string pointName, string identity = "")
                {
                    var visual = course.transform.Find(visualName);
                    var point = course.transform.Find(pointName);
                    if (visual == null || point == null || point.GetComponent<PlatformerStoryPoint>() == null || point.GetComponent<Collider2D>() == null)
                        throw new InvalidOperationException("Missing authored character or story point: " + visualName + " / " + pointName);
                    var pointFields = new SerializedObject(point.GetComponent<PlatformerStoryPoint>());
                    int index = actors.arraySize;
                    actors.InsertArrayElementAtIndex(index);
                    var entry = actors.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("Visual").objectReferenceValue = visual.gameObject;
                    entry.FindPropertyRelative("Trigger").objectReferenceValue = point.GetComponent<Collider2D>();
                    entry.FindPropertyRelative("WorldId").stringValue = pointFields.FindProperty("_worldId").stringValue;
                    entry.FindPropertyRelative("LocationId").stringValue = pointFields.FindProperty("_locationId").stringValue;
                    entry.FindPropertyRelative("AlternativeLocationId").stringValue = pointFields.FindProperty("_alternativeLocationId").stringValue;
                    entry.FindPropertyRelative("Identity").stringValue = identity;
                }
                Add("Lira", "Keeper Story", "lira");
                Add("Ranger Witness Lira", "Ranger Witness Story", "lira");
                Add("First Road Lira", "First Road Witness Story", "lira");
                Add("Willow Witness Lira", "Willow Witness Story", "lira");
                Add("Hollow Witness Lira", "Hollow Witness Story", "lira");
                Add("Lorekeeper Lira", "Lorekeeper Story", "lira");
                foreach (string section in new[] { "Ranger", "Willow", "Hollow" })
                {
                    Add(section + " Practical Keeper", section + " Trial A Story", "practical-keeper");
                    Add(section + " Neighbor Witness", section + " Trial B Story", "neighbor-witness");
                    Add(section + " Shelter Tender A", section + " Trial A Camp Story", "shelter-tender");
                    Add(section + " Shelter Tender B", section + " Trial B Camp Story", "shelter-tender");
                }
                Add("Shrine Sentinel", "Shrine Sentinel Story", "sentinel");
                Add("Emerald Falls Companion", "Emerald Falls Story");
                Add("Canopy Hollow Companion", "Canopy Hollow Story");
                Add("Ancient Grove Companion", "Ancient Grove Story");
                Add("Shrine Sentinel Companion", "Shrine Sentinel Story");
                Add("Verdant Guardian Companion", "Verdant Guardian Story");
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the World Map scene.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
