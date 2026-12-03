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
        public void CleanInventoryInspectsItemsWithoutUsingThem(int width,int height)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            var root=UnityEngine.Object.Instantiate(prefab);
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();monster.Id="leafkit";monster.DisplayName="Leafkit";
            string folder=Path.Combine(Path.GetTempPath(),"aevareth-inventory-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"world.json");File.WriteAllText(path,"{\"version\":15,\"coins\":10000,\"crystals\":100,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":10}]}");
            try
            {
                root.SetActive(true);var inventory=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null);
                ((RectTransform)inventory.transform.parent).sizeDelta=new Vector2(width,height);inventory.gameObject.SetActive(true);
                var authored=new SerializedObject(inventory);var authoredSheet=(RectTransform)authored.FindProperty("_detailTemplate").objectReferenceValue;
                var titleRect=(RectTransform)authoredSheet.Find("Detail Name");var descriptionRect=(RectTransform)authoredSheet.Find("Item Effect Scroll");
                var titleMin=titleRect.anchorMin;var titleMax=titleRect.anchorMax;var descriptionMin=descriptionRect.anchorMin;var descriptionMax=descriptionRect.anchorMax;
                var session=new WorldSession(path);var catalog=CommerceCatalog.Load();
                foreach(var item in catalog.Items)Assert.That(session.TryPurchaseItem(catalog,item.Id,2,"seed-"+item.Id),Is.True,session.LastError);
                string before=File.ReadAllText(path);inventory.Open(session,"leafkit",new[]{monster},Array.Empty<MapDefinition>(),catalog,CommerceUiTheme.Load(),null);
                var product=inventory.ListScroll.content.GetComponentsInChildren<Button>().First();
                Assert.That(product.image.sprite,Is.Null,"The catalog uses unframed tiles on one parchment surface.");
                Assert.That(product.transform.Find("Product State").GetComponent<Text>().text,Is.EqualTo("×2"));
                inventory.SelectItem(catalog.Items.First(item=>item.Effect==ItemEffect.Heal));
                var modal=inventory.ActiveModal;Assert.That(modal,Is.Not.Null);
                var fields=new SerializedObject(inventory);var sheet=(RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue;
                Assert.That(titleRect.anchorMin,Is.EqualTo(titleMin));Assert.That(titleRect.anchorMax,Is.EqualTo(titleMax));
                Assert.That(descriptionRect.anchorMin,Is.EqualTo(descriptionMin));Assert.That(descriptionRect.anchorMax,Is.EqualTo(descriptionMax),"Refresh must preserve the authored clean description layout.");
                Assert.That(sheet.Find("Close Selection").gameObject.activeSelf,Is.False);
                Assert.That(sheet.Find("Owned Count").GetComponent<Text>().text,Is.EqualTo("2"));
                var close=sheet.Find("Close Inventory Item").GetComponent<Button>();
                var targetPanel = (GameObject)fields.FindProperty("_monsterItemPanel").objectReferenceValue;
                var targetBack = (Button)fields.FindProperty("_monsterItemBack").objectReferenceValue;
                var targetConfirm = (Button)fields.FindProperty("_monsterItemConfirm").objectReferenceValue;
                foreach(var item in catalog.Items)
                {
                    inventory.SelectItem(item);
                    var use = sheet.Find("Choose Item Target").GetComponent<Button>();
                    bool canChooseTarget = WorldSession.IsMonsterItem(item.Id) || item.Effect is ItemEffect.Heal or ItemEffect.Revive or ItemEffect.RestoreSkills or ItemEffect.FullRecovery;
                    Assert.That(use.gameObject.activeSelf, Is.EqualTo(canChooseTarget), item.Id);
                    use.onClick.Invoke();
                    Assert.That(targetPanel.activeSelf, Is.EqualTo(canChooseTarget), item.Id);
                    if (canChooseTarget)
                    {
                        Assert.That(targetConfirm.interactable, Is.False, item.Id + " requires selecting a companion before confirmation.");
                        targetBack.onClick.Invoke();
                        Assert.That(targetPanel.activeSelf, Is.False, item.Id);
                    }
                    inventory.ConfirmPurchase();
                    Assert.That(sheet.Find("Owned Item Targets").gameObject.activeSelf,Is.False);
                    Assert.That(sheet.Find("Battle Item Guidance").gameObject.activeSelf,Is.False);
                    Assert.That(sheet.Find("Detail Artwork").gameObject.activeSelf,Is.EqualTo(item.Icon!=null));
                    Assert.That(close.GetComponentInChildren<Text>().text,Is.EqualTo("Close"));
                    close.onClick.Invoke();Assert.That(inventory.ActiveModal,Is.Null);
                    Assert.That(session.Progress.GetItemCount(item.Id),Is.EqualTo(2));
                }
                Assert.That(session.Progress.GetMonsterHp(monster),Is.EqualTo(10));
                Assert.That(File.ReadAllText(path),Is.EqualTo(before),"Inspection must not write the player's save.");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(monster);Directory.Delete(folder,true);}
        }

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
                Assert.That(sheet.Find("Detail Monster Element").gameObject.activeSelf,Is.False);Assert.That(sheet.Find("Detail Monster Type"),Is.Null);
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
            Assert.That(invArt,Is.Not.SameAs(shopArt));
            Assert.That(invArt.GetComponent<Image>().sprite,Is.SameAs(CommerceUiTheme.Load().Paper));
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
