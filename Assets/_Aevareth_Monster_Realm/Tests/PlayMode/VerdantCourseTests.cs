#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class VerdantCourseTests
    {
        [UnityTest]
        public IEnumerator RestoresTheRangerEvidenceCheckpointFromAdventureProgress()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var session = new WorldSession();
            session.SelectMap(map);
            Assert.That(session.VisitNode(map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(session.TryBeginTravel(map, "keeper"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            Assert.That(session.CompleteNode(map, map.Nodes.Single(n => n.Id == "keeper")), Is.True);
            Assert.That(session.TryBeginPlatformerTravel(map, "trail-keeper-path-brook-1"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
            typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, map);
            var course = Object.Instantiate(prefab);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                view.Bind(owner);
                Assert.That(view.TryRestoreSavedLocation(), Is.True);
                Assert.That(body.position.x, Is.EqualTo(course.transform.Find("Ranger Evidence Checkpoint").position.x).Within(.01f));
                Assert.That(session.IsAdventureComplete("verdant-reach-main-1"), Is.False);
                yield return null;
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); }
        }

        [UnityTest]
        public IEnumerator ReachingFernbrookCompletesTheExistingStoryStopAndRestoresItsCheckpoint()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var session = new WorldSession();
            session.SelectMap(map);
            Assert.That(session.VisitNode(map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(session.TryBeginTravel(map, "keeper"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            Assert.That(session.CompleteNode(map, map.Nodes.Single(n => n.Id == "keeper")), Is.True);
            int coins = session.Progress.Coins;
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
            typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, map);
            var course = Object.Instantiate(prefab);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                var brook = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.name == "Fernbrook Story");
                view.Bind(owner);
                body.position = new Vector2(brook.transform.position.x, body.position.y);
                Physics2D.SyncTransforms();
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("path-brook"));
                Assert.That(session.Progress.HasCompleted(map.Id, "path-brook"), Is.True);
                Assert.That(session.Progress.Coins, Is.EqualTo(coins), "A path stop must preserve the existing reward rules.");
                var checkpoint = course.transform.Find("Fernbrook Checkpoint");
                Assert.That(checkpoint, Is.Not.Null);
                body.position = new Vector2(15f, -20f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.1f));
                body.position = new Vector2(-2f, 5f);
                Assert.That(view.TryRestoreSavedLocation(), Is.True);
                Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.01f));
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); }
        }

        [UnityTest]
        public IEnumerator BoundCourseCompletesEntryAndReachesTheExistingKeeperEncounter()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Assert.That(prefab, Is.Not.Null);
            Assert.That(map, Is.Not.Null);
            var session = new WorldSession();
            session.SelectMap(map);
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
            typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, map);
            var course = Object.Instantiate(prefab);
            try
            {
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
                Assert.That(session.Progress.HasCompleted(map.Id, "arrival"), Is.False);
                course.GetComponent<PlatformerAdventureView>().Bind(owner);
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Assert.That(session.Progress.HasCompleted(map.Id, "arrival"), Is.True);
                yield return null;
                var keeperNode = map.Nodes.Single(n => n.Id == "keeper");
                Assert.That(session.CanTravelTo(map, keeperNode, out string reason), Is.True, reason);
                Assert.That(owner.CanProcessPlatformerStory, Is.True);
                var keeper = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.name == "Keeper Story");
                body.position = new Vector2(keeper.transform.position.x, body.position.y);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                yield return null;
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("keeper"));
                Assert.That(owner.PendingNode.Id, Is.EqualTo("keeper"));
                var checkpoint = course.transform.Find("Keeper Checkpoint");
                Assert.That(checkpoint, Is.Not.Null);
                body.position = new Vector2(15f, -20f);
                body.linearVelocity = Vector2.down * 8f;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.1f));
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("keeper"));
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); }
        }

        [UnityTest]
        public IEnumerator RestoresTheCommittedKeeperCheckpointWithoutChangingProgress()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var session = new WorldSession();
            session.SelectMap(map);
            session.VisitNode(map, "arrival", 0);
            Assert.That(session.TryBeginTravel(map, "keeper"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            int coins = session.Progress.Coins;
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
            typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, map);
            var course = Object.Instantiate(prefab);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                view.Bind(owner);
                Assert.That(view.TryRestoreSavedLocation(), Is.True);
                var checkpoint = course.transform.Find("Keeper Checkpoint");
                Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.01f));
                Assert.That(body.position.y, Is.EqualTo(checkpoint.position.y).Within(.01f));
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("keeper"));
                Assert.That(session.Progress.Coins, Is.EqualTo(coins));
                body.position = new Vector2(15f, -20f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.1f));
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); }
        }

        [UnityTest]
        public IEnumerator UnauthoredSavedLocationDoesNotMoveThePlayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "verdant-reach";
            map.Nodes = new[] { new MapNodeDefinition { Id = "not-yet-authored" } };
            var session = new WorldSession();
            session.SelectMap(map);
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
            typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, map);
            var course = Object.Instantiate(prefab);
            try
            {
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                var position = body.position;
                var view = course.GetComponent<PlatformerAdventureView>();
                view.Bind(owner);
                Assert.That(view.TryRestoreSavedLocation(), Is.False);
                Assert.That(body.position, Is.EqualTo(position));
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("not-yet-authored"));
                yield return null;
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(map); }
        }

        [UnityTest]
        public IEnumerator CapturePortraitCoursePreview()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            var previous = RenderTexture.active;
            try
            {
                var camera = course.GetComponentInChildren<Camera>();
                var canvas = course.GetComponentsInChildren<Canvas>().Single(c => c.name == "Platformer HUD");
                var scaler = canvas.GetComponent<CanvasScaler>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = .5f;
                var shots = new[] { (Height: 960, X: -22.4f, Name: "western-exploration"),
                    (Height: 960, X: -2.5f, Name: "960"),
                    (Height: 1200, X: -2.5f, Name: "1200"), (Height: 960, X: 7f, Name: "keeper"),
                    (Height: 960, X: 11f, Name: "ranger-evidence"), (Height: 960, X: 36f, Name: "ranger-route"),
                    (Height: 960, X: 79.6f, Name: "first-road-witness"), (Height: 960, X: 102.4f, Name: "willow"),
                    (Height: 960, X: 144.2f, Name: "fernbrook"), (Height: 960, X: 153.7f, Name: "emerald-falls"),
                    (Height: 960, X: 178.4f, Name: "hollow"), (Height: 960, X: 273.4f, Name: "shrine"),
                    (Height: 960, X: 282.9f, Name: "guardian"), (Height: 960, X: 286.7f, Name: "passage") };
                foreach (var shot in shots)
                {
                    int height = shot.Height;
                    var target = new RenderTexture(540, height, 24);
                    Texture2D image = null;
                    try
                    {
                        Assert.That(target.Create(), Is.True);
                        camera.targetTexture = target;
                        camera.aspect = 540f / height;
                        var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                        var position = new Vector2(shot.X, body.position.y);
                        body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
                        body.position = position;
                        body.linearVelocity = Vector2.zero;
                        Physics2D.SyncTransforms();
                        yield return null;
                        course.GetComponentInChildren<PlatformerCamera>().SnapToTarget();
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                        else
                        {
                            var type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline+SingleCameraRequest, Unity.RenderPipelines.Universal.Runtime", true);
                            var request = System.Activator.CreateInstance(type);
                            type.GetField("destination").SetValue(request, target);
                            var submit = typeof(RenderPipeline).GetMethods(BindingFlags.Public | BindingFlags.Static)
                                .Single(m => m.Name == "SubmitRenderRequest" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
                            submit.MakeGenericMethod(type).Invoke(null, new[] { (object)camera, request });
                        }
                        RenderTexture.active = target;
                        image = new Texture2D(540, height, TextureFormat.RGBA32, false);
                        image.ReadPixels(new Rect(0, 0, 540, height), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Path.Combine(Application.dataPath, "../Logs/VerdantCoursePreview-" + shot.Name + ".png"), image.EncodeToPNG());
                    }
                    finally
                    {
                        camera.targetTexture = null;
                        RenderTexture.active = previous;
                        if (image != null) Object.Destroy(image);
                        target.Release();
                        Object.Destroy(target);
                    }
                }
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(course);
            }
        }

        [UnityTest]
        public IEnumerator FallingBelowTheCourseReturnsThePlayerToTheEntry()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
                Vector2 entry = body.position;
                body.position = new Vector2(12f, -20f);
                body.linearVelocity = Vector2.down * 8f;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.EqualTo(entry.x).Within(.1f));
                Assert.That(body.position.y, Is.GreaterThan(-1f));
                Assert.That(body.linearVelocity.y, Is.GreaterThan(-2f));
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator PlayerWalksAcrossEveryFormerGapWithoutJumpingOrFalling()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                var platforms = Enumerable.Range(1, 31)
                    .Select(i => course.transform.Find("Platform " + i).GetComponent<BoxCollider2D>()).ToArray();
                Physics2D.SyncTransforms();
                for (int gap = 0; gap < platforms.Length - 1; gap++)
                {
                    float midpoint = (platforms[gap].bounds.max.x + platforms[gap + 1].bounds.min.x) * .5f;
                    float ground = platforms[gap].bounds.max.y;
                    motor.SetMove(0f);
                    body.position = new Vector2(midpoint - 1.5f, ground + .02f);
                    body.linearVelocity = Vector2.zero;
                    Physics2D.SyncTransforms();
                    for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                    motor.SetMove(1f);
                    for (int i = 0; i < 35; i++)
                    {
                        yield return new WaitForFixedUpdate();
                        Assert.That(body.position.y, Is.EqualTo(ground).Within(.1f), "Gap " + gap);
                    }
                    Assert.That(body.position.x, Is.GreaterThan(midpoint + 1f), "Gap " + gap);
                }
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator PlayerWalksUnderWesternPlatformsWithoutJumpingOrFalling()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                Physics2D.SyncTransforms();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                body.position = new Vector2(-25f, ground + .02f);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                motor.SetMove(1f);
                for (int i = 0; i < 70; i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(ground).Within(.1f), "The western path must stay level.");
                }
                Assert.That(body.position.x, Is.GreaterThan(-20f), "The raised platforms must not block ground-level walking.");
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator PlayerWalksWestUnderWesternPlatformsWithoutJumpingOrFalling()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                Physics2D.SyncTransforms();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                body.position = new Vector2(-20f, ground + .02f);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                motor.SetMove(-1f);
                for (int i = 0; i < 70; i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(ground).Within(.1f), "The western path must stay level.");
                }
                Assert.That(body.position.x, Is.LessThan(-25f), "The raised platforms must not block walking west.");
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator WesternPlatformDoesNotAllowAnExtraJumpFromUnderneath()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                Physics2D.SyncTransforms();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                body.position = new Vector2(-22.4f, ground + .25f);
                body.linearVelocity = Vector2.down;
                Physics2D.SyncTransforms();
                motor.RequestJump();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.y, Is.LessThanOrEqualTo(.05f), "An overlapping ledge must not grant an airborne jump.");
            }
            finally { Object.Destroy(course); }
        }

        [UnityTest]
        public IEnumerator PlayerCanJumpOntoTheWesternUpperPlatform()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                Physics2D.SyncTransforms();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                var platform = course.transform.Find("Optional Elevated Walks/Upper Rise").GetComponent<BoxCollider2D>();
                float surface = platform.bounds.max.y;
                body.position = new Vector2(-22.4f, ground + .02f);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                motor.RequestJump();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.y, Is.GreaterThan(0f), "Jumping from the main path must still work.");
                bool landed = false;
                for (int i = 0; i < 100; i++)
                {
                    yield return new WaitForFixedUpdate();
                    if (Mathf.Abs(body.position.y - surface) < .08f && Mathf.Abs(body.linearVelocity.y) < .1f)
                    {
                        landed = true;
                        break;
                    }
                }
                Assert.That(landed, Is.True, "The upper platform must be reachable and support a landing.");
            }
            finally { Object.Destroy(course); }
        }
    }
}
#endif
