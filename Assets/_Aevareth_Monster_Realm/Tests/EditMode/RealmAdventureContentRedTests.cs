using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmAdventureContentRedTests
    {
        [Test] public void CatalogResourceExistsForTheNativeAdventureDispatcher()
        {
            Assert.That(Resources.Load<UnityEngine.Object>("Aevareth/Adventure/RealmAdventureCatalog"), Is.Not.Null,
                "The authored ten-realm adventure catalog must be built in the disposable validation project.");
        }

        [Test] public void ActivityContractIncludesRecoverableChoicesAndAuthoredRewards()
        {
            Type type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Aevareth.Adventure.AdventureActivity")).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, "The adventure activity contract is missing.");
            foreach (string field in new[] { "Id", "MapId", "NodeId", "Title", "Prompt", "RequiredFlags", "Choices", "Rewards", "RewardExperience", "Postgame" })
                Assert.That(type.GetField(field), Is.Not.Null, field);
        }
    }
}
