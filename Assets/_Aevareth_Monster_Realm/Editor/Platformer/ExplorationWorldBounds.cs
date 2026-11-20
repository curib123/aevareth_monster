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
    /// Explicit, idempotent resize of the ten exploration courses to <see cref="Width"/>. Moves the passages inside the new span,
    /// deletes terrain and scenery that lie wholly outside it, places tall boundary walls behind a natural cliff of the world's own
    /// art at each edge, and fits the camera bounds to the span. Art and data files are never touched.
    /// Successors are resized in their course prefabs. Verdant's course is completed by its scene, so it is resized there and the
    /// prefab-owned objects outside the span are deleted in its prefab. Run in a closed batch Editor with an AEVARETH_TEST_SESSION.
    /// </summary>
    public static class ExplorationWorldBounds
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string VerdantPrefab = Root + "Prefabs/VerdantCourse.prefab";
        private const string VerdantEdgeArt = Root + "Art/Worlds/Platformer/Verdant Reach/hollow-witness.png";
        /// <summary>Distance from the span edge to the wall's inner face; the cliff art covers this strip.</summary>
        public const float EdgeInset = 2.2f;
        private const float PassageInset = 9f, CliffHeight = 6f, WallThickness = .4f, StructureWidth = 30f;

        /// <summary>Visible course width in world units, smallest in Verdant and growing gently in campaign order.</summary>
        public static float Width(int world) => 160f + 24f * world;

        /// <summary>The span's west edge: a quarter of the course lies behind the entry.</summary>
        public static float West(float entryX, int world) => Mathf.Round(entryX - Width(world) * .25f);

        [MenuItem("Tools/Aevareth/Platformer/Resize Exploration Worlds")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            for (int i = 1; i < RealmAdventureContent.WorldIds.Length; i++)
            {
                string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[i];
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (Resize(root.GetComponent<PlatformerAdventureView>(), i, path, null) > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            // Verdant: resize in the scene, then delete the prefab-owned objects it found outside the span.
            var owned = new List<int[]>();
            ResizeScene(0, owned);
            if (owned.Count > 0)
            {
                var root = PrefabUtility.LoadPrefabContents(VerdantPrefab);
                try
                {
                    var doomed = owned.Select(indices => Resolve(root, indices)).Where(go => go != null).ToArray();
                    foreach (var go in doomed) Debug.Log("WORLD_BOUNDS_REMOVE " + VerdantPrefab + " :: " + PathOf(go.transform));
                    foreach (var go in doomed) Object.DestroyImmediate(go);
                    PrefabUtility.SaveAsPrefabAsset(root, VerdantPrefab);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                ResizeScene(0, null, true);
            }
            for (int i = 1; i < RealmAdventureContent.WorldIds.Length; i++) ResizeScene(i, null);
            AssetDatabase.SaveAssets();
            Debug.Log("WORLD_BOUNDS_DONE");
        }

        private static void ResizeScene(int world, List<int[]> owned, bool pruneOverrides = false)
        {
            string path = ScenePath(world);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var view = Object.FindObjectsByType<PlatformerAdventureView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            Touched.Clear();
            int changes = Resize(view, world, path, owned);
            if (owned != null) PushToPrefab(view, VerdantPrefab);
            if (pruneOverrides)
            {
                PrefabUtility.RemoveUnusedOverrides(scene.GetRootGameObjects().Where(PrefabUtility.IsOutermostPrefabInstanceRoot).ToArray(),
                    InteractionMode.AutomatedAction);
                changes++;
            }
            if (changes == 0) return;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
        }

        public static string ScenePath(int world)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + RealmAdventureContent.WorldIds[world] + ".asset");
            return Root + "Scenes/Platformer/" + map.DisplayName + ".unity";
        }

        /// <param name="owned">In a scene, collects objects owned by the course prefab (by child-index path) instead of deleting them.</param>
        /// <returns>The number of changes made.</returns>
        private static int Resize(PlatformerAdventureView view, int world, string source, List<int[]> owned)
        {
            if (view == null) throw new InvalidOperationException(source + " has no course view.");
            string id = RealmAdventureContent.WorldIds[world];
            var spawn = view.transform.Find("Entry Spawn") ?? throw new InvalidOperationException(source + " has no Entry Spawn.");
            float width = Width(world), west = West(spawn.position.x, world), east = west + width, ground = spawn.position.y;
            int changes = 0;
            var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var solids = view.GetComponentsInChildren<Collider2D>(true)
                .Where(c => c.enabled && !c.isTrigger && c.GetComponentInParent<PlatformerMotor>(true) == null && !c.name.EndsWith(" Boundary")).ToArray();

            // 1. Passages move inside the span, west ones near the west edge and east ones near the east edge, keeping their spacing.
            // A course prefab's own _passage flag can be off (its scene turns it on), so passages are found by their map nodes.
            var portals = ExplorationContentReset.PassageLocations();
            var passages = points.Where(p =>
            {
                var fields = new SerializedObject(p);
                return ExplorationContentReset.IsPassage(portals, id, fields.FindProperty("_locationId").stringValue) ||
                    ExplorationContentReset.IsPassage(portals, id, fields.FindProperty("_alternativeLocationId").stringValue);
            }).ToArray();
            foreach (var side in passages.GroupBy(p => p.transform.position.x < spawn.position.x))
            {
                var group = side.ToArray();
                bool westSide = side.Key;
                float edge = westSide ? group.Min(p => p.transform.position.x) : group.Max(p => p.transform.position.x);
                float target = westSide ? west + PassageInset : east - PassageInset;
                while (group.Any(p => Blocked(Checkpoint(p).position.x + target - edge, ground, solids)))
                {
                    float at = Checkpoint(group[0]).position.x + target - edge;
                    Debug.Log($"WORLD_BOUNDS_BLOCKED {id} x={at:F1} by " + string.Join(", ", solids.Where(c => Blocked(at, ground, new[] { c }))
                        .Select(c => PathOf(c.transform) + " " + Extent(c.transform, c).ToString())));
                    target += westSide ? 2.5f : -2.5f;
                    if (Mathf.Abs(target - (westSide ? west : east)) > 40f) throw new InvalidOperationException("No clear ground for the passages in " + source);
                }
                if (Mathf.Abs(target - edge) < .01f) continue;
                var moved = new HashSet<Transform>();
                var keep = Protected(view, points);
                foreach (var point in group) moved.UnionWith(PassageParts(view, point, keep));
                changes += Shift(moved, target - edge, source);
            }

            // 2. Boundary walls just inside each edge, from below the camera floor to well above its ceiling, behind a cliff.
            var follow = view.GetComponentInChildren<PlatformerCamera>(true);
            var cameraFields = new SerializedObject(follow);
            var bounds = cameraFields.FindProperty("_bounds").rectValue;
            var boundaries = view.transform.Find("Course Boundaries");
            if (boundaries == null)
            {
                boundaries = new GameObject("Course Boundaries").transform;
                boundaries.SetParent(view.transform, false);
                changes++;
            }
            float wallHeight = bounds.height + 40f, wallY = bounds.yMin + wallHeight * .5f - 2f;
            changes += Wall(boundaries, "West Boundary", west + EdgeInset - WallThickness * .5f, wallY, wallHeight);
            changes += Wall(boundaries, "East Boundary", east - EdgeInset + WallThickness * .5f, wallY, wallHeight);
            var template = EdgeTemplate(view, world);
            changes += Cliff(boundaries, "West Cliff", template, west + EdgeInset, ground, false);
            changes += Cliff(boundaries, "East Cliff", template, east - EdgeInset, ground, true);

            // 3. Camera bounds and the course's recorded width match the span.
            if (Mathf.Abs(bounds.x - west) > .001f || Mathf.Abs(bounds.width - width) > .001f)
            {
                bounds.x = west; bounds.width = width;
                cameraFields.FindProperty("_bounds").rectValue = bounds;
                cameraFields.ApplyModifiedPropertiesWithoutUndo();
                Record(follow);
                changes++;
            }
            if (Mathf.Abs(view.CourseWidth - width) > .001f)
            {
                view.CourseWidth = width;
                Record(view);
                changes++;
            }

            // 4. District signs spread evenly between the entry and the eastern passage.
            var waymarks = view.transform.Find("District Waymarks");
            if (waymarks != null && waymarks.childCount > 0)
            {
                float from = spawn.position.x + 6f, to = east - PassageInset - 14f;
                for (int i = 0; i < waymarks.childCount; i++)
                {
                    var sign = waymarks.GetChild(i);
                    float x = waymarks.childCount == 1 ? from : Mathf.Lerp(from, to, i / (float)(waymarks.childCount - 1));
                    if (Mathf.Abs(sign.position.x - x) < .01f) continue;
                    sign.position = new Vector3(x, sign.position.y, sign.position.z);
                    Record(sign);
                    changes++;
                }
            }

            // 5. Everything wholly outside the span goes.
            foreach (var go in Outside(view, west, east))
            {
                bool prefabOwned = owned != null && PrefabUtility.IsPartOfPrefabInstance(go) &&
                    PrefabUtility.GetOutermostPrefabInstanceRoot(go) == view.gameObject;
                if (prefabOwned) { owned.Add(SourceIndices(go)); continue; }
                if (PrefabUtility.IsPartOfPrefabInstance(go) && PrefabUtility.GetOutermostPrefabInstanceRoot(go) == view.gameObject)
                {
                    Debug.LogError("WORLD_BOUNDS_LEFTOVER " + source + " :: " + PathOf(go.transform));
                    continue;
                }
                Debug.Log("WORLD_BOUNDS_REMOVE " + source + " :: " + PathOf(go.transform));
                Object.DestroyImmediate(go);
                changes++;
            }
            Debug.Log($"WORLD_BOUNDS {id} {source} span=[{west},{east}] changes={changes} prefabOwnedOutside={owned?.Count ?? 0}");
            return changes;
        }

        private static Transform Checkpoint(PlatformerStoryPoint point) =>
            (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue ?? point.transform;

        /// <summary>A raised solid (step, shelf, rock) standing where a passage checkpoint would land.</summary>
        private static bool Blocked(float x, float ground, Collider2D[] solids) => solids.Any(c =>
        {
            var b = Extent(c.transform, c);
            return b.max.x > x - 1.5f && b.min.x < x + 1.5f && b.max.y > ground + .15f && b.min.y < ground + 3f;
        });

        /// <summary>The point, its checkpoint, every object named for its location, and loose sprites standing beside it (Verdant's waymarker).</summary>
        private static IEnumerable<Transform> PassageParts(PlatformerAdventureView view, PlatformerStoryPoint point, HashSet<Transform> keep)
        {
            var fields = new SerializedObject(point);
            var ids = new[] { fields.FindProperty("_locationId").stringValue, fields.FindProperty("_alternativeLocationId").stringValue }
                .Where(s => !string.IsNullOrEmpty(s)).Select(s => " - " + s).ToArray();
            float x = point.transform.position.x;
            yield return point.transform;
            yield return Checkpoint(point);
            foreach (var t in view.GetComponentsInChildren<Transform>(true))
                if (ids.Any(suffix => t.name.EndsWith(suffix, StringComparison.Ordinal))) yield return t;
            foreach (Transform t in view.transform)
                if (!keep.Contains(t) && t.GetComponent<SpriteRenderer>() != null && t.GetComponent<Collider2D>() == null && t.childCount == 0 &&
                    Mathf.Abs(t.position.x - x) <= 3.5f) yield return t;
        }

        /// <summary>Moves each transform once in world space; children already travel with a moved ancestor.</summary>
        private static int Shift(HashSet<Transform> moved, float amount, string source)
        {
            int changes = 0;
            foreach (var t in moved)
            {
                bool ancestorMoves = false;
                for (var p = t.parent; p != null && !ancestorMoves; p = p.parent) ancestorMoves = moved.Contains(p);
                if (ancestorMoves) continue;
                t.position += Vector3.right * amount;
                Record(t);
                Debug.Log($"WORLD_BOUNDS_MOVE {source} :: {PathOf(t)} by {amount:F2}");
                changes++;
            }
            return changes;
        }

        private static int Wall(Transform parent, string name, float x, float y, float height)
        {
            var wall = parent.Find(name);
            int changes = 0;
            if (wall == null)
            {
                wall = new GameObject(name, typeof(BoxCollider2D)).transform;
                wall.SetParent(parent, false);
                changes++;
            }
            var box = wall.GetComponent<BoxCollider2D>();
            var position = new Vector3(x, y, wall.position.z);
            var size = new Vector2(WallThickness / Mathf.Abs(wall.lossyScale.x), height / Mathf.Abs(wall.lossyScale.y));
            if ((wall.position - position).sqrMagnitude > 1e-6f) { wall.position = position; Record(wall); changes++; }
            if ((box.size - size).sqrMagnitude > 1e-6f || box.offset != Vector2.zero || !box.enabled || box.isTrigger)
            {
                box.size = size; box.offset = Vector2.zero; box.enabled = true; box.isTrigger = false;
                Record(box);
                changes++;
            }
            return changes;
        }

        /// <summary>The world's own cliff art: each successor's kit Terrain block, Verdant's mossy root stump.</summary>
        private static SpriteRenderer EdgeTemplate(PlatformerAdventureView view, int world)
        {
            var renderers = view.GetComponentsInChildren<SpriteRenderer>(true);
            var template = world == 0
                ? renderers.FirstOrDefault(r => r.sprite != null && AssetDatabase.GetAssetPath(r.sprite) == VerdantEdgeArt)
                : renderers.FirstOrDefault(r => r.sprite != null && r.sprite.name == "Terrain" &&
                    AssetDatabase.GetAssetPath(r.sprite).Contains("/Art/Worlds/Platformer/"));
            return template != null ? template : throw new InvalidOperationException("No edge art in " + view.name);
        }

        /// <param name="face">X of the wall's inner face; the cliff's foot overlaps it slightly so the player meets the rock.</param>
        private static int Cliff(Transform parent, string name, SpriteRenderer template, float face, float ground, bool east)
        {
            var cliff = parent.Find(name);
            int changes = 0;
            if (cliff == null)
            {
                cliff = new GameObject(name, typeof(SpriteRenderer)).transform;
                cliff.SetParent(parent, false);
                changes++;
            }
            var renderer = cliff.GetComponent<SpriteRenderer>();
            var sprite = template.sprite;
            float scale = CliffHeight / sprite.bounds.size.y, half = sprite.bounds.size.x * scale * .5f;
            float x = east ? face + half * .8f : face - half * .8f;
            var position = new Vector3(x - sprite.bounds.center.x * scale * (east ? -1 : 1), ground - .35f - sprite.bounds.min.y * scale, template.transform.position.z);
            var localScale = new Vector3(scale / Mathf.Abs(parent.lossyScale.x), scale / Mathf.Abs(parent.lossyScale.y), 1f);
            if (renderer.sprite != sprite || renderer.flipX != east || renderer.sharedMaterial != template.sharedMaterial ||
                renderer.sortingLayerID != template.sortingLayerID || renderer.sortingOrder != template.sortingOrder + 1)
            {
                renderer.sprite = sprite; renderer.flipX = east; renderer.sharedMaterial = template.sharedMaterial;
                renderer.sortingLayerID = template.sortingLayerID; renderer.sortingOrder = template.sortingOrder + 1;
                renderer.color = Color.white;
                Record(renderer);
                changes++;
            }
            if ((cliff.position - position).sqrMagnitude > 1e-6f || (cliff.localScale - localScale).sqrMagnitude > 1e-6f)
            {
                cliff.position = position; cliff.localScale = localScale;
                Record(cliff);
                changes++;
            }
            return changes;
        }

        /// <summary>The largest subtrees of terrain and scenery lying wholly outside [west, east]; nested prefab instances stay whole.</summary>
        public static List<GameObject> Outside(PlatformerAdventureView view, float west, float east)
        {
            var keep = Protected(view, view.GetComponentsInChildren<PlatformerStoryPoint>(true));
            var outside = new List<GameObject>();
            foreach (Transform child in view.transform) Collect(child, west, east, keep, outside);
            return outside;
        }

        /// <summary>Objects the course runs on, which are never deleted: they are moved or fitted instead.</summary>
        private static HashSet<Transform> Protected(PlatformerAdventureView view, PlatformerStoryPoint[] points)
        {
            var keep = new HashSet<Transform>();
            foreach (string name in new[] { "Entry Spawn", "Course Boundaries", "District Waymarks" })
                if (view.transform.Find(name) is Transform t) keep.Add(t);
            foreach (var c in view.GetComponentsInChildren<PlatformerCamera>(true)) keep.Add(c.transform);
            foreach (var c in view.GetComponentsInChildren<Canvas>(true)) keep.Add(c.transform);
            foreach (var c in view.GetComponentsInChildren<PlatformerMotor>(true)) keep.Add(c.transform);
            foreach (var c in view.GetComponentsInChildren<PlatformerAmbientFlights>(true)) keep.Add(c.transform);
            foreach (var point in points) { keep.Add(point.transform); keep.Add(Checkpoint(point)); }
            foreach (var parallax in view.GetComponentsInChildren<PlatformerParallax>(true))
            {
                var layers = new SerializedObject(parallax).FindProperty("_layers");
                for (int i = 0; i < layers.arraySize; i++)
                    if (layers.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue is Transform t) keep.Add(t);
            }
            keep.Remove(view.transform);
            return keep;
        }

        /// <summary>Deletes a whole subtree when it lies outside the span; otherwise looks inside, keeping nested prefab instances whole.</summary>
        private static void Collect(Transform t, float west, float east, HashSet<Transform> keep, List<GameObject> doomed)
        {
            if (keep.Contains(t)) return;
            bool holdsKept = t.GetComponentsInChildren<Transform>(true).Any(keep.Contains);
            if (!holdsKept)
            {
                var b = Extent(t, null);
                if (b.max.x < west || b.min.x > east) { doomed.Add(t.gameObject); return; }
                // A structure (shelf, steps, landmark) crossing an edge stays whole; only broad containers are opened up.
                if (b.size.x <= StructureWidth) return;
            }
            if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) return;
            foreach (Transform child in t) Collect(child, west, east, keep, doomed);
        }

        /// <summary>
        /// World extent of a subtree from sprites, colliders, renderers and childless markers; works on inactive objects.
        /// A container's own pivot is ignored: older authoring left some group pivots far from their contents.
        /// </summary>
        public static Bounds Extent(Transform root, Collider2D only)
        {
            Bounds b = default;
            bool any = false;
            void Add(Vector3 point)
            {
                if (any) b.Encapsulate(point);
                else { b = new Bounds(point, Vector3.zero); any = true; }
            }
            void Corners(Transform t, Vector2 center, Vector2 size)
            {
                for (int i = 0; i < 4; i++)
                    Add(t.TransformPoint(center + new Vector2(size.x * ((i & 1) == 0 ? -.5f : .5f), size.y * ((i & 2) == 0 ? -.5f : .5f))));
            }
            bool Collider(Collider2D c)
            {
                if (c is BoxCollider2D box) Corners(c.transform, box.offset, box.size);
                else if (c.enabled && c.gameObject.activeInHierarchy && c.bounds.size != Vector3.zero) { Add(c.bounds.min); Add(c.bounds.max); }
                else return false;
                return true;
            }
            if (only != null) { if (!Collider(only)) Add(only.transform.position); return b; }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                bool shaped = false;
                if (t.TryGetComponent<SpriteRenderer>(out var sprite) && sprite.sprite != null)
                {
                    Corners(t, sprite.sprite.bounds.center, sprite.sprite.bounds.size);
                    shaped = true;
                }
                else if (t.TryGetComponent<Renderer>(out var renderer) && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                    renderer.bounds.size != Vector3.zero)
                {
                    Add(renderer.bounds.min); Add(renderer.bounds.max); // Inactive renderers report stale bounds.
                    shaped = true;
                }
                foreach (var c in t.GetComponents<Collider2D>()) shaped |= Collider(c);
                if (!shaped && t.childCount == 0) Add(t.position);
            }
            if (!any) Add(root.position);
            return b;
        }

        private static int[] SourceIndices(GameObject go)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(go);
            if (source == null || AssetDatabase.GetAssetPath(source) != VerdantPrefab)
                throw new InvalidOperationException("Unexpected prefab owner for " + PathOf(go.transform));
            var indices = new List<int>();
            for (var t = source.transform; t.parent != null; t = t.parent) indices.Insert(0, t.GetSiblingIndex());
            return indices.ToArray();
        }

        private static GameObject Resolve(GameObject root, int[] indices)
        {
            var t = root.transform;
            foreach (int index in indices)
            {
                if (index >= t.childCount) return null;
                t = t.GetChild(index);
            }
            return t.gameObject;
        }

        private static readonly HashSet<Object> Touched = new HashSet<Object>();

        private static void Record(Object obj)
        {
            EditorUtility.SetDirty(obj);
            if (!PrefabUtility.IsPartOfPrefabInstance(obj)) return;
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
            Touched.Add(obj);
        }

        /// <summary>Applies the scene's resize edits on prefab-owned objects to the course prefab, so the prefab alone stays coherent.</summary>
        private static void PushToPrefab(PlatformerAdventureView view, string prefab)
        {
            foreach (var obj in Touched)
            {
                if (obj == null) continue;
                string[] paths = obj switch
                {
                    Transform _ => new[] { "m_LocalPosition", "m_LocalScale" },
                    BoxCollider2D _ => new[] { "m_Size", "m_Offset", "m_Enabled", "m_IsTrigger" },
                    PlatformerCamera _ => new[] { "_bounds" },
                    PlatformerAdventureView _ => new[] { "CourseWidth" },
                    _ => Array.Empty<string>()
                };
                var fields = new SerializedObject(obj);
                foreach (string path in paths)
                    if (fields.FindProperty(path) is SerializedProperty property && property.prefabOverride)
                        PrefabUtility.ApplyPropertyOverride(property, prefab, InteractionMode.AutomatedAction);
            }
            var boundaries = view.transform.Find("Course Boundaries");
            foreach (Transform child in boundaries)
                if (PrefabUtility.IsAddedGameObjectOverride(child.gameObject))
                    PrefabUtility.ApplyAddedGameObject(child.gameObject, prefab, InteractionMode.AutomatedAction);
            Touched.Clear();
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (var p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
