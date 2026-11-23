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
    public static partial class PlatformerWorldSceneAuthoring
    {
        [MenuItem("Tools/Aevareth/Platformer/Author Missing Ambient Flights")]
        public static void AuthorMissingAmbientFlights()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION and no Prefab Mode.");
            var sprites = new[] { "wildlife-flight", "elemental-flight" }
                .SelectMany(name => AssetDatabase.LoadAllAssetsAtPath(CampaignRoot + "Art/Worlds/Platformer/Adventure/" + name + ".png").OfType<Sprite>())
                .ToDictionary(sprite => sprite.name);
            foreach (string id in PlatformerCourseAudit.WorldIds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + id + ".asset");
                if (map == null) throw new InvalidOperationException("Preserve the missing world for review: " + id);
                // Verdant's flock is scene-owned; the other saved scenes inherit their course prefabs.
                if (id == "verdant-reach")
                {
                    var scene = EditorSceneManager.OpenPreviewScene(VerdantScene);
                    try
                    {
                        var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                        if (view.GetComponentsInChildren<PlatformerAmbientFlights>(true).Length != 1)
                            throw new InvalidOperationException("Preserve and repair Verdant's existing scene-owned flock separately.");
                    }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                    Debug.Log("AMBIENT_FLIGHTS_PRESERVED: " + id);
                    continue;
                }
                string path = CampaignRoot + "Prefabs/" + (id == "tideglass-coast" ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course") + ".prefab";
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (course.GetComponentsInChildren<PlatformerAmbientFlights>(true).Length > 0)
                    {
                        Debug.Log("AMBIENT_FLIGHTS_PRESERVED: " + id);
                        continue;
                    }
                    var view = course.GetComponent<PlatformerAdventureView>();
                    if (view == null || view.CourseCamera == null || course.GetComponent<PlatformerStoryPresentation>() == null ||
                        course.transform.Find("Ambient Flights") != null)
                        throw new InvalidOperationException("Extend only a complete course without a customized flight socket: " + id);
                    string[] species = id switch
                    {
                        "terra-crown-badlands" => new[] { "Dragonfly", "Swallow" },
                        "dragonspire-aerie" => new[] { "Lantern Moth", "Swallow" },
                        "mythveil-gardens" => new[] { "Butterfly", "Lantern Moth" },
                        "steelcrest-citadel" => new[] { "Spark Moth", "Swallow" },
                        "sapphire-spires" => new[] { "Dragonfly", "Butterfly" },
                        "cedarheart-grove" => new[] { "Seedwing", "Swallow" },
                        "clearpane-terraces" => new[] { "Dragonfly", "Gull" },
                        "neonvault-sanctum" => new[] { "Spark Moth", "Dragonfly" },
                        "twinfold-confluence" => new[] { "Lantern Moth", "Gull" },
                        "emberfrost-rift" => new[] { "Spark Moth", "Gull" },
                        "stormroot-wilds" => new[] { "Seedwing", "Spark Moth" },
                        "prismtide-lagoon" => new[] { "Butterfly", "Gull" },
                        _ => throw new InvalidOperationException("Choose wildlife for this world before authoring: " + id)
                    };
                    var root = new GameObject("Ambient Flights");
                    root.transform.SetParent(course.transform, false);
                    var flock = root.AddComponent<PlatformerAmbientFlights>();
                    var fields = new SerializedObject(flock);
                    fields.FindProperty("_camera").objectReferenceValue = view.CourseCamera;
                    fields.FindProperty("_course").objectReferenceValue = view;
                    var flights = fields.FindProperty("_flights");
                    flights.arraySize = species.Length;
                    for (int i = 0; i < species.Length; i++)
                    {
                        var frames = Enumerable.Range(0, 4).Select(frame => sprites[species[i] + frame]).ToArray();
                        var body = new GameObject(species[i]).AddComponent<SpriteRenderer>();
                        body.transform.SetParent(root.transform, false);
                        body.transform.localScale = Vector3.one * ((i == 0 ? .55f : .8f) / frames.Max(frame => frame.bounds.size.x));
                        body.sprite = frames[0]; body.sortingOrder = 6; body.enabled = false;
                        var entry = flights.GetArrayElementAtIndex(i);
                        entry.FindPropertyRelative("Body").objectReferenceValue = body;
                        var strip = entry.FindPropertyRelative("Frames"); strip.arraySize = frames.Length;
                        for (int frame = 0; frame < frames.Length; frame++) strip.GetArrayElementAtIndex(frame).objectReferenceValue = frames[frame];
                        entry.FindPropertyRelative("Height").floatValue = i == 0 ? .12f : .58f;
                        entry.FindPropertyRelative("Depth").floatValue = i == 0 ? .7f : .5f;
                        entry.FindPropertyRelative("Seconds").floatValue = i == 0 ? 6.5f : 8f;
                        entry.FindPropertyRelative("Interval").floatValue = i == 0 ? 4.5f : 6.5f;
                        entry.FindPropertyRelative("WingBeat").floatValue = i == 0 ? 8f : 6f;
                        entry.FindPropertyRelative("BeginsAfterStep").stringValue = string.Empty;
                        entry.FindPropertyRelative("Motion").enumValueIndex = (int)PlatformerAmbientFlights.Path.Crossing;
                        entry.FindPropertyRelative("Anchor").objectReferenceValue = null;
                        entry.FindPropertyRelative("Radius").vector2Value = new Vector2(1.1f, .45f);
                    }
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException("Could not save the flock in " + path);
                    Debug.Log("AMBIENT_FLIGHTS_AUTHORED: " + id + "; species=" + string.Join(",", species));
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
        }
    }
}
