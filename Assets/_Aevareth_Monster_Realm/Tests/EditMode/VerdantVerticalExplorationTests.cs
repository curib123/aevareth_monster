using System;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantVerticalExplorationTests
    {
        private const string Path = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        private static readonly string[] Routes =
        {
            "Rootstep Terraces",
            "High Canopy Crossing",
            "Hidden Fern Galleries",
            "Mossfall Overlook",
            "Guardian Canopy Approach"
        };

        private GameObject course;

        [SetUp]
        public void Load() => course = PrefabUtility.LoadPrefabContents(Path);

        [TearDown]
        public void Unload() => PrefabUtility.UnloadPrefabContents(course);

        [Test]
        public void FiveOptionalRoutesProvideThirtyGroundedOneWayLedges()
        {
            var root = course.transform.Find("Branching Vertical Exploration");
            Assert.That(root, Is.Not.Null);
            int count = 0;
            foreach (string route in Routes)
            {
                var ledges = Enumerable.Range(1, 6)
                    .Select(i => root.Find(route + " " + i))
                    .ToArray();
                Assert.That(ledges, Has.All.Not.Null, route);
                var colliders = ledges.Select(t => t.GetComponent<BoxCollider2D>()).ToArray();
                Assert.That(colliders, Has.All.Not.Null, route);
                foreach (var collider in colliders)
                {
                    Assert.That(collider.isTrigger, Is.False);
                    Assert.That(collider.usedByEffector, Is.True);
                    Assert.That(collider.GetComponent<PlatformEffector2D>(), Is.Not.Null);
                    count++;
                }

                float[] heights = colliders.Select(c =>
                    c.transform.TransformPoint(c.offset + Vector2.up * (c.size.y * .5f)).y).ToArray();
                Assert.That(heights[3], Is.GreaterThan(heights[0] + 1.5f), route);
                Assert.That(heights[5], Is.LessThan(heights[3] - 1.5f), route);
                for (int i = 1; i < 4; i++)
                    Assert.That(heights[i] - heights[i - 1], Is.InRange(.1f, .9f),
                        route + " upward steps must stay within the player's existing jump height.");
                for (int i = 1; i < ledges.Length; i++)
                    Assert.That(ledges[i].position.x - ledges[i - 1].position.x, Is.InRange(4f, 5f), route);
            }
            Assert.That(count, Is.EqualTo(30));
        }

        [Test]
        public void VineRoutesHaveClimbTriggersAndUnchangedCoreStory()
        {
            var root = course.transform.Find("Branching Vertical Exploration");
            Assert.That(root, Is.Not.Null);
            var ladders = root.GetComponentsInChildren<PlatformerLadder>(true);
            Assert.That(ladders.Length, Is.EqualTo(5));
            foreach (var ladder in ladders)
            {
                var trigger = ladder.GetComponent<BoxCollider2D>();
                Assert.That(trigger, Is.Not.Null, ladder.name);
                Assert.That(trigger.isTrigger, Is.True, ladder.name);
                Assert.That(trigger.size.y, Is.GreaterThan(3f), ladder.name);
            }
            Assert.That(course.transform.Find("Ground Bridges"), Is.Not.Null);
            Assert.That(course.transform.Find("Optional Elevated Walks"), Is.Not.Null);
            Assert.That(course.transform.Find("Entry Spawn").position.x, Is.EqualTo(-2.5f).Within(.01f));
            Assert.That(course.GetComponentsInChildren<PlatformerStoryPoint>(true).Length,
                Is.GreaterThanOrEqualTo(62), "Do not replace story/capture/guardian checkpoint bindings.");
        }
    }
}
