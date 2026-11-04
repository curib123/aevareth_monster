using Aevareth.UI;
using NUnit.Framework;
using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SeparateCommerceScreensTests
    {
        [TestCase(1080,1920)]
        [TestCase(1080,2400)]
        [TestCase(1320,1760)]
        public void DedicatedShopCombinesProductsAndKeepsItsDialogInsideThePortrait(int width,int height)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            var root=UnityEngine.Object.Instantiate(prefab);
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();monster.Id="aquafin";monster.DisplayName="Aquafin";
            string folder=Path.Combine(Path.GetTempPath(),"aevareth-shop-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"world.json");File.WriteAllText(path,"{\"version\":14,\"coins\":2000}");
            try
            {
                root.SetActive(true);var shop=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null).DedicatedShop;
                ((RectTransform)shop.transform.parent).sizeDelta=new Vector2(width,height);shop.gameObject.SetActive(true);
                var session=new WorldSession(path);var catalog=CommerceCatalog.Load();string before=File.ReadAllText(path);
                shop.Open(session,"aquafin",new[]{monster},Array.Empty<MapDefinition>(),catalog,CommerceUiTheme.Load(),null);shop.ShowShop(true);
                Assert.That(shop.ListScroll.content.GetComponentsInChildren<Button>().Any(button=>button.name=="CommerceItem_"+catalog.Items[0].Id),Is.True);
                Assert.That(shop.ListScroll.content.GetComponentsInChildren<Button>().Any(button=>button.name=="ShopMonster_aquafin"),Is.True,"Items and monsters share one scroll without a category action.");
                Assert.That(shop.GetComponentsInChildren<Button>().Any(button=>button.name=="Shop Items Tab"||button.name=="Shop Monsters Tab"),Is.False);
                var first=(RectTransform)shop.ListScroll.content.GetComponentsInChildren<Button>()[0].transform;
                Assert.That(first.rect.width,Is.GreaterThan(300));Assert.That(first.rect.height,Is.GreaterThan(240));
                shop.ListScroll.content.anchoredPosition=new Vector2(0,180);float scroll=shop.ListScroll.content.anchoredPosition.y;
                shop.SelectItem(catalog.Items[0]);shop.ChangeQuantity(1);
                var modal=shop.ActiveShopModal;Assert.That(modal,Is.Not.Null);
                Assert.That(modal.GetComponentsInChildren<Button>().Any(button=>button.name=="Close Selection"),Is.False);
                var sheet=(RectTransform)modal.Find("Shop Purchase Card");
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(modal,sheet);var outer=((RectTransform)modal).rect;
                Assert.That(bounds.min.x,Is.GreaterThanOrEqualTo(outer.xMin));Assert.That(bounds.max.x,Is.LessThanOrEqualTo(outer.xMax));
                Assert.That(bounds.min.y,Is.GreaterThanOrEqualTo(outer.yMin));Assert.That(bounds.max.y,Is.LessThanOrEqualTo(outer.yMax));
                sheet.Find("Cancel Purchase").GetComponent<Button>().onClick.Invoke();Assert.That(shop.ActiveShopModal,Is.Null);
                Assert.That(shop.ListScroll.content.anchoredPosition.y,Is.EqualTo(scroll));Assert.That(File.ReadAllText(path),Is.EqualTo(before));
                shop.SelectMonster(monster);
                Assert.That(sheet.Find("Quantity Label").GetComponent<Text>().text,Is.EqualTo("Level"));
                Assert.That(sheet.Find("Purchase Quantity").gameObject.activeSelf,Is.True);
                Assert.That(sheet.Find("Purchase Quantity").GetComponent<Text>().text,Is.EqualTo(catalog.MonsterPurchaseLevelFor(monster).ToString()));
                Assert.That(sheet.Find("Increase Quantity").gameObject.activeSelf,Is.False);Assert.That(sheet.Find("Decrease Quantity").gameObject.activeSelf,Is.False);
                Assert.That(sheet.Find("Detail Monster Element").gameObject.activeSelf,Is.False);Assert.That(sheet.Find("Detail Monster Type").gameObject.activeSelf,Is.False);
                Assert.That(sheet.Find("Item Effect Scroll").GetComponentInChildren<Text>().text,Does.Not.Contain("Lv."),"The level belongs in the shared item-style information row.");
                shop.SelectItem(catalog.Items[0]);
                Assert.That(sheet.Find("Quantity Label").GetComponent<Text>().text,Is.EqualTo("Quantity"));
                Assert.That(sheet.Find("Increase Quantity").gameObject.activeSelf,Is.True);
                Assert.That(File.ReadAllText(path),Is.EqualTo(before));
            }
            finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(monster);Directory.Delete(folder,true);}
        }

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
