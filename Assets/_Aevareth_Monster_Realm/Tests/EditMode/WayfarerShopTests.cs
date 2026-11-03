using System;
using System.IO;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WayfarerShopTests
    {
        [Test]
        public void SavedShopUsesDedicatedModalAndKeepsInventorySheetSeparate()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            var view = shell.GetComponentInChildren<InventoryShopView>(true);
            view = view.DedicatedShop;
            Assert.That(view, Is.Not.Null);
            var fields = new SerializedObject(view);
            var rootField = fields.FindProperty("_shopModalRoot");
            Assert.That(rootField, Is.Not.Null, "The shop must own a saved modal.");
            var modal = rootField.objectReferenceValue as GameObject;
            var sheet = fields.FindProperty("_shopModalSheet").objectReferenceValue as RectTransform;
            var inventorySheet = fields.FindProperty("_detailTemplate").objectReferenceValue as RectTransform;
            Assert.That(modal, Is.Not.Null);
            Assert.That(sheet, Is.Not.Null);
            Assert.That(inventorySheet, Is.Not.SameAs(sheet));
            Assert.That(sheet.IsChildOf(modal.transform), Is.True);
            Assert.That(modal.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(modal.GetComponent<Image>().color.a, Is.GreaterThan(.3f));
            Assert.That(modal.activeSelf, Is.False);
            foreach (string name in new[] { "Detail Artwork", "Detail Name", "Item Effect Scroll", "Decrease Quantity", "Purchase Quantity", "Increase Quantity", "Purchase Total", "Confirm Purchase", "Cancel Purchase", "Close Selection" })
                Assert.That(sheet.Find(name), Is.Not.Null, name);
        }

        [Test]
        public void ShopSelectionAndCancellationNeverChangeTheInventory()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            var instance = Object.Instantiate(prefab);
            string folder = Path.Combine(Path.GetTempPath(), "wayfarer-shop-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "world.json");
            File.WriteAllText(path, "{\"version\":14,\"coins\":200}");
            try
            {
                var view = instance.GetComponentInChildren<InventoryShopView>(true);
                view = view.DedicatedShop;
            Assert.That(view, Is.Not.Null);
            var fields = new SerializedObject(view);
                var rootField = fields.FindProperty("_shopModalRoot");
                Assert.That(rootField, Is.Not.Null);
                var modal = (GameObject)rootField.objectReferenceValue;
                var session = new WorldSession(path);
                var catalog = CommerceCatalog.Load();
                var item = catalog.Items[0];
                string saved = File.ReadAllText(path);
                instance.SetActive(true);
                view.Open(session, "leafkit", Array.Empty<MonsterDefinition>(), Array.Empty<MapDefinition>(), catalog, CommerceUiTheme.Load(), null);
                view.ShowShop(true);
                view.SelectItem(item);
                Assert.That(modal.activeSelf, Is.True);
                Assert.That(((RectTransform)fields.FindProperty("_detail").objectReferenceValue).gameObject.activeSelf, Is.False);
                view.ChangeQuantity(1);
                view.ConfirmPurchase();
                Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
                Assert.That(view.CancelSelection(), Is.True);
                Assert.That(modal.activeSelf, Is.True, "Cancel confirmation returns to the selection.");
                Assert.That(view.CancelSelection(), Is.True);
                Assert.That(modal.activeSelf, Is.False);
                Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
            }
            finally { Object.DestroyImmediate(instance); Directory.Delete(folder, true); }
        }
    }
}
