using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerReturnTriggerTests
    {
        [Test]
        public void ReturningInsideTriggerStaysSuppressedUntilThePlayerExits()
        {
            var triggerObject = new GameObject("Return trigger");
            var playerObject = new GameObject("Returning player");
            try
            {
                var trigger = triggerObject.AddComponent<BoxCollider2D>();
                trigger.isTrigger = true;
                trigger.size = new Vector2(2f, 2f);
                var point = triggerObject.AddComponent<PlatformerStoryPoint>();
                var body = playerObject.AddComponent<Rigidbody2D>();
                var playerCollider = playerObject.AddComponent<BoxCollider2D>();
                body.position = Vector2.zero;
                Physics2D.SyncTransforms();

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var player = typeof(PlatformerStoryPoint).GetField("_player", flags);
                var handled = typeof(PlatformerStoryPoint).GetField("_handled", flags);
                var suppress = typeof(PlatformerStoryPoint).GetMethod("SuppressReturnUntilExit", flags);
                var exit = typeof(PlatformerStoryPoint).GetMethod("OnTriggerExit2D", flags);
                Assert.That(player, Is.Not.Null); Assert.That(handled, Is.Not.Null);
                Assert.That(suppress, Is.Not.Null); Assert.That(exit, Is.Not.Null);
                player.SetValue(point, body);

                suppress.Invoke(point, new object[] { body });
                Assert.That((bool)handled.GetValue(point), Is.True,
                    "A returning player overlapping the encounter trigger must not immediately reopen it.");
                exit.Invoke(point, new object[] { playerCollider });
                Assert.That((bool)handled.GetValue(point), Is.False,
                    "Leaving the trigger must allow the next encounter.");
                body.position = new Vector2(10f, 0f);
                Physics2D.SyncTransforms();
                suppress.Invoke(point, new object[] { body });
                Assert.That((bool)handled.GetValue(point), Is.False,
                    "A returning player outside the trigger must not be suppressed.");
            }
            finally
            {
                Object.DestroyImmediate(playerObject);
                Object.DestroyImmediate(triggerObject);
            }
        }
    }
}
