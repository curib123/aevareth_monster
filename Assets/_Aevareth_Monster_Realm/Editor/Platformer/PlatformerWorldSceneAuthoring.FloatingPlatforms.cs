using System;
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
        // Local x, tread height and width: short rises, broad landings, and a low entry at either end.
        private static readonly Vector3[][] FloatingPlatformShapes =
        {
            new[] { new Vector3(0f, .82f, 2f), new Vector3(1.8f, 1.42f, 2.2f), new Vector3(3.7f, 2.02f, 3f),
                new Vector3(5.7f, 1.42f, 2.2f), new Vector3(7.5f, .82f, 2f) },
            new[] { new Vector3(0f, .82f, 2.1f), new Vector3(1.6f, 1.4f, 2f), new Vector3(3.3f, 2f, 2.3f),
                new Vector3(5.4f, 2.58f, 3.2f), new Vector3(7.5f, 2f, 2.2f), new Vector3(9.2f, 1.4f, 2f), new Vector3(10.9f, .82f, 2.1f) },
            new[] { new Vector3(0f, .84f, 1.9f), new Vector3(1.9f, 1.44f, 2.2f), new Vector3(4f, 1.94f, 2.9f),
                new Vector3(6.2f, 1.44f, 2.1f), new Vector3(8.1f, .84f, 2f) },
            new[] { new Vector3(0f, .82f, 2f), new Vector3(1.8f, 1.42f, 2.2f), new Vector3(3.8f, 1.98f, 2.6f),
                new Vector3(6f, 1.98f, 3f), new Vector3(8.1f, 1.42f, 2.1f), new Vector3(9.9f, .82f, 2f) }
        };

        [MenuItem("Tools/Aevareth/Platformer/Author Additional World Floating Platforms")]
        public static void AuthorAdditionalFloatingPlatforms()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION and no Prefab Mode.");
            float[] starts = { 26f, 65f, 116f, 156f, 198f, 241f, 283f, 326f };
            for (int world = 0; world < AdditionalWorldIds.Length; world++)
            {
                string id = AdditionalWorldIds[world], path = AdditionalPrefabPath(id);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AdditionalMapPath(id));
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (map == null || course.GetComponent<PlatformerAdventureView>()?.CourseCamera == null ||
                        course.transform.Find("Campaign Ground") == null)
                        throw new InvalidOperationException("Extend only an existing complete additional course: " + id);
                    if (course.transform.Find("Floating Platform Trails") != null)
                    {
                        Debug.Log("FLOATING_PLATFORMS_PRESERVED: " + id);
                        continue;
                    }
                    var sprite = LoadElementalSprites(map)["Platform"];
                    var root = new GameObject("Floating Platform Trails").transform;
                    root.SetParent(course.transform, false);
                    for (int cluster = 0; cluster < starts.Length; cluster++)
                    {
                        var group = new GameObject("Trail " + (cluster + 1)).transform;
                        group.SetParent(root, false);
                        float start = starts[cluster] + (cluster % 3 - 1) * (world % 3) * .8f;
                        var shape = FloatingPlatformShapes[(world + cluster) % FloatingPlatformShapes.Length];
                        for (int step = 0; step < shape.Length; step++)
                        {
                            Vector3 point = shape[step];
                            AuthorDiscoveryPlatform(group, sprite, "Floating Platform " + (step + 1),
                                start + point.x, point.y + .02f * ((world + cluster) % 3), point.z, 0f);
                            var artwork = group.GetChild(group.childCount - 1).GetComponentInChildren<SpriteRenderer>();
                            artwork.transform.localScale = Vector3.one * ((point.z + .08f) / sprite.bounds.size.x);
                            artwork.flipX = (world + cluster + step) % 2 != 0;
                        }
                    }
                    // Seat only the new, proportion-preserving artwork on its measured painted walking edge.
                    CalibrateAdditionalTerrain(root.gameObject, map);
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                        throw new InvalidOperationException("Could not save floating platforms in " + path);
                    Debug.Log("FLOATING_PLATFORMS_AUTHORED: " + id + "; trails=8; platforms=" + root.GetComponentsInChildren<BoxCollider2D>(true).Length);
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
        }
    }
}
