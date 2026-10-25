using System;
using Aevareth.Adventure;
using NUnit.Framework;
namespace Aevareth.Tests.EditMode
{
    public sealed class CommerceContractTests
    {
        [Test] public void ApprovedItemCatalogHasAnAuthoritativeRuntimeDefinition()
        { Assert.That(typeof(WorldSession).Assembly.GetType("Aevareth.Adventure.CommerceCatalog"),Is.Not.Null); }
        [Test] public void PurchasesAndItemUseAreOwnedByTheExistingSession()
        {
            foreach(string method in new[]{"TryPurchaseItem","TryPurchaseMonster","TryUseInventoryItem","TryUseBattleItem","TryResumeItemBattle"})
                Assert.That(typeof(WorldSession).GetMethod(method),Is.Not.Null,method);
        }
    }
}
