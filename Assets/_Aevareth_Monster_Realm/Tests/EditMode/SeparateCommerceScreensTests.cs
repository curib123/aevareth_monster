using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SeparateCommerceScreensTests
    {
        [Test]
        public void SavedScreensHaveSeparateRootsArtworkAndModalLayers()
        {
            var shell=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            var inventory=System.Array.Find(shell.GetComponentsInChildren<InventoryShopView>(true), view=>view.DedicatedShop!=null);
            Assert.That(inventory,Is.Not.Null);
            var shop=inventory.DedicatedShop;
            Assert.That(shop,Is.Not.SameAs(inventory));
            Assert.That(shop.transform.parent,Is.SameAs(inventory.transform.parent));
            var invFields=new SerializedObject(inventory);var shopFields=new SerializedObject(shop);
            var invArt=(GameObject)invFields.FindProperty("_inventoryBackdrop").objectReferenceValue;
            var shopArt=(GameObject)shopFields.FindProperty("_shopBackdrop").objectReferenceValue;
            Assert.That(invArt.GetComponent<Image>().sprite,Is.Not.SameAs(shopArt.GetComponent<Image>().sprite));
            Assert.That(((Button)invFields.FindProperty("_switch").objectReferenceValue).gameObject.activeSelf,Is.False);
            Assert.That(((Button)shopFields.FindProperty("_switch").objectReferenceValue).gameObject.activeSelf,Is.False);
            foreach(var fields in new[]{invFields,shopFields})
            {
                string name=fields==invFields?"_inventoryModalRoot":"_shopModalRoot";
                var modal=(GameObject)fields.FindProperty(name).objectReferenceValue;
                Assert.That(modal,Is.Not.Null);Assert.That(modal.activeSelf,Is.False);
                Assert.That(modal.GetComponent<Image>().raycastTarget,Is.True);
            }
        }
    }
}
