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
        private static readonly string[] WorldIds = RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(WorldIds))]
        public void SavedBoundariesKeepTheFirstEntryAndEveryPassageLandingInsideSolidLimits(string worldId)
        {
            var scene = OpenWorld(worldId);
            try
            {
                var course = Course(scene);
                var forward = Forward(course, worldId);
                RequireAuthored(course, forward);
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
                    Assert.That(ground.Any(surface => body.min.x >= surface.min.x - .01f && body.max.x <= surface.max.x + .01f &&
                        Mathf.Abs(body.min.y - surface.max.y) < .11f), Is.True, anchor.name + " needs support under the whole capsule.");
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
                var checkpoint = Read<Transform>(forward, "_checkpoint");
                Assert.That(Vector2.Distance(checkpoint.position, forward.GuidePosition),
                    Is.LessThanOrEqualTo(new SerializedObject(forward).FindProperty("_interactionDistance").floatValue),
                    "The saved forward landing remains close enough to tap its passage.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCaseSource(nameof(WorldIds))]
        public void SavedStartAndEndArtworkFitEverySupportedPortraitViewport(string worldId)
        {
            var scene = OpenWorld(worldId);
            try
            {
                var course = Course(scene);
                var forward = Forward(course, worldId);
                RequireAuthored(course, forward);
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
                        AssertVisible(camera, start, worldId + "/start at " + size);
                        AssertLensAndHeight(camera, player.position.y + offset.y, limits, authoredLens, minimumSpan);
                        Assert.That(forward.RestoreCheckpoint(), Is.True);
                        Physics2D.SyncTransforms(); follow.SnapToTarget();
                        AssertVisible(camera, end, worldId + "/end at " + size);
                        AssertLensAndHeight(camera, player.position.y + offset.y, limits, authoredLens, minimumSpan);
                        var screenPoint = (Vector2)camera.WorldToScreenPoint(ArtworkBounds(end).center);
                        var containsTap = typeof(PlatformerStoryPoint).GetMethod("ContainsTap", PrivateInstance);
                        Assert.That(containsTap.Invoke(forward, new object[] { camera, screenPoint }), Is.EqualTo(true),
                            "The fully framed end marker keeps its existing tap hitbox.");
                    }
                    finally { camera.targetTexture = previousTarget; Object.DestroyImmediate(target); }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCaseSource(nameof(WorldIds))]
        public void ExplicitBoundaryAuthoringPreservesPassagesAndIsIdempotentOnDisposableContents(string worldId)
        {
            var map = Map(worldId);
            string name = worldId == "verdant-reach" ? "VerdantCourse" : worldId == "tideglass-coast" ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course";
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
                Assert.That(start, Is.Not.Null);
                start.color = new Color(.81f, .87f, .93f, 1f);
                var sprite = start.sprite;
                Vector3 scale = start.transform.localScale;
                var hierarchy = root.GetComponentsInChildren<Transform>(true);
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
        private static Scene OpenWorld(string id) => EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + Map(id).DisplayName + ".unity");
        private static PlatformerAdventureView Course(Scene scene) => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
        private static PlatformerStoryPoint Point(PlatformerAdventureView course, string world, string location) =>
            course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(point => point.Matches(world, location));
        private static PlatformerStoryPoint Forward(PlatformerAdventureView course, string world) => Point(course, world, world == "tideglass-coast" ? "sigil-passage" : "world-passage");
        private static BoxCollider2D Wall(PlatformerAdventureView course, string name) => course.transform.Find("Course Boundaries/" + name).GetComponent<BoxCollider2D>();
        private static T Read<T>(Object owner, string name) where T : Object => new SerializedObject(owner).FindProperty(name).objectReferenceValue as T;
        private static bool ReadBool(Object owner, string name) => new SerializedObject(owner).FindProperty(name).boolValue;
        private static Transform[] Anchors(IEnumerable<PlatformerStoryPoint> points) => points.SelectMany(point => new[] { Read<Transform>(point, "_entry"), Read<Transform>(point, "_checkpoint") }).Where(anchor => anchor != null).Distinct().ToArray();

        private static void RequireAuthored(PlatformerAdventureView course, PlatformerStoryPoint forward)
        {
            var follow = course.CourseCamera.GetComponent<PlatformerCamera>();
            var start = Read<SpriteRenderer>(follow, "_startBoundaryArtwork");
            var end = Read<SpriteRenderer>(follow, "_endBoundaryArtwork");
            Assert.That(start != null && end != null, Is.True,
                "Run PlatformerWorldSceneAuthoring.AuthorCampaignBoundaries in a closed test-session Editor; source changes do not migrate saved scenes.");
            Assert.That(start.transform.parent, Is.SameAs(Wall(course, "West Boundary").transform));
            Assert.That(start.sprite, Is.Not.Null);
            Assert.That(start.enabled, Is.True);
            Assert.That(end, Is.SameAs(Read<SpriteRenderer>(forward, "_tapArtwork")), "Reuse the current passage artwork and tap authority.");
            Assert.That(end.sprite, Is.Not.Null);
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

        private static void AssertVisible(Camera camera, SpriteRenderer artwork, string context)
        {
            Assert.That(artwork.enabled && artwork.gameObject.activeInHierarchy, Is.True, context);
            Bounds bounds = artwork.bounds;
            foreach (var point in new[] { bounds.min, bounds.max, new Vector3(bounds.min.x, bounds.max.y), new Vector3(bounds.max.x, bounds.min.y) })
            {
                Vector3 viewport = camera.WorldToViewportPoint(point);
                Assert.That(viewport.z, Is.GreaterThan(0f), context);
                Assert.That(viewport.x, Is.InRange(.005f, .995f), context + " full horizontal sprite bounds");
                Assert.That(viewport.y, Is.InRange(0f, 1f), context + " full vertical sprite bounds");
            }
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
