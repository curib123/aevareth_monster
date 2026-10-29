using System.Collections;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerTouchControlsTests
    {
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

        [Test]
        public void CancelHeldInputWaitsForKeyboardReleaseBeforeMovingAgain()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var player = new GameObject("Player");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var controlsObject = new GameObject("Controls");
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
                controls.CancelHeldInput();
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
