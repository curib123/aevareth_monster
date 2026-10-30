using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerStoryPointTests
    {
#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator ReachingAStoryPointPlaysTheAuthoredInteraction()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = "animation-test-world";
            map.Nodes = new[] {
                new MapNodeDefinition { Id = "entry", NeighborNodeIds = new[] { "meeting" }, AllowReplay = false },
                new MapNodeDefinition { Id = "meeting", Trigger = NodeTrigger.Npc, NeighborNodeIds = new[] { "entry" }, AllowReplay = false }
            };
            var session = new WorldSession();
            session.SelectMap(map);
            Assert.That(session.VisitNode(map, "entry", 0), Is.EqualTo(NodeVisitResult.Empty));
            var ownerObject = new GameObject("Story owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            Set(owner, "_session", session);
            Set(owner, "_currentMap", map);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            var player = Object.Instantiate(prefab, new Vector3(-3f, 0f, 0f), Quaternion.identity);
            var body = player.GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var pointObject = new GameObject("Story point");
            pointObject.SetActive(false);
            pointObject.AddComponent<BoxCollider2D>().isTrigger = true;
            var point = pointObject.AddComponent<PlatformerStoryPoint>();
            Set(point, "_owner", owner);
            Set(point, "_player", body);
            Set(point, "_worldId", map.Id);
            Set(point, "_locationId", "meeting");
            pointObject.SetActive(true);
            try
            {
                body.position = Vector2.zero;
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("meeting"));
                var animator = player.GetComponentInChildren<Animator>(true);
                float until = Time.realtimeSinceStartup + 1f;
                while (!animator.GetCurrentAnimatorStateInfo(0).IsName("Interact") && Time.realtimeSinceStartup < until)
                    yield return null;
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Interact"), Is.True);
            }
            finally
            {
                Object.Destroy(pointObject); Object.Destroy(player); Object.Destroy(ownerObject); Object.Destroy(map);
            }
        }
#endif

        [UnityTest]
        public IEnumerator OneStoryPointEntersTheEligibleRoadWitnessForEitherSavedChoice()
        {
            var alternativeField = typeof(PlatformerStoryPoint).GetField("_alternativeLocationId", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(alternativeField, Is.Not.Null, "The authored witness needs both original route locations.");
            foreach (string selected in new[] { "a", "b" })
            {
                var map = ScriptableObject.CreateInstance<MapDefinition>();
                map.Id = "test-world";
                map.Nodes = new[] {
                    new MapNodeDefinition { Id = "entry", GrantedStoryFlag = "choice-" + selected },
                    new MapNodeDefinition { Id = "route-a", RequiredStoryFlag = "choice-a" },
                    new MapNodeDefinition { Id = "route-b", RequiredStoryFlag = "choice-b" }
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
                var body = player.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                player.AddComponent<BoxCollider2D>();
                var pointObject = new GameObject("Road witness");
                pointObject.SetActive(false);
                pointObject.AddComponent<BoxCollider2D>().isTrigger = true;
                var point = pointObject.AddComponent<PlatformerStoryPoint>();
                Set(point, "_owner", owner);
                Set(point, "_player", body);
                Set(point, "_worldId", map.Id);
                Set(point, "_locationId", "route-a");
                alternativeField.SetValue(point, "route-b");
                pointObject.SetActive(true);
                try
                {
                    Assert.That(point.Matches(map.Id, "route-" + selected), Is.True);
                    body.position = Vector2.zero;
                    Physics2D.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return new WaitForFixedUpdate();
                    Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("route-" + selected));
                    Assert.That(session.Progress.HasCompleted(map.Id, "route-" + selected), Is.True);
                    Assert.That(session.Progress.HasCompleted(map.Id, "route-" + (selected == "a" ? "b" : "a")), Is.False);
                }
                finally
                {
                    Object.Destroy(pointObject); Object.Destroy(player); Object.Destroy(ownerObject); Object.Destroy(map);
                }
                yield return null;
            }
        }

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
            var motor = player.AddComponent<PlatformerMotor>();
            var controlsObject = new GameObject("Controls");
            controlsObject.SetActive(false);
            var controls = controlsObject.AddComponent<PlatformerTouchControls>();
            var right = new GameObject("Right").AddComponent<PlatformerTouchButton>();
            right.transform.SetParent(controlsObject.transform);
            Set(controls, "_motor", motor);
            Set(controls, "_right", right);
            controlsObject.SetActive(true);
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            var pointer = new PointerEventData(events) { pointerId = 1 };
            var recovery = new GameObject("Recovery");
            recovery.SetActive(false);
            var respawn = recovery.AddComponent<PlatformerRespawn>();
            Set(respawn, "_player", body);
            Set(respawn, "_spawn", checkpoint);
            Set(respawn, "_controls", controls);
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
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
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
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(right.IsPressed, Is.False, "A touch held through the gate must not keep moving the player.");
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
                right.OnPointerUp(pointer);
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f), "Movement should resume after a fresh press.");
            }
            finally
            {
                Object.Destroy(point); Object.Destroy(recovery); Object.Destroy(player); Object.Destroy(checkpoint.gameObject);
                Object.Destroy(feedback); Object.Destroy(ownerObject); Object.Destroy(map);
                Object.Destroy(viewObject);
                Object.Destroy(controlsObject); Object.Destroy(events.gameObject);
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
