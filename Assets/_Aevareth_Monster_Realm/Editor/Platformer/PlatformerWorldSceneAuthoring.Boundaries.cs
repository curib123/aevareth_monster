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
        internal const string EndBoundaryArtworkName = "End Boundary Artwork";
        private const float BoundaryClearance = .2f;
        private const float BoundaryArtworkWidth = 7.2f, BoundaryArtworkHeight = 8.4f;
        private const float VerdantBoundaryArtworkWidth = 8.2f;

        [MenuItem("Tools/Aevareth/Platformer/Author Campaign Boundaries")]
        public static void AuthorCampaignBoundaries()
        {
            RequireIdleCleanScenes();
            RequireBoundary(Application.isBatchMode && JourneySavePaths.IsTestSession,
                "Use a closed batch Editor with an isolated AEVARETH_TEST_SESSION.");
            var courses = PlatformerWayfarerGuideAuthoring.ReadRegisteredCourses();
            string selectedWorld = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (!string.IsNullOrWhiteSpace(selectedWorld))
            {
                courses = courses.Where(course => course.World == selectedWorld.Trim()).ToArray();
                RequireBoundary(courses.Length == 1, "AEVARETH_AUTHOR_WORLD must select one registered course.");
            }
            int prefabsChanged = 0, scenesChanged = 0;

            // Validate the complete operation in disposable contents before saving any asset.
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var item in courses)
                {
                    var course = PrefabUtility.LoadPrefabContents(item.Prefab);
                    try
                    {
                        if (!AuthorCourseBoundaries(course, item.World) || pass == 0) continue;
                        if (PrefabUtility.SaveAsPrefabAsset(course, item.Prefab) == null)
                            throw new InvalidOperationException("Could not save boundaries in " + item.Prefab);
                        prefabsChanged++;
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
                        var forward = BoundaryForwardPassage(views[0].gameObject, BoundaryMap(item.World));
                        var passage = new SerializedObject(forward);
                        RequireBoundary(passage.FindProperty("_passage").boolValue &&
                            passage.FindProperty("_tapArtwork").objectReferenceValue is SpriteRenderer,
                            "Preserve the saved passage interaction and artwork in " + item.Scene);
                        bool changed = AuthorCourseBoundaries(views[0].gameObject, item.World);
                        if (pass == 1 && changed)
                        {
                            EditorSceneManager.MarkSceneDirty(scene);
                            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save boundaries in " + item.Scene);
                            scenesChanged++;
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
            Debug.Log($"CAMPAIGN_BOUNDARIES worlds={courses.Length} prefabs_changed={prefabsChanged} scenes_changed={scenesChanged}");
        }

        internal static bool AuthorCourseBoundaries(GameObject course, string id)
        {
            RequireBoundary(course != null, "Select a canonical course.");
            var map = BoundaryMap(id);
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

            var forward = BoundaryForwardPassage(course, map);
            var forwardFields = new SerializedObject(forward);
            var passageArt = forwardFields.FindProperty("_tapArtwork").objectReferenceValue as SpriteRenderer;
            // Verdant's legacy base prefab predates passage bindings; its saved scene supplies them.
            if (passageArt == null && id == "verdant-reach")
                passageArt = course.transform.Find("Verdant Passage Landmark")?.GetComponent<SpriteRenderer>();
            // The campaign prefabs bind passage artwork only in their saved scenes; use that same prefab renderer.
            if (passageArt == null && id != "verdant-reach")
                passageArt = course.transform.Find("Course Visual - " + BoundaryExitLocation(map) + "/Artwork/Sprite")?.GetComponent<SpriteRenderer>();
            RequireBoundary(passageArt != null && passageArt.sprite != null && passageArt.enabled && passageArt.transform.IsChildOf(course.transform) &&
                BoundaryPathActive(passageArt.transform, course.transform), "Keep the existing forward passage artwork for " + id);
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
            float innerEast = Mathf.Max(BoundaryBoxBounds(trigger).max.x, BoundaryArtworkBounds(passageArt, true).max.x);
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
            innerEast = Mathf.Max(innerEast + BoundaryClearance, BoundaryBoxBounds(east).min.x);
            RequireBoundary(FiniteBoundary(innerEast) && innerEast > innerWest, "The retained course endpoints must form a positive span.");

            var supports = course.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(box => box != west && box != east && box.enabled && !box.isTrigger &&
                    Mathf.Abs(Mathf.DeltaAngle(box.transform.eulerAngles.z, 0f)) < .01f && BoundaryPathActive(box.transform, course.transform))
                .Select(BoundaryBoxBounds).ToArray();
            float startGround = BoundaryGround(supports, first.position.x, first.position.x, first.position.y, id + "/start");
            var last = forwardFields.FindProperty("_checkpoint").objectReferenceValue as Transform;
            RequireBoundary(last != null, "Keep the forward passage checkpoint for " + id);
            // The lip of the last terrain piece can end just before the passage or wall face.
            float endGround = BoundaryGround(supports, innerEast - 2f, innerEast, last.position.y, id + "/end");
            float gravity = -Physics2D.gravity.y * body.gravityScale;
            float jumpSpeed = new SerializedObject(motor).FindProperty("_jumpSpeed").floatValue;
            RequireBoundary(gravity > 0f && FiniteBoundary(gravity) && FiniteBoundary(jumpSpeed), "Keep valid authored player gravity and jump settings.");
            float wallTop = limits.yMax + jumpSpeed * jumpSpeed / (2f * gravity) + player.size.y + BoundaryClearance;

            var start = FindBoundaryArtwork(west, StartBoundaryArtworkName);
            var end = FindBoundaryArtwork(east, EndBoundaryArtworkName);
            bool verdant = id == "verdant-reach";
            Sprite sprite = start != null && !(verdant && start.sprite.name == "star-blight-vines")
                ? start.sprite : BoundaryStartSprite(id);
            Bounds opaque = DiscoveryVisibleGeometry(sprite);
            RequireBoundary(opaque.size.x > 0f && opaque.size.y > 0f && FiniteBoundary(wallTop), "Finished visible boundary artwork is required for " + id);

            bool changed = false;
            // Verdant's wider foliage needs a little more room to match the other blockers' height.
            float width = verdant ? VerdantBoundaryArtworkWidth : BoundaryArtworkWidth;
            float scale = Mathf.Min(BoundaryArtworkHeight / opaque.size.y, width / opaque.size.x);
            start = FitBoundaryArtwork(start, west, StartBoundaryArtworkName, start != null ? start : passageArt, sprite,
                start != null && start.flipX, scale, innerWest, startGround, true, ref changed);
            end = FitBoundaryArtwork(end, east, EndBoundaryArtworkName, start, sprite,
                !start.flipX, scale, innerEast, endGround, false, ref changed);
            changed |= FitBoundaryCollider(west, BoundaryArtworkBounds(start, true).min.x, innerWest, limits.yMin, wallTop);
            changed |= FitBoundaryCollider(east, innerEast, BoundaryArtworkBounds(end, true).max.x, limits.yMin, wallTop);

            Bounds startFull = BoundaryArtworkBounds(start, false), endFull = BoundaryArtworkBounds(end, false);
            // Clamp the frame at the sprite centers while the solid walls still cover the full artwork.
            var framed = Rect.MinMaxRect(startFull.center.x, limits.yMin, endFull.center.x, limits.yMax);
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

        internal static string BoundaryExitLocation(MapDefinition map) =>
            map.IsEndless ? "convergence-gate" : map.Id == "tideglass-coast" ? "sigil-passage" : "world-passage";

        private static PlatformerStoryPoint BoundaryForwardPassage(GameObject course, MapDefinition map)
        {
            string location = BoundaryExitLocation(map);
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Where(point => point.Matches(map.Id, location)).ToArray();
            RequireBoundary(points.Length == 1, "Keep one existing forward passage for " + map.Id);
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
            var sprites = id == "verdant-reach" ? AssetDatabase.LoadAllAssetsAtPath(folder + "Adventure/verdant-reach.png").OfType<Sprite>()
                    .Where(sprite => sprite.name == "Discovery").ToArray() :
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

        private static float BoundaryGround(Bounds[] supports, float left, float right, float nearHeight, string context)
        {
            var matches = supports.Where(bounds => bounds.max.x >= left - .01f && bounds.min.x <= right + .01f &&
                Mathf.Abs(bounds.max.y - nearHeight) < .75f)
                .OrderBy(bounds => Mathf.Abs(bounds.max.y - nearHeight)).ThenByDescending(bounds => bounds.max.x).ToArray();
            RequireBoundary(matches.Length > 0, "Keep supported ground at " + context);
            return matches[0].max.y;
        }

        private static SpriteRenderer FindBoundaryArtwork(BoxCollider2D wall, string name)
        {
            var children = wall.transform.Cast<Transform>().Where(child => child.name == name).ToArray();
            if (children.Length == 0) return null;
            var artwork = children[0].GetComponent<SpriteRenderer>();
            RequireBoundary(children.Length == 1 && artwork != null && artwork.sprite != null && artwork.enabled &&
                artwork.gameObject.activeSelf && artwork.GetComponents<Component>().All(component => component is Transform || component is SpriteRenderer),
                "Keep one plain, visible artwork socket at " + wall.name);
            return artwork;
        }

        private static SpriteRenderer FitBoundaryArtwork(SpriteRenderer artwork, BoxCollider2D wall, string name,
            SpriteRenderer style, Sprite sprite, bool flip, float scale, float face, float ground, bool start, ref bool changed)
        {
            if (artwork == null)
            {
                var go = new GameObject(name, typeof(SpriteRenderer));
                go.transform.SetParent(wall.transform, false);
                artwork = go.GetComponent<SpriteRenderer>();
                changed = true;
            }
            if (artwork.sprite != sprite || artwork.flipX != flip || artwork.flipY != style.flipY || artwork.color != style.color ||
                artwork.sharedMaterial != style.sharedMaterial || artwork.sortingLayerID != style.sortingLayerID || artwork.sortingOrder != style.sortingOrder)
            {
                artwork.sprite = sprite;
                artwork.flipX = flip;
                artwork.flipY = style.flipY;
                artwork.color = style.color;
                artwork.sharedMaterial = style.sharedMaterial;
                artwork.sortingLayerID = style.sortingLayerID;
                artwork.sortingOrder = style.sortingOrder;
                RecordDiscoveryOverride(artwork);
                changed = true;
            }
            var placement = artwork.transform;
            Vector3 parentScale = wall.transform.lossyScale;
            var fittedScale = new Vector3(scale / Mathf.Abs(parentScale.x), scale / Mathf.Abs(parentScale.y), 1f);
            if (placement.localScale != fittedScale)
            {
                placement.localScale = fittedScale;
                RecordDiscoveryOverride(placement);
                changed = true;
            }
            Bounds visible = BoundaryArtworkBounds(artwork, true);
            changed |= MoveBoundary(placement, placement.position + new Vector3(
                face - (start ? visible.max.x : visible.min.x), ground - visible.min.y, 0f));
            return artwork;
        }

        private static bool FitBoundaryCollider(BoxCollider2D wall, float left, float right, float min, float max)
        {
            Bounds current = BoundaryBoxBounds(wall);
            min = Mathf.Min(min, current.min.y); max = Mathf.Max(max, current.max.y);
            if (Mathf.Abs(left - current.min.x) <= .0001f && Mathf.Abs(right - current.max.x) <= .0001f &&
                Mathf.Abs(min - current.min.y) <= .0001f && Mathf.Abs(max - current.max.y) <= .0001f) return false;
            Vector2 low = wall.transform.InverseTransformPoint(new Vector3(left, min, current.center.z));
            Vector2 high = wall.transform.InverseTransformPoint(new Vector3(right, max, current.center.z));
            wall.size = new Vector2(Mathf.Abs(high.x - low.x), Mathf.Abs(high.y - low.y));
            wall.offset = (high + low) * .5f;
            RecordDiscoveryOverride(wall); return true;
        }

        private static bool FiniteBoundary(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static void RequireBoundary(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Course boundaries: " + message);
        }
    }
}
