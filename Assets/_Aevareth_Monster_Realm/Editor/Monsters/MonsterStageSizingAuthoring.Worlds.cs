using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class MonsterStageSizingAuthoring
    {
        private const float WorldLabelClearance = .15f;

        private static int AuthorWorlds(MonsterStageSizing policy)
        {
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Close Prefab Mode before authoring monster sizes.");
            // Validate every saved owner before changing the first course. Verdant's prefab is
            // still a supported template; its scene also owns the later exploration additions.
            var paths = RealmAdventureCatalog.Load().Worlds.Select(map =>
            {
                if (map == null) throw new InvalidOperationException("Missing canonical course map.");
                bool original = RealmAdventureContent.WorldIds.Contains(map.Id);
                string path = CoursePrefabPath(map);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponent<PlatformerAdventureView>() == null || EditorUtility.IsDirty(asset))
                    throw new InvalidOperationException("Preserve the missing, incomplete or dirty course: " + path);
                return (Path: path, Original: original);
            }).ToArray();
            string verdantPath = Root + "Scenes/Platformer/Verdant Reach.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(verdantPath) == null)
                throw new InvalidOperationException("The saved Verdant scene owns additional monster sockets.");

            int changes = 0;
            foreach (var entry in paths)
            {
                string path = entry.Path;
                var course = PrefabUtility.LoadPrefabContents(path);
                int changed = 0;
                try
                {
                    changed = FitWorldCourse(course, policy);
                    if (entry.Original) changed += AuthorWorldCamera(course, policy) + AuthorWorldFarCoverage(course);
                    if (changed == 0) continue;
                    SaveCoursePrefab(course, path, "m_LocalScale", "m_LocalPosition", "_minimumHorizontalHalfSpan", "_offset");
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                changes += changed;
            }

            var scene = EditorSceneManager.OpenScene(verdantPath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                int changed = FitWorldCourse(course.gameObject, policy) + AuthorWorldCamera(course.gameObject, policy) + AuthorWorldFarCoverage(course.gameObject);
                if (changed > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Verdant monster presentation.");
                }
                changes += changed;
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            return changes;
        }

        private static string CoursePrefabPath(MapDefinition map)
        {
            string name = map.Id == "verdant-reach" ? "VerdantCourse" : map.Id == "tideglass-coast" ?
                "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course";
            return RealmAdventureContent.WorldIds.Contains(map.Id) ? Root + "Prefabs/" + name + ".prefab" :
                PlatformerWorldSceneAuthoring.WildHabitatPrefabPath(map.Id);
        }

        /// <summary>Saves an edited course template, keeping every authored field outside <paramref name="fields"/> byte for byte.</summary>
        private static void SaveCoursePrefab(GameObject course, string path, params string[] fields)
        {
            string original = File.ReadAllText(path);
            if (PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                throw new InvalidOperationException("Could not save monster presentation in " + path);
            try { File.WriteAllText(path, MonsterCanonicalSpriteAuthoring.MergeAuthoredFields(original, File.ReadAllText(path), fields)); }
            catch
            {
                File.WriteAllText(path, original);
                throw;
            }
        }

        /// <summary>
        /// Re-fits each campaign Guardian's course artwork to the form its battle resolves (the team lead at its level), so
        /// exploration and battle show the same creature. Run it again after changing a Guardian's level, lead or form.
        /// </summary>
        [MenuItem("Tools/Aevareth/Monsters/Align Guardian Course Art")]
        public static void AlignGuardianCourseArt()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var policy = AssetDatabase.LoadAssetAtPath<MonsterStageSizing>(PolicyPath);
            if (policy == null) throw new InvalidOperationException("Missing saved monster sizing policy.");
            int aligned = 0;
            foreach (var map in RealmAdventureCatalog.Load().Worlds.Where(world => world != null && !world.IsEndless))
            {
                var guardian = map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId);
                if (!guardian.TryGetTrainerTeam(out var team, out string error))
                    throw new InvalidOperationException(map.Id + ": " + error);
                var lead = team[0];
                int stage = lead.Monster.ResolveEvolutionStage(lead.Level, lead.Stage);
                string path = CoursePrefabPath(map);
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var visual = course.transform.Find("Course Visual - " + map.GuardianChallengeNodeId);
                    if (visual == null) throw new InvalidOperationException("Preserve the missing Guardian course visual: " + path);
                    var body = visual.GetComponentsInChildren<SpriteRenderer>(true)
                        .Single(renderer => renderer.sprite != null && policy.TryGetForm(renderer.sprite, out _, out _));
                    policy.TryGetForm(body.sprite, out var shown, out int shownStage);
                    if (shown == lead.Monster && shownStage == stage) continue;
                    UpdateWorldEncounterSprite(visual.gameObject, lead.Monster.GetFrontForStage(stage), policy);
                    SaveCoursePrefab(course, path, "m_Sprite", "m_LocalScale", "m_LocalPosition");
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("GUARDIAN_COURSE_ART_ALIGNED " + map.Id + " stage " + stage);
                aligned++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("GUARDIAN_COURSE_ART_DONE aligned=" + aligned);
        }

        private static int AuthorWorldCamera(GameObject course, MonsterStageSizing policy)
        {
            var follow = course.GetComponent<PlatformerAdventureView>()?.CourseCamera?.GetComponent<PlatformerCamera>();
            if (follow == null) throw new InvalidOperationException("Preserve the course's existing following camera.");
            var fields = new SerializedObject(follow);
            var minimum = fields.FindProperty("_minimumHorizontalHalfSpan");
            var offset = fields.FindProperty("_offset");
            bool changed = false;
            // The Inspector value is a minimum allowance. Explicit authoring may raise
            // capacity for new forms or family tuning, but never narrows a wider custom lens.
            Vector2 position = offset.vector2Value;
            if (Mathf.Approximately(position.x, 0f)) { position.x = .5f; offset.vector2Value = position; changed = true; }
            float required = RequiredWorldHalfSpan(course, policy, position.x);
            if (required > minimum.floatValue + .0001f)
            {
                minimum.floatValue = required;
                changed = true;
            }
            if (!changed) return 0;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(follow);
            if (PrefabUtility.IsPartOfPrefabInstance(follow)) PrefabUtility.RecordPrefabInstancePropertyModifications(follow);
            return 1;
        }

        private static float RequiredWorldHalfSpan(GameObject course, MonsterStageSizing policy, float cameraOffset)
        {
            float required = 3.1f;
            var presenter = course.GetComponent<PlatformerStoryPresentation>();
            if (presenter == null) return required;
            var actors = new SerializedObject(presenter).FindProperty("_actors");
            var theme = CommerceUiTheme.Load();
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                var trigger = actor.FindPropertyRelative("Trigger").objectReferenceValue as Collider2D;
                var point = trigger != null ? trigger.GetComponent<PlatformerStoryPoint>() : null;
                if (visual == null || point == null) continue;
                var checkpoint = new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue as Transform;
                if (checkpoint == null) throw new InvalidOperationException("Preserve the monster's saved checkpoint: " + visual.name);
                float cameraX = checkpoint.position.x + cameraOffset;
                foreach (var renderer in visual.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (renderer.sprite == null || !policy.TryGetForm(renderer.sprite, out _, out _)) continue;
                    Rect visible = policy.VisibleBounds(renderer.sprite, theme != null ? theme.VisibleBounds(renderer.sprite) : new Rect(0, 0, 1, 1));
                    foreach (Vector2 corner in new[] { visible.min, visible.max, new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMin) })
                    {
                        float x = renderer.transform.TransformPoint(MonsterStageSizing.WorldSpritePoint(renderer, corner)).x;
                        // Actual checkpoint clearance can exceed the usual 1.4-unit approach.
                        // Reserve two percent of the viewport at either edge without moving that checkpoint.
                        required = Mathf.Max(required, Mathf.Abs(x - cameraX) / .96f);
                    }
                }
            }
            return Mathf.Ceil((required - .0001f) * 20f) / 20f;
        }

        internal static int AuthorWorldFarCoverage(GameObject course)
        {
            var camera = course.GetComponent<PlatformerAdventureView>()?.CourseCamera;
            var follow = camera != null ? camera.GetComponent<PlatformerCamera>() : null;
            var parallax = course.GetComponent<PlatformerParallax>();
            if (follow == null || parallax == null)
                throw new InvalidOperationException("Preserve the course's existing camera and parallax owners.");
            var group = course.transform.Find("Elemental Presentation/Far Parallax");
            var tiles = (group != null ? group.GetComponentsInChildren<SpriteRenderer>(true) :
                course.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer =>
                    renderer.name.StartsWith("Distant Valley", StringComparison.Ordinal) ||
                    renderer.name.StartsWith("Regional Distant Valley", StringComparison.Ordinal)).ToArray())
                .OrderBy(renderer => renderer.bounds.center.x).ToArray();
            if (tiles.Length < 3 || group != null && (tiles.Length != 3 || group.childCount != 3 ||
                group.GetComponentsInChildren<Component>(true).Any(component => !(component is Transform) && !(component is SpriteRenderer))))
                throw new InvalidOperationException("Preserve unexpected far scenery instead of rebuilding its hierarchy.");

            var layers = new SerializedObject(parallax).FindProperty("_layers");
            foreach (var tile in tiles)
            {
                if (tile.sprite == null || tile.sprite != tiles[0].sprite || tile.drawMode != SpriteDrawMode.Simple ||
                    tile.bounds.size.y <= .001f || tile.bounds.size.x <= .001f ||
                    tile.transform.childCount != 0 || tile.GetComponents<Component>().Any(component => !(component is Transform) && !(component is SpriteRenderer)) ||
                    Mathf.Abs(tile.bounds.center.y - tiles[0].bounds.center.y) > .001f ||
                    Mathf.Abs(tile.bounds.size.x - tiles[0].bounds.size.x) > .001f ||
                    Mathf.Abs(tile.bounds.size.y - tiles[0].bounds.size.y) > .001f ||
                    Enumerable.Range(0, layers.arraySize).Count(index => layers.GetArrayElementAtIndex(index)
                        .FindPropertyRelative("Transform").objectReferenceValue == tile.transform) != 1)
                    throw new InvalidOperationException("Far coverage requires the existing bound artwork-only repeated tiles: " + tile.name);
            }
            for (int i = 1; i < tiles.Length; i++)
                if (Mathf.Abs(tiles[i].bounds.min.x - tiles[i - 1].bounds.max.x) > .01f)
                    throw new InvalidOperationException("Preserve the authored far scenery spacing instead of rebuilding it.");

            var fields = new SerializedObject(follow);
            Rect level = fields.FindProperty("_bounds").rectValue;
            float largestHalfHeight = Mathf.Max(camera.orthographicSize,
                fields.FindProperty("_minimumHorizontalHalfSpan").floatValue / (9f / 20f));
            var middle = group != null ? tiles[tiles.Length / 2] : tiles.Single(tile => tile.name == "Distant Valley");
            Vector3 center = middle.bounds.center;
            // Battle returns rebase parallax after the camera snaps. Cover its existing
            // vertical travel bounds as well as the tallest supported lens, without moving art.
            float halfHeight = Mathf.Max(largestHalfHeight + Mathf.Abs(center.y - camera.transform.position.y),
                Mathf.Max(center.y - level.yMin, level.yMax - center.y)) + .1f;
            float factor = halfHeight / middle.bounds.extents.y;
            if (factor <= 1.00001f) return 0; // Keep any wider designer-authored backdrop.
            if (group != null)
            {
                Vector3 scale = group.localScale;
                group.localScale = new Vector3(scale.x * factor, scale.y * factor, scale.z);
                group.position += center - middle.bounds.center;
                RecordWorldTransform(group);
                return 1;
            }

            // Verdant's distant tiles are siblings of gameplay objects, so scale only
            // those existing tiles about their original center and preserve the repeat spacing.
            foreach (var tile in tiles)
            {
                Vector3 before = tile.bounds.center;
                Vector3 scale = tile.transform.localScale;
                tile.transform.localScale = new Vector3(scale.x * factor, scale.y * factor, scale.z);
                tile.transform.position += center + (before - center) * factor - tile.bounds.center;
                RecordWorldTransform(tile.transform);
            }
            return tiles.Length;
        }

        /// <summary>Fits only existing artwork and necessary caption clearance in an in-memory course.</summary>
        public static int FitWorldCourse(GameObject course, MonsterStageSizing policy)
        {
            if (course == null || policy == null) throw new ArgumentNullException();
            int changes = 0;
            foreach (var renderer in course.GetComponentsInChildren<SpriteRenderer>(true))
                if (FitWorld(renderer, policy)) changes++;

            return changes + EnsureWorldLabelClearance(course, policy);
        }

        internal static int EnsureWorldLabelClearance(GameObject course, MonsterStageSizing policy)
        {
            var presenter = course.GetComponent<PlatformerStoryPresentation>();
            if (presenter == null) return 0; // Verdant's original template owns no story presenter.
            int changes = 0;
            var actors = new SerializedObject(presenter).FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var visual = actors.GetArrayElementAtIndex(i).FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                if (visual == null) continue;
                var monsters = visual.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(renderer => renderer.sprite != null && policy.TryGetForm(renderer.sprite, out _, out _)).ToArray();
                if (monsters.Length > 0 && ClearWorldLabel(visual.transform, monsters.Max(renderer => WorldVisibleTop(renderer, policy)))) changes++;
            }
            return changes;
        }

        internal static bool UpdateWorldEncounterSprite(GameObject visual, Sprite expected, MonsterStageSizing policy)
        {
            if (expected == null || !policy.TryGetForm(expected, out _, out _))
                throw new InvalidOperationException("Missing canonical encounter artwork for " + visual.name);
            var renderer = visual.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(candidate => candidate.sprite != null && policy.TryGetForm(candidate.sprite, out _, out _));
            if (renderer.sprite == expected) return false;

            Vector3 ground = policy.WorldGroundPoint(renderer);
            renderer.sprite = expected;
            FitWorld(renderer, policy, ground);
            RecordWorldTransform(renderer.transform);
            EditorUtility.SetDirty(renderer);
            if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            ClearWorldLabel(visual.transform, WorldVisibleTop(renderer, policy));
            return true;
        }

        private static bool ClearWorldLabel(Transform visual, float top)
        {
            var label = visual.Find("Location Label");
            if (label == null || label.GetComponent<TextMesh>() == null) return false;
            float rise = top + WorldLabelClearance - label.position.y;
            if (rise <= .0001f) return false;
            label.position += Vector3.up * rise;
            RecordWorldTransform(label);
            // Keep the designer's shadow offset and typography intact.
            var shadow = visual.Find("Location Label Shadow");
            if (shadow != null)
            {
                shadow.position += Vector3.up * rise;
                RecordWorldTransform(shadow);
            }
            return true;
        }

        /// <summary>Uses the shared family/form policy without moving the authored ground contact.</summary>
        public static bool FitWorld(SpriteRenderer renderer, MonsterStageSizing policy)
            => FitWorld(renderer, policy, null);

        private static bool FitWorld(SpriteRenderer renderer, MonsterStageSizing policy, Vector3? ground)
        {
            if (renderer == null || renderer.sprite == null || policy == null ||
                !policy.TryGetForm(renderer.sprite, out _, out _)) return false;
            if (renderer.drawMode != SpriteDrawMode.Simple || renderer.GetComponentsInChildren<Collider2D>(true).Length != 0)
                throw new InvalidOperationException("Monster sizing requires a simple artwork-only socket: " + renderer.name);
            Bounds bounds = renderer.sprite.bounds;
            Vector3 worldScale = renderer.transform.lossyScale;
            if (bounds.size.x <= 0f || bounds.size.y <= 0f || Mathf.Abs(worldScale.x) < .000001f || Mathf.Abs(worldScale.y) < .000001f)
                throw new InvalidOperationException("Monster artwork needs nonzero bounds and scale: " + renderer.name);
            if (!policy.FitWorldSprite(renderer, ground ?? policy.WorldGroundPoint(renderer))) return false;
            RecordWorldTransform(renderer.transform);
            return true;
        }

        private static float WorldVisibleTop(SpriteRenderer renderer, MonsterStageSizing policy)
        {
            var theme = CommerceUiTheme.Load();
            Rect visible = policy.VisibleBounds(renderer.sprite, theme != null ? theme.VisibleBounds(renderer.sprite) : new Rect(0, 0, 1, 1));
            float top = float.NegativeInfinity;
            foreach (Vector2 corner in new[] { new Vector2(visible.xMin, visible.yMin), new Vector2(visible.xMax, visible.yMin),
                new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMax) })
                top = Mathf.Max(top, renderer.transform.TransformPoint(MonsterStageSizing.WorldSpritePoint(renderer, corner)).y);
            return top;
        }

        private static void RecordWorldTransform(Transform transform)
        {
            EditorUtility.SetDirty(transform);
            if (PrefabUtility.IsPartOfPrefabInstance(transform)) PrefabUtility.RecordPrefabInstancePropertyModifications(transform);
        }
    }
}
