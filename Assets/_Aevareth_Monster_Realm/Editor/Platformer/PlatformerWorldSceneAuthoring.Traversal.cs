using System;
using System.Collections.Generic;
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
        public const string ElevationRouteName = "Linear Elevation Route";

        [MenuItem("Tools/Aevareth/Platformer/Author Linear Multi Elevation Routes")]
        public static void AuthorMultiElevationRoutes()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            string selected = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            for (int index = 0; index < RealmAdventureContent.WorldIds.Length; index++)
            {
                string world = RealmAdventureContent.WorldIds[index];
                if (!string.IsNullOrEmpty(selected) && selected != world) continue;
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + world + ".asset");
                string path = CampaignRoot + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[index];
                GameObject course;
                if (index == 0)
                {
                    var scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Single);
                    course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                    AuthorElevationRoute(course, map, index);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(VerdantScene);
                }
                else
                {
                    course = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        AuthorElevationRoute(course, map, index);
                        if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException(path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(course); }
                }
                Debug.Log("MULTI_ELEVATION_AUTHORED " + world);
            }
            AssetDatabase.SaveAssets();
        }

        private static void AuthorElevationRoute(GameObject course, MapDefinition map, int index)
        {
            // Preserve hand edits on a second invocation. This is an additive migration, never a startup rebuild.
            if (course.transform.Find(ElevationRouteName) != null)
            { if (index == 0) PolishForestTerrain(course.transform.Find(ElevationRouteName)); return; }
            float ground = index == 0 ? VerdantLinearCourseAuthoring.GroundVisualY : 0;
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var checkpoints = points.Select(p => (Transform)new SerializedObject(p).FindProperty("_checkpoint").objectReferenceValue)
                .Where(t => t != null).Distinct().ToArray();
            var view = course.GetComponent<PlatformerAdventureView>();
            var camera = course.GetComponentInChildren<PlatformerCamera>(true);
            var cameraFields = new SerializedObject(camera);
            Rect bounds = cameraFields.FindProperty("_bounds").rectValue;
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            var visuals = Enumerable.Range(0, actors.arraySize).Select(i =>
                actors.GetArrayElementAtIndex(i).FindPropertyRelative("Visual").objectReferenceValue as GameObject).Where(v => v != null).Distinct().ToArray();
            var safeX = points.Select(p => p.transform.position.x).Concat(checkpoints.Select(p => p.position.x))
                .Concat(visuals.Select(v => v.transform.position.x)).ToArray();
            float left = bounds.xMin - 1, right = bounds.xMax + 1;
            var spans = new List<Vector3>(); // left, right, surface height
            float height = ground;
            for (float x = left; x < right; x += 3f)
            {
                float desired = ground + .5f * Mathf.Round((1f + Mathf.Sin((x - 12f) / (19f + index))) * (2f + (index % 3) * .5f));
                if (Mathf.Abs(x) < 14f) desired = ground;
                if (!safeX.Any(p => Mathf.Abs(p - x) < 1.1f)) height = Mathf.MoveTowards(height, desired, .5f);
                spans.Add(new Vector3(x, Mathf.Min(right, x + 3f), height));
            }
            float Surface(float x) => spans[Mathf.Clamp(Mathf.FloorToInt((x - left) / 3f), 0, spans.Count - 1)].z;

            // Replace only physical terrain. Story gates, player shapes, interaction triggers and boundary walls retain their owners.
            foreach (var solid in course.GetComponentsInChildren<BoxCollider2D>(true))
            {
                if (solid.isTrigger || solid.GetComponentInParent<PlatformerMotor>() != null ||
                    solid.GetComponentInParent<PlatformerStoryProp>() != null || solid.name == "Barrier Collider") continue;
                float width = solid.size.x * Mathf.Abs(solid.transform.lossyScale.x);
                float depth = solid.size.y * Mathf.Abs(solid.transform.lossyScale.y);
                if (width < 1f || depth > 5f) continue;
                solid.enabled = false;
                foreach (var renderer in solid.GetComponentsInChildren<SpriteRenderer>(true)) renderer.enabled = false;
                if (solid.TryGetComponent<PlatformEffector2D>(out var effector)) effector.enabled = false;
            }
            foreach (var ladder in course.GetComponentsInChildren<PlatformerLadder>(true))
            { ladder.enabled = false; ladder.GetComponent<BoxCollider2D>().enabled = false; }

            var route = new GameObject(ElevationRouteName).transform; route.SetParent(course.transform, false);
            Dictionary<string, Sprite> sprites = index > 0 ? LoadElementalSprites(map) : null;
            Sprite verdant = index == 0 ? AssetDatabase.LoadAssetAtPath<GameObject>(CampaignRoot + "Prefabs/VerdantPlatform.prefab").GetComponent<SpriteRenderer>().sprite : null;
            float offset = index > 0 ? PlatformerWorldArtImport.PlatformSurfaceOffset(map) : 0;
            for (int i = 0; i < spans.Count; i++)
            {
                var span = spans[i];
                var tile = new GameObject("Supported Terrace " + i, typeof(BoxCollider2D)).transform;
                tile.SetParent(route, false);
                float bottom = ground - 3f;
                tile.position = new Vector3((span.x + span.y) * .5f, (span.z + bottom) * .5f, 0);
                tile.GetComponent<BoxCollider2D>().size = new Vector2(span.y - span.x + .005f, span.z - bottom);
                // Repeated native-sized rock/earth strata connect the cap to the ground beneath it.
                for (float y = bottom; y < span.z - .2f; y += 2.25f)
                    ElevationArt(tile, "Terrain Stratum", sprites != null ? sprites["Terrain"] : verdant,
                        tile.position.x, y, span.y - span.x + .045f, Mathf.Min(2.5f, span.z - y), 1);
                ElevationArt(tile, "Walkable Surface", sprites != null ? sprites["Platform"] : verdant,
                    tile.position.x, span.z - .44f + offset * (.55f / .6f), span.y - span.x + .045f, .55f, 2);
            }
            // Designated roots/ropes guide the body up the face and over its lip. Decorative art has no climb volume.
            for (int i = 1; i < spans.Count - 1; i++)
            {
                if (i % 7 != index % 7 || spans[i].z - spans[i - 1].z < .4f) continue;
                float x = spans[i].x, low = spans[i - 1].z + .03f, high = spans[i].z + .03f;
                var climb = new GameObject("Authored Climb " + i, typeof(BoxCollider2D), typeof(PlatformerLadder)).transform;
                climb.SetParent(route, false);
                climb.position = new Vector3(x - .05f, (low + high) * .5f + .7f, 0);
                var box = climb.GetComponent<BoxCollider2D>(); box.isTrigger = true; box.size = new Vector2(2f, high - low + 2f);
                Transform Landing(string name, float px, float py)
                { var t = new GameObject(name).transform; t.SetParent(climb, false); t.position = new Vector3(px, py, 0); return t; }
                var fields = new SerializedObject(climb.GetComponent<PlatformerLadder>());
                fields.FindProperty("_automaticTraversal").boolValue = true;
                fields.FindProperty("_lowerLanding").objectReferenceValue = Landing("Lower Landing", x - .65f, low);
                fields.FindProperty("_crestLanding").objectReferenceValue = Landing("Crest Landing", x - .65f, high);
                fields.FindProperty("_upperLanding").objectReferenceValue = Landing("Upper Landing", x + .65f, high);
                fields.ApplyModifiedPropertiesWithoutUndo();
                Sprite vine = AssetDatabase.LoadAssetAtPath<Sprite>(CampaignRoot + "Art/Worlds/Platformer/Star/star-blight-vines.png");
                if (vine != null) ElevationArt(climb, "Climbable Roots", vine, x - .65f, low - .1f, .35f, high - low + .8f, 3);
            }
            foreach (var point in points)
            {
                var p = point.transform.position; p.y = Surface(p.x) + 1f; point.transform.position = p;
                point.GetComponent<BoxCollider2D>().size = new Vector2(point.GetComponent<BoxCollider2D>().size.x, 2.2f);
            }
            foreach (var checkpoint in checkpoints)
            { var p = checkpoint.position; p.y = Surface(p.x) + .03f; checkpoint.position = p; }
            foreach (var visual in visuals)
            { var p = visual.transform.position; p.y = Surface(p.x); visual.transform.position = p; }
            // Story stage objects are siblings of their state owner. Move their saved roots, preserving all stage bindings.
            var story = course.transform.Find("Falling Star Story");
            if (story != null)
                foreach (Transform child in story)
                    if (child.GetComponent<PlatformerQuestMarker>() == null && child.GetComponent<PlatformerStoryProp>() == null)
                        child.position += Vector3.up * (Surface(child.position.x) - ground);
            foreach (var particle in course.GetComponentsInChildren<PlatformerLegendaryReveal>(true))
            {
                var fields = new SerializedObject(particle);
                var burst = fields.FindProperty("_particles").objectReferenceValue as ParticleSystem;
                if (burst != null) { var p = burst.transform.position; p.y = Surface(p.x) + .8f; burst.transform.position = p; }
            }
            var spawn = course.transform.Find("Entry Spawn");
            if (spawn != null) { var p = spawn.position; p.y = Surface(p.x) + .03f; spawn.position = p; }
            var motor = course.GetComponentInChildren<PlatformerMotor>(true);
            var playerPosition = motor.transform.position; playerPosition.y = Surface(playerPosition.x) + .03f; motor.transform.position = playerPosition;
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            var guideFields = new SerializedObject(guide); guideFields.FindProperty("_routes").arraySize = 0; guideFields.ApplyModifiedPropertiesWithoutUndo();
            bounds.yMax = Mathf.Max(bounds.yMax, ground + 13f);
            cameraFields.FindProperty("_bounds").rectValue = bounds; cameraFields.ApplyModifiedPropertiesWithoutUndo();
            PlatformerDiscoveryAuthoring.Bind(course);
            if (index == 0) PolishForestTerrain(route);
        }

        private static void PolishForestTerrain(Transform route)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(AdventureArtworkImport.Folder + "forest-earth.png").OfType<Sprite>().ToDictionary(s => s.name);
            if (!sprites.ContainsKey("Fill")) throw new InvalidOperationException("Import the continuous forest terrain first.");
            foreach (Transform terrace in route)
            {
                if (!terrace.name.StartsWith("Supported Terrace", StringComparison.Ordinal)) continue;
                if (terrace.Find("Continuous Earth") != null) continue;
                foreach (var art in terrace.GetComponentsInChildren<SpriteRenderer>(true)) art.enabled = false;
                var box = terrace.GetComponent<BoxCollider2D>();
                float top = terrace.position.y + box.size.y * .5f, bottom = top - box.size.y;
                ElevationArt(terrace, "Continuous Earth", sprites["Fill"], terrace.position.x, bottom - 2f, box.size.x + .04f, box.size.y + 1.75f, 1);
                ElevationArt(terrace, "Grass Lip", sprites["Cap"], terrace.position.x, top - .3f, box.size.x + .04f, .3f, 2);
            }
        }

        private static void ElevationArt(Transform parent, string name, Sprite sprite, float x, float y, float width, float height, int order)
        {
            var art = new GameObject(name, typeof(SpriteRenderer)).transform; art.SetParent(parent, false);
            var renderer = art.GetComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = order;
            FitPresentationArtwork(art, sprite, x, y, width, height, false);
        }
    }
}
