using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Rules found by the exploration audit: what the course shows and opens for passages and fought creatures.</summary>
    public sealed class ExplorationPresentationRuleTests
    {
        [Test]
        public void ADisabledEncounterKeepsItsCheckpointWithoutAnActorOrTrigger()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                map.Id = "disabled-encounter-test";
                map.Nodes = new[] { new MapNodeDefinition { Id = "retained-refuge", Trigger = NodeTrigger.None, AllowReplay = true } };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                Assert.That(owner.TryGetPlatformerActorState(map.Id, "retained-refuge", out bool visible, out bool needed), Is.True);
                Assert.That(visible, Is.False);
                Assert.That(needed, Is.False);
                Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo("retained-refuge"));
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(map); }
        }

        [Test]
        public void APassageStaysDrawnAndOpenAfterItWasUsed()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                map.Id = "passage-rule-test";
                var passage = new MapNodeDefinition { Id = "passage", Trigger = NodeTrigger.Portal, TargetWorldId = "elsewhere", AllowReplay = true };
                map.Nodes = new[] { new MapNodeDefinition { Id = "entry", AllowReplay = false }, passage };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);

                Assert.That(owner.TryGetPlatformerActorState(map.Id, "passage", out bool visible, out bool needed), Is.True);
                Assert.That(visible && needed, Is.True, "A passage that can be used is drawn.");
                Assert.That(session.CompleteNode(map, passage), Is.True);
                Assert.That(owner.TryGetPlatformerActorState(map.Id, "passage", out visible, out needed), Is.True);
                Assert.That(visible, Is.True, "After travel, the passage stays visible and can be tapped again.");
                Assert.That(needed, Is.True);
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(map); }
        }

        [Test]
        public void AFoughtCreatureLeavesEvenWhenItsActorIsSetToStayAfterAStepButAFriendStays()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("Owner");
            var course = new GameObject("Course");
            ownerObject.SetActive(false);
            course.SetActive(false);
            try
            {
                monster.Id = "stay-rule-wild";
                map.Id = "stay-rule-test";
                var wild = new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { monster }, AllowReplay = true };
                var friend = new MapNodeDefinition { Id = "friend", Trigger = NodeTrigger.Npc, AllowReplay = false };
                map.Nodes = new[] { wild, friend };
                var session = new WorldSession();
                session.SelectMap(map);
                // The step both characters belong to is finished before the fight, as the third step of a story is.
                typeof(WorldProgress).GetMethod("GrantStoryFlag", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(session.Progress, new object[] { AdventureFlags.Done("the-step") });
                Assert.That(session.CompleteNode(map, friend), Is.True);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                var creature = new GameObject("Creature"); creature.transform.SetParent(course.transform);
                var creatureTrigger = new GameObject("Creature trigger").AddComponent<BoxCollider2D>(); creatureTrigger.transform.SetParent(course.transform);
                var person = new GameObject("Friend"); person.transform.SetParent(course.transform);
                var personTrigger = new GameObject("Friend trigger").AddComponent<BoxCollider2D>(); personTrigger.transform.SetParent(course.transform);
                var presenter = course.AddComponent<PlatformerStoryPresentation>();
                Set(presenter, "_owner", owner);
                Set(presenter, "_actors", new[]
                {
                    new PlatformerStoryPresentation.Actor { Visual = creature, Trigger = creatureTrigger, WorldId = map.Id, LocationId = wild.Id, StaysAfterStepId = "the-step" },
                    new PlatformerStoryPresentation.Actor { Visual = person, Trigger = personTrigger, WorldId = map.Id, LocationId = friend.Id, StaysAfterStepId = "the-step" },
                });
                Invoke(presenter, "OnEnable");
                Assert.That(creature.activeSelf, Is.True, "The creature is there before it is fought.");
                Assert.That(person.activeSelf, Is.True, "A friend whose step is finished stays in the world.");
                Assert.That(personTrigger.enabled, Is.False, "...quiet, with nothing to open.");

                Assert.That(session.VisitNode(map, wild.Id, 3), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.ResolveEncounter(true, false), Is.True, session.LastError);
                Invoke(presenter, "LateUpdate");
                Assert.That(creature.activeSelf, Is.False, "A creature that was fought is gone, whatever the story says about its step.");
                Assert.That(person.activeSelf, Is.True);
            }
            finally { Object.DestroyImmediate(course); Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(monster); Object.DestroyImmediate(map); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
