using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// Real Verdant data regression: reaching a far-away trigger is not equivalent
    /// to earning its prerequisites. Guides may suggest paths but never advance saves.
    /// </summary>
    public sealed class PlatformerStoryOrderGuardTests
    {
        [Test]
        public void NewPlayerCannotSkipDirectlyToVerdantGuardianOrShrine()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Assert.That(map, Is.Not.Null);
            var session = new WorldSession();
            var guardian = System.Array.Find(map.Nodes, node => node.Id == "guardian");
            var shrine = System.Array.Find(map.Nodes, node => node.Id == "shrine");
            var sentinel = System.Array.Find(map.Nodes, node => node.Id == "sentinel");
            Assert.That(guardian, Is.Not.Null);
            Assert.That(shrine, Is.Not.Null);
            Assert.That(sentinel, Is.Not.Null);
            Assert.That(session.CanReachPlatformerLocation(map, guardian, out _), Is.False);
            Assert.That(session.CanReachPlatformerLocation(map, shrine, out _), Is.False);
            Assert.That(session.CanReachPlatformerLocation(map, sentinel, out _), Is.False);
            Assert.That(session.TryBeginPlatformerTravel(map, guardian.Id), Is.False);
            Assert.That(session.Progress.HasCompleted(map.Id, guardian.Id), Is.False);
            Assert.That(session.Progress.HasCompleted(map.Id, shrine.Id), Is.False);
        }

        [Test]
        public void NavigationIsReadOnlyAndCannotUnlockFarStoryMilestones()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Assert.That(map, Is.Not.Null);
            var session = new WorldSession();
            int coinsBefore = session.Progress.Coins;
            string currentBefore = session.Progress.GetCurrentNodeId(map.Id);
            var next = ExplorationGuidance.NextStep(session, map);
            var destination = ExplorationGuidance.Destination(session, map);
            Assert.That(session.Progress.Coins, Is.EqualTo(coinsBefore));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(currentBefore));
            Assert.That(session.Progress.HasCompleted(map.Id, "guardian"), Is.False);
            Assert.That(session.Progress.HasCompleted(map.Id, "sentinel"), Is.False);
        }
    }
}
