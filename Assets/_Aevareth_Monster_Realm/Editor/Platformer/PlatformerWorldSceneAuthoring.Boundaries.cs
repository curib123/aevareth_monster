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
    public static partial class PlatformerWorldSceneAuthoring
    {
        internal const string StartBoundaryArtworkName = "Start Boundary Artwork";
        private const float BoundaryClearance = .2f;

        [MenuItem("Tools/Aevareth/Platformer/Author Campaign Boundaries")]
        public static void AuthorCampaignBoundaries()
        {
            RequireIdleCleanScenes();
            RequireBoundary(Application.isBatchMode && JourneySavePaths.IsTestSession,
                "Use a closed batch Editor with an isolated AEVARETH_TEST_SESSION.");
            var courses = CampaignWorlds.Prepend("verdant-reach").Select(id =>
            {
                var map = BoundaryMap(id);
                string prefab = id == "verdant-reach" ? CoursePath : id == "tideglass-coast" ? PlaceholderPath :
                    CampaignRoot + "Prefabs/" + map.DisplayName.Replace(" ", "") + "Course.prefab";
                string scene = PlatformerScenes + "/" + map.DisplayName + ".unity";
                RequireBoundary(AssetDatabase.LoadAssetAtPath<GameObject>(prefab) != null &&
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) != null, "Missing saved course assets for " + id);
                return (Id: id, Prefab: prefab, Scene: scene);
            }).ToArray();

            // Validate the complete operation in disposable contents before saving any asset.
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var item in courses)
                {
                    var course = PrefabUtility.LoadPrefabContents(item.Prefab);
                    try
                    {
                        bool changed = AuthorCourseBoundaries(course, item.Id);
                        if (pass == 1 && changed && PrefabUtility.SaveAsPrefabAsset(course, item.Prefab) == null)
                            throw new InvalidOperationException("Could not save boundaries in " + item.Prefab);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(course); }
                }
                foreach (var item in courses)
                {
                    var scene = pass == 0 ? EditorSceneManager.OpenPreviewScene(item.Scene) : SceneManager.GetSceneByPath(item.Scene);
                    bool opened = pass == 0 || !scene.IsValid() || !scene.isLoaded;
                    if (pass == 1 && opened) scene = EditorSceneManager.OpenScene(item.Scene, OpenSceneMode.Additive);
                    try
                    {
                        var views = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).ToArray();
                        RequireBoundary(views.Length == 1, "Expected one course in " + item.Scene);
                        var forward = BoundaryForwardPassage(views[0].gameObject, item.Id);
                        var passage = new SerializedObject(forward);
                        RequireBoundary(passage.FindProperty("_passage").boolValue &&
                            passage.FindProperty("_tapArtwork").objectReferenceValue is SpriteRenderer,
                            "Preserve the saved passage interaction and artwork in " + item.Scene);
                        bool changed = AuthorCourseBoundaries(views[0].gameObject, item.Id);
                        if (pass == 1 && changed)
                        {
                            EditorSceneManager.MarkSceneDirty(scene);
                            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save boundaries in " + item.Scene);
                        }
                    }
                    finally
                    {
                        if (pass == 0) EditorSceneManager.ClosePreviewScene(scene);
                        else if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("CAMPAIGN_BOUNDARIES verified ten prefabs and ten saved scenes; entries, passages and course pacing are preserved.");
        }

        internal static bool AuthorCourseBoundaries(GameObject course, string id)
        {
            RequireBoundary(course != null && (id == "verdant-reach" || CampaignWorlds.Contains(id) || PlatformerWorldArtImport.IsAdditionalWorld(id)), "Select a canonical course.");
            var view = course.GetComponent<PlatformerAdventureView>();
            var camera = view != null && view.CourseCamera != null ? view.CourseCamera.GetComponent<PlatformerCamera>() : null;
            var west = course.transform.Find("Course Boundaries/West Boundary")?.GetComponent<BoxCollider2D>();
            var east = course.transform.Find("Course Boundaries/East Boundary")?.GetComponent<BoxCollider2D>();
            var first = course.transform.Find("First Respawn");
            var entry = course.transform.Find("Entry Spawn");
            RequireBoundary(camera != null && view.CourseCamera.orthographic && first != null && entry != null,
                "Keep the existing camera and entry anchors for " + id);
            foreach (var wall in new[] { west, east })
                RequireBoundary(wall != null && wall.enabled && !wall.isTrigger && wall.size.x > 0f && wall.size.y > 0f &&
                    Mathf.Abs(Mathf.DeltaAngle(wall.transform.eulerAngles.z, 0f)) < .01f &&
                    Mathf.Abs(wall.transform.lossyScale.x) > .0001f && Mathf.Abs(wall.transform.lossyScale.y) > .0001f &&
                    BoundaryPathActive(wall.transform, course.transform), "Keep both enabled, axis-aligned solid walls for " + id);

            var follow = new SerializedObject(camera);
            RequireBoundary(follow.FindProperty("_startBoundaryArtwork") != null && follow.FindProperty("_endBoundaryArtwork") != null,
                "The existing camera needs boundary framing support before authoring.");
            var limits = follow.FindProperty("_bounds").rectValue;
            RequireBoundary(limits.width > 0f && limits.height > 0f, "Keep positive authored camera bounds for " + id);
            float padding = follow.FindProperty("_boundaryFramingPadding").floatValue;
            RequireBoundary(FiniteBoundary(padding) && padding >= 0f, "Boundary camera padding must be finite and nonnegative.");

            var forward = BoundaryForwardPassage(course, id);
            var forwardFields = new SerializedObject(forward);
            var end = forwardFields.FindProperty("_tapArtwork").objectReferenceValue as SpriteRenderer;
            // Verdant's legacy base prefab predates passage bindings; its saved scene supplies them.
            if (end == null && id == "verdant-reach")
                end = course.transform.Find("Verdant Passage Landmark")?.GetComponent<SpriteRenderer>();
            // The campaign prefabs bind passage artwork only in their saved scenes; use that same prefab renderer.
            if (end == null && id != "verdant-reach")
                end = course.transform.Find("Course Visual - " + (id == "tideglass-coast" ? "sigil-passage" : "world-passage") + "/Artwork/Sprite")?.GetComponent<SpriteRenderer>();
            RequireBoundary(end != null && end.sprite != null && end.enabled && end.transform.IsChildOf(course.transform) &&
                BoundaryPathActive(end.transform, course.transform), "Keep the existing forward passage artwork for " + id);
            var trigger = forward.GetComponent<BoxCollider2D>();
            RequireBoundary(trigger != null && trigger.enabled && trigger.isTrigger, "Keep the forward passage trigger for " + id);
            var arrival = course.GetComponentsInChildren<PlatformerStoryPoint>(true).SingleOrDefault(point => point.Matches(id, "arrival"));
            RequireBoundary(arrival != null, "Keep the arrival point for " + id);
            var body = new SerializedObject(arrival).FindProperty("_player").objectReferenceValue as Rigidbody2D;
            var capsule = body != null ? body.GetComponent<CapsuleCollider2D>() : null;
            var motor = body != null ? body.GetComponent<PlatformerMotor>() : null;
            RequireBoundary(capsule != null && capsule.enabled && motor != null, "Keep the existing player movement and capsule for " + id);
            Bounds player = BoundaryTransformBounds(capsule.transform, new Bounds(capsule.offset, capsule.size));
            float leftFootprint = player.min.x - body.transform.position.x;
            float rightFootprint = player.max.x - body.transform.position.x;
            float innerWest = BoundaryBoxBounds(west).max.x;
            float innerEast = Mathf.Max(BoundaryBoxBounds(trigger).max.x, BoundaryArtworkBounds(end, true).max.x);
            var anchors = course.GetComponentsInChildren<PlatformerStoryPoint>(true).SelectMany(point =>
            {
                var fields = new SerializedObject(point);
                RequireBoundary(fields.FindProperty("_worldId").stringValue == id && fields.FindProperty("_player").objectReferenceValue == body,
                    "Every retained point must keep its world and player binding in " + id);
                return new[] { fields.FindProperty("_entry").objectReferenceValue as Transform,
                    fields.FindProperty("_checkpoint").objectReferenceValue as Transform };
            }).Concat(new[] { first, entry }).Where(anchor => anchor != null).Distinct().ToArray();
            foreach (var anchor in anchors)
            {
                RequireBoundary(anchor.IsChildOf(course.transform) && anchor.position.x + leftFootprint >= innerWest - .0001f,
                    "A retained entry/checkpoint would be outside the west wall: " + id + "/" + anchor.name);
                innerEast = Mathf.Max(innerEast, anchor.position.x + rightFootprint);
            }
            innerEast += BoundaryClearance;
            RequireBoundary(FiniteBoundary(innerEast) && innerEast > innerWest, "The retained course endpoints must form a positive span.");

            var supports = course.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(box => box != west && box != east && box.enabled && !box.isTrigger &&
                    Mathf.Abs(Mathf.DeltaAngle(box.transform.eulerAngles.z, 0f)) < .01f && BoundaryPathActive(box.transform, course.transform))
                .Select(BoundaryBoxBounds).Where(bounds => first.position.x + leftFootprint >= bounds.min.x - .01f &&
                    first.position.x + rightFootprint <= bounds.max.x + .01f && Mathf.Abs(bounds.max.y - first.position.y) < .75f)
                .OrderBy(bounds => Mathf.Abs(bounds.max.y - first.position.y)).ToArray();
            RequireBoundary(supports.Length > 0, "First Respawn needs its existing supported ground in " + id);
            float ground = supports[0].max.y;
            float gravity = -Physics2D.gravity.y * body.gravityScale;
            float jumpSpeed = new SerializedObject(motor).FindProperty("_jumpSpeed").floatValue;
            RequireBoundary(gravity > 0f && FiniteBoundary(gravity) && FiniteBoundary(jumpSpeed), "Keep valid authored player gravity and jump settings.");
            float wallTop = limits.yMax + jumpSpeed * jumpSpeed / (2f * gravity) + player.size.y + BoundaryClearance;

            var matches = west.transform.Cast<Transform>().Where(child => child.name == StartBoundaryArtworkName).ToArray();
            RequireBoundary(matches.Length <= 1, "Keep one start boundary artwork socket in " + id);
            var start = matches.Length == 0 ? null : matches[0].GetComponent<SpriteRenderer>();
            if (matches.Length > 0)
                RequireBoundary(start != null && start.sprite != null && start.enabled && start.gameObject.activeSelf &&
                    start.GetComponents<Component>().All(component => component is Transform || component is SpriteRenderer),
                    "The existing start socket must remain plain, visible scenery in " + id);
            Sprite sprite = start != null ? start.sprite : BoundaryStartSprite(id);
            Bounds opaque = DiscoveryVisibleGeometry(sprite);
            RequireBoundary(opaque.size.x > 0f && opaque.size.y > 0f && FiniteBoundary(wallTop), "Finished visible boundary artwork is required for " + id);

            bool changed = false;
            if (start == null)
            {
                var go = new GameObject(StartBoundaryArtworkName, typeof(SpriteRenderer));
                go.transform.SetParent(west.transform, false);
                start = go.GetComponent<SpriteRenderer>();
                start.sprite = sprite; start.color = Color.white;
                start.sharedMaterial = end.sharedMaterial;
                start.sortingLayerID = end.sortingLayerID; start.sortingOrder = end.sortingOrder;
                float scale = Mathf.Min(2.6f / opaque.size.y, 2.4f / opaque.size.x);
                Vector3 parentScale = west.transform.lossyScale;
                start.transform.localScale = new Vector3(scale / Mathf.Abs(parentScale.x), scale / Mathf.Abs(parentScale.y), 1f);
                changed = true;
            }
            Bounds startOpaque = BoundaryArtworkBounds(start, true);
            changed |= MoveBoundary(start.transform, start.transform.position + new Vector3(innerWest - startOpaque.max.x, ground - startOpaque.min.y, 0f));
            changed |= MoveBoundary(east.transform, east.transform.position + Vector3.right * (innerEast - BoundaryBoxBounds(east).min.x));
            changed |= ExtendBoundaryHeight(west, limits.yMin, wallTop);
            changed |= ExtendBoundaryHeight(east, limits.yMin, wallTop);

            Bounds startFull = BoundaryArtworkBounds(start, false), endFull = BoundaryArtworkBounds(end, false);
            float min = Mathf.Min(startFull.min.x, BoundaryBoxBounds(west).min.x) - padding;
            float max = Mathf.Max(endFull.max.x, BoundaryBoxBounds(east).max.x) + padding;
            var framed = new Rect(min, limits.yMin, max - min, limits.height);
            follow.FindProperty("_startBoundaryArtwork").objectReferenceValue = start;
            follow.FindProperty("_endBoundaryArtwork").objectReferenceValue = end;
            if (Mathf.Abs(framed.xMin - limits.xMin) > .0001f || Mathf.Abs(framed.xMax - limits.xMax) > .0001f)
                follow.FindProperty("_bounds").rectValue = framed;
            if (follow.ApplyModifiedPropertiesWithoutUndo()) { RecordDiscoveryOverride(camera); changed = true; }
            // CourseWidth and StoryWalkBudget are inputs to the separate pacing tool, not camera presentation bounds.
            return changed;
        }

        internal static Bounds BoundaryArtworkBounds(SpriteRenderer artwork, bool opaque)
        {
            RequireBoundary(artwork != null && artwork.sprite != null, "A boundary renderer needs its retained sprite.");
            return BoundaryTransformBounds(artwork.transform, opaque ? DiscoveryVisibleGeometry(artwork.sprite) : artwork.sprite.bounds,
                artwork.flipX, artwork.flipY);
        }

        private static PlatformerStoryPoint BoundaryForwardPassage(GameObject course, string id)
        {
            string location = id == "tideglass-coast" ? "sigil-passage" : "world-passage";
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Where(point => point.Matches(id, location)).ToArray();
            RequireBoundary(points.Length == 1, "Keep one existing forward passage for " + id);
            return points[0];
        }

        private static MapDefinition BoundaryMap(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + id + ".asset");
            RequireBoundary(map != null && map.Id == id && !string.IsNullOrWhiteSpace(map.DisplayName), "Missing canonical world " + id);
            return map;
        }

        private static Sprite BoundaryStartSprite(string id)
        {
            string folder = CampaignRoot + "Art/Worlds/Platformer/";
            var sprites = id == "verdant-reach" ? AssetDatabase.LoadAllAssetsAtPath(folder + "Star/star-blight-vines.png").OfType<Sprite>().ToArray() :
                AssetDatabase.LoadAllAssetsAtPath(folder + BoundaryMap(id).DisplayName + "/" + id + "-kit.png").OfType<Sprite>()
                    .Where(sprite => sprite.name == "Terrain").ToArray();
            RequireBoundary(sprites.Length == 1, "Import the retained start boundary sprite for " + id);
            return sprites[0];
        }

        private static Bounds BoundaryBoxBounds(BoxCollider2D box) => BoundaryTransformBounds(box.transform, new Bounds(box.offset, box.size));

        private static Bounds BoundaryTransformBounds(Transform transform, Bounds local, bool flipX = false, bool flipY = false)
        {
            Bounds result = default;
            for (int i = 0; i < 4; i++)
            {
                var point = new Vector3((i & 1) == 0 ? local.min.x : local.max.x, (i & 2) == 0 ? local.min.y : local.max.y, local.center.z);
                if (flipX) point.x = -point.x;
                if (flipY) point.y = -point.y;
                point = transform.TransformPoint(point);
                if (i == 0) result = new Bounds(point, Vector3.zero); else result.Encapsulate(point);
            }
            return result;
        }

        private static bool BoundaryPathActive(Transform item, Transform course)
        {
            for (var current = item; current != null && current != course; current = current.parent)
                if (!current.gameObject.activeSelf) return false;
            return item.IsChildOf(course);
        }

        private static bool MoveBoundary(Transform target, Vector3 position)
        {
            if ((target.position - position).sqrMagnitude <= .00000001f) return false;
            target.position = position; RecordDiscoveryOverride(target); return true;
        }

        private static bool ExtendBoundaryHeight(BoxCollider2D wall, float min, float max)
        {
            Bounds current = BoundaryBoxBounds(wall);
            min = Mathf.Min(min, current.min.y); max = Mathf.Max(max, current.max.y);
            if (Mathf.Abs(min - current.min.y) <= .0001f && Mathf.Abs(max - current.max.y) <= .0001f) return false;
            float low = wall.transform.InverseTransformPoint(new Vector3(current.center.x, min, current.center.z)).y;
            float high = wall.transform.InverseTransformPoint(new Vector3(current.center.x, max, current.center.z)).y;
            wall.size = new Vector2(wall.size.x, Mathf.Abs(high - low));
            wall.offset = new Vector2(wall.offset.x, (high + low) * .5f);
            RecordDiscoveryOverride(wall); return true;
        }

        private static bool FiniteBoundary(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static void RequireBoundary(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Course boundaries: " + message);
        }
    }
}
