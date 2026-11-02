using System;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class InventoryShopReuseTests
    {
        private GameObject _root;
        private CommerceUiTheme _theme;
        private CommerceCatalog _catalog;
        private InventoryShopView _view;
        private WorldSession _session;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Inventory reuse", typeof(RectTransform));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1080, 1920);
            _theme = ScriptableObject.CreateInstance<CommerceUiTheme>();
            _catalog = CommerceCatalog.CreateDefaults();
            _view = _root.AddComponent<InventoryShopView>();
            _view.Author(_theme);
            _session = new WorldSession();
            _view.Open(_session, "leafkit", Array.Empty<MonsterDefinition>(),
                Array.Empty<MapDefinition>(), _catalog, _theme, null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_theme);
            Object.DestroyImmediate(_catalog);
        }

        [Test]
        public void QuantityAndConfirmationKeepTheSavedDetailSheetAndDesignerTypography()
        {
            var detail = Field<RectTransform>("_detail");
            var sheet = Field<RectTransform>("_detailTemplate");
            Assert.That(sheet.parent, Is.SameAs(detail), "The fixed selection sheet belongs in the saved hierarchy.");
            var title = sheet.Find("Detail Name").GetComponent<Text>();
            title.color = Color.magenta;
            title.fontSize = 31;
            title.alignment = TextAnchor.LowerLeft;
            _view.ShowShop(true);
            _view.SelectItem(_catalog.Items[0]);
            int hierarchyCount = _root.GetComponentsInChildren<Transform>(true).Length;

            for (int step = 0; step < 3; step++)
                sheet.Find("Increase Quantity").GetComponent<Button>().onClick.Invoke();
            Assert.That(_view.Quantity, Is.EqualTo(4), "Rebinding the retained sheet must not accumulate quantity listeners.");
            _view.ConfirmPurchase();
            Assert.That(sheet.Find("Confirm Purchase").GetComponentInChildren<Text>().text, Is.EqualTo("Confirm purchase"));
            Assert.That(_view.CancelSelection(), Is.True);
            Assert.That(sheet.Find("Confirm Purchase").GetComponentInChildren<Text>().text, Is.EqualTo("Buy"));
            Assert.That(detail.Find("Commerce Detail"), Is.SameAs(sheet));
            Assert.That(_root.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(hierarchyCount));
            Assert.That(title.color, Is.EqualTo(Color.magenta));
            Assert.That(title.fontSize, Is.EqualTo(31));
            Assert.That(title.alignment, Is.EqualTo(TextAnchor.LowerLeft));
        }

        [Test]
        public void ProductCategoryRefreshesReuseCardsAndKeepAuthoredStateTextStyle()
        {
            _view.ShowShop(true);
            var list = _view.ListScroll.content;
            string name = "CommerceItem_" + _catalog.Items[0].Id;
            var product = list.Find(name);
            var state = product.Find("Product State").GetComponent<Text>();
            state.fontSize = state.resizeTextMinSize = state.resizeTextMaxSize = 19;
            state.color = Color.magenta;
            int cardCount = list.childCount;

            for (int cycle = 0; cycle < 3; cycle++)
            {
                _view.ShowShop(false);
                Assert.That(list.GetComponentsInChildren<Button>(), Is.Empty, "An empty bag must hide retained shop cards.");
                _view.ShowShop(true);
            }
            Assert.That(list.Find(name), Is.SameAs(product), "Reopening a category should reuse its authored card clones.");
            Assert.That(list.childCount, Is.EqualTo(cardCount), "Repeated category visits must not grow the pool.");
            Assert.That(state.fontSize, Is.EqualTo(19));
            Assert.That(state.color, Is.EqualTo(Color.magenta));
            product.GetComponent<Button>().onClick.Invoke();
            Assert.That(Field<RectTransform>("_detail").Find("Commerce Detail/Detail Name").GetComponent<Text>().text,
                Is.EqualTo(_catalog.Items[0].DisplayName));
        }

        [Test]
        public void SharedArtworkAnimatesMonsterProductsButNotItemsAfterRebinding()
        {
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();
            var texture=new Texture2D(2,2);
            var sprite=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            var item=_catalog.Items[0];var originalIcon=item.Icon;
            try
            {
                monster.Id="leafkit";monster.DisplayName="Leafkit";monster.Front=sprite;
                item.Icon=sprite;
                _view.Open(_session,monster.Id,new[]{monster},Array.Empty<MapDefinition>(),_catalog,_theme,null);
                _view.ShowShop(true);
                var itemArt=_view.ListScroll.content.Find("CommerceItem_"+item.Id+"/Product Artwork").GetComponent<MonsterIdleMotion>();
                var detailArt=Field<RectTransform>("_detail").Find("Commerce Detail/Detail Artwork").GetComponent<MonsterIdleMotion>();
                Assert.That(itemArt,Is.Not.Null);Assert.That(detailArt,Is.Not.Null);
                Assert.That(MotionEnabled(itemArt),Is.False);
                _view.SelectItem(item);Assert.That(MotionEnabled(detailArt),Is.False);
                _view.ShowMonsters(true);
                var monsterArt=_view.ListScroll.content.Find("ShopMonster_"+monster.Id+"/Product Artwork").GetComponent<MonsterIdleMotion>();
                Assert.That(monsterArt,Is.Not.Null);Assert.That(MotionEnabled(monsterArt),Is.True);
                _view.SelectMonster(monster);Assert.That(MotionEnabled(detailArt),Is.True);
                _view.SelectItem(item);Assert.That(MotionEnabled(detailArt),Is.False,"The reused detail must stop animating item artwork.");
                _view.ShowMonsters(false);
                Assert.That(_view.ListScroll.content.Find("CommerceItem_"+item.Id+"/Product Artwork").GetComponent<MonsterIdleMotion>(),Is.SameAs(itemArt));
                Assert.That(MotionEnabled(itemArt),Is.False);
            }
            finally {item.Icon=originalIcon;Object.DestroyImmediate(monster);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }

        [Test]
        public void RareShopOfferDisplaysItsConfiguredPriceAndHidesOtherRestrictedTypes()
        {
            var rare=ScriptableObject.CreateInstance<MonsterDefinition>();
            var disabled=ScriptableObject.CreateInstance<MonsterDefinition>();
            var legendary=ScriptableObject.CreateInstance<MonsterDefinition>();
            var ancient=ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                rare.Id="rare";rare.DisplayName="Rare companion";rare.Type=MonsterType.Rare;
                rare.AcquisitionMethods=MonsterAcquisitionMethods.Shop;rare.ShopPriceOverride=475;rare.AcquiredLevelOverride=7;
                disabled.Id="disabled";disabled.Type=MonsterType.Rare;
                legendary.Id="legendary";legendary.Type=MonsterType.Legendary;legendary.AcquisitionMethods=MonsterAcquisitionMethods.Shop;
                ancient.Id="ancient";ancient.Type=MonsterType.AncientGuardian;ancient.AcquisitionMethods=MonsterAcquisitionMethods.Shop;
                _view.Open(_session,"leafkit",new[]{rare,disabled,legendary,ancient},Array.Empty<MapDefinition>(),_catalog,_theme,null);
                _view.ShowShop(true);_view.ShowMonsters(true);
                var list=_view.ListScroll.content;var card=list.Find("ShopMonster_rare");
                Assert.That(card,Is.Not.Null);Assert.That(card.Find("Product Name").GetComponent<Text>().text,Is.EqualTo(rare.DisplayName));
                Assert.That(card.Find("Product State").GetComponent<Text>().text,Does.StartWith("475 coins"));
                Assert.That(list.Find("ShopMonster_disabled"),Is.Null);Assert.That(list.Find("ShopMonster_legendary"),Is.Null);Assert.That(list.Find("ShopMonster_ancient"),Is.Null);
                _view.SelectMonster(rare);
                Assert.That(Field<RectTransform>("_detail").Find("Commerce Detail/Purchase Total").GetComponent<Text>().text,Does.Contain("475"));
                Assert.That(Field<RectTransform>("_detail").Find("Commerce Detail/Item Effect Scroll").GetComponent<ScrollRect>().content.GetComponentInChildren<Text>().text,Does.Contain("Lv. 7"));
            }
            finally{Object.DestroyImmediate(rare);Object.DestroyImmediate(disabled);Object.DestroyImmediate(legendary);Object.DestroyImmediate(ancient);}
        }

        [Test]
        public void ReopeningTheHealingPickerReusesItsRowsWithoutUsingAnItem()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                map.Id = "inventory-row-reuse";
                var supplies = new MapNodeDefinition { Id = "supplies", Trigger = NodeTrigger.Npc, RewardCoins = 100 };
                map.Nodes = new[] { supplies };
                monster.Id = "leafkit";
                monster.DisplayName = "Leafkit";
                _session.SelectMap(map);
                Assert.That(_session.CompleteNode(map, supplies), Is.True, _session.LastError);
                Assert.That(_session.TryPurchaseItem(_catalog, ItemIds.VitalDraught, 1, "target-reuse-seed"), Is.True, _session.LastError);
                _view.Open(_session, monster.Id, new[] { monster }, new[] { map }, _catalog, _theme, null);
                _view.SelectItem(_catalog.FindItem(ItemIds.VitalDraught));
                var detail = Field<RectTransform>("_detail");
                detail.Find("Commerce Detail/Choose Item Target").GetComponent<Button>().onClick.Invoke();
                var targets = detail.Find("Commerce Detail/Owned Item Targets").GetComponent<ScrollRect>().content;
                var row = targets.Find("HealTarget_leafkit");
                Assert.That(row, Is.Not.Null);
                var label = row.GetComponentInChildren<Text>();
                label.color = Color.magenta;
                label.fontSize = 23;
                int coins = _session.Progress.Coins;

                for (int cycle = 0; cycle < 3; cycle++)
                {
                    Assert.That(_view.CancelSelection(), Is.True);
                    detail.Find("Commerce Detail/Choose Item Target").GetComponent<Button>().onClick.Invoke();
                }
                var currentTargets = detail.Find("Commerce Detail/Owned Item Targets").GetComponent<ScrollRect>().content;
                Assert.That(currentTargets.Find("HealTarget_leafkit"), Is.SameAs(row));
                Assert.That(currentTargets.childCount, Is.EqualTo(1), "Returning to target mode must not accumulate hidden rows.");
                Assert.That(label.color, Is.EqualTo(Color.magenta));
                Assert.That(label.fontSize, Is.EqualTo(23));
                Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1));
                Assert.That(_session.Progress.Coins, Is.EqualTo(coins));
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(monster); }
        }

        private T Field<T>(string name) => (T)typeof(InventoryShopView)
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_view);
        private static bool MotionEnabled(MonsterIdleMotion motion) => (bool)typeof(MonsterIdleMotion)
            .GetField("_motionEnabled",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(motion);
    }
}
