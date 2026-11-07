using System;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Verifies the serialized, editor-authored alternative links without runtime terrain generation.</summary>
    public sealed class VerdantNonlinearTraversalTests
    {
        private const string Course = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";

        [Test]
        public void FourCanopyConnectionsJoinAllFiveBranchingExplorationAreas()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Course);
            Assert.That(prefab, Is.Not.Null);
            var links = prefab.transform.Find("Branching Vertical Exploration");
            Assert.That(links, Is.Not.Null);
            string[][] paths =
            {
                new[] { "Rootstep Terraces 6", "Rootcave Canopy Link 1", "Rootcave Canopy Link 2", "Rootcave Canopy Link 3", "Rootcave Canopy Link 4", "High Canopy Crossing 1" },
                new[] { "High Canopy Crossing 6", "Fern Crossing Link 1", "Fern Crossing Link 2", "Fern Crossing Link 3", "Fern Crossing Link 4", "Fern Crossing Link 5", "Hidden Fern Galleries 1" },
                new[] { "Hidden Fern Galleries 6", "Mossfall Crossing Link 1", "Mossfall Crossing Link 2", "Mossfall Crossing Link 3", "Mossfall Crossing Link 4", "Mossfall Crossing Link 5", "Mossfall Overlook 1" },
                new[] { "Mossfall Overlook 6", "Moonfern Return Link 1", "Moonfern Return Link 2", "Moonfern Return Link 3", "Moonfern Return Link 4", "Moonfern Return Link 5", "Moonfern Return Link 6", "Moonfern Return Link 7", "Moonfern Return Link 8", "Moonfern Return Link 9", "Guardian Canopy Approach 1" }
            };
            var authored = links.GetComponentsInChildren<Transform>(true);
            foreach (var names in paths)
            {
                Transform last = null;
                foreach (string name in names)
                {
                    var current = authored.SingleOrDefault(t => t.name == name);
                    Assert.That(current, Is.Not.Null, "Missing physical ledge " + name);
                    var collider = current.GetComponent<BoxCollider2D>();
                    Assert.That(collider, Is.Not.Null, name + " needs a real landing collider");
                    Assert.That(collider.isTrigger, Is.False, name);
                    Assert.That(collider.usedByEffector, Is.True, name);
                    Assert.That(current.GetComponent<PlatformEffector2D>()?.useOneWay, Is.True, name);
                    if (last != null)
                    {
                        Assert.That(Mathf.Abs(current.position.x - last.position.x), Is.LessThanOrEqualTo(4.51f), name);
                        Assert.That(Mathf.Abs(current.position.y - last.position.y), Is.LessThanOrEqualTo(.96f), name);
                    }
                    last = current;
                }
            }
        }

        [Test]
        public void TwoShelteredSideChambersExistWithoutBlockingGroundStoryRoad()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Course);
            var links = prefab.transform.Find("Branching Vertical Exploration");
            Assert.That(links, Is.Not.Null);
            foreach (string room in new[]
            {
                "Rootcave Chamber Roof West", "Rootcave Chamber Roof East",
                "Moonfern Hidden Chamber Roof West", "Moonfern Hidden Chamber Roof East"
            })
            {
                var roof = links.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == room);
                Assert.That(roof, Is.Not.Null, room);
                var collider = roof.GetComponent<BoxCollider2D>();
                Assert.That(collider, Is.Not.Null, room);
                Assert.That(collider.isTrigger, Is.False, room);
                Assert.That(collider.usedByEffector, Is.False, room + " must be a solid chamber roof");
                Assert.That(roof.localPosition.y, Is.GreaterThan(5.5f), room + " must stay above the character's ground road");
            }
            Assert.That(prefab.transform.Find("Ground Bridges"), Is.Not.Null);
            Assert.That(prefab.GetComponentInChildren<PlatformerQuestGuide>(true), Is.Not.Null);
        }
    }
}
