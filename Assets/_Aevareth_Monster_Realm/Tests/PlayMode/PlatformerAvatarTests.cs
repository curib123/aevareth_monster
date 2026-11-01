using System.Collections;
using System.Reflection;
using System.Collections.Generic;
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
using UnityEngine.EventSystems;
using UnityEngine.UI;
#endif

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerAvatarTests
    {
#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator RewardSlotsShowOnlyGrantedAmountsAndResetWhenReopened()
        {
            var course = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var panel = Object.Instantiate(course.GetComponentInChildren<PlatformerRewardPanel>(true));
            try
            {
                var slots = panel.transform.Find("Reward Card/Reward Slots");
                Assert.That(slots, Is.Not.Null);
                var coins = slots.Find("Coins");
                var vital = slots.Find("Vital Draught");
                var greater = slots.Find("Greater Vital Draught");
                panel.Show("Cache", "+90 coins\nVital Draught ×1\nGreater Vital Draught ×1", new PlatformerRewardAmounts(90, 1, 1));
                Assert.That(coins.gameObject.activeSelf && vital.gameObject.activeSelf && greater.gameObject.activeSelf, Is.True);
                Assert.That(coins.Find("Amount").GetComponent<Text>().text, Is.EqualTo("+90"));
                Assert.That(vital.Find("Amount").GetComponent<Text>().text, Is.EqualTo("×1"));
                Assert.That(greater.Find("Amount").GetComponent<Text>().text, Is.EqualTo("×1"));
                panel.Close();
                panel.Show("Partial", "Vital Draught ×2", new PlatformerRewardAmounts(0, 2, 0));
                Assert.That(coins.gameObject.activeSelf, Is.False);
                Assert.That(vital.gameObject.activeSelf, Is.True);
                Assert.That(vital.Find("Amount").GetComponent<Text>().text, Is.EqualTo("×2"));
                Assert.That(greater.gameObject.activeSelf, Is.False);
                panel.Show("Custom", "", new PlatformerRewardAmounts(5,
                    new PlatformerRewardItem(ItemIds.EmpowerTonic, 2),
                    new PlatformerRewardItem(ItemIds.Prism(MapElement.Grass), 3)));
                var catalog = CommerceCatalog.Load();
                Assert.That(vital.Find("Icon").GetComponent<Image>().sprite, Is.SameAs(catalog.FindItem(ItemIds.EmpowerTonic).Icon));
                Assert.That(greater.Find("Icon").GetComponent<Image>().sprite, Is.SameAs(catalog.FindItem(ItemIds.Prism(MapElement.Grass)).Icon));
                Assert.That(vital.Find("Amount").GetComponent<Text>().text, Is.EqualTo("\u00d72"));
                Assert.That(greater.Find("Amount").GetComponent<Text>().text, Is.EqualTo("\u00d73"));
                panel.Show("Empty", "Treasure collected.", default);
                Assert.That(vital.gameObject.activeSelf, Is.False);
                Assert.That(panel.transform.Find("Reward Card/Rewards").gameObject.activeSelf, Is.False);
            }
            finally { Object.Destroy(panel.gameObject); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AuthoredRewardPanelRestartsItsAppearanceWhenShownAgain()
        {
            var course = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var panel = Object.Instantiate(course.GetComponentInChildren<PlatformerRewardPanel>(true));
            var fields = new SerializedObject(panel);
            var animator = (Animator)fields.FindProperty("_cardAnimator").objectReferenceValue;
            var opacity = animator.GetComponent<CanvasGroup>();
            var card = (RectTransform)animator.transform;
            var missingStates = new List<string>();
            Application.LogCallback capture = (message, trace, type) =>
            {
                if (message.Contains("Animator.GotoState") || message.Contains("State could not be found"))
                    missingStates.Add(message);
            };
            Application.logMessageReceived += capture;
            try
            {
                panel.Show("First reward", "90 coins");
                yield return null;
                animator.Update(.8f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.RewardAppear"), Is.True);
                Assert.That(opacity.alpha, Is.EqualTo(1f).Within(.02f));
                Assert.That(card.localScale.x, Is.EqualTo(1f).Within(.02f));

                // Rebinding an already-open panel must restart its authored appearance,
                // rather than relying on default-state playback during activation.
                panel.Show("Second reward", "Vital Draught");
                animator.Update(0f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.LessThan(.05f));
                Assert.That(opacity.alpha, Is.EqualTo(0f).Within(.001f));
                Assert.That(card.localScale.x, Is.EqualTo(.75f).Within(.001f));
                Assert.That(((Text)fields.FindProperty("_title").objectReferenceValue).text, Is.EqualTo("Second reward"));
                Assert.That(((Text)fields.FindProperty("_rewards").objectReferenceValue).text, Is.EqualTo("Vital Draught"));
                animator.Update(.8f);
                Assert.That(opacity.alpha, Is.EqualTo(1f).Within(.02f));
                Assert.That(card.localScale.x, Is.EqualTo(1f).Within(.02f));

                panel.Close();
                Assert.That(panel.IsOpen, Is.False);
                panel.Show("Third reward", "Greater Vital Draught");
                animator.Update(0f);
                Assert.That(opacity.alpha, Is.EqualTo(0f).Within(.001f));
                Assert.That(missingStates, Is.Empty, "Every Show must play a state from the saved controller.");
            }
            finally
            {
                Application.logMessageReceived -= capture;
                Object.Destroy(panel.gameObject);
            }
            yield return null;
        }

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
                    floor.AddComponent<BoxCollider2D>().size = new Vector2(30f, 1f);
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
                        var expected = typeof(PlatformerAvatar).GetField("_" + characterId + "Controller", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(avatar);
                        Assert.That(animator.runtimeAnimatorController, Is.SameAs(expected));
                        yield return WaitForState(animator, "Idle", 2f);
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
                        while (Time.realtimeSinceStartup < walkDeadline) { steps.Add(renderer.sprite); yield return null; }
                        Assert.That(steps.Count, Is.GreaterThanOrEqualTo(3), characterId + " should alternate walking poses");
                        var setRunning = typeof(PlatformerMotor).GetMethod("SetRunning", new[] { typeof(bool) });
                        Assert.That(setRunning, Is.Not.Null, "The motor must expose running input.");
                        setRunning.Invoke(motor, new object[] { true });
                        yield return new WaitForSeconds(.12f);
                        Assert.That(animator.GetFloat("WalkRate"), Is.GreaterThan(1.1f),
                            characterId + " should animate a faster stride while running.");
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
        public IEnumerator VerdantNpcCharactersRemainGroundedAndBreatheInTheCourse()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var previousApp = AppRoot.Instance;
            var appObject = new GameObject("In-memory profile");
            appObject.SetActive(false);
            var app = appObject.AddComponent<AppRoot>();
            Set(app, "_profile", new JourneyProfile("wanderer"));
            var setInstance = typeof(AppRoot).GetProperty(nameof(AppRoot.Instance)).GetSetMethod(true);
            setInstance.Invoke(null, new object[] { app });
            var course = Object.Instantiate(prefab);
            try
            {
                var avatar = course.GetComponentInChildren<PlatformerAvatar>(true);
                var body = avatar.GetComponent<Rigidbody2D>();
                var camera = course.GetComponentInChildren<PlatformerCamera>(true).GetComponent<Camera>();
                foreach (string name in new[] { "Ranger Shelter Tender A", "Ranger Practical Keeper", "Ranger Neighbor Witness", "Shrine Sentinel", "Lira" })
                {
                    var npc = course.transform.Find(name);
                    Assert.That(npc, Is.Not.Null, name);
                    body.position = new Vector2(npc.position.x - 1.1f, body.position.y);
                    Physics2D.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return new WaitForSeconds(.2f);
                    CaptureCourse(camera, avatar.transform, "npc", name.Replace(' ', '-'));
                    var animator = npc.GetComponent<Animator>();
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    yield return null;
                    float initialScale = npc.localScale.y;
                    float initialBottom = npc.GetComponent<SpriteRenderer>().bounds.min.y;
                    yield return new WaitForSeconds(.65f);
                    Assert.That(Mathf.Abs(npc.localScale.y - initialScale), Is.GreaterThan(.0001f), name);
                    Assert.That(npc.GetComponent<SpriteRenderer>().bounds.min.y, Is.EqualTo(initialBottom).Within(.03f), name);
                }
            }
            finally
            {
                Object.Destroy(course); Object.Destroy(appObject);
                setInstance.Invoke(null, new object[] { previousApp });
            }
        }

        [UnityTest]
        public IEnumerator BothPlayersOpenTheFoxfireChestOnceAndRestoreItsSavedAppearance()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var previousApp = AppRoot.Instance;
            var appObject = new GameObject("In-memory profile"); appObject.SetActive(false);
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
                    var session = new WorldSession(); session.SelectMap(map);
                    Assert.That(session.VisitNode(map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
                    var ownerObject = new GameObject("In-memory world screen"); ownerObject.SetActive(false);
                    var owner = ownerObject.AddComponent<WorldMapScreen>();
                    Set(owner, "_session", session); Set(owner, "_currentMap", map);
                    var course = Object.Instantiate(prefab);
                    try
                    {
                        var view = course.GetComponent<PlatformerAdventureView>(); view.Bind(owner);
                        var avatar = course.GetComponentInChildren<PlatformerAvatar>(true);
                        var body = avatar.GetComponent<Rigidbody2D>();
                        var checkpoint = course.transform.Find("Foxfire Chest Checkpoint");
                        body.position = checkpoint.position;
                        Physics2D.SyncTransforms();
                        yield return new WaitForFixedUpdate(); yield return null;
                        var chest = course.transform.Find("Foxfire Chest");
                        var animator = chest.GetComponentInChildren<Animator>();
                        var camera = course.GetComponentInChildren<PlatformerCamera>(true).GetComponent<Camera>();
                        CaptureCourse(camera, avatar.transform, character, "chest-closed");
                        var panel = course.GetComponentInChildren<PlatformerRewardPanel>(true);
                        var controls = course.GetComponentInChildren<PlatformerTouchControls>(true);
                        var right = (PlatformerTouchButton)typeof(PlatformerTouchControls).GetField("_right", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controls);
                        var pointer = new PointerEventData(events) { pointerId = 41 };
                        right.OnPointerDown(pointer);
                        float until = Time.realtimeSinceStartup + 3f;
                        while (!panel.IsOpen && Time.realtimeSinceStartup < until) yield return null;
                        right.OnPointerUp(pointer);
                        Assert.That(panel.IsOpen, Is.True, character + " should open the chest on contact");
                        Assert.That(session.Progress.HasCompleted(map.Id, "treasure-hollow"), Is.True);
                        Assert.That(session.Progress.Coins, Is.EqualTo(75));
                        Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1));
                        Assert.That(owner.IsModalOpen, Is.True);
                        yield return new WaitForSeconds(.8f);
                        var chestState = animator.GetCurrentAnimatorStateInfo(0);
                        Assert.That(chestState.IsName("Opened"), Is.True,
                            "state=" + chestState.shortNameHash + " open=" + animator.GetBool("Open") + " visible=" + chest.GetComponentInChildren<SpriteRenderer>().isVisible);
                        var panelFields = new SerializedObject(panel);
                        var rewardText = (Text)panelFields.FindProperty("_rewards").objectReferenceValue;
                        Assert.That(rewardText.text, Does.Contain("75").And.Contain("Vital Draught"));
                        var slots = panel.transform.Find("Reward Card/Reward Slots");
                        Assert.That(slots.Find("Coins/Amount").GetComponent<Text>().text, Is.EqualTo("+75"));
                        Assert.That(slots.Find("Vital Draught/Amount").GetComponent<Text>().text, Is.EqualTo("×1"));
                        Assert.That(slots.Find("Greater Vital Draught/Amount").GetComponent<Text>().text, Is.EqualTo("×1"));
                        Assert.That(panel.GetComponentInChildren<CanvasGroup>(true).alpha, Is.EqualTo(1f).Within(.02f));
                        Canvas.ForceUpdateCanvases();
                        Assert.That(((RectTransform)panel.transform).rect.width, Is.GreaterThan(0f));
                        Assert.That(((RectTransform)panel.transform).rect.height, Is.GreaterThan(0f));
                        Assert.That(controls.GetComponent<CanvasGroup>().alpha, Is.Zero);
                        var continueButton = (Button)panelFields.FindProperty("_continue").objectReferenceValue;
                        var buttonRect = (RectTransform)continueButton.transform;
                        var buttonPosition = RectTransformUtility.WorldToScreenPoint(null, buttonRect.TransformPoint(buttonRect.rect.center));
                        var hits = new List<RaycastResult>();
                        var click = new PointerEventData(events) { position = buttonPosition, button = PointerEventData.InputButton.Left };
                        events.RaycastAll(click, hits);
                        Assert.That(hits.Count, Is.GreaterThan(0));
                        Assert.That(hits[0].gameObject, Is.EqualTo(continueButton.gameObject), "The reward button must receive touches while controls are hidden.");
                        string directory = System.Environment.GetEnvironmentVariable("AEVARETH_PLATFORMER_CAPTURE_DIR");
                        if (!string.IsNullOrWhiteSpace(directory))
                        {
                            var canvas = panel.GetComponentInParent<Canvas>();
                            var mode = canvas.renderMode; var canvasCamera = canvas.worldCamera; float distance = canvas.planeDistance;
                            var canvasRect = (RectTransform)canvas.transform;
                            var position = canvasRect.position; var rotation = canvasRect.rotation; var scale = canvasRect.localScale; var size = canvasRect.sizeDelta;
                            try
                            {
                                canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
                                canvasRect.sizeDelta = new Vector2(1080f, 1920f);
                                canvasRect.localScale = Vector3.one * (camera.orthographicSize * 2f / 1920f);
                                canvasRect.rotation = camera.transform.rotation;
                                yield return null;
                                camera.aspect = 9f / 16f; camera.GetComponent<PlatformerCamera>().SnapToTarget();
                                canvasRect.position = camera.transform.position + camera.transform.forward * 2f;
                                RenderCamera(camera, directory, character + "-reward-panel");
                            }
                            finally
                            {
                                canvas.renderMode = mode; canvas.worldCamera = canvasCamera; canvas.planeDistance = distance;
                                canvasRect.position = position; canvasRect.rotation = rotation; canvasRect.localScale = scale; canvasRect.sizeDelta = size;
                            }
                        }
                        ExecuteEvents.Execute(hits[0].gameObject, click, ExecuteEvents.pointerClickHandler);
                        yield return null;
                        Assert.That(panel.IsOpen, Is.False);
                        Assert.That(owner.IsModalOpen, Is.False);
                        course.SetActive(false); course.SetActive(true);
                        yield return null;
                        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Opened"), Is.True);
                        Assert.That(session.Progress.Coins, Is.EqualTo(75));
                        Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1));
                    }
                    finally { Object.Destroy(course); Object.Destroy(ownerObject); }
                    yield return null;
                }
            }
            finally { setInstance.Invoke(null, new object[] { previousApp }); Object.Destroy(appObject); Object.Destroy(eventObject); }
        }

        private static IEnumerator WaitForState(Animator animator, string name, float timeout)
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

        private static void RenderCamera(Camera camera, string directory, string name, Transform player = null)
        {
            System.IO.Directory.CreateDirectory(directory);
            var target = new RenderTexture(540, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D capture = null;
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            try
            {
                target.Create();
                camera.targetTexture = target;
                camera.aspect = 9f / 16f;
                camera.GetComponent<PlatformerCamera>()?.SnapToTarget();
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
                capture = new Texture2D(540, 960, TextureFormat.RGBA32, false);
                capture.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
                capture.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, name + ".png"), capture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                camera.GetComponent<PlatformerCamera>()?.SnapToTarget();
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
