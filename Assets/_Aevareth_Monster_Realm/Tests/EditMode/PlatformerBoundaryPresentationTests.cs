using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerBoundaryPresentationTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static IEnumerable<string> WorldIds() => RealmAdventureCatalog.Load().Worlds.Select(map => map.Id);

        [TestCaseSource(nameof(WorldIds))]
        public void SavedBoundariesKeepTheFirstEntryAndEveryPassageLandingInsideSolidLimits(string worldId)
        {
            var scene = OpenWorld(worldId);
            try
            {
                var course = Course(scene);
                var forward = Forward(course, worldId);
                RequireAuthored(course, forward, worldId);
                course.gameObject.SetActive(true);
                var west = Wall(course, "West Boundary");
                var east = Wall(course, "East Boundary");
                foreach (var wall in new[] { west, east })
                {
                    Assert.That(wall.enabled && wall.gameObject.activeInHierarchy, Is.True, wall.name);
                    Assert.That(wall.isTrigger, Is.False, wall.name + " must physically stop the player.");
                    Assert.That(wall.size.x, Is.GreaterThan(0f));
                }
                var arrival = Point(course, worldId, "arrival");
                var player = Read<Rigidbody2D>(arrival, "_player");
                var capsule = player.GetComponent<CapsuleCollider2D>();
                Assert.That(capsule, Is.Not.Null);
                var first = Read<Transform>(arrival, "_entry");
                Assert.That(first, Is.Not.Null, "First entry retains its dedicated west-edge landing.");
                Bounds left = ColliderBounds(west), right = ColliderBounds(east);
                var ground = course.GetComponentsInChildren<BoxCollider2D>(true)
                    .Where(item => item != west && item != east && item.enabled && !item.isTrigger && item.gameObject.activeInHierarchy)
                    .Select(ColliderBounds).ToArray();
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                foreach (var anchor in Anchors(points))
                {
                    Bounds body = CapsuleAt(capsule, anchor.position);
                    Assert.That(body.min.x, Is.GreaterThanOrEqualTo(left.max.x - .001f), anchor.name);
                    Assert.That(body.max.x, Is.LessThanOrEqualTo(right.min.x + .001f), anchor.name);
                    Assert.That(HasGroundSupport(ground, body), Is.True, anchor.name + " needs support under the whole capsule.");
                }
                Assert.That(first.position.x - left.max.x, Is.InRange(.35f, 3f));
                Bounds firstBody = CapsuleAt(capsule, first.position);
                Assert.That(points.All(point => !ColliderBounds(point.GetComponent<BoxCollider2D>()).Intersects(firstBody)), Is.True,
                    "The first entry must not immediately activate a passage or arrival trigger.");
                var trigger = forward.GetComponent<BoxCollider2D>();
                Assert.That(trigger.enabled && trigger.isTrigger, Is.True);
                Assert.That(ReadBool(forward, "_passage") && forward.RequiresTap, Is.True);
                Assert.That(ColliderBounds(trigger).max.x, Is.LessThanOrEqualTo(right.min.x + .001f),
                    "The end wall must not cut through the retained passage trigger.");
                var end = Read<SpriteRenderer>(forward, "_tapArtwork");
                Assert.That(ArtworkBounds(end).max.x, Is.LessThanOrEqualTo(right.min.x + .001f));
                Bounds approach = CapsuleAt(capsule, PassageApproach(forward));
                Assert.That(approach.min.x, Is.GreaterThanOrEqualTo(left.max.x - .001f));
                Assert.That(approach.max.x, Is.LessThanOrEqualTo(right.min.x + .001f));
                Assert.That(HasGroundSupport(ground, approach), Is.True, "The passage needs a walkable point within tap range.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCaseSource(nameof(WorldIds))]
        public void SavedStartAndEndShowThePlayableHalfAtEverySupportedPortraitViewport(string worldId)
        {
            var scene = OpenWorld(worldId);
            try
            {
                var course = Course(scene);
                var forward = Forward(course, worldId);
                RequireAuthored(course, forward, worldId);
                var camera = course.CourseCamera;
                var follow = camera.GetComponent<PlatformerCamera>();
                float authoredLens = camera.orthographicSize;
                typeof(PlatformerCamera).GetField("_camera", PrivateInstance).SetValue(follow, camera);
                course.gameObject.SetActive(true);
                var fields = new SerializedObject(follow);
                Vector2 offset = fields.FindProperty("_offset").vector2Value;
                Rect limits = fields.FindProperty("_bounds").rectValue;
                float minimumSpan = fields.FindProperty("_minimumHorizontalHalfSpan").floatValue;
                var arrival = Point(course, worldId, "arrival");
                var player = Read<Rigidbody2D>(arrival, "_player");
                var start = Read<SpriteRenderer>(follow, "_startBoundaryArtwork");
                var end = Read<SpriteRenderer>(follow, "_endBoundaryArtwork");
                var previousTarget = camera.targetTexture;
                foreach (var size in new[] { new Vector2Int(540, 960), new Vector2Int(540, 1200), new Vector2Int(540, 1440), new Vector2Int(768, 1024) })
                {
                    var target = new RenderTexture(size.x, size.y, 24);
                    try
                    {
                        camera.targetTexture = target;
                        camera.aspect = size.x / (float)size.y;
                        Assert.That(arrival.RestoreEntry(), Is.True);
                        Physics2D.SyncTransforms(); follow.SnapToTarget();
                        AssertHalfFramed(camera, start, player, true, worldId + "/start at " + size);
                        AssertLensAndHeight(camera, player.position.y + offset.y, limits, authoredLens, minimumSpan);
                        Assert.That(forward.RestoreCheckpoint(), Is.True);
                        MovePlayer(player, PassageApproach(forward));
                        Physics2D.SyncTransforms(); follow.SnapToTarget();
                        var passage = Read<SpriteRenderer>(forward, "_tapArtwork");
                        var screenPoint = (Vector2)camera.WorldToScreenPoint(ArtworkBounds(passage).center);
                        var containsTap = typeof(PlatformerStoryPoint).GetMethod("ContainsTap", PrivateInstance);
                        Assert.That(containsTap.Invoke(forward, new object[] { camera, screenPoint }), Is.EqualTo(true),
                            "The passage keeps its existing tap hitbox.");
                        var nearWall = player.transform.position;
                        nearWall.x = ColliderBounds(Wall(course, "East Boundary")).min.x - 1f;
                        MovePlayer(player, nearWall);
                        follow.SnapToTarget();
                        AssertHalfFramed(camera, end, player, false, worldId + "/end at " + size);
                        AssertLensAndHeight(camera, player.position.y + offset.y, limits, authoredLens, minimumSpan);
                    }
                    finally { camera.targetTexture = previousTarget; Object.DestroyImmediate(target); }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCaseSource(nameof(WorldIds))]
        public void ExplicitBoundaryAuthoringPreservesPassagesAndIsIdempotentOnDisposableContents(string worldId)
        {
            string name = worldId == "verdant-reach" ? "VerdantCourse" : worldId == "tideglass-coast" ? "TideglassPlaceholder" : WorldAssetName(worldId).Replace(" ", "") + "Course";
            var root = PrefabUtility.LoadPrefabContents(Root + "Prefabs/" + name + ".prefab");
            try
            {
                var course = root.GetComponent<PlatformerAdventureView>();
                var points = root.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var retained = new List<Object>(points);
                retained.AddRange(points.Select(point => point.GetComponent<BoxCollider2D>()));
                retained.AddRange(points.Select(point => point.transform));
                retained.AddRange(Anchors(points));
                var before = retained.Distinct().ToDictionary(item => item, item => EditorJsonUtility.ToJson(item));
                float westX = Wall(course, "West Boundary").transform.position.x;
                Vector3 rootPosition = root.transform.position, rootScale = root.transform.localScale;
                float courseWidth = course.CourseWidth, storyBudget = course.StoryWalkBudget;
                var follow = course.CourseCamera.GetComponent<PlatformerCamera>();
                Rect oldBounds = new SerializedObject(follow).FindProperty("_bounds").rectValue;
                var author = typeof(PlatformerWorldSceneAuthoring).GetMethod("AuthorCourseBoundaries", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(author, Is.Not.Null);
                author.Invoke(null, new object[] { root, worldId });
                foreach (var pair in before) Assert.That(EditorJsonUtility.ToJson(pair.Key), Is.EqualTo(pair.Value), pair.Key.name);
                Assert.That(Wall(course, "West Boundary").transform.position.x, Is.EqualTo(westX));
                Assert.That(root.transform.position, Is.EqualTo(rootPosition));
                Assert.That(root.transform.localScale, Is.EqualTo(rootScale));
                Assert.That(course.CourseWidth, Is.EqualTo(courseWidth));
                Assert.That(course.StoryWalkBudget, Is.EqualTo(storyBudget));
                Rect newBounds = new SerializedObject(follow).FindProperty("_bounds").rectValue;
                Assert.That(newBounds.y, Is.EqualTo(oldBounds.y));
                Assert.That(newBounds.height, Is.EqualTo(oldBounds.height));
                var start = Read<SpriteRenderer>(follow, "_startBoundaryArtwork");
                var end = Read<SpriteRenderer>(follow, "_endBoundaryArtwork");
                Assert.That(start, Is.Not.Null);
                start.color = new Color(.81f, .87f, .93f, 1f);
                var sprite = start.sprite;
                Vector3 scale = start.transform.localScale;
                var hierarchy = root.GetComponentsInChildren<Transform>(true);
                Assert.That(author.Invoke(null, new object[] { root, worldId }), Is.EqualTo(true));
                Assert.That(end.color, Is.EqualTo(start.color));
                Assert.That(author.Invoke(null, new object[] { root, worldId }), Is.EqualTo(false));
                Assert.That(root.GetComponentsInChildren<Transform>(true), Is.EqualTo(hierarchy));
                Assert.That(start.color, Is.EqualTo(new Color(.81f, .87f, .93f, 1f)));
                Assert.That(start.sprite, Is.SameAs(sprite));
                Assert.That(start.transform.localScale, Is.EqualTo(scale));
                foreach (var pair in before) Assert.That(EditorJsonUtility.ToJson(pair.Key), Is.EqualTo(pair.Value), pair.Key.name);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
        private static string WorldAssetName(string id) => Map(id).DisplayName.Replace(":", "");
        private static Scene OpenWorld(string id) => EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + WorldAssetName(id) + ".unity");
        private static PlatformerAdventureView Course(Scene scene) => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
        private static PlatformerStoryPoint Point(PlatformerAdventureView course, string world, string location) =>
            course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(point => point.Matches(world, location));
        private static PlatformerStoryPoint Forward(PlatformerAdventureView course, string world) => Point(course, world,
            Map(world).IsEndless ? "convergence-gate" : world == "tideglass-coast" ? "sigil-passage" : "world-passage");
        private static BoxCollider2D Wall(PlatformerAdventureView course, string name) => course.transform.Find("Course Boundaries/" + name).GetComponent<BoxCollider2D>();
        private static T Read<T>(Object owner, string name) where T : Object => new SerializedObject(owner).FindProperty(name).objectReferenceValue as T;
        private static bool ReadBool(Object owner, string name) => new SerializedObject(owner).FindProperty(name).boolValue;
        private static Transform[] Anchors(IEnumerable<PlatformerStoryPoint> points) => points.SelectMany(point => new[] { Read<Transform>(point, "_entry"), Read<Transform>(point, "_checkpoint") }).Where(anchor => anchor != null).Distinct().ToArray();

        private static Vector3 PassageApproach(PlatformerStoryPoint point)
        {
            Vector3 checkpoint = Read<Transform>(point, "_checkpoint").position;
            float range = new SerializedObject(point).FindProperty("_interactionDistance").floatValue;
            return Vector3.MoveTowards(new Vector3(point.GuidePosition.x, checkpoint.y, checkpoint.z), checkpoint, range * .75f);
        }

        private static void MovePlayer(Rigidbody2D player, Vector3 position)
        {
            player.position = position;
            player.transform.position = position;
        }

        private static void RequireAuthored(PlatformerAdventureView course, PlatformerStoryPoint forward, string worldId)
        {
            var follow = course.CourseCamera.GetComponent<PlatformerCamera>();
            var start = Read<SpriteRenderer>(follow, "_startBoundaryArtwork");
            var end = Read<SpriteRenderer>(follow, "_endBoundaryArtwork");
            Assert.That(start != null && end != null, Is.True,
                "Run PlatformerWorldSceneAuthoring.AuthorCampaignBoundaries in a closed test-session Editor; source changes do not migrate saved scenes.");
            Assert.That(end, Is.Not.SameAs(Read<SpriteRenderer>(forward, "_tapArtwork")));
            Assert.That(start.sprite, Is.Not.Null);
            Assert.That(end.sprite, Is.SameAs(start.sprite));
            bool verdant = worldId == "verdant-reach";
            if (verdant)
                Assert.That(AssetDatabase.GetAssetPath(start.sprite), Is.EqualTo(Root + "Art/Worlds/Platformer/Adventure/verdant-reach.png"));
            Assert.That(end.flipX, Is.EqualTo(!start.flipX));
            Assert.That(end.color, Is.EqualTo(start.color));
            var startVisible = ArtworkBounds(start);
            var endVisible = ArtworkBounds(end);
            Assert.That(startVisible.size.x, Is.EqualTo(endVisible.size.x).Within(.001f));
            Assert.That(startVisible.size.y, Is.EqualTo(endVisible.size.y).Within(.001f));
            foreach (var (art, visible, wall) in new[] { (start, startVisible, Wall(course, "West Boundary")), (end, endVisible, Wall(course, "East Boundary")) })
            {
                Assert.That(art.transform.parent, Is.SameAs(wall.transform));
                Assert.That(art.enabled && wall.enabled && !wall.isTrigger, Is.True);
                Assert.That(visible.size.y, Is.InRange(6f, 8.401f), art.name);
                float width = verdant ? 8.2f : 7.2f;
                Assert.That(visible.size.x, Is.LessThanOrEqualTo(width + .001f), art.name);
                Assert.That(Mathf.Max(visible.size.x / width, visible.size.y / 8.4f), Is.EqualTo(1f).Within(.001f), art.name);
                Bounds solid = ColliderBounds(wall);
                Assert.That(solid.min.x, Is.EqualTo(visible.min.x).Within(.001f), art.name);
                Assert.That(solid.max.x, Is.EqualTo(visible.max.x).Within(.001f), art.name);
                Assert.That(solid.min.y, Is.LessThanOrEqualTo(visible.min.y));
                Assert.That(solid.max.y, Is.GreaterThan(visible.max.y));
            }
        }

        private static bool HasGroundSupport(Bounds[] ground, Bounds body)
        {
            float covered = body.min.x;
            foreach (var surface in ground.Where(surface => Mathf.Abs(body.min.y - surface.max.y) < .11f).OrderBy(surface => surface.min.x))
            {
                if (surface.min.x > covered + .01f) break;
                covered = Mathf.Max(covered, surface.max.x);
                if (covered >= body.max.x - .01f) return true;
            }
            return false;
        }

        private static Bounds ColliderBounds(BoxCollider2D collider)
        {
            Vector2 half = collider.size * .5f;
            var bounds = new Bounds(collider.transform.TransformPoint(collider.offset - half), Vector3.zero);
            foreach (var corner in new[] { new Vector2(half.x, -half.y), new Vector2(-half.x, half.y), half })
                bounds.Encapsulate(collider.transform.TransformPoint(collider.offset + corner));
            return bounds;
        }

        private static Bounds CapsuleAt(CapsuleCollider2D capsule, Vector3 position)
        {
            Vector3 scale = capsule.transform.lossyScale;
            return new Bounds(position + capsule.transform.TransformVector(capsule.offset),
                new Vector3(capsule.size.x * Mathf.Abs(scale.x), capsule.size.y * Mathf.Abs(scale.y), 0f));
        }

        private static Bounds ArtworkBounds(SpriteRenderer artwork) => (Bounds)typeof(PlatformerWorldSceneAuthoring)
            .GetMethod("BoundaryArtworkBounds", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { artwork, true });

        private static void AssertHalfFramed(Camera camera, SpriteRenderer artwork, Rigidbody2D player, bool start, string context)
        {
            Assert.That(artwork.enabled && artwork.gameObject.activeInHierarchy, Is.True, context);
            Bounds bounds = artwork.bounds;
            Vector3 min = camera.WorldToViewportPoint(bounds.min), max = camera.WorldToViewportPoint(bounds.max);
            Assert.That(min.z, Is.GreaterThan(0f), context);
            Assert.That((min.x + max.x) * .5f, Is.EqualTo(start ? 0f : 1f).Within(.005f), context + " center at screen edge");
            Assert.That(start ? max.x : min.x, Is.InRange(.005f, .995f), context + " inside edge");
            Assert.That(min.y, Is.LessThan(1f), context);
            Assert.That(max.y, Is.GreaterThan(0f), context);
            Assert.That(camera.WorldToViewportPoint(player.transform.position).x, Is.InRange(.02f, .98f), context + " player stays in frame");
        }

        private static void AssertLensAndHeight(Camera camera, float targetY, Rect limits, float authoredLens, float minimumSpan)
        {
            float lens = Mathf.Max(authoredLens, minimumSpan / camera.aspect);
            Assert.That(camera.orthographicSize, Is.EqualTo(lens).Within(.0001f));
            float expectedY = limits.height < lens * 2f ? limits.center.y : Mathf.Clamp(targetY, limits.yMin + lens, limits.yMax - lens);
            Assert.That(camera.transform.position.y, Is.EqualTo(expectedY).Within(.001f), "Boundary framing changes horizontal position only.");
        }
    }
}
