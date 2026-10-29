using System.Collections;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerTouchControlsTests
    {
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
