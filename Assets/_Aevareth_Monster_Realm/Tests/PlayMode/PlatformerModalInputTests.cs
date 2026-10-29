using System.Collections;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerModalInputTests
    {
        [UnityTest]
        public IEnumerator ModalStopsMovementAndRequiresAReleasedTouchToMoveAgain()
        {
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            var modal = new GameObject("Dialogue");
            modal.SetActive(false);
            Set(owner, "_modalRoot", modal);
            var player = new GameObject("Player");
            player.AddComponent<BoxCollider2D>();
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var controlsObject = new GameObject("Controls");
            controlsObject.SetActive(false);
            var controls = controlsObject.AddComponent<PlatformerTouchControls>();
            var right = new GameObject("Right").AddComponent<PlatformerTouchButton>();
            right.transform.SetParent(controlsObject.transform);
            Set(controls, "_owner", owner);
            Set(controls, "_motor", motor);
            Set(controls, "_right", right);
            controlsObject.SetActive(true);
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            var pointer = new PointerEventData(events) { pointerId = 1 };
            try
            {
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
                modal.SetActive(true);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
                modal.SetActive(false);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
                right.OnPointerUp(pointer);
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
            }
            finally
            {
                Object.Destroy(ownerObject); Object.Destroy(modal); Object.Destroy(player);
                Object.Destroy(controlsObject); Object.Destroy(events.gameObject);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
