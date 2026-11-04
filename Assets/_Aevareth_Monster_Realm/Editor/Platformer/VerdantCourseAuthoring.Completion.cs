using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public static partial class VerdantCourseAuthoring
    {
        private const string CompletionScene = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";

        [MenuItem("Tools/Aevareth/Project/Complete Verdant Regional Routes")]
        public static void CompleteVerdantWorld()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            if (map == null) throw new InvalidOperationException("The existing Verdant map is missing.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                var floor = course.transform.Find("Platform 1")?.GetComponent<BoxCollider2D>();
                var camera = course.GetComponentInChildren<PlatformerCamera>(true);
                if (view == null || floor == null || camera == null)
                    throw new InvalidOperationException("Preserve the existing Verdant course; its authored bindings are incomplete.");
                var missing = map.Nodes.Where(node => node != null && !view.SupportsLocation(map.Id, node.Id)).ToArray();
                if (missing.Length > 0)
                {
                    float ground = course.transform.InverseTransformPoint(floor.transform.TransformPoint(floor.offset + Vector2.up * floor.size.y * .5f)).y;
                    const float start = -42f, step = -6f;
                    float west = start + step * (missing.Length - 1) - 7f;
                    var branch = course.transform.Find("Regional Story Trails");
                    if (branch != null) throw new InvalidOperationException("An incomplete regional extension already exists; inspect it before authoring.");
                    branch = new GameObject("Regional Story Trails").transform;branch.SetParent(course.transform, false);
                    var platform = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/VerdantPlatform.prefab");
                    PlatformerWorldSceneAuthoring.AddGroundRoute(course, branch, platform, west, -29f, ground, Color.white);
                    PlatformerWorldSceneAuthoring.AppendCourseLocations(course, map, missing, start, step, ground);
                    var boundary = course.transform.Find("Course Boundaries/West Boundary");
                    if (boundary == null) throw new InvalidOperationException("The saved western course boundary is missing.");
                    var position = boundary.localPosition;position.x = west + .4f;boundary.localPosition = position;
                    var fields = new SerializedObject(camera);var bounds = fields.FindProperty("_bounds").rectValue;
                    bounds.xMin = west;fields.FindProperty("_bounds").rectValue = bounds;fields.ApplyModifiedPropertiesWithoutUndo();
                    ExtendWesternScenery(course, west - 10f);
                    foreach (var node in map.Nodes)
                        if (!view.SupportsLocation(map.Id, node.Id)) throw new InvalidOperationException("Missing regional checkpoint: " + node.Id);

                }
                PlatformerWorldSceneAuthoring.AdjustCourseCheckpoints(course, map);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("Could not save the additive Verdant routes.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }

            var scene = SceneManager.GetSceneByPath(CompletionScene);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(CompletionScene, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                if (view.GetComponent<PlatformerStoryPresentation>() == null)
                    throw new InvalidOperationException("The existing scene-authored Verdant story presentation must be preserved.");
                PlatformerWorldSceneAuthoring.AppendActorBindings(view, map);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the existing Verdant actor bindings.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            AssetDatabase.SaveAssets();
        }

        private static void ExtendWesternScenery(GameObject course, float west)
        {
            var parallax = course.GetComponent<PlatformerParallax>();
            if (parallax == null) throw new InvalidOperationException("The saved Verdant parallax is missing.");
            var fields = new SerializedObject(parallax);var layers = fields.FindProperty("_layers");
            foreach (string name in new[] { "Distant Valley", "Forest Canopy", "Midground Foliage" })
            {
                var source = course.transform.Find(name);
                var renderer = source != null ? source.GetComponent<SpriteRenderer>() : null;
                if (renderer == null || renderer.sprite == null) throw new InvalidOperationException("Missing scenery source: " + name);
                Vector2 factor = default;bool found = false;
                for (int i = 0; i < layers.arraySize; i++)
                {
                    var layer = layers.GetArrayElementAtIndex(i);
                    if (layer.FindPropertyRelative("Transform").objectReferenceValue != source) continue;
                    factor = layer.FindPropertyRelative("Factor").vector2Value;found = true;break;
                }
                if (!found) throw new InvalidOperationException("The existing parallax binding is missing: " + name);
                float width = renderer.sprite.bounds.size.x * Mathf.Abs(source.localScale.x);
                if (width < 1f) throw new InvalidOperationException("The scenery has no usable width: " + name);
                int count = Mathf.CeilToInt((source.localPosition.x - west) / width) + 1;
                for (int i = 1; i <= count; i++)
                {
                    var clone = UnityEngine.Object.Instantiate(source.gameObject, course.transform);
                    clone.name = "Regional " + name + " " + i;
                    clone.transform.localPosition = source.localPosition - Vector3.right * width * i;
                    clone.GetComponent<SpriteRenderer>().flipX = renderer.flipX ^ ((i & 1) != 0);
                    int index = layers.arraySize;layers.InsertArrayElementAtIndex(index);
                    var layer = layers.GetArrayElementAtIndex(index);
                    layer.FindPropertyRelative("Transform").objectReferenceValue = clone.transform;
                    layer.FindPropertyRelative("Factor").vector2Value = factor;
                }
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
