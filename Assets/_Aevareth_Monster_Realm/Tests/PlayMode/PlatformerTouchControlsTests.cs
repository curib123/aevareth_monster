using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerTouchControlsTests
    {
#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator AuthoredSurfaceDispatchesTouchMovementAndSwipeThroughInputSystem()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            var eventsObject = new GameObject("Touch EventSystem");
            var events = eventsObject.AddComponent<EventSystem>();
            var module = eventsObject.AddComponent<InputSystemUIInputModule>();
            var previousSettings = InputSystem.settings;
            // Replacing Unity's temporary settings destroys that instance, so retain a copy for restoration.
            var restoreSettings = previousSettings.hideFlags == HideFlags.HideAndDontSave
                ? Object.Instantiate(previousSettings) : previousSettings;
            if (restoreSettings != previousSettings) restoreSettings.hideFlags = HideFlags.HideAndDontSave;
            var testSettings = Object.Instantiate(previousSettings);
            testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = testSettings;
            var touch = InputSystem.AddDevice<Touchscreen>();
            try
            {
                var controls = course.GetComponentInChildren<PlatformerTouchControls>();
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = motor.GetComponent<Rigidbody2D>();
                var surface = course.transform.Find("Platformer HUD/Safe Controls/Gesture Surface");
                Assert.That(surface, Is.Not.Null);
                for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                Assert.That(motor.Grounded, Is.True, "The test starts on the authored floor.");
                Canvas.ForceUpdateCanvases();
                var start = new Vector2(Screen.width * .8f, Screen.height * .15f);
                var hits = new List<RaycastResult>();
                events.RaycastAll(new PointerEventData(events) { position = start }, hits);
                Assert.That(hits, Is.Not.Empty);
                Assert.That(ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject), Is.EqualTo(controls.gameObject));

                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = start });
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                bool controlFocused = (bool)typeof(PlatformerTouchControls).GetField("_focused", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controls);
                int gestures = ((ICollection)typeof(PlatformerTouchControls).GetField("_gestures", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controls)).Count;
                string diagnostic = $"EventSystem.current={EventSystem.current == events}, activeModule={events.currentInputModule == module}, " +
                    $"eventFocus={events.isFocused}, applicationFocus={Application.isFocused}, controlsFocus={controlFocused}, " +
                    $"runInBackground={Application.runInBackground}, touchPressed={touch.primaryTouch.press.isPressed}, " +
                    $"touchPosition={touch.primaryTouch.position.ReadValue()}, clickEnabled={module.leftClick.action.enabled}, " +
                    $"clickValue={module.leftClick.action.ReadValue<float>()}, gestures={gestures}";
                Assert.That(touch.primaryTouch.press.isPressed, Is.True, diagnostic);
                Assert.That(gestures, Is.GreaterThan(0), diagnostic);
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f), "A real touch event must reach the authored controls. " + diagnostic);
                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = start });
                yield return null;
                controls.CancelHeldInput();
                for (int i = 0; i < 2; i++) yield return new WaitForFixedUpdate();
                Assert.That(motor.Grounded, Is.True);

                start = new Vector2(Screen.width * .25f, Screen.height * .15f);
                var end = new Vector2(Screen.width * .7f, Screen.height * .15f);
                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Began, position = start });
                yield return null;
                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = end });
                yield return null;
                Assert.That(motor.IsSliding, Is.True, "A real touch drag must start a slide.");
                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = end });
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(touch);
                InputSystem.settings = restoreSettings;
                if (testSettings != null) Object.Destroy(testSettings);
                Object.Destroy(course);
                Object.Destroy(eventsObject);
            }
        }
#endif

        [UnityTest]
        public IEnumerator TappingTheRightSideMovesAfterTheFingerLifts()
        {
            var player = new GameObject("Player");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var cameraObject = new GameObject("Course camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var root = new GameObject("Controls");
            root.SetActive(false);
            var controls = root.AddComponent<PlatformerTouchControls>();
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            try
            {
                Set(controls, "_motor", motor);
                root.SetActive(true);
                var down = (controls as object) as IPointerDownHandler;
                var up = (controls as object) as IPointerUpHandler;
                Assert.That(down, Is.Not.Null, "The authored touch surface must accept gestures.");
                Assert.That(up, Is.Not.Null);
                Set(controls, "_camera", camera);
                var pointer = new PointerEventData(events) { pointerId = 42,
                    position = new Vector2(Screen.width * .8f, Screen.height * .25f) };
                down.OnPointerDown(pointer);
                up.OnPointerUp(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f), "A short tap takes a step.");
                down.OnPointerDown(pointer);
                up.OnPointerUp(pointer);
                yield return null;
                for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(motor.MoveSpeed), "Rapid repeated taps accelerate into a run within the tap step.");
                controls.CancelHeldInput();
                body.position = camera.ScreenToWorldPoint(new Vector3(Screen.width * .1f, Screen.height * .5f, 10f));
                pointer.position = new Vector2(Screen.width * .3f, Screen.height * .25f);
                down.OnPointerDown(pointer);
                up.OnPointerUp(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.LessThan(0f), "The left screen half moves left even when the player is near the left edge.");
            }
            finally
            {
                Object.Destroy(root); Object.Destroy(player); Object.Destroy(cameraObject); Object.Destroy(events.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator TouchAtBodyHeightWalksAndTouchAboveHeadJumps()
        {
            var floor = new GameObject("Floor");
            floor.transform.position = new Vector2(0f, -.5f);
            floor.AddComponent<BoxCollider2D>().size = new Vector2(100f, 1f);
            var player = new GameObject("Foot-pivot player");
            var shape = player.AddComponent<CapsuleCollider2D>();
            shape.offset = new Vector2(0f, .9f);
            shape.size = new Vector2(.7f, 1.8f);
            var body = player.AddComponent<Rigidbody2D>();
            body.freezeRotation = true;
            var motor = player.AddComponent<PlatformerMotor>();
            var cameraObject = new GameObject("Course camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.5f;
            cameraObject.transform.position = new Vector3(0f, 2f, -10f);
            var root = new GameObject("Controls");
            root.SetActive(false);
            var controls = root.AddComponent<PlatformerTouchControls>();
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            try
            {
                Set(controls, "_motor", motor);
                Set(controls, "_camera", camera);
                root.SetActive(true);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                float feet = camera.WorldToScreenPoint(body.position).y;
                float head = camera.WorldToScreenPoint(shape.bounds.max).y;
                var pointer = new PointerEventData(events) { pointerId = 10,
                    position = new Vector2(Screen.width * .8f, (feet + head) * .5f) };
                controls.OnPointerDown(pointer);
                controls.OnPointerUp(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f), "A tap at body height walks.");
                Assert.That(body.linearVelocity.y, Is.EqualTo(0f).Within(.05f), "A tap below the head must not jump.");
                controls.CancelHeldInput();
                pointer.position = new Vector2(Screen.width * .8f, head + Screen.height * .06f);
                controls.OnPointerDown(pointer);
                controls.OnPointerUp(pointer);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.y, Is.GreaterThan(0f), "A tap above the head jumps.");
            }
            finally
            {
                Object.Destroy(root); Object.Destroy(player); Object.Destroy(floor);
                Object.Destroy(cameraObject); Object.Destroy(events.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator GestureHoldSwipeAndJumpDriveTheGroundedPlayerAndCancelSafely()
        {
            var floor = new GameObject("Floor");
            floor.transform.position = new Vector2(0f, -.5f);
            floor.AddComponent<BoxCollider2D>().size = new Vector2(100f, 1f);
            var player = new GameObject("Player");
            player.transform.position = new Vector2(0f, .5f);
            player.AddComponent<BoxCollider2D>();
            var body = player.AddComponent<Rigidbody2D>();
            body.freezeRotation = true;
            var motor = player.AddComponent<PlatformerMotor>();
            var cameraObject = new GameObject("Course camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 10f;
            cameraObject.transform.position = new Vector3(0f, .5f, -10f);
            var root = new GameObject("Controls");
            root.SetActive(false);
            var controls = root.AddComponent<PlatformerTouchControls>();
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            try
            {
                Set(controls, "_motor", motor);
                Set(controls, "_camera", camera);
                Set(controls, "_holdSeconds", .05f);
                root.SetActive(true);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                var pointer = new PointerEventData(events) { pointerId = 8,
                    position = new Vector2(Screen.width * .8f, Screen.height * .25f) };
                controls.OnPointerDown(pointer);
                yield return new WaitForSecondsRealtime(.12f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(motor.MoveSpeed * 1.1f), "Holding accelerates into a run.");
                controls.OnPointerUp(pointer);
                float releasedAt = body.position.x;
                yield return null;
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
                Assert.That(body.position.x - releasedAt, Is.LessThan(.25f), "Release braking must fit on a small landing.");

                pointer.position = new Vector2(Screen.width * .25f, Screen.height * .25f);
                controls.OnPointerDown(pointer);
                pointer.position = new Vector2(Screen.width * .65f, Screen.height * .25f);
                controls.OnDrag(pointer);
                controls.OnPointerUp(pointer);
                Assert.That(motor.IsSliding, Is.True, "A horizontal swipe starts the grounded slide.");
                controls.CancelHeldInput();
                Assert.That(motor.IsSliding, Is.False, "Opening a modal or leaving the course cancels the slide.");
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));

                pointer.position = new Vector2(Screen.width * .5f, Screen.height * .9f);
                controls.OnPointerDown(pointer);
                controls.OnPointerUp(pointer);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.y, Is.GreaterThan(0f), "A tap above the player jumps.");
            }
            finally
            {
                Object.Destroy(root); Object.Destroy(player); Object.Destroy(floor);
                Object.Destroy(cameraObject); Object.Destroy(events.gameObject);
            }
        }

        [Test]
        public void SimultaneousDirectionAndJumpApplyDirectionBeforeTheNextFrame()
        {
            var player = new GameObject("Player");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var root = new GameObject("Controls");
            root.SetActive(false);
            var controls = root.AddComponent<PlatformerTouchControls>();
            var right = new GameObject("Right").AddComponent<PlatformerTouchButton>();
            var jump = new GameObject("Jump").AddComponent<PlatformerTouchButton>();
            right.transform.SetParent(root.transform);
            jump.transform.SetParent(root.transform);
            Set(controls, "_motor", motor);
            Set(controls, "_right", right);
            Set(controls, "_jump", jump);
            root.SetActive(true);
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            try
            {
                right.OnPointerDown(new PointerEventData(events) { pointerId = 1 });
                jump.OnPointerDown(new PointerEventData(events) { pointerId = 2 });
                motor.SendMessage("FixedUpdate");
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
            }
            finally { Object.Destroy(root); Object.Destroy(player); Object.Destroy(events.gameObject); }
        }

        [TestCase("cancel")]
        [TestCase("dialogue")]
        [TestCase("focus")]
        public void InterruptedInputWaitsForKeyboardReleaseBeforeMovingAgain(string interruption)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var player = new GameObject("Player");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var controlsObject = new GameObject("Controls");
            var ownerObject = new GameObject("Inactive world owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            var dialogue = Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue")).GetComponent<StoryDialogueView>();
            controlsObject.SetActive(false);
            var controls = controlsObject.AddComponent<PlatformerTouchControls>();
            Set(controls, "_motor", motor);
            controlsObject.SetActive(true);
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                InputSystem.Update();
                Assert.That(Keyboard.current, Is.EqualTo(keyboard));
                Assert.That(keyboard.dKey.isPressed, Is.True, "The synthetic keyboard must receive the press.");
                controls.SendMessage("Update");
                motor.SendMessage("FixedUpdate");
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
                if (interruption == "dialogue")
                {
                    Set(owner, "_storyDialogue", dialogue);
                    controls.BindOwner(owner);
                    dialogue.Open(new[] { new DialogueLine { Speaker = "Guide", Text = "The path is clear." } }, null);
                    Assert.That(owner.IsModalOpen, Is.True);
                    controls.SendMessage("Update");
                    dialogue.Close();
                    // Advance the dialogue's one-frame close guard in this synchronous input test.
                    Set(dialogue, "_closedFrame", -1);
                    Assert.That(owner.IsModalOpen, Is.False);
                }
                else if (interruption == "focus")
                {
                    controls.SendMessage("OnApplicationFocus", false);
                    controls.SendMessage("OnApplicationFocus", true);
                }
                else controls.CancelHeldInput();
                controls.SendMessage("Update");
                motor.SendMessage("FixedUpdate");
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                controls.SendMessage("Update");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                InputSystem.Update();
                controls.SendMessage("Update");
                motor.SendMessage("FixedUpdate");
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                Object.Destroy(dialogue.gameObject);
                Object.Destroy(ownerObject);
                Object.Destroy(controlsObject);
                Object.Destroy(player);
            }
        }

        [UnityTest]
        public IEnumerator ReleasingOneDirectionKeepsTheOtherHeldAndDisablingStopsMovement()
        {
            var player = new GameObject("Player");
            player.AddComponent<BoxCollider2D>();
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var root = new GameObject("Controls");
            root.SetActive(false);
            var input = root.AddComponent<PlatformerTouchControls>();
            var left = new GameObject("Left").AddComponent<PlatformerTouchButton>();
            var right = new GameObject("Right").AddComponent<PlatformerTouchButton>();
            left.transform.SetParent(root.transform);
            right.transform.SetParent(root.transform);
            Set(input, "_motor", motor);
            Set(input, "_left", left);
            Set(input, "_right", right);
            root.SetActive(true);
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            var a = new PointerEventData(events) { pointerId = 1 };
            var b = new PointerEventData(events) { pointerId = 2 };
            try
            {
                left.OnPointerDown(a);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.LessThan(0f));
                right.OnPointerDown(b);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(0.01f));
                left.OnPointerUp(a);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
                root.SetActive(false);
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(0.01f));
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(player);
                Object.Destroy(events.gameObject);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
