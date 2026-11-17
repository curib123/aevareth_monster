using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Narrow, explicit binding of deliberate discovery taps to the existing gesture surface.</summary>
    public static class PlatformerDiscoveryAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [MenuItem("Tools/Aevareth/Platformer/Bind Deliberate Discoveries")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            foreach (string prefab in PlatformerCourseAudit.CoursePrefabs.Skip(1))
            {
                string path = Root + "Prefabs/" + prefab;
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Bind(course);
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
            // Verdant's additional actors belong to its saved scene, not the base template.
            var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Single);
            var verdant = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
            Bind(verdant.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Verdant discovery bindings.");
            AssetDatabase.SaveAssets();
        }

        public static void Bind(GameObject course)
        {
            var targets = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Where(p => p.RequiresTap).ToArray();
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            // The base Verdant template intentionally has no scene-owned actor presentation.
            if (presentation == null && targets.Length == 0) return;
            if (presentation == null) throw new InvalidOperationException("Missing actor presentation: " + course.name);
            var actors = new SerializedObject(presentation).FindProperty("_actors");
            foreach (var point in targets)
            {
                GameObject visual = null;
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    if (point.Matches(actor.FindPropertyRelative("WorldId").stringValue, actor.FindPropertyRelative("LocationId").stringValue))
                    { visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject; break; }
                }
                var art = visual != null ? visual.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(s => s.sprite != null).OrderByDescending(s => s.bounds.size.sqrMagnitude).FirstOrDefault() : null;
                if (art == null) throw new InvalidOperationException("Missing discovery artwork: " + point.name);
                var fields = new SerializedObject(point);
                fields.FindProperty("_tapArtwork").objectReferenceValue = art;
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var controls in course.GetComponentsInChildren<PlatformerTouchControls>(true))
            {
                var fields = new SerializedObject(controls);
                var bindings = fields.FindProperty("_tapTargets");
                bindings.arraySize = targets.Length;
                for (int i = 0; i < targets.Length; i++) bindings.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
