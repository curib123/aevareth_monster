using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerStoryPresentationRuntimeTests
    {
        [UnityTest]
        public IEnumerator CompletingAnNpcUpdatesItsAuthoredVisualAndTriggerDuringPlay()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            var course = new GameObject("Course");
            ownerObject.SetActive(false);
            course.SetActive(false);
            try
            {
                map.Id = "runtime-actor-test";
                var node = new MapNodeDefinition { Id = "keeper", Trigger = NodeTrigger.Npc, AllowReplay = false };
                map.Nodes = new[] { node };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                var visual = new GameObject("Keeper"); visual.transform.SetParent(course.transform);
                var trigger = new GameObject("Keeper trigger").AddComponent<BoxCollider2D>(); trigger.transform.SetParent(course.transform);
                var presenter = course.AddComponent<PlatformerStoryPresentation>();
                Set(presenter, "_owner", owner);
                Set(presenter, "_actors", new[] { new PlatformerStoryPresentation.Actor {
                    Visual = visual, Trigger = trigger, WorldId = map.Id, LocationId = node.Id } });
                course.SetActive(true);
                yield return null;
                Assert.That(visual.activeSelf, Is.True);
                Assert.That(session.CompleteNode(map, node), Is.True);
                yield return null;
                yield return null;
                Assert.That(visual.activeSelf, Is.False);
                Assert.That(trigger.enabled, Is.False);
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(map); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
