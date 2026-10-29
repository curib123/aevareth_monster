using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerStoryPointTests
    {
        [UnityTest]
        public IEnumerator LockedEncounterReturnsThePlayerToTheLastCheckpoint()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "test-world";
            map.Nodes = new[] {
                new MapNodeDefinition { Id = "entry", NeighborNodeIds = new[] { "gate" }, AllowReplay = false },
                new MapNodeDefinition { Id = "gate", NeighborNodeIds = new[] { "entry" }, RequiredStoryFlag = "missing", AllowReplay = false }
            };
            var session = new WorldSession();
            session.SelectMap(map);
            session.VisitNode(map, "entry", 0);
            int coins = session.Progress.Coins;
            var ownerObject = new GameObject("Story owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            Set(owner, "_session", session);
            Set(owner, "_currentMap", map);
            var feedback = new GameObject("Feedback", typeof(RectTransform), typeof(Text));
            Set(owner, "_feedbackLabel", feedback.GetComponent<Text>());
            var viewObject = new GameObject("Platformer view");
            viewObject.SetActive(false);
            var view = viewObject.AddComponent<PlatformerAdventureView>();
            var notice = new GameObject("Notice", typeof(RectTransform), typeof(Text));
            notice.transform.SetParent(viewObject.transform, false);
            notice.SetActive(false);
            Set(view, "_feedbackRoot", notice);
            Set(view, "_feedbackLabel", notice.GetComponent<Text>());
            Set(view, "_owner", owner);
            viewObject.SetActive(true);
            var checkpoint = new GameObject("Checkpoint").transform;
            checkpoint.position = new Vector2(-3f, 0f);
            var player = new GameObject("Adventurer");
            player.transform.position = checkpoint.position;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            player.AddComponent<BoxCollider2D>();
            var recovery = new GameObject("Recovery");
            recovery.SetActive(false);
            var respawn = recovery.AddComponent<PlatformerRespawn>();
            Set(respawn, "_player", body);
            Set(respawn, "_spawn", checkpoint);
            recovery.SetActive(true);
            var point = new GameObject("Locked story point");
            point.SetActive(false);
            point.AddComponent<BoxCollider2D>().isTrigger = true;
            var trigger = point.AddComponent<PlatformerStoryPoint>();
            Set(trigger, "_owner", owner);
            Set(trigger, "_player", body);
            Set(trigger, "_respawn", respawn);
            Set(trigger, "_worldId", "test-world");
            Set(trigger, "_locationId", "gate");
            point.SetActive(true);
            try
            {
                body.position = Vector2.zero;
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.1f));
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("entry"));
                Assert.That(session.Progress.Coins, Is.EqualTo(coins));
                Assert.That(feedback.GetComponent<Text>().text, Is.Not.Empty);
                Assert.That(notice.activeSelf, Is.True);
                Assert.That(notice.GetComponent<Text>().text, Is.EqualTo(feedback.GetComponent<Text>().text));
            }
            finally
            {
                Object.Destroy(point); Object.Destroy(recovery); Object.Destroy(player); Object.Destroy(checkpoint.gameObject);
                Object.Destroy(feedback); Object.Destroy(ownerObject); Object.Destroy(map);
                Object.Destroy(viewObject);
            }
        }

        [UnityTest]
        public IEnumerator OnlyTheBoundAdventurerCanEnterTheStoryLocation()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "test-world";
            map.Nodes = new[] {
                new MapNodeDefinition { Id = "entry", NeighborNodeIds = new[] { "meeting" }, AllowReplay = false },
                new MapNodeDefinition { Id = "meeting", NeighborNodeIds = new[] { "entry" }, AllowReplay = false }
            };
            var session = new WorldSession();
            session.SelectMap(map);
            Assert.That(session.VisitNode(map, "entry", 0), Is.EqualTo(NodeVisitResult.Empty));
            var ownerObject = new GameObject("Story owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            Set(owner, "_session", session);
            Set(owner, "_currentMap", map);
            var player = new GameObject("Adventurer");
            player.transform.position = new Vector2(-3f, 0f);
            var playerBody = player.AddComponent<Rigidbody2D>();
            playerBody.gravityScale = 0f;
            player.AddComponent<BoxCollider2D>();
            var other = new GameObject("Other body");
            other.transform.position = new Vector2(3f, 0f);
            var otherBody = other.AddComponent<Rigidbody2D>();
            otherBody.gravityScale = 0f;
            other.AddComponent<BoxCollider2D>();
            var point = new GameObject("Story point");
            point.SetActive(false);
            point.AddComponent<BoxCollider2D>().isTrigger = true;
            var trigger = point.AddComponent<PlatformerStoryPoint>();
            Set(trigger, "_owner", owner);
            Set(trigger, "_player", playerBody);
            Set(trigger, "_locationId", "meeting");
            point.SetActive(true);
            try
            {
                Set(trigger, "_worldId", "another-world");
                otherBody.position = Vector2.zero;
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("entry"));
                otherBody.position = new Vector2(3f, 0f);
                playerBody.position = Vector2.zero;
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("entry"), "A point in another world must not dispatch this world's encounter.");
                playerBody.position = new Vector2(-3f, 0f);
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Set(trigger, "_worldId", "test-world");
                playerBody.position = Vector2.zero;
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("meeting"));
                Assert.That(session.Progress.HasCompleted(map.Id, "meeting"), Is.True);
            }
            finally
            {
                Object.Destroy(point); Object.Destroy(player); Object.Destroy(other);
                Object.Destroy(ownerObject); Object.Destroy(map);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
