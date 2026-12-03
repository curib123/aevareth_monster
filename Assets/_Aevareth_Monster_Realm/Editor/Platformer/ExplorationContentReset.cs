using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, idempotent exploration content reset. Deletes every NPC, creature, trainer, chest, camp, Legendary hide, story prop,
    /// and story trigger from the saved courses. Objective guidance belongs to the persistent course HUD, not retired story content.
    /// Terrain, scenery, parallax, ambient flights, the HUD and its guide/marker, the player and the few triggers the course still runs on stay: passages,
    /// passage landings and each world's entry. Art and data files are never touched.
    /// Set AEVARETH_RESET_DRY_RUN=1 to only log what would go. Run in a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.
    /// </summary>
    public static class ExplorationContentReset
    {
        private const string PrefabFolder = "Assets/_Aevareth_Monster_Realm/Prefabs";
        private const string SceneFolder = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer";
        private const string WorldMapScene = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        public static readonly string[] StoryGroups = { "Falling Star Story", "Local restorations" };
        public const string LegendaryCluePrefix = "Legendary Clues - ";
        public static readonly Type[] ContentComponents =
        {
            typeof(PlatformerTreasureChest), typeof(PlatformerLegendaryReveal), typeof(PlatformerDiscoveryMotion),
            typeof(PlatformerResidentPatrol),
            typeof(PlatformerStoryProp), typeof(PlatformerRestorationMotion)
        };

        [MenuItem("Tools/Aevareth/Platformer/Reset Exploration Content")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            bool dryRun = Environment.GetEnvironmentVariable("AEVARETH_RESET_DRY_RUN") == "1";
            if (!dryRun && RealmAdventureCatalog.Load()?.Worlds.Any(map => map != null && map.Nodes.Any(node => node != null &&
                !node.IsRetired && (node.StandaloneGameplay || node.StandaloneWildEncounter || node.EndlessGameplay || node.PostgameGameplay))) == true)
                throw new InvalidOperationException("The exploration reset requires an unpublished foundation. Published course gameplay is preserved.");
            var passages = PassageLocations();
            var kept = KeptLocations();
            int total = 0;
            // A course scene can name characters that live inside its course prefab (Verdant). Collect those first and remove them
            // in the prefab, the only place they can be deleted.
            var owned = new Dictionary<string, List<int[]>>(StringComparer.Ordinal);
            foreach (string path in CourseScenes())
            {
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var view in Object.FindObjectsByType<PlatformerAdventureView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Clean(view, passages, kept, path, true, owned, null);
            }
            foreach (string path in CoursePrefabs())
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var extra = owned.TryGetValue(path, out var paths)
                        ? paths.Select(indices => Resolve(root, indices)).Where(go => go != null).ToArray()
                        : Array.Empty<GameObject>();
                    int removed = Clean(root.GetComponent<PlatformerAdventureView>(), passages, kept, path, dryRun, null, extra);
                    if (removed > 0 && !dryRun) PrefabUtility.SaveAsPrefabAsset(root, path);
                    total += removed;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (string path in CourseScenes())
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int removed = 0;
                foreach (var view in Object.FindObjectsByType<PlatformerAdventureView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    removed += Clean(view, passages, kept, path, dryRun, null, null);
                if (removed == 0 || dryRun) { total += removed; continue; }
                var instances = scene.GetRootGameObjects().Where(PrefabUtility.IsOutermostPrefabInstanceRoot).ToArray();
                if (instances.Length > 0) PrefabUtility.RemoveUnusedOverrides(instances, InteractionMode.AutomatedAction);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
                total += removed;
            }
            total += PruneSceneOnlyLocations(kept, dryRun);
            if (!dryRun) AssetDatabase.SaveAssets();
            Debug.Log((dryRun ? "EXPLORATION_RESET_DRY_RUN " : "EXPLORATION_RESET_DONE ") + total);
        }

        public static IEnumerable<string> CoursePrefabs() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<PlatformerAdventureView>() != null)
                .OrderBy(path => path, StringComparer.Ordinal);

        public static IEnumerable<string> CourseScenes() =>
            AssetDatabase.FindAssets("t:Scene", new[] { SceneFolder }).Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal);

        /// <summary>World/location keys of every passage; their landmark actors are the only actors a course keeps.</summary>
        public static HashSet<string> PassageLocations()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition"))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var node in map?.Nodes ?? Array.Empty<MapNodeDefinition>())
                    if (node != null && node.Trigger == NodeTrigger.Portal) keys.Add(map.Id + "/" + node.Id);
            }
            return keys;
        }

        /// <summary>
        /// World/location keys whose triggers the course still runs on: passages, every passage landing, and each world's first
        /// location, where a world with no saved position starts.
        /// </summary>
        public static HashSet<string> KeptLocations()
        {
            var keys = PassageLocations();
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition"))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                var first = map?.Nodes?.FirstOrDefault(node => node != null && !string.IsNullOrWhiteSpace(node.Id));
                if (first != null) keys.Add(map.Id + "/" + first.Id);
                foreach (var node in map?.Nodes ?? Array.Empty<MapNodeDefinition>())
                    if (node != null && node.Trigger == NodeTrigger.Portal && !string.IsNullOrEmpty(node.TargetNodeId))
                        keys.Add(node.TargetWorldId + "/" + node.TargetNodeId);
            }
            return keys;
        }

        public static bool IsKeptPoint(HashSet<string> kept, PlatformerStoryPoint point)
        {
            var fields = new SerializedObject(point);
            string world = fields.FindProperty("_worldId").stringValue;
            return IsPassage(kept, world, fields.FindProperty("_locationId").stringValue) ||
                IsPassage(kept, world, fields.FindProperty("_alternativeLocationId").stringValue);
        }

        /// <summary>The World Map course registry names Verdant checkpoints saved only in its scene; keep the names that still exist.</summary>
        private static int PruneSceneOnlyLocations(HashSet<string> kept, bool dryRun)
        {
            var scene = EditorSceneManager.OpenScene(WorldMapScene, OpenSceneMode.Single);
            var owner = Object.FindObjectsByType<WorldMapScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            var fields = new SerializedObject(owner);
            var courses = fields.FindProperty("_courseScenes");
            int removed = 0;
            for (int i = 0; i < courses.arraySize; i++)
            {
                var course = courses.GetArrayElementAtIndex(i);
                string world = (course.FindPropertyRelative("Map").objectReferenceValue as MapDefinition)?.Id;
                var locations = course.FindPropertyRelative("SceneOnlyLocations");
                for (int j = locations.arraySize - 1; j >= 0; j--)
                {
                    string location = locations.GetArrayElementAtIndex(j).stringValue;
                    if (IsPassage(kept, world, location)) continue;
                    Debug.Log("EXPLORATION_RESET_REMOVE " + WorldMapScene + " :: scene-only " + world + "/" + location);
                    locations.DeleteArrayElementAtIndex(j);
                    removed++;
                }
            }
            if (removed == 0 || dryRun) return removed;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + WorldMapScene);
            return removed;
        }

        public static bool IsPassage(HashSet<string> passages, string world, string location) =>
            !string.IsNullOrEmpty(location) && passages.Contains(world + "/" + location);

        /// <param name="owned">When set, only collects objects owned by the course prefab, by prefab path and child-index path.</param>
        /// <param name="extra">Objects a course scene asked this prefab to remove.</param>
        private static int Clean(PlatformerAdventureView view, HashSet<string> passages, HashSet<string> kept, string source, bool dryRun,
            Dictionary<string, List<int[]>> owned, GameObject[] extra)
        {
            if (view == null) throw new InvalidOperationException(source + " has no course view.");
            var doomed = new HashSet<GameObject>();
            int edits = 0;
            var presentation = view.GetComponent<PlatformerStoryPresentation>();
            if (presentation != null)
            {
                var fields = new SerializedObject(presentation);
                var actors = fields.FindProperty("_actors");
                for (int i = actors.arraySize - 1; i >= 0; i--)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    string world = actor.FindPropertyRelative("WorldId").stringValue;
                    if (IsPassage(passages, world, actor.FindPropertyRelative("LocationId").stringValue) ||
                        IsPassage(passages, world, actor.FindPropertyRelative("AlternativeLocationId").stringValue)) continue;
                    if (actor.FindPropertyRelative("Visual").objectReferenceValue is GameObject visual) doomed.Add(visual);
                    if (actor.FindPropertyRelative("PracticeSign").objectReferenceValue is GameObject sign) doomed.Add(sign);
                    actors.DeleteArrayElementAtIndex(i);
                    edits++;
                }
                if (!dryRun) fields.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var type in ContentComponents)
                foreach (var component in view.GetComponentsInChildren(type, true)) doomed.Add(component.gameObject);
            foreach (var transform in view.GetComponentsInChildren<Transform>(true))
                if (transform.parent == view.transform && StoryGroups.Contains(transform.name) ||
                    transform.name.StartsWith(LegendaryCluePrefix, StringComparison.Ordinal)) doomed.Add(transform.gameObject);
            // Creatures drawn outside the actor list (the Verdant companions and guardian) go by their monster art.
            foreach (var renderer in view.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.sprite != null && renderer.GetComponentInParent<PlatformerAvatar>(true) == null &&
                    AssetDatabase.GetAssetPath(renderer.sprite).Contains("/Art/Monsters/")) doomed.Add(renderer.gameObject);
            if (extra != null) doomed.UnionWith(extra);

            // Story triggers go with their own checkpoints. A checkpoint a kept trigger still uses stays.
            var keptPoints = view.GetComponentsInChildren<PlatformerStoryPoint>(true).Where(point => IsKeptPoint(kept, point)).ToArray();
            if (keptPoints.Length == 0) throw new InvalidOperationException(source + " would lose every trigger, including its entry.");
            var keptCheckpoints = new HashSet<Object>(keptPoints.Select(point => new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue));
            foreach (var point in view.GetComponentsInChildren<PlatformerStoryPoint>(true))
            {
                if (keptPoints.Contains(point)) continue;
                doomed.Add(point.gameObject);
                if (new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue is Transform checkpoint &&
                    !keptCheckpoints.Contains(checkpoint) && checkpoint.name.Contains("Checkpoint")) doomed.Add(checkpoint.gameObject);
            }

            // A nested prefab (a chest) goes as a whole. Anything owned by the course prefab itself is cleaned in that prefab first.
            var targets = new HashSet<GameObject>();
            foreach (var go in doomed)
            {
                if (go == null) continue;
                var target = go;
                if (PrefabUtility.IsPartOfPrefabInstance(go))
                {
                    var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                    if (instance == view.gameObject || view.transform.IsChildOf(instance.transform))
                    {
                        if (owned != null) { RecordOwned(owned, go); continue; }
                        if (dryRun) continue;
                        throw new InvalidOperationException(source + ": " + Path(go) + " belongs to the course prefab; clean that prefab first.");
                    }
                    target = instance;
                }
                targets.Add(target);
            }
            if (owned != null) return 0;
            var keep = Protected(view, keptPoints);
            var roots = targets.Where(go => !HasDoomedAncestor(go, targets)).ToList();
            foreach (var go in roots)
            {
                var guarded = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => keep.Contains(t.gameObject));
                if (guarded != null)
                    throw new InvalidOperationException(source + ": " + Path(go) + " holds " + Path(guarded.gameObject) + ", which the course still needs.");
                Debug.Log("EXPLORATION_RESET_REMOVE " + source + " :: " + Path(go));
            }
            if (!dryRun)
            {
                foreach (var go in roots) Object.DestroyImmediate(go);
                var fields = new SerializedObject(view);
                var points = fields.FindProperty("_storyPoints");
                for (int i = points.arraySize - 1; i >= 0; i--)
                    if (points.GetArrayElementAtIndex(i).objectReferenceValue == null) points.DeleteArrayElementAtIndex(i);
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
            ReportLeftovers(view, source, dryRun ? doomed : null);
            return roots.Count + edits;
        }

        /// <summary>Objects the course still needs: HUD guidance, player, camera, and each kept trigger with its checkpoint and respawn.</summary>
        private static HashSet<GameObject> Protected(PlatformerAdventureView view, PlatformerStoryPoint[] keptPoints)
        {
            var keep = new HashSet<GameObject> { view.gameObject };
            foreach (var guide in view.GetComponentsInChildren<PlatformerQuestGuide>(true)) keep.Add(guide.gameObject);
            foreach (var marker in view.GetComponentsInChildren<PlatformerQuestMarker>(true)) keep.Add(marker.gameObject);
            foreach (var panel in view.GetComponentsInChildren<PlatformerObjectivePanel>(true)) keep.Add(panel.gameObject);
            foreach (var avatar in view.GetComponentsInChildren<PlatformerAvatar>(true)) keep.Add(avatar.gameObject);
            foreach (var camera in view.GetComponentsInChildren<PlatformerCamera>(true)) keep.Add(camera.gameObject);
            foreach (var point in keptPoints)
            {
                keep.Add(point.gameObject);
                var fields = new SerializedObject(point);
                foreach (string name in new[] { "_checkpoint", "_respawn", "_player" })
                    if (fields.FindProperty(name).objectReferenceValue is Component component) keep.Add(component.gameObject);
            }
            return keep;
        }

        private static void RecordOwned(Dictionary<string, List<int[]>> owned, GameObject go)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(go);
            string path = AssetDatabase.GetAssetPath(source);
            if (source == null || string.IsNullOrEmpty(path)) return;
            var indices = new List<int>();
            for (var transform = source.transform; transform.parent != null; transform = transform.parent) indices.Insert(0, transform.GetSiblingIndex());
            if (!owned.TryGetValue(path, out var list)) owned[path] = list = new List<int[]>();
            list.Add(indices.ToArray());
        }

        private static GameObject Resolve(GameObject root, int[] indices)
        {
            var transform = root.transform;
            foreach (int index in indices)
            {
                if (index >= transform.childCount) return null;
                transform = transform.GetChild(index);
            }
            return transform.gameObject;
        }

        private static bool HasDoomedAncestor(GameObject go, HashSet<GameObject> doomed)
        {
            for (var parent = go.transform.parent; parent != null; parent = parent.parent)
                if (doomed.Contains(parent.gameObject)) return true;
            return false;
        }

        /// <summary>Lists character, creature or chest artwork the rules above did not reach, so nothing slips through unseen.</summary>
        private static void ReportLeftovers(PlatformerAdventureView view, string source, HashSet<GameObject> pending)
        {
            foreach (var renderer in view.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.sprite == null || renderer.GetComponentInParent<PlatformerAvatar>(true) != null) continue;
                if (pending != null && pending.Any(go => renderer.transform.IsChildOf(go.transform))) continue;
                string art = AssetDatabase.GetAssetPath(renderer.sprite);
                string name = renderer.sprite.name;
                if (art.Contains("/Monsters/") || name.Contains("Chibi") || art.EndsWith("-cast.png", StringComparison.Ordinal) ||
                    art.Contains("chest", StringComparison.OrdinalIgnoreCase))
                    Debug.LogWarning("EXPLORATION_RESET_LEFTOVER " + source + " :: " + Path(renderer.gameObject) + " => " + art + ":" + name);
            }
        }

        private static string Path(GameObject go)
        {
            string path = go.name;
            for (var parent = go.transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
            return path;
        }
    }
}
