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
        [Test] public void AuthoredCommerceSwitchShowsTheDestinationIconAndRetainsItsAction()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/UI/CommerceShell.prefab");
            Assert.That(prefab,Is.Not.Null);
            _viewRoot=Object.Instantiate(prefab);
            _view=_viewRoot.GetComponentsInChildren<InventoryShopView>(true).Single();
            for(Transform current=_view.transform;current!=null;current=current.parent)current.gameObject.SetActive(true);
            var bindings=new SerializedObject(_view);
            var icon=(Image)bindings.FindProperty("_switchIcon").objectReferenceValue;
            var shop=(Sprite)bindings.FindProperty("_shopIcon").objectReferenceValue;
            var inventory=(Sprite)bindings.FindProperty("_inventoryIcon").objectReferenceValue;
            var button=(Button)bindings.FindProperty("_switch").objectReferenceValue;
            Assert.That(icon,Is.Not.Null);Assert.That(shop,Is.Not.Null);Assert.That(inventory,Is.Not.Null);
            Assert.That(shop,Is.Not.SameAs(inventory));Assert.That(icon.transform.IsChildOf(button.transform),Is.True);
            Assert.That(icon.raycastTarget,Is.False,"The existing button must receive the touch.");
            string before=File.ReadAllText(_path);
            _view.Open(_session,"leafkit",Array.Empty<MonsterDefinition>(),Array.Empty<MapDefinition>(),_catalog,_theme,null);
            Assert.That(_view.IsShop,Is.False);Assert.That(icon.sprite,Is.SameAs(shop));
            _view.ShowShop(true);
            Assert.That(_view.IsShop,Is.True);Assert.That(icon.sprite,Is.SameAs(inventory));
            button.onClick.Invoke();
            Assert.That(_view.IsShop,Is.False);Assert.That(icon.sprite,Is.SameAs(shop));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before),"Switching tabs must not write the save.");
        }
        [Test] public void DisabledUnseenRareDoesNotRevealItsElementOrTypeInShopDetails()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/UI/CommerceShell.prefab");
            _viewRoot=Object.Instantiate(prefab);_view=_viewRoot.GetComponentsInChildren<InventoryShopView>(true).Single();
            for(Transform current=_view.transform;current!=null;current=current.parent)current.gameObject.SetActive(true);
            var rare=ScriptableObject.CreateInstance<MonsterDefinition>();
            rare.Id="unseen-rare";rare.DisplayName="Hidden rare";rare.Type=MonsterType.Rare;rare.Element=MapElement.Fire;
            try
            {
                _view.Open(_session,"leafkit",new[]{rare},Array.Empty<MapDefinition>(),_catalog,_theme,null);
                _view.ShowShop(true);_view.SelectMonster(rare);
                var sheet=(RectTransform)new SerializedObject(_view).FindProperty("_detailTemplate").objectReferenceValue;
                var element=sheet.Find("Detail Monster Element").GetComponent<Image>();
                var type=sheet.Find("Detail Monster Type").GetComponent<Image>();
                Assert.That(sheet.Find("Detail Name").GetComponent<Text>().text,Is.EqualTo("???"));
                Assert.That(element.gameObject.activeSelf,Is.False);Assert.That(type.gameObject.activeSelf,Is.False);
                rare.AcquisitionMethods=MonsterAcquisitionMethods.Shop;_view.SelectMonster(rare);
                Assert.That(element.gameObject.activeSelf,Is.True);Assert.That(type.gameObject.activeSelf,Is.True);
            }
            finally{Object.DestroyImmediate(rare);}
        }
        [Test] public void EachPrismUsesItsCatalogArtworkInInventoryShopAndSelection()
        {
            Object.DestroyImmediate(_catalog);_catalog=Object.Instantiate(CommerceCatalog.Load());
            Assert.That(_catalog,Is.Not.Null);var prisms=_catalog.Items.Where(item=>item.IsPrism).ToArray();
            Assert.That(prisms.Length,Is.EqualTo(10));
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
            File.WriteAllText(_path,"{\"version\":12,\"coins\":10000}");var session=new WorldSession(_path);var catalog=CommerceCatalog.Load();Assert.That(catalog.IsValid,Is.True);
            foreach(var item in catalog.Items){Assert.That(session.TryPurchaseItem(catalog,item.Id,2,"authored-"+item.Id),Is.True,item.Id+": "+session.LastError);Assert.That(session.Progress.GetItemCount(item.Id),Is.EqualTo(2));}
            session=new WorldSession(_path);foreach(var item in catalog.Items)Assert.That(session.Progress.GetItemCount(item.Id),Is.EqualTo(2));Assert.That(session.Progress.Coins,Is.EqualTo(10000-catalog.Items.Sum(item=>item.Price*2)));
        }
        [Test] public void AllTenIndependentBackgroundsAreConfigured()
        {
            var theme=CommerceUiTheme.Load();Assert.That(theme,Is.Not.Null);Assert.That(theme.Elements.Length,Is.EqualTo(10));Assert.That(theme.Elements.All(sprite=>sprite!=null),Is.True);Assert.That(theme.Elements.Distinct().Count(),Is.EqualTo(10));
        }
        [Test] public void MonsterDetailsHealthBarShowsTheActualInjuredFraction()
        {
            File.WriteAllText(_path,"{\"version\":11,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":10}]}");_session=new WorldSession(_path);
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");var home=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<HomeScreen>(true)).Single();
            var codex=home.GetComponentInChildren<MonsterCodexView>(true);Assert.That(codex.OpenDetail(_session,"leafkit","leafkit",null),Is.True);
            var data=new SerializedObject(codex);var fill=(RectTransform)data.FindProperty("_monsterHpFill").objectReferenceValue;
            Assert.That(fill.anchorMax.x,Is.EqualTo(10f/72f).Within(.001f),"The HP bar must reflect the injured companion.");codex.Close();
        }
        [TestCase("Home/Home")][TestCase("World Map/World Map")]
        public void EachSceneHeaderHasOneRealWalletAndFunctionalBagAndIdentityBindings(string path)
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/"+path+".unity");var host=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<CommerceHost>(true)).Single();
            foreach(var header in scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<CelestialHeader>(true)))
            {
                var fields=new SerializedObject(header);Assert.That(fields.FindProperty("_commerceHost").objectReferenceValue,Is.SameAs(host));Assert.That(fields.FindProperty("_bagButton").objectReferenceValue,Is.Not.Null);
                Assert.That(fields.FindProperty("_settingsButton").objectReferenceValue,Is.Not.Null,header.name);
                Assert.That(fields.FindProperty("_ownsSettingsAction").boolValue,Is.True,header.name+" must own its commerce settings action.");
                var crystal=(Text)fields.FindProperty("_crystalBalance").objectReferenceValue;Assert.That(crystal==null||!crystal.transform.parent.gameObject.activeSelf,Is.True);
            }
        }
        [Test] public void StarterHasNoVisibleBackControl()
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Starter Selection/Starter Selection.unity");var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();var back=(Button)new SerializedObject(screen).FindProperty("_backButton").objectReferenceValue;Assert.That(back==null||!back.gameObject.activeSelf,Is.True);
        }
        [Test] public void CodexKeepsAllEntriesInTwoColumnsWithMainSearchFilterAndBackHidden()
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");var codex=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();codex.Open(_session,"leafkit",null);codex.ApplyLayout();
            Assert.That(codex.ResultCount,Is.EqualTo(80));var cards=codex.GetComponentsInChildren<MonsterCodexCard>().ToArray();Assert.That(cards.Length,Is.EqualTo(80));
            var first=(RectTransform)cards[0].transform;var second=(RectTransform)cards[1].transform;var third=(RectTransform)cards[2].transform;
            Assert.That(second.anchoredPosition.x,Is.GreaterThan(first.anchoredPosition.x));Assert.That(second.anchoredPosition.y,Is.EqualTo(first.anchoredPosition.y));Assert.That(third.anchoredPosition.y,Is.LessThan(first.anchoredPosition.y));
            foreach(string field in new[]{"_close","_search","_clear","_filterToggle","_element","_discovery"})Assert.That(((Component)new SerializedObject(codex).FindProperty(field).objectReferenceValue).gameObject.activeSelf,Is.False,field);codex.Close();
        }
    }
}
