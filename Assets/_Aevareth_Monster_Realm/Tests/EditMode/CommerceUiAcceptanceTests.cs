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
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CommerceUiAcceptanceTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private SceneSetup[] _scenes;
        private string _folder,_path;
        private GameObject _viewRoot;
        private CommerceCatalog _catalog;
        private CommerceUiTheme _theme;
        private WorldSession _session;
        private InventoryShopView _view;
        [SetUp] public void SetUp()
        {
            _scenes=EditorSceneManager.GetSceneManagerSetup();_folder=Path.Combine(Path.GetTempPath(),"aevareth-commerce-ui-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            File.WriteAllText(_path,"{\"version\":11,\"coins\":200}");_session=new WorldSession(_path);_catalog=CommerceCatalog.CreateDefaults();_theme=ScriptableObject.CreateInstance<CommerceUiTheme>();
        }
        [TearDown] public void TearDown()
        {
            if(_viewRoot!=null)Object.DestroyImmediate(_viewRoot);if(_catalog!=null)Object.DestroyImmediate(_catalog);if(_theme!=null)Object.DestroyImmediate(_theme);
            if(_scenes.Any(scene=>scene.isLoaded&&scene.isActive))EditorSceneManager.RestoreSceneManagerSetup(_scenes);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if(Directory.Exists(_folder))Directory.Delete(_folder,true);
        }
        private InventoryShopView View()
        {
            _viewRoot=new GameObject("Native Inventory Test",typeof(RectTransform));((RectTransform)_viewRoot.transform).sizeDelta=new Vector2(941,1672);
            _view=_viewRoot.AddComponent<InventoryShopView>();_view.Author(_theme);_view.Open(_session,"leafkit",Array.Empty<MonsterDefinition>(),Array.Empty<MapDefinition>(),_catalog,_theme,null);return _view;
        }
        [Test] public void ShopTabsRestoreAuthoredIdleAppearanceAndUseConfiguredSelectedStyle()
        {
            _viewRoot=new GameObject("Styled shop",typeof(RectTransform));((RectTransform)_viewRoot.transform).sizeDelta=new Vector2(941,1672);
            _view=_viewRoot.AddComponent<InventoryShopView>();_view.Author(_theme);
            var tabs=_viewRoot.GetComponentsInChildren<Button>(true);
            var items=tabs.Single(button=>button.name=="Shop Items Tab");var monsters=tabs.Single(button=>button.name=="Shop Monsters Tab");
            var texture=new Texture2D(2,2);var idleSprite=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            var selectedSprite=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            try
            {
                var idleColor=new Color(.18f,.27f,.32f);var selectedColor=new Color(.84f,.73f,.52f);
                foreach(var tab in new[]{items,monsters}){tab.image.sprite=idleSprite;tab.image.pixelsPerUnitMultiplier=2f;tab.GetComponentInChildren<Text>().color=idleColor;}
                var serialized=new SerializedObject(_view);serialized.FindProperty("_selectedTabSprite").objectReferenceValue=selectedSprite;
                serialized.FindProperty("_selectedTabPixelsPerUnit").floatValue=4f;serialized.FindProperty("_selectedTabTextColor").colorValue=selectedColor;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                _view.Open(_session,"leafkit",Array.Empty<MonsterDefinition>(),Array.Empty<MapDefinition>(),_catalog,_theme,null);_view.ShowShop(true);
                Assert.That(items.image.sprite,Is.SameAs(selectedSprite));Assert.That(items.image.pixelsPerUnitMultiplier,Is.EqualTo(4f));
                Assert.That(items.GetComponentInChildren<Text>().color,Is.EqualTo(selectedColor));
                _view.ShowMonsters(true);
                Assert.That(items.image.sprite,Is.SameAs(idleSprite));Assert.That(items.image.pixelsPerUnitMultiplier,Is.EqualTo(2f));
                Assert.That(items.GetComponentInChildren<Text>().color,Is.EqualTo(idleColor));Assert.That(monsters.image.sprite,Is.SameAs(selectedSprite));
                _view.ShowMonsters(false);Assert.That(monsters.image.sprite,Is.SameAs(idleSprite));Assert.That(items.image.sprite,Is.SameAs(selectedSprite));
            }
            finally{Object.DestroyImmediate(idleSprite);Object.DestroyImmediate(selectedSprite);Object.DestroyImmediate(texture);}
        }
        [TestCase(false)][TestCase(true)] public void CloseMedallionRetainsExistingActionAfterRepeatedStyling(bool submit)
        {
            _viewRoot=new GameObject("Close Control Test",typeof(RectTransform));
            ((RectTransform)_viewRoot.transform).sizeDelta=new Vector2(1080,1920);
            int closed=0;var button=CommerceUi.Button("Existing Close",_viewRoot.transform,"Close",_theme,0,0,1,1,()=>closed++,false);
            var original=button;var navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnDown=button};button.navigation=navigation;
            GameCloseButtonGraphic.Apply(button);GameCloseButtonGraphic.Apply(button);
            Assert.That(button,Is.SameAs(original));Assert.That(button.navigation.selectOnDown,Is.SameAs(button));
            Assert.That(button.GetComponentsInChildren<GameCloseButtonGraphic>(true).Length,Is.EqualTo(1));
            Assert.That(button.targetGraphic.GetComponent<CanvasRenderer>(),Is.Not.Null);
            Assert.That(button.GetComponentsInChildren<Text>().Length,Is.Zero,"The close uses a real icon, not a font glyph in a panel.");
            var events=new GameObject("Close Events",typeof(EventSystem));
            try
            {
                if(submit)ExecuteEvents.Execute(button.gameObject,new BaseEventData(events.GetComponent<EventSystem>()),ExecuteEvents.submitHandler);
                else ExecuteEvents.Execute(button.gameObject,new PointerEventData(events.GetComponent<EventSystem>()){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);
                Assert.That(closed,Is.EqualTo(1));
            }
            finally{Object.DestroyImmediate(events);}
        }
        [Test] public void EmptyBagHasNoPlaceholderProductsAndOpeningNeverWrites()
        {
            string before=File.ReadAllText(_path);View();Assert.That(_viewRoot.GetComponentsInChildren<Button>().Any(button=>button.name.StartsWith("CommerceItem_")),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void SeparateScreensKeepTheirLegacySwitchesHidden()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/UI/CommerceShell.prefab");
            var inventory=prefab.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null);
            foreach(var view in new[]{inventory,inventory.DedicatedShop})
            {
                var fields=new SerializedObject(view);
                var button=(Button)fields.FindProperty("_switch").objectReferenceValue;
                Assert.That(button.gameObject.activeSelf,Is.False);
            }
        }
        [Test] public void UnseenSpeciesRevealsItsElementAfterItHasAConfiguredShopOffer()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/UI/CommerceShell.prefab");
            _viewRoot=Object.Instantiate(prefab);_view=_viewRoot.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null).DedicatedShop;
            for(Transform current=_view.transform;current!=null;current=current.parent)current.gameObject.SetActive(true);
            var rare=ScriptableObject.CreateInstance<MonsterDefinition>();
            rare.Id="unseen-monster";rare.DisplayName="Hidden species";rare.Element=MapElement.Fire;
            try
            {
                _view.Open(_session,"leafkit",new[]{rare},Array.Empty<MapDefinition>(),_catalog,_theme,null);
                _view.ShowShop(true);_view.SelectMonster(rare);
                var sheet=(RectTransform)new SerializedObject(_view).FindProperty("_shopModalSheet").objectReferenceValue;
                var element=sheet.Find("Detail Monster Element").GetComponent<Image>();
                Assert.That(sheet.Find("Detail Monster Type"),Is.Null);
                Assert.That(sheet.Find("Detail Name").GetComponent<Text>().text,Is.EqualTo("???"));
                Assert.That(element.gameObject.activeSelf,Is.False);
                Assert.That(sheet.Find("Item Effect Scroll").GetComponentInChildren<Text>().text,Does.Not.Contain("Fire"));
                rare.AcquisitionMethods=MonsterAcquisitionMethods.Shop;_view.SelectMonster(rare);
                Assert.That(element.gameObject.activeSelf,Is.False);
                Assert.That(sheet.Find("Item Effect Scroll").GetComponentInChildren<Text>().text,Does.Contain("Fire"));
            }
            finally{Object.DestroyImmediate(rare);}
        }
        [Test] public void EachPrismUsesItsCatalogArtworkInInventoryShopAndSelection()
        {
            Object.DestroyImmediate(_catalog);_catalog=Object.Instantiate(CommerceCatalog.Load());
            Assert.That(_catalog,Is.Not.Null);var prisms=_catalog.Items.Where(item=>item.IsPrism).ToArray();
            Assert.That(prisms.Length,Is.EqualTo(Elements.All.Count));
            File.WriteAllText(_path,"{\"version\":14,\"coins\":10000}");_session=new WorldSession(_path);
            foreach(var item in prisms)
            {
                Assert.That(item.Icon,Is.Not.Null,item.Id);
                Assert.That(_session.TryPurchaseItem(_catalog,item.Id,1,"prism-art-"+item.Id),Is.True,_session.LastError);
            }
            var view=View();int coins=_session.Progress.Coins;string saved=File.ReadAllText(_path);
            foreach(bool shop in new[]{false,true})
            {
                view.ShowShop(shop);
                foreach(var item in prisms)
                {
                    var card=_viewRoot.GetComponentsInChildren<Button>().Single(button=>button.name=="CommerceItem_"+item.Id);
                    var art=card.transform.Find("Product Artwork").GetComponent<Image>();
                    Assert.That(art.isActiveAndEnabled,Is.True,item.Id);Assert.That(art.sprite,Is.SameAs(item.Icon),item.Id);
                    var legacy=card.GetComponentInChildren<PrismIconGraphic>(true);
                    Assert.That(legacy==null||!legacy.gameObject.activeSelf,Is.True,item.Id);
                    view.SelectItem(item);
                    var detail=_viewRoot.GetComponentsInChildren<Image>().Single(image=>image.name=="Detail Artwork");
                    Assert.That(detail.isActiveAndEnabled,Is.True,item.Id);Assert.That(detail.sprite,Is.SameAs(item.Icon),item.Id);
                    Assert.That(_viewRoot.GetComponentsInChildren<Text>().Single(text=>text.name=="Detail Effect").text,Is.EqualTo(item.Description),item.Id);
                    if(shop){view.ChangeQuantity(1);Assert.That(view.Quantity,Is.EqualTo(2));}
                }
            }
            Assert.That(_session.Progress.Coins,Is.EqualTo(coins));Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
            foreach(var item in prisms)Assert.That(_session.Progress.GetItemCount(item.Id),Is.EqualTo(1));
        }
        [Test] public void InspectQuantityAndCancelNeverChargesOrGrants()
        {
            var view=View();string before=File.ReadAllText(_path);view.ShowShop(true);view.SelectItem(_catalog.Items[0]);view.ChangeQuantity(2);view.ConfirmPurchase();Assert.That(view.CancelSelection(),Is.True);
            Assert.That(_session.Progress.Coins,Is.EqualTo(200));Assert.That(_session.Progress.GetItemCount(_catalog.Items[0].Id),Is.Zero);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void ExplicitConfirmedPurchaseRefreshesFromSavedAuthorityAndRepeatedEventDoesNotChargeAgain()
        {
            var view=View();var item=_catalog.Items[0];view.ShowShop(true);view.SelectItem(item);view.ChangeQuantity(1);view.ConfirmPurchase();view.ConfirmPurchase();view.ConfirmPurchase();
            Assert.That(_session.Progress.Coins,Is.EqualTo(200-item.Price*2));Assert.That(_session.Progress.GetItemCount(item.Id),Is.EqualTo(2));Assert.That(new WorldSession(_path).Progress.GetItemCount(item.Id),Is.EqualTo(2));
        }
        [Test] public void UnaffordableConfirmationDoesNotWrite()
        {
            var view=View();string before=File.ReadAllText(_path);view.ShowShop(true);view.SelectItem(_catalog.Items[0]);view.ChangeQuantity(98);view.ConfirmPurchase();view.ConfirmPurchase();Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void ConfiguredHighPriceCannotOverflowIntoAnAffordableNegativeTotal()
        {
            _catalog.Items[0].Price=int.MaxValue;var view=View();view.ShowShop(true);view.SelectItem(_catalog.Items[0]);view.ChangeQuantity(1);
            var button=_viewRoot.GetComponentsInChildren<Button>().Single(control=>control.name=="Confirm Purchase");
            Assert.That(button.interactable,Is.False,"A configured large price times quantity must remain unaffordable, never wrap negative.");
            var total=_viewRoot.GetComponentsInChildren<Text>().Single(text=>text.name=="Purchase Total");Assert.That(total.text,Does.Contain("4294967294"));
        }
        [Test] public void AffordableQuantityClearsThePriorInsufficientFundsMessageWithoutWriting()
        {
            File.WriteAllText(_path,"{\"version\":12,\"coins\":40}");_session=new WorldSession(_path);var view=View();string saved=File.ReadAllText(_path);
            view.ShowShop(true);view.SelectItem(_catalog.Items.First());view.ChangeQuantity(2);Assert.That(_viewRoot.GetComponentsInChildren<Text>().Single(t=>t.name=="Commerce Status").text,Does.Contain("Not enough"));view.ChangeQuantity(-1);
            Assert.That(_viewRoot.GetComponentsInChildren<Button>().Single(b=>b.name=="Confirm Purchase").interactable,Is.True);Assert.That(_viewRoot.GetComponentsInChildren<Text>().Single(t=>t.name=="Commerce Status").text,Does.Not.Contain("Not enough"));Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }
        [Test] public void QuantityButtonsStayWithinPositiveBoundedRange()
        {
            var view=View();view.ShowShop(true);view.SelectItem(_catalog.Items[0]);view.ChangeQuantity(int.MaxValue-1);Assert.That(view.Quantity,Is.EqualTo(99));view.ChangeQuantity(-999);Assert.That(view.Quantity,Is.EqualTo(1));
        }
        [Test] public void EveryAuthoredItemCanBePurchasedWithItsConfiguredMetadataAndReloaded()
        {
            File.WriteAllText(_path, "{\"version\":15,\"coins\":10000,\"crystals\":1000}");
            var session = new WorldSession(_path);
            var catalog = CommerceCatalog.Load();
            Assert.That(catalog.IsValid, Is.True);
            int coins = 10000, crystals = 1000;
            foreach (var item in catalog.Items)
            {
                Assert.That(session.TryPurchaseItem(catalog, item.Id, 2, "authored-" + item.Id),
                    Is.True, item.Id + ": " + session.LastError);
                Assert.That(session.Progress.GetItemCount(item.Id), Is.EqualTo(2), item.Id);
                if (item.PriceCurrency == Currency.Crystals) crystals -= item.Price * 2;
                else coins -= item.Price * 2;
                Assert.That(session.Progress.Coins, Is.EqualTo(coins), item.Id);
                Assert.That(session.Progress.Crystals, Is.EqualTo(crystals), item.Id);
            }
            var reopened = new WorldSession(_path);
            foreach (var item in catalog.Items)
                Assert.That(reopened.Progress.GetItemCount(item.Id), Is.EqualTo(2), item.Id);
            Assert.That(reopened.Progress.Coins, Is.EqualTo(coins));
            Assert.That(reopened.Progress.Crystals, Is.EqualTo(crystals));
        }
        [Test] public void AllTenIndependentBackgroundsAreConfigured()
        {
            var theme=CommerceUiTheme.Load();Assert.That(theme,Is.Not.Null);Assert.That(theme.Elements.Length,Is.EqualTo(Elements.All.Count));Assert.That(theme.Elements.All(sprite=>sprite!=null),Is.True);Assert.That(theme.Elements.Distinct().Count(),Is.EqualTo(Elements.All.Count));
        }
        [Test] public void MonsterDetailsHealthBarShowsTheActualInjuredFraction()
        {
            File.WriteAllText(_path,"{\"version\":11,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":10}]}");_session=new WorldSession(_path);
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");var home=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<HomeScreen>(true)).Single();
            var codex=home.GetComponentInChildren<MonsterCodexView>(true);Assert.That(codex.OpenDetail(_session,"leafkit","leafkit",null),Is.True);
            var data=new SerializedObject(codex);var fill=(RectTransform)data.FindProperty("_monsterHpFill").objectReferenceValue;
            Assert.That(fill.anchorMax.x,Is.EqualTo(10f/72f).Within(.001f),"The HP bar must reflect the injured companion.");codex.Close();
        }
        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void EachSceneHeaderBindsBothWalletsAndTheAuthoredCommerceActions(string path)
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + path + ".unity");
            var roots = scene.GetRootGameObjects();
            var host = roots.SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
            var headers = roots.SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)).ToArray();
            Assert.That(headers, Has.Length.EqualTo(2), path + " has a main header and a Codex header.");

            foreach (var header in headers)
            {
                var fields = new SerializedObject(header);
                Assert.That(fields.FindProperty("_commerceHost").objectReferenceValue, Is.SameAs(host), header.name);
                Assert.That(fields.FindProperty("_ownsSettingsAction").boolValue, Is.True, header.name);
                foreach (string action in new[] { "_shopButton", "_settingsButton", "_avatarButton" })
                {
                    var button = fields.FindProperty(action).objectReferenceValue as Button;
                    Assert.That(button != null && button.gameObject.activeSelf && button.interactable, Is.True, header.name + "/" + action);
                }
                var bag = fields.FindProperty("_bagButton").objectReferenceValue as Button;
                Assert.That(bag, Is.Not.Null, header.name);
                Assert.That(bag.gameObject.activeSelf, Is.EqualTo(bag.transform.parent != header.transform), header.name);

                var coin = fields.FindProperty("_coinBalance").objectReferenceValue as Text;
                var crystal = fields.FindProperty("_crystalBalance").objectReferenceValue as Text;
                Assert.That(coin, Is.Not.Null, header.name);
                Assert.That(crystal, Is.Not.Null, header.name);
                var coinWallet = (RectTransform)coin.transform.parent;
                var crystalWallet = (RectTransform)crystal.transform.parent;
                Assert.That(crystalWallet, Is.Not.SameAs(coinWallet), header.name);
                foreach (var balance in new[] { coin, crystal })
                {
                    Assert.That(balance.enabled && balance.gameObject.activeSelf && balance.transform.parent.gameObject.activeSelf, Is.True, balance.name);
                    var wallet = (RectTransform)balance.transform.parent;
                    Assert.That(wallet.parent, Is.SameAs(header.transform), balance.name);
                    Assert.That(wallet.anchorMin.y, Is.EqualTo(CelestialHeader.SharedWalletBand.x).Within(.001f), balance.name);
                    Assert.That(wallet.anchorMax.y, Is.EqualTo(CelestialHeader.SharedWalletBand.y).Within(.001f), balance.name);
                    Assert.That(wallet.anchorMax.x, Is.GreaterThan(wallet.anchorMin.x), balance.name);
                }
                Assert.That(coinWallet.anchorMax.x, Is.LessThan(crystalWallet.anchorMin.x), header.name);
            }
        }
        [Test] public void StarterHasNoVisibleBackControl()
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Starter Selection/Starter Selection.unity");var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();var back=(Button)new SerializedObject(screen).FindProperty("_backButton").objectReferenceValue;Assert.That(back==null||!back.gameObject.activeSelf,Is.True);
        }
        [Test]
        public void CodexKeepsTwoColumnsWithCompactFiltersAndVisibleDockNavigation()
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity");
            var codex = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
            int dismissals = 0;
            codex.Open(_session, "leafkit", () => dismissals++);
            codex.ApplyLayout();

            int familyCount = Aevareth.Editor.ElementalWorldContent.ReadProductionMonsters()
                .Count(family => family.kind == MonsterKind.Wild && !family.retired);
            Assert.That(codex.ResultCount, Is.EqualTo(familyCount));
            var cards = codex.GetComponentsInChildren<MonsterCodexCard>();
            Assert.That(cards, Has.Length.EqualTo(familyCount));
            var first = (RectTransform)cards[0].transform;
            var second = (RectTransform)cards[1].transform;
            var third = (RectTransform)cards[2].transform;
            Assert.That(second.anchoredPosition.x, Is.GreaterThan(first.anchoredPosition.x));
            Assert.That(second.anchoredPosition.y, Is.EqualTo(first.anchoredPosition.y));
            Assert.That(third.anchoredPosition.y, Is.LessThan(first.anchoredPosition.y));

            var fields = new SerializedObject(codex);
            bool Visible(string field) => ((Component)fields.FindProperty(field).objectReferenceValue).gameObject.activeInHierarchy;
            foreach (string field in new[] { "_search", "_filterToggle" })
                Assert.That(Visible(field), Is.True, field);
            foreach (string field in new[] { "_clear", "_element", "_discovery" })
                Assert.That(Visible(field), Is.False, field + " appears only while filtering.");
            Assert.That(Visible("_close"), Is.False, "The library uses the dock for touch navigation.");
            Assert.That(((Button)fields.FindProperty("_detailBack").objectReferenceValue).gameObject.activeSelf, Is.True,
                "The shared detail page keeps its own Back button.");
            var dock = codex.LibraryRoot.GetComponentsInChildren<CelestialNavigation>().Single();
            var dockFields = new SerializedObject(dock);
            Assert.That(dockFields.FindProperty("_ownsActions").boolValue, Is.True);
            Assert.That(dockFields.FindProperty("_codex").objectReferenceValue, Is.SameAs(codex));
            var homeButton = dockFields.FindProperty("_buttons").GetArrayElementAtIndex(0).objectReferenceValue as Button;
            Assert.That(homeButton != null && homeButton.name == "Codex HomeButton" && homeButton.gameObject.activeInHierarchy &&
                homeButton.IsInteractable(), Is.True, "The Home destination is available in the open library.");

            codex.OnCancel(new BaseEventData(EventSystem.current));
            Assert.That(codex.IsOpen, Is.False);
            Assert.That(dismissals, Is.EqualTo(1), "Cancel invokes the owning screen's close callback once.");
        }
    }
}
