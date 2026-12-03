using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using Aevareth.Core;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#endif

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerAvatarTests
    {
#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator BothCharactersLeanDuringSlidesAndRestoreTheirAuthoredPose()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            var previousApp = AppRoot.Instance;
            var appObject = new GameObject("In-memory slide profile");
            appObject.SetActive(false);
            var app = appObject.AddComponent<AppRoot>();
            var setInstance = typeof(AppRoot).GetProperty(nameof(AppRoot.Instance)).GetSetMethod(true);
            setInstance.Invoke(null, new object[] { app });
            try
            {
                var slide = typeof(PlatformerMotor).GetMethod("RequestSlide", new[] { typeof(float) });
                Assert.That(slide, Is.Not.Null, "The motor must expose the slide gesture.");
                foreach (string characterId in new[] { "wanderer", "wayfarer" })
                {
                    Set(app, "_profile", new JourneyProfile(characterId));
                    var floor = new GameObject("Slide floor");
                    floor.transform.position = new Vector2(0f, -.5f);
                    floor.AddComponent<BoxCollider2D>().size = new Vector2(30f, 1f);
                    var player = Object.Instantiate(prefab, new Vector3(0f, .02f, 0f), Quaternion.identity);
                    try
                    {
                        var avatar = player.GetComponent<PlatformerAvatar>();
                        var motor = player.GetComponent<PlatformerMotor>();
                        var visual = player.GetComponentInChildren<Animator>(true).transform;
                        Quaternion authoredRotation = visual.localRotation;
                        for (int i = 0; i < 10 && !motor.Grounded; i++) yield return new WaitForFixedUpdate();
                        Assert.That(motor.Grounded, Is.True, characterId + " must stand on the floor.");

                        slide.Invoke(motor, new object[] { 1f });
                        yield return new WaitForSeconds(.08f);
                        Assert.That(Quaternion.Angle(authoredRotation, visual.localRotation), Is.GreaterThan(1f),
                            characterId + " should visibly lean while sliding.");
                        motor.SetInputEnabled(false);
                        yield return null;
                        Assert.That(Quaternion.Angle(authoredRotation, visual.localRotation), Is.LessThan(.1f),
                            "Blocking input must restore the authored visual pose.");

                        motor.SetInputEnabled(true);
                        slide.Invoke(motor, new object[] { -1f });
                        yield return new WaitForSeconds(.08f);
                        Assert.That(Quaternion.Angle(authoredRotation, visual.localRotation), Is.GreaterThan(1f));
                        avatar.enabled = false;
                        Assert.That(Quaternion.Angle(authoredRotation, visual.localRotation), Is.LessThan(.1f),
                            "Disabling the avatar must restore the authored visual pose immediately.");
                    }
                    finally
                    {
                        Object.Destroy(player);
                        Object.Destroy(floor);
                    }
                    yield return null;
                }
            }
            finally
            {
                setInstance.Invoke(null, new object[] { previousApp });
                Object.Destroy(appObject);
            }
        }

        [UnityTest]
        public IEnumerator BothSelectedCharactersAnimateMovementCollisionsAndInteraction()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            Assert.That(prefab, Is.Not.Null);
            var previousApp = AppRoot.Instance;
            var appObject = new GameObject("In-memory profile");
            appObject.SetActive(false);
            var app = appObject.AddComponent<AppRoot>();
            var setInstance = typeof(AppRoot).GetProperty(nameof(AppRoot.Instance)).GetSetMethod(true);
            setInstance.Invoke(null, new object[] { app });
            try
            {
                foreach (string characterId in new[] { "wanderer", "wayfarer" })
                {
                    Set(app, "_profile", new JourneyProfile(characterId));
                    var floor = new GameObject("Floor");
                    floor.transform.position = new Vector2(0f, -.5f);
                    var floorShape = floor.AddComponent<BoxCollider2D>();
                    floorShape.size = new Vector2(30f, 1f);
                    var player = Object.Instantiate(prefab, new Vector3(0f, .02f, 0f), Quaternion.identity);
                    GameObject wall = null, ceiling = null;
                    try
                    {
                        var avatar = player.GetComponent<PlatformerAvatar>();
                        var motor = player.GetComponent<PlatformerMotor>();
                        var animator = player.GetComponentInChildren<Animator>(true);
                        Assert.That(animator, Is.Not.Null, characterId + " needs an authored Animator");
                        var renderer = animator.GetComponent<SpriteRenderer>();
                        Assert.That(renderer, Is.Not.Null);
                        void AssertStandingOnFloor(string phase)
                        {
                            Assert.That(motor.Grounded, Is.True, characterId + " " + phase);
                            Assert.That(renderer.transform.position.y, Is.EqualTo(floorShape.bounds.max.y).Within(.02f),
                                characterId + " " + phase + " must keep its authored sole anchor on the floor.");
                        }

                        var expected = typeof(PlatformerAvatar).GetField("_" + characterId + "Controller", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(avatar);
                        Assert.That(animator.runtimeAnimatorController, Is.SameAs(expected));
                        for (int i = 0; i < 10 && !motor.Grounded; i++) yield return new WaitForFixedUpdate();
                        yield return WaitForState(animator, "Idle", 2f);
                        AssertStandingOnFloor("idle");
                        Capture(animator, characterId, "idle");
                        float blinkDeadline = Time.realtimeSinceStartup + 4f;
                        while ((renderer.sprite == null || renderer.sprite.name != "Platformer_Blink") &&
                            Time.realtimeSinceStartup < blinkDeadline) yield return null;
                        Assert.That(renderer.sprite != null ? renderer.sprite.name : null,
                            Is.EqualTo("Platformer_Blink"), characterId + " should blink while idle");
                        motor.SetMove(1f);
                        yield return WaitForState(animator, "Walk", 2f);
                        Capture(animator, characterId, "walk");
                        Assert.That(renderer.flipX, Is.False);
                        var steps = new HashSet<Sprite>();
                        float walkDeadline = Time.realtimeSinceStartup + .6f;
                        while (Time.realtimeSinceStartup < walkDeadline)
                        {
                            AssertStandingOnFloor("walk");
                            steps.Add(renderer.sprite);
                            yield return null;
                        }
                        Assert.That(steps.Count, Is.GreaterThanOrEqualTo(3), characterId + " should alternate walking poses");
                        var setRunning = typeof(PlatformerMotor).GetMethod("SetRunning", new[] { typeof(bool) });
                        Assert.That(setRunning, Is.Not.Null, "The motor must expose running input.");
                        setRunning.Invoke(motor, new object[] { true });
                        yield return new WaitForSeconds(.12f);
                        Assert.That(animator.GetFloat("WalkRate"), Is.GreaterThan(1.1f),
                            characterId + " should animate a faster stride while running.");
                        float runDeadline = Time.realtimeSinceStartup + .45f;
                        while (Time.realtimeSinceStartup < runDeadline)
                        {
                            AssertStandingOnFloor("run");
                            yield return null;
                        }
                        setRunning.Invoke(motor, new object[] { false });
                        motor.SetMove(.5f);
                        yield return new WaitForSeconds(.12f);
                        Assert.That(animator.GetFloat("WalkRate"), Is.EqualTo(.5f).Within(.1f));
                        motor.SetMove(-1f);
                        yield return new WaitForSeconds(.12f);
                        Assert.That(renderer.flipX, Is.True);
                        motor.SetMove(0f);
                        yield return WaitForState(animator, "Idle", 2f);
                        motor.RequestJump();
                        yield return WaitForState(animator, "Jump", 2f);
                        yield return new WaitForSeconds(.07f);
                        Capture(animator, characterId, "jump");
                        yield return WaitForState(animator, "Fall", 2f);
                        Capture(animator, characterId, "fall");
                        yield return WaitForState(animator, "Landing", 2f);
                        Capture(animator, characterId, "landing");
                        yield return WaitForState(animator, "Idle", 2f);

                        var interact = typeof(PlatformerAvatar).GetMethod("PlayInteraction");
                        Assert.That(interact, Is.Not.Null);
                        interact.Invoke(avatar, null);
                        yield return WaitForState(animator, "Interact", 2f);
                        yield return new WaitForSeconds(.07f);
                        Capture(animator, characterId, "interact");
                        yield return WaitForState(animator, "Idle", 2f);

                        wall = new GameObject("Wall");
                        wall.transform.position = player.transform.position + new Vector3(1.2f, 1f, 0f);
                        wall.AddComponent<BoxCollider2D>().size = new Vector2(.2f, 3f);
                        motor.SetMove(1f);
                        yield return WaitForState(animator, "BumpWall", 2f);
                        Capture(animator, characterId, "wall");
                        motor.SetMove(-1f);
                        yield return new WaitForFixedUpdate();
                        yield return new WaitForFixedUpdate();
                        Assert.That(player.GetComponent<Rigidbody2D>().linearVelocity.x, Is.LessThan(0f),
                            "The bump reaction must not lock movement away from the wall.");
                        motor.SetMove(0f);
                        yield return WaitForState(animator, "Idle", 2f);

                        ceiling = new GameObject("Ceiling");
                        ceiling.transform.position = player.transform.position + new Vector3(0f, 2.4f, 0f);
                        ceiling.AddComponent<BoxCollider2D>().size = new Vector2(5f, .2f);
                        motor.RequestJump();
                        yield return WaitForState(animator, "BumpCeiling", 2f);
                        Capture(animator, characterId, "ceiling");
                    }
                    finally
                    {
                        Object.Destroy(player);
                        Object.Destroy(floor);
                        if (wall != null) Object.Destroy(wall);
                        if (ceiling != null) Object.Destroy(ceiling);
                    }
                    yield return null;
                }
            }
            finally
            {
                setInstance.Invoke(null, new object[] { previousApp });
                Object.Destroy(appObject);
            }
        }

        [UnityTest]
        public IEnumerator BothCharactersUseAuthoredTouchControlsOnTheVerdantCourse()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var previousApp = AppRoot.Instance;
            var appObject = new GameObject("In-memory profile");
            appObject.SetActive(false);
            var app = appObject.AddComponent<AppRoot>();
            var setInstance = typeof(AppRoot).GetProperty(nameof(AppRoot.Instance)).GetSetMethod(true);
            setInstance.Invoke(null, new object[] { app });
            var eventObject = new GameObject("Touch events");
            var events = eventObject.AddComponent<EventSystem>();
            try
            {
                foreach (string character in new[] { "wanderer", "wayfarer" })
                {
                    Set(app, "_profile", new JourneyProfile(character));
                    var course = Object.Instantiate(prefab);
                    try
                    {
                        var avatar = course.GetComponentInChildren<PlatformerAvatar>(true);
                        var animator = avatar.GetComponentInChildren<Animator>(true);
                        var controls = course.GetComponentInChildren<PlatformerTouchControls>(true);
                        var right = (PlatformerTouchButton)typeof(PlatformerTouchControls)
                            .GetField("_right", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controls);
                        var jump = (PlatformerTouchButton)typeof(PlatformerTouchControls)
                            .GetField("_jump", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controls);
                        var camera = course.GetComponentInChildren<PlatformerCamera>(true).GetComponent<Camera>();
                        var pointer = new PointerEventData(events) { pointerId = 1 };
                        yield return WaitForState(animator, "Idle", 3f);
                        CaptureCourse(camera, avatar.transform, character, "idle");
                        right.OnPointerDown(pointer);
                        yield return WaitForState(animator, "Walk", 3f);
                        CaptureCourse(camera, avatar.transform, character, "walk");
                        jump.OnPointerDown(pointer);
                        yield return WaitForState(animator, "Jump", 3f);
                        yield return new WaitForSeconds(.07f);
                        CaptureCourse(camera, avatar.transform, character, "jump");
                        right.OnPointerUp(pointer);
                        jump.OnPointerUp(pointer);
                        yield return WaitForState(animator, "Landing", 3f);
                        CaptureCourse(camera, avatar.transform, character, "landing");
                    }
                    finally { Object.Destroy(course); }
                    yield return null;
                }
            }
            finally
            {
                setInstance.Invoke(null, new object[] { previousApp });
                Object.Destroy(appObject);
                Object.Destroy(eventObject);
            }
        }

        [UnityTest]
        public IEnumerator VerdantGuideBreathesAndBothSavedNpcVisualsKeepTheirFooting()
        {
            const string scenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
            yield return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(scenePath);
            AsyncOperation unload;
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                view.gameObject.SetActive(true);
                var motor = view.GetComponentInChildren<PlatformerMotor>();
                var player = motor.GetComponent<Rigidbody2D>();
                foreach (string id in new[] { "gameplay-guide-001", "gameplay-trainer-001" })
                {
                    var actor = view.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Course Visual - " + id);
                    var renderer = actor.Find("Artwork").GetComponentInChildren<SpriteRenderer>();
                    var label = actor.Find("Location Label");
                    Assert.That(renderer.sprite, Is.Not.Null, id);
                    Assert.That(renderer.enabled && renderer.gameObject.activeInHierarchy, Is.True, id);
                    Assert.That(label, Is.Not.Null, id);
                    Assert.That(label.position.y, Is.GreaterThan(renderer.bounds.center.y), id);
                    var point = view.GetComponentsInChildren<PlatformerStoryPoint>(true)
                        .Single(item => item.Matches("verdant-reach", id));
                    Assert.That(point.RestoreCheckpoint(), Is.True, id);
                    Physics2D.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    CaptureCourse(view.CourseCamera, player.transform, "npc", id);

                    var animator = renderer.GetComponent<Animator>();
                    if (id == "gameplay-guide-001")
                    {
                        Assert.That(animator, Is.Not.Null, id);
                        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                    yield return null;
                    float scale = renderer.transform.localScale.y;
                    float bottom = renderer.bounds.min.y;
                    Vector3 labelPosition = label.position;
                    bool changedScale = false;
                    for (float until = Time.realtimeSinceStartup + .65f; Time.realtimeSinceStartup < until;)
                    {
                        yield return null;
                        changedScale |= Mathf.Abs(renderer.transform.localScale.y - scale) > .0001f;
                        Assert.That(renderer.bounds.min.y, Is.EqualTo(bottom).Within(.03f), id);
                        Assert.That(label.position, Is.EqualTo(labelPosition), id);
                    }
                    if (animator != null) Assert.That(changedScale, Is.True, id);
                }
            }
            finally { unload = SceneManager.UnloadSceneAsync(scene); }
            yield return unload;
        }

        [UnityTest]
        public IEnumerator BothPlayersOpenTheSavedVerdantChestOnceAndRestoreItsSavedAppearance()
        {
            const string scenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
            const string chestId = "gameplay-chest-001";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var node = map.Nodes.Single(candidate => candidate.Id == chestId);
            Assert.That(node.RandomTreasureRewards, Is.Not.Null);
            var previousApp = AppRoot.Instance;
            var appObject = new GameObject("Scoped avatar profile");
            appObject.SetActive(false);
            var app = appObject.AddComponent<AppRoot>();
            var setInstance = typeof(AppRoot).GetProperty(nameof(AppRoot.Instance)).GetSetMethod(true);
            setInstance.Invoke(null, new object[] { app });
            var eventObject = new GameObject("Touch events");
            var events = eventObject.AddComponent<EventSystem>();
            try
            {
                foreach (string character in new[] { "wanderer", "wayfarer" })
                {
                    Set(app, "_profile", new JourneyProfile(character));
                    var session = new WorldSession();
                    session.SelectMap(map);
                    Assert.That(session.VisitNode(map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
                    var ownerObject = new GameObject("Scoped course screen");
                    ownerObject.SetActive(false);
                    var owner = ownerObject.AddComponent<WorldMapScreen>();
                    Set(owner, "_session", session);
                    Set(owner, "_currentMap", map);
                    yield return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
                    var scene = SceneManager.GetSceneByPath(scenePath);
                    AsyncOperation unload;
                    try
                    {
                        var view = scene.GetRootGameObjects().SelectMany(root =>
                            root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                        var point = view.GetComponentsInChildren<PlatformerStoryPoint>(true)
                            .Single(candidate => candidate.Matches(map.Id, chestId));
                        var chestField = typeof(PlatformerStoryPoint).GetField("_chest", BindingFlags.Instance | BindingFlags.NonPublic);
                        var chest = (PlatformerTreasureChest)chestField.GetValue(point);
                        Assert.That(chest, Is.Not.Null);
                        var animator = chest.GetComponentInChildren<Animator>(true);
                        Assert.That(animator, Is.Not.Null);
                        view.Bind(owner);
                        view.gameObject.SetActive(true);
                        var avatar = view.GetComponentInChildren<PlatformerAvatar>(true);
                        Assert.That(point.RestoreCheckpoint(), Is.True);
                        Physics2D.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                        yield return null;
                        CaptureCourse(view.CourseCamera, avatar.transform, character, "chest-closed");
                        var controls = view.GetComponentInChildren<PlatformerTouchControls>(true);
                        var right = (PlatformerTouchButton)typeof(PlatformerTouchControls)
                            .GetField("_right", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controls);
                        var pointer = new PointerEventData(events) { pointerId = 41 };
                        right.OnPointerDown(pointer);
                        yield return new WaitForSeconds(.35f);
                        right.OnPointerUp(pointer);
                        Assert.That(session.Progress.HasCompleted(map.Id, chestId), Is.False,
                            character + " must be able to walk beside the chest before collecting it.");
                        Assert.That(point.RestoreCheckpoint(), Is.True);
                        Physics2D.SyncTransforms();
                        Assert.That(point.TryTap(), Is.True, character);
                        yield return WaitForState(animator, "Opened", 5f);
                        Assert.That(session.Progress.HasCompleted(map.Id, chestId), Is.True);
                        var reward = node.RandomTreasureRewards;
                        Assert.That(session.Progress.Coins, Is.InRange(reward.MinimumCoins, reward.MaximumCoins));
                        int earnedCoins = session.Progress.Coins;
                        var earnedInventory = session.Progress.Inventory.ToDictionary(item => item.Key, item => item.Value);
                        Assert.That(earnedInventory.Values.Sum(), Is.EqualTo(reward.ItemRolls));
                        view.gameObject.SetActive(false);
                        view.gameObject.SetActive(true);
                        yield return null;
                        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Opened"), Is.True);
                        Assert.That(session.Progress.Coins, Is.EqualTo(earnedCoins));
                        CollectionAssert.AreEquivalent(earnedInventory, session.Progress.Inventory);
                    }
                    finally
                    {
                        Object.Destroy(ownerObject);
                        unload = SceneManager.UnloadSceneAsync(scene);
                    }
                    yield return unload;
                }
            }
            finally { setInstance.Invoke(null, new object[] { previousApp }); Object.Destroy(appObject); Object.Destroy(eventObject); }
        }

        internal static IEnumerator WaitForState(Animator animator, string name, float timeout)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < until)
            {
                if (animator.GetCurrentAnimatorStateInfo(0).IsName(name)) yield break;
                yield return null;
            }
            Assert.Fail("Animator did not enter " + name);
        }

        private static void Capture(Animator animator, string character, string state)
        {
            string directory = System.Environment.GetEnvironmentVariable("AEVARETH_PLATFORMER_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(directory)) return;
            System.IO.Directory.CreateDirectory(directory);
            var cameraObject = new GameObject("Animation capture camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 2.2f;
            camera.aspect = 9f / 16f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f, .16f, .18f, 1f);
            camera.transform.position = animator.transform.position + new Vector3(0f, .85f, -10f);
            RenderCamera(camera, directory, character + "-" + state);
            Object.Destroy(cameraObject);
        }

        private static void CaptureCourse(Camera camera, Transform player, string character, string state)
        {
            string directory = System.Environment.GetEnvironmentVariable("AEVARETH_PLATFORMER_CAPTURE_DIR");
            if (!string.IsNullOrWhiteSpace(directory)) RenderCamera(camera, directory, character + "-course-" + state, player);
        }

        internal static void RenderCamera(Camera camera, string directory, string name, Transform player = null,
            int width = 540, int height = 960, System.Action updateScenery = null)
        {
            System.IO.Directory.CreateDirectory(directory);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D capture = null;
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            try
            {
                Assert.That(target.Create(), Is.True, "The requested camera evidence target must be allocated.");
                camera.targetTexture = target;
                camera.aspect = width / (float)height;
                camera.GetComponent<PlatformerCamera>()?.SnapToTarget();
                updateScenery?.Invoke();
                Canvas.ForceUpdateCanvases();
                if (player != null)
                {
                    var viewport = camera.WorldToViewportPoint(player.position + Vector3.up * .9f);
                    Assert.That(viewport.x, Is.InRange(0f, 1f), "The character must be inside the portrait camera view.");
                    Assert.That(viewport.y, Is.InRange(0f, 1f));
                }
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                capture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                capture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                capture.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, name + ".png"), capture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                camera.GetComponent<PlatformerCamera>()?.SnapToTarget();
                updateScenery?.Invoke();
                if (capture != null) Object.Destroy(capture);
                target.Release();
                Object.Destroy(target);
            }
        }
#endif

        [UnityTest]
        public IEnumerator HorizontalMotionChangesFacingAndIdleStopsWalking()
        {
            var player = new GameObject("Player");
            player.SetActive(false);
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var view = player.AddComponent<ExplorationAvatarView>();
            var avatar = player.AddComponent<PlatformerAvatar>();
            Set(avatar, "_body", body);
            Set(avatar, "_view", view);
            player.SetActive(true);
            try
            {
                body.linearVelocity = Vector2.left;
                yield return null;
                Assert.That(view.Facing, Is.EqualTo(NodeFacing.Left));
                Assert.That(view.IsWalking, Is.True);
                body.linearVelocity = Vector2.right;
                yield return null;
                Assert.That(view.Facing, Is.EqualTo(NodeFacing.Right));
                body.linearVelocity = Vector2.zero;
                yield return null;
                Assert.That(view.IsWalking, Is.False);
            }
            finally { Object.Destroy(player); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
