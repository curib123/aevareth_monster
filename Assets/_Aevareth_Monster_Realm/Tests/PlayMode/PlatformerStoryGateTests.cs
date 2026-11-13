using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>
    /// A story barrier (dark vines, an ice wall) really blocks the road while its step is open, but it must never trap a player who is
    /// already on its far side, such as a save made before the story changed: they are let back through, and it closes behind them.
    /// </summary>
    public sealed class PlatformerStoryGateTests
    {
        private const string World = "gate-test";
        private const string Step = World + "-star-1";

        [UnityTest]
        public IEnumerator APlayerBeyondASolidStageIsLetBackThroughAndTheBarrierClosesBehindThem()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Gate owner");
            var course = new GameObject("Gate course");
            var playerObject = new GameObject("Gate player");
            ownerObject.SetActive(false);
            course.SetActive(false);
            try
            {
                map.Id = World;
                map.Nodes = new[] { new MapNodeDefinition { Id = "entry", AllowReplay = false } };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);

                var presentation = course.AddComponent<PlatformerStoryPresentation>();
                Set(presentation, "_owner", owner);
                Set(presentation, "_player", playerObject.transform);
                var barrier = new GameObject("Barrier");
                barrier.transform.SetParent(course.transform);
                barrier.transform.position = new Vector3(10f, 0f, 0f);
                var solid = barrier.AddComponent<BoxCollider2D>();
                solid.size = new Vector2(1.3f, 6.5f);
                var prop = barrier.AddComponent<PlatformerStoryProp>();
                Set(prop, "_worldId", World);
                Set(prop, "_steps", new[] { Step });
                Set(prop, "_stages", new[]
                {
                    new PlatformerStoryProp.Stage { Solid = new Collider2D[] { solid } },
                    new PlatformerStoryProp.Stage(),
                });
                course.SetActive(true);
                prop.BindOwner(owner);
                Assert.That(solid.enabled, Is.True, "Before the step is done the barrier blocks the road.");

                // A player who starts on the near (left) side is blocked.
                playerObject.transform.position = new Vector3(3f, 0f, 0f);
                yield return null; yield return null;
                Assert.That(solid.enabled, Is.True);
                Assert.That(prop.IsLettingPlayerThrough, Is.False);

                // A player found beyond it may walk back; the barrier does not trap them.
                playerObject.transform.position = new Vector3(14f, 0f, 0f);
                yield return null; yield return null;
                Assert.That(solid.enabled, Is.False, "A player on the far side is let through.");
                Assert.That(prop.IsLettingPlayerThrough, Is.True);

                // Still passing: standing in the barrier itself must not close it on them.
                playerObject.transform.position = new Vector3(10f, 0f, 0f);
                yield return null; yield return null;
                Assert.That(solid.enabled, Is.False, "Walking through it never closes it on the player.");

                // Clear on the near side, it closes again behind them.
                playerObject.transform.position = new Vector3(5f, 0f, 0f);
                yield return null; yield return null;
                Assert.That(solid.enabled, Is.True, "Once the player is clear on the near side the barrier blocks again.");
                Assert.That(prop.IsLettingPlayerThrough, Is.False);
            }
            finally { Object.Destroy(course); Object.Destroy(playerObject); Object.Destroy(ownerObject); Object.Destroy(map); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
