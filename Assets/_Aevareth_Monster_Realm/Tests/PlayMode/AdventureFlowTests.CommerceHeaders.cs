using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator SeparateCommerceHeaderButtonsOpenTheirOwnScreens()
        {
            yield return LoadScene(HomePath);
            var host = SceneComponent<CommerceHost>();
            yield return Click(ActiveCommerceButton("Celestial Shop Button"));
            Assert.That(host.IsOpen, Is.True);
            Assert.That(host.InventoryView.IsShop, Is.True);
            host.Close();
            yield return null;
            yield return Click(ActiveCommerceButton("Celestial Inventory Bag"));
            Assert.That(host.IsOpen, Is.True);
            Assert.That(host.InventoryView.IsShop, Is.False);
            yield return Click(ActiveCommerceButton("Commerce Shop"));
            Assert.That(host.InventoryView.IsShop, Is.True);
            yield return Click(ActiveCommerceButton("Commerce Bag"));
            Assert.That(host.InventoryView.IsShop, Is.False);
        }
    }
}
