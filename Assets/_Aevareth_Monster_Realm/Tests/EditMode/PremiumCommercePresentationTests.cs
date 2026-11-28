using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Saved presentation contracts for the Shop, Inventory, Rewards and Draw screens.</summary>
    public sealed class PremiumCommercePresentationTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private SceneSetup[] _scenes;
        private string _folder;
        private GameObject _instance;

        [SetUp]
        public void SetUp()
        {
            _scenes = EditorSceneManager.GetSceneManagerSetup();
            _folder = Path.Combine(Path.GetTempPath(), "aevareth-premium-commerce-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (_instance != null) Object.DestroyImmediate(_instance);
            if (_scenes.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(_scenes);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void CommerceHeaderShowsBothSavedWallets(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + scenePath + ".unity", OpenSceneMode.Single);
            var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
            var fields = new SerializedObject(host);
            var coins = (Text)fields.FindProperty("_coins").objectReferenceValue;
            var crystals = (Text)fields.FindProperty("_crystals").objectReferenceValue;
            Assert.That(coins, Is.Not.Null);
            Assert.That(crystals, Is.Not.Null, "A visible Crystal Wallet must show its saved balance, never an empty socket.");
            Assert.That(crystals.name, Is.EqualTo("Saved Crystal Balance"));
            Assert.That(crystals.transform.parent.name, Is.EqualTo("Crystal Wallet"));
            RectTransform Control(string field) => (RectTransform)((Button)fields.FindProperty(field).objectReferenceValue).transform;
            var coin = (RectTransform)coins.transform.parent;
            var crystal = (RectTransform)crystals.transform.parent;
            var headerParts = new[] { Control("_avatar"), coin, crystal, Control("_bag"), Control("_shop"), Control("_gear") };
            for (int i = 1; i < headerParts.Length; i++)
                Assert.That(headerParts[i].anchorMin.x, Is.GreaterThan(headerParts[i - 1].anchorMax.x),
                    headerParts[i].name + " should have its own space in the header.");
            foreach (var wallet in new[] { coin, crystal })
                Assert.That(wallet.GetComponent<Image>().raycastTarget, Is.False, wallet.name);
        }

        [Test]
        public void ShopPriceIconsFollowEachProductsCurrency()
        {
            var catalog = CommerceCatalog.Load();
            var theme = CommerceUiTheme.Load();
            var crystal = catalog.Items.First(item => item != null && item.PriceCurrency == Currency.Crystals);
            var coin = catalog.Items.First(item => item != null && item.PriceCurrency == Currency.Coins);
            string path = Path.Combine(_folder, "world.json");
            File.WriteAllText(path, "{\"version\":15,\"coins\":500,\"crystals\":40}");
            var session = new WorldSession(path);
            var shop = OpenCatalog(session, catalog, theme, shop: true);

            Image TileIcon(ItemDefinition item) =>
                shop.ListScroll.content.Find("CommerceItem_" + item.Id + "/Product Coin").GetComponent<Image>();
            Assert.That(TileIcon(crystal).sprite, Is.SameAs(theme.Crystal), crystal.Id + " is priced in Crystals.");
            Assert.That(TileIcon(coin).sprite, Is.SameAs(theme.Coin), coin.Id + " is priced in Coins.");

            var sheet = (RectTransform)new SerializedObject(shop).FindProperty("_shopModalSheet").objectReferenceValue;
            shop.SelectItem(crystal);
            Assert.That(sheet.Find("Purchase Coin").GetComponent<Image>().sprite, Is.SameAs(theme.Crystal));
            shop.SelectItem(coin);
            Assert.That(sheet.Find("Purchase Coin").GetComponent<Image>().sprite, Is.SameAs(theme.Coin));
        }

        [Test]
        public void RewardsPanelUsesTheVictoryCardLanguage()
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity", OpenSceneMode.Single);
            var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PeriodicRewardsView>(true)).Single();
            var fields = new SerializedObject(view);
            var panel = ((RectTransform)fields.FindProperty("_overlay").objectReferenceValue).Find("Rewards Panel");
            Assert.That(panel.GetComponent<Image>().sprite, Is.SameAs(CommerceUiTheme.Load().Paper));
            Assert.That(panel.Find("Gilded Frame").gameObject.activeSelf, Is.False, "The Victory card has no ornate inner frame.");
            Assert.That(panel.GetComponent<AevarethCardEntrance>(), Is.Not.Null);
            var effects = (ProgressionCelebrationGraphic)fields.FindProperty("_claimEffects").objectReferenceValue;
            Assert.That(effects, Is.Not.Null, "Run PeriodicRewardsAuthoring.AuthorVictoryPresentation before shipping.");
            Assert.That(effects.gameObject.activeSelf, Is.False);
            Assert.That(effects.raycastTarget, Is.False);
            foreach (string name in new[] { "_weeklyChest", "_chestClosed", "_chestOpening", "_chestOpen", "_weeklyRewardCoin", "_weeklyRewardItem", "_weeklyRewardCount" })
                Assert.That(fields.FindProperty(name).objectReferenceValue, Is.Not.Null, name);

            var days = fields.FindProperty("_days");
            Image Plate(int index) => (Image)days.GetArrayElementAtIndex(index).FindPropertyRelative("Plate").objectReferenceValue;
            for (int i = 0; i < days.arraySize; i++)
            {
                foreach (string part in new[] { "Coin", "Count", "Check" })
                    Assert.That(days.GetArrayElementAtIndex(i).FindPropertyRelative(part).objectReferenceValue, Is.Not.Null, "day " + (i + 1) + " " + part);
                var frame = Plate(i).transform.Find("Gilded Frame");
                Assert.That(frame == null || !frame.gameObject.activeSelf, Is.True, "Day tiles are not nested framed cards.");
            }
            float Width(int index) => Plate(index).rectTransform.anchorMax.x - Plate(index).rectTransform.anchorMin.x;
            Assert.That(Width(6), Is.GreaterThan(Width(0) * 1.9f), "Day 7 is the featured double-width tile.");
            foreach (string action in new[] { "_claimDaily", "_claimWeekly" })
            {
                var button = (Button)fields.FindProperty(action).objectReferenceValue;
                Assert.That(button.colors.normalColor, Is.EqualTo(CommerceUi.Ink), action + " is an ink commit action.");
                Assert.That(button.GetComponent<AevarethButtonFeedback>(), Is.Not.Null, action);
            }
        }

        [Test]
        public void DrawCardHasOneCommitActionAndAnElementalReveal()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(Aevareth.Editor.CommerceShellBuilder.PrefabPath);
            var view = shell.GetComponentsInChildren<WayfarerDrawView>(true).Single();
            var fields = new SerializedObject(view);
            var effects = (ProgressionCelebrationGraphic)fields.FindProperty("_revealEffects").objectReferenceValue;
            var result = (GameObject)fields.FindProperty("_result").objectReferenceValue;
            Assert.That(effects, Is.Not.Null, "Run CommerceShellBuilder.AuthorPremiumDrawPresentation before shipping.");
            Assert.That(effects.transform.IsChildOf(result.transform), Is.True);
            Assert.That(effects.gameObject.activeSelf, Is.False);
            Assert.That(effects.raycastTarget, Is.False);
            Assert.That(fields.FindProperty("_rewardElement").objectReferenceValue, Is.Not.Null);
            Assert.That(((Button)fields.FindProperty("_draw").objectReferenceValue).colors.normalColor, Is.EqualTo(CommerceUi.Ink));
            var odds = (Button)fields.FindProperty("_details").objectReferenceValue;
            var hit = odds.GetComponent<Image>();
            Assert.That(hit.color.a, Is.Zero, "Odds keeps its full touch target behind a light outline.");
            Assert.That(hit.raycastTarget, Is.True);
            Assert.That(odds.targetGraphic, Is.SameAs(odds.transform.Find("Odds Pill").GetComponent<Image>()));
            Assert.That(odds.targetGraphic.raycastTarget, Is.False);
            Assert.That(odds.colors.normalColor.a, Is.Zero);
            Assert.That(odds.colors.selectedColor.a, Is.GreaterThan(0f));
            Assert.That(view.transform.Find("Home Draw Card Envelope").GetComponent<AevarethCardEntrance>(), Is.Not.Null);
            Assert.That(result.GetComponent<AevarethCardEntrance>(), Is.Not.Null);
        }

        [Test]
        public void ShopAndInventoryOfferIconCategoriesAboveTheirGrids()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(Aevareth.Editor.CommerceShellBuilder.PrefabPath);
            var inventory = shell.GetComponentsInChildren<InventoryShopView>(true).Single(view => view.DedicatedShop != null);
            foreach (var (view, count, top) in new[] { (inventory.DedicatedShop, 6, "_shopListTop"), (inventory, 5, "_inventoryListTop") })
            {
                var fields = new SerializedObject(view);
                var tabs = fields.FindProperty("_categoryTabs");
                var indicators = fields.FindProperty("_categoryIndicators");
                Assert.That(tabs.arraySize, Is.EqualTo(count), view.name);
                Assert.That(indicators.arraySize, Is.EqualTo(count), view.name);
                var strip = (RectTransform)((Button)tabs.GetArrayElementAtIndex(0).objectReferenceValue).transform.parent;
                Assert.That(fields.FindProperty(top).floatValue, Is.LessThanOrEqualTo(strip.anchorMin.y), "The grid starts below the tabs.");
                for (int i = 0; i < count; i++)
                {
                    var tab = (Button)tabs.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(((GameObject)indicators.GetArrayElementAtIndex(i).objectReferenceValue).transform.IsChildOf(tab.transform), Is.True, tab.name);
                    Assert.That(tab.GetComponent<AevarethButtonFeedback>(), Is.Not.Null, tab.name);
                }
            }
            Assert.That(new SerializedObject(inventory.DedicatedShop).FindProperty("_purchaseEffects").objectReferenceValue, Is.Not.Null);
        }

        [Test]
        public void EveryCatalogItemBelongsToOneDisplayCategory()
        {
            var catalog = CommerceCatalog.Load();
            foreach (var item in catalog.Items.Where(item => item != null))
            {
                var category = InventoryShopView.CategoryOf(item);
                Assert.That(category, Is.Not.EqualTo(InventoryShopView.CatalogCategory.All).And.Not.EqualTo(InventoryShopView.CatalogCategory.Companions), item.Id);
                if (item.IsPrism) Assert.That(category, Is.EqualTo(InventoryShopView.CatalogCategory.Capture), item.Id);
            }
            Assert.That(InventoryShopView.CategoryOf(catalog.FindItem(ItemIds.VitalDraught)), Is.EqualTo(InventoryShopView.CatalogCategory.Recovery));
            Assert.That(InventoryShopView.CategoryOf(catalog.FindItem(ItemIds.EmpowerTonic)), Is.EqualTo(InventoryShopView.CatalogCategory.Battle));
            Assert.That(InventoryShopView.CategoryOf(catalog.FindItem(ItemIds.GrowthBerry)), Is.EqualTo(InventoryShopView.CatalogCategory.Growth));
            Assert.That(InventoryShopView.CategoryOf(catalog.FindItem(WayfarerDrawCatalog.DrawTicketId)), Is.EqualTo(InventoryShopView.CatalogCategory.Growth));
        }

        [Test]
        public void CategoryTabsFilterTheShopWithoutWriting()
        {
            var catalog = CommerceCatalog.Load();
            var theme = CommerceUiTheme.Load();
            string path = Path.Combine(_folder, "world.json");
            File.WriteAllText(path, "{\"version\":15,\"coins\":500,\"crystals\":40}");
            string before = File.ReadAllText(path);
            var shop = OpenCatalog(new WorldSession(path), catalog, theme, shop: true);
            Button[] Visible() => shop.ListScroll.content.GetComponentsInChildren<Button>().ToArray();

            shop.ShowCategory(InventoryShopView.CatalogCategory.Capture);
            Assert.That(shop.Category, Is.EqualTo(InventoryShopView.CatalogCategory.Capture));
            Assert.That(Visible(), Is.Not.Empty);
            Assert.That(Visible().All(button => catalog.FindItem(button.name.Substring("CommerceItem_".Length))?.IsPrism == true), Is.True);
            shop.ShowCategory(InventoryShopView.CatalogCategory.Growth);
            Assert.That(Visible().Select(button => button.name), Does.Contain("CommerceItem_" + WayfarerDrawCatalog.DrawTicketId));
            shop.ShowCategory(InventoryShopView.CatalogCategory.All);
            Assert.That(Visible().Length, Is.EqualTo(catalog.Items.Count(item => item != null)));
            Assert.That(File.ReadAllText(path), Is.EqualTo(before), "Browsing categories never writes the save.");
        }

        [Test]
        public void InventorySortOrdersOwnedStacksAcrossCategoriesWithoutWriting()
        {
            string path = Path.Combine(_folder, "world.json");
            File.WriteAllText(path, "{\"version\":15,\"inventory\":[{\"itemId\":\"vital-draught\",\"count\":6}," +
                "{\"itemId\":\"growth-berry\",\"count\":3},{\"itemId\":\"purifying-draught\",\"count\":3}]}");
            string before = File.ReadAllText(path);
            var inventory = OpenCatalog(new WorldSession(path), CommerceCatalog.Load(), CommerceUiTheme.Load(), shop: false);
            var fields = new SerializedObject(inventory);
            var sort = (Button)fields.FindProperty("_inventorySort").objectReferenceValue;
            var label = (Text)fields.FindProperty("_inventorySortLabel").objectReferenceValue;
            string[] Visible() => inventory.ListScroll.content.GetComponentsInChildren<Button>()
                .Select(button => button.name.Substring("CommerceItem_".Length)).ToArray();

            Assert.That(sort.gameObject.activeInHierarchy, Is.True);
            Assert.That(label.text, Is.EqualTo("By name"));
            Assert.That(Visible(), Is.EqualTo(new[] { "growth-berry", "purifying-draught", "vital-draught" }));
            sort.onClick.Invoke();
            Assert.That(label.text, Is.EqualTo("By quantity"));
            Assert.That(Visible(), Is.EqualTo(new[] { "vital-draught", "growth-berry", "purifying-draught" }));
            inventory.ShowCategory(InventoryShopView.CatalogCategory.Recovery);
            Assert.That(Visible(), Is.EqualTo(new[] { "vital-draught", "purifying-draught" }));
            sort.onClick.Invoke();
            Assert.That(Visible(), Is.EqualTo(new[] { "purifying-draught", "vital-draught" }));
            Assert.That(File.ReadAllText(path), Is.EqualTo(before));
        }

        [Test]
        public void MotionHelpersSettleAtRestAndShowNumbersAtOnceOutsidePlay()
        {
            Assert.That(AevarethMotion.EaseOutCubic(0f), Is.EqualTo(0f));
            Assert.That(AevarethMotion.EaseOutCubic(1f), Is.EqualTo(1f));
            Assert.That(AevarethMotion.EaseOutBack(0f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(AevarethMotion.EaseOutBack(1f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Enumerable.Range(0, 21).Max(i => AevarethMotion.EaseOutBack(i / 20f)), Is.GreaterThan(1f).And.LessThan(1.15f),
                "One small overshoot, never a bounce.");
            _instance = new GameObject("Rolling Number", typeof(RectTransform));
            var label = _instance.AddComponent<Text>();
            var number = new AevarethRollingNumber();
            number.Show(label, 120);
            Assert.That(label.text, Is.EqualTo("120"));
            number.Show(label, 90);
            Assert.That(label.text, Is.EqualTo("90"), "Edit-time previews never animate a balance.");
        }

        private InventoryShopView OpenCatalog(WorldSession session, CommerceCatalog catalog, CommerceUiTheme theme, bool shop)
        {
            _instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Aevareth.Editor.CommerceShellBuilder.PrefabPath));
            var inventory = _instance.GetComponentsInChildren<InventoryShopView>(true).Single(candidate => candidate.DedicatedShop != null);
            var view = shop ? inventory.DedicatedShop : inventory;
            for (Transform current = view.transform; current != null; current = current.parent) current.gameObject.SetActive(true);
            view.Open(session, "leafkit", Array.Empty<MonsterDefinition>(), Array.Empty<MapDefinition>(), catalog, theme, null);
            if (shop) view.ShowShop(true);
            return view;
        }
    }
}
