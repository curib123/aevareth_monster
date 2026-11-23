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
