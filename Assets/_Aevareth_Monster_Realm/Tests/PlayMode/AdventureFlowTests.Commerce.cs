using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static Button ActiveCommerceButton(string name)
        {var button=Resources.FindObjectsOfTypeAll<Button>().Single(b=>b.gameObject.activeInHierarchy&&b.name==name);Assert.That(button.interactable,Is.True,name+" is ready.");return button;}

        private IEnumerator ClickToDismiss(Button button)
        {
            yield return Click(button);
            yield return WaitFor(() => !button.gameObject.activeInHierarchy, button.name + " finishes closing.");
        }

        [UnityTest]
        public IEnumerator ReopenedWalletImmediatelyShowsTheCurrentBalance()
        {
            yield return LoadScene(HomePath);
            var world = AppRoot.Instance.World;
            var label = CurrentVisibleUi<Text>("Celestial Coin Balance");
            var header = label.GetComponentInParent<CelestialHeader>();
            Assert.That(label.text, Is.EqualTo(world.Progress.Coins.ToString()));
            header.gameObject.SetActive(false);
            Assert.That(world.TryClaimPeriodicReward(PeriodicRewardKind.Daily, "wallet-while-hidden"), Is.True, world.LastError);
            header.gameObject.SetActive(true);
            Assert.That(label.text, Is.EqualTo(world.Progress.Coins.ToString()), "The first visible frame shows the saved total.");
        }

        [UnityTest] public IEnumerator CommerceHomeBagPurchasesThenReopensSavedInventoryWithoutChangingIdentity()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();File.WriteAllText(WorldPath,"{\"version\":11,\"coins\":200}");yield return LoadScene(HomePath);
            var host=SceneComponent<CommerceHost>();string profile=File.ReadAllText(ProfilePath);var bag=ActiveCommerceButton("Celestial Inventory Bag");
            yield return Click(bag);Assert.That(host.IsOpen,Is.True);Assert.That(SceneComponent<HomeScreen>().IsCollectionOpen,Is.True);
            yield return Click(ActiveCommerceButton("Commerce Shop"));var item=CommerceCatalog.Load().Items.First();yield return Click(ActiveCommerceButton("CommerceItem_"+item.Id));yield return Click(ActiveCommerceButton("Increase Quantity"));
            int before=AppRoot.Instance.World.Progress.Coins;yield return Click(ActiveCommerceButton("Confirm Purchase"));Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(before));yield return Click(ActiveCommerceButton("Confirm Purchase"));
            Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(before-item.Price*2));Assert.That(AppRoot.Instance.World.Progress.GetItemCount(item.Id),Is.EqualTo(2));
            yield return WaitFor(() => host.InventoryView.ActiveModal == null, "The paid purchase returns to the catalog.");
            yield return UiAuditRecorder.Capture("commerce-home-confirmed-purchase");host.Close();yield return null;Assert.That(SceneComponent<HomeScreen>().IsCollectionOpen,Is.False);Assert.That(ActiveCommerceButton("ExploreButton").interactable,Is.True);
            yield return Click(bag);Assert.That(ActiveCommerceButton("CommerceItem_"+item.Id),Is.Not.Null);host.Close();yield return null;Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator PrismArtworkAndDescriptionsMatchTheCatalogInInventoryAndShop()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"coins\":2000}");
            var catalog=CommerceCatalog.Load();var prisms=catalog.Items.Where(item=>item.IsPrism).ToArray();
            Assert.That(prisms.Select(item => item.PrismElement), Is.EquivalentTo(Elements.All));
            var seed=new WorldSession(WorldPath);
            foreach(var item in prisms)
            {
                Assert.That(item.Icon,Is.Not.Null,item.Id);
                Assert.That(seed.TryPurchaseItem(catalog,item.Id,1,"prism-ui-"+item.Id),Is.True,seed.LastError);
            }
            yield return LoadScene(HomePath);var host=SceneComponent<CommerceHost>();host.OpenInventory();yield return null;
            var view=host.InventoryView;var world=AppRoot.Instance.World;int coins=world.Progress.Coins;
            foreach(bool shop in new[]{false,true})
            {
                if(shop)host.OpenShop();else host.OpenInventory();yield return null;view=host.InventoryView;
                foreach(var item in prisms)
                {
                    var card=view.GetComponentsInChildren<Button>().Single(button=>button.name=="CommerceItem_"+item.Id);
                    var art=card.transform.Find("Product Artwork").GetComponent<Image>();
                    Assert.That(art.isActiveAndEnabled,Is.True,item.Id);Assert.That(art.sprite,Is.SameAs(item.Icon),item.Id);
                    var legacy=card.GetComponentInChildren<PrismIconGraphic>(true);
                    Assert.That(legacy==null||!legacy.gameObject.activeSelf,Is.True,item.Id);
                    view.SelectItem(item);yield return null;
                    var detail=host.GetComponentsInChildren<Image>().Single(image=>image.name=="Detail Artwork");
                    Assert.That(detail.isActiveAndEnabled,Is.True,item.Id);Assert.That(detail.sprite,Is.SameAs(item.Icon),item.Id);
                    Assert.That(host.GetComponentsInChildren<Text>().Single(text=>text.name=="Detail Effect").text,Is.EqualTo(item.Description),item.Id);
                    Assert.That(world.Progress.GetItemCount(item.Id),Is.EqualTo(1));
                }
            }
            yield return Click(ActiveCommerceButton("Increase Quantity"));
            Assert.That(view.Quantity,Is.EqualTo(2));Assert.That(world.Progress.Coins,Is.EqualTo(coins));
            Assert.That(new WorldSession(WorldPath).Progress.Coins,Is.EqualTo(coins));host.Close();
        }
        [UnityTest] public IEnumerator CommerceIdentityAndSharedSettingsRestoreHomeFocusAndNeverRewriteProfile()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(HomePath);var host=SceneComponent<CommerceHost>();string profile=File.ReadAllText(ProfilePath);
            var header=Object.FindObjectsByType<CelestialHeader>().Single();var avatar=header.GetComponentsInChildren<RawImage>().Single().GetComponentInParent<Button>();yield return Click(avatar);
            Assert.That(host.IsOpen,Is.True);Assert.That(FindText("Saved Name").text,Is.EqualTo("Aelia"));var firstBond = SceneComponent<HomeScreen>().MonsterCatalog.Single(monster => monster.Id == "flampio");
            Assert.That(AppRoot.Instance.SavedProfile.StarterId, Is.EqualTo(firstBond.Id));
            Assert.That(FindText("First Bond Name").text, Is.EqualTo(firstBond.DisplayName));
            yield return UiAuditRecorder.Capture("commerce-read-only-identity");yield return PressCollectionKey(Key.Escape);yield return null;Assert.That(host.IsOpen,Is.False);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(avatar.gameObject));
            host.OpenSettings();yield return null;Assert.That(host.IsOpen,Is.True);yield return Click(ActiveCommerceButton("How to Play"));Assert.That(Resources.FindObjectsOfTypeAll<Text>().Single(text=>text.gameObject.activeInHierarchy&&text.name=="Settings Title").text,Is.EqualTo("How to Play"));yield return PressCollectionKey(Key.Escape);yield return null;Assert.That(Resources.FindObjectsOfTypeAll<Text>().Single(text=>text.gameObject.activeInHierarchy&&text.name=="Settings Title").text,Is.EqualTo("Settings"));yield return PressCollectionKey(Key.Escape);yield return null;Assert.That(host.IsOpen,Is.False);Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator CommerceInventoryInspectionAndMonsterPurchaseKeepPermanentFirstBondAndActiveSelection()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":1000,\"seenMonsterIds\":[\"leafkit\"],\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":10}]}");
            var seed=new WorldSession(WorldPath);Assert.That(seed.TryPurchaseItem(CommerceCatalog.Load(),ItemIds.VitalDraught,1,"native-heal-seed"),Is.True);yield return LoadScene(MapPath);
            var host=SceneComponent<CommerceHost>();var world=AppRoot.Instance.World;string profile=File.ReadAllText(ProfilePath);host.OpenInventory();yield return null;
            string saved=File.ReadAllText(WorldPath);
            yield return Click(ActiveCommerceButton("CommerceItem_"+ItemIds.VitalDraught));
            yield return ClickToDismiss(ActiveCommerceButton("Close Inventory Item"));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            var flampio=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Single(m=>m.Id=="flampio");Assert.That(world.Progress.GetMonsterHp(flampio),Is.EqualTo(10));
            Assert.That(world.Progress.GetItemCount(ItemIds.VitalDraught),Is.EqualTo(1));
            yield return Click(ActiveCommerceButton("Commerce Shop"));
            var offer=ActiveCommerceButton("ShopMonster_leafkit");EventSystem.current.SetSelectedGameObject(offer.gameObject);CommerceUi.Reveal(host.InventoryView.ListScroll,offer.gameObject);yield return null;yield return Click(offer);
            int coins=world.Progress.Coins;string active=world.Progress.ActiveMonsterId;yield return Click(ActiveCommerceButton("Confirm Purchase"));yield return Click(ActiveCommerceButton("Confirm Purchase"));
            Assert.That(world.Progress.Coins,Is.EqualTo(coins-250));Assert.That(world.Progress.GetMonsterLevel("leafkit"),Is.EqualTo(1));Assert.That(world.Progress.ActiveMonsterId,Is.EqualTo(active));Assert.That(world.GetOwnedMonsters("flampio",Resources.FindObjectsOfTypeAll<MonsterDefinition>()).Any(m=>m.Id=="leafkit"),Is.True);Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator AtlasCodexAndShopRestoreTheSameCameraAndKeepBothSavesUnchanged()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadScene(MapPath);
            var screen = CurrentMapScreen();
            var atlas = SceneComponent<WorldSelectionView>();
            var host = SceneComponent<CommerceHost>();
            Vector2 camera = atlas.Scroll.content.anchoredPosition;
            string world = File.ReadAllText(WorldPath), profile = File.ReadAllText(ProfilePath);
            yield return Click(FindButton("MonsterCodexButton"));
            var codex = SceneComponent<MonsterCodexView>();
            Assert.That(codex.IsOpen && screen.IsModalOpen, Is.True);
            Assert.That(codex.ResultCount, Is.EqualTo(PublicCodexCount));
            Assert.That(codex.GetComponentsInChildren<Button>().Any(button => button.name.EndsWith("Celestial Inventory Bag")), Is.False);
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !codex.IsOpen && !screen.IsModalOpen, "Close Codex before shopping from the Atlas.");
            Assert.That(Vector2.Distance(camera, atlas.Scroll.content.anchoredPosition), Is.LessThan(.1f));
            yield return Click(ActiveCommerceButton("Celestial Shop Button"));
            Assert.That(host.IsOpen && host.InventoryView.IsShop && !codex.IsOpen, Is.True);
            yield return UiAuditRecorder.Capture("commerce-atlas-shop");
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !host.IsOpen && !screen.IsModalOpen, "Close the Shop and restore the Atlas.");
            Assert.That(atlas.IsOpen, Is.True);
            Assert.That(Vector2.Distance(camera, atlas.Scroll.content.anchoredPosition), Is.LessThan(.1f));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(world));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator UnifiedShopModalBlocksHeaderAndCancelRestoresTheCatalog()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"coins\":2000}");yield return LoadScene(HomePath);
            var host=SceneComponent<CommerceHost>();host.OpenShop();yield return null;
            var view=host.InventoryView;Assert.That(view.UsesUnifiedShop,Is.True);
            Assert.That(view.ListScroll.content.GetComponentsInChildren<Button>().Any(button=>button.name.StartsWith("ShopMonster_")),Is.True);
            Assert.That(view.GetComponentsInChildren<Button>().Any(button=>button.name=="Shop Items Tab"||button.name=="Shop Monsters Tab"),Is.False);
            var item=CommerceCatalog.Load().Items.Last();var tile=ActiveCommerceButton("CommerceItem_"+item.Id);
            CommerceUi.Reveal(view.ListScroll,tile.gameObject);yield return null;float scroll=view.ListScroll.content.anchoredPosition.y;
            string saved=File.ReadAllText(WorldPath);yield return Click(tile);Assert.That(view.ActiveShopModal,Is.Not.Null);
            // Newly enabled graphics receive their raycast depth during the next canvas render.
            yield return null;
            Canvas.ForceUpdateCanvases();
            AssertShopModalNavigation(view.ActiveShopModal);
            var bag=host.GetComponentsInChildren<Button>().Single(button=>button.name=="Commerce Bag");
            var canvas=bag.GetComponentInParent<Canvas>();var rect=(RectTransform)bag.transform;
            var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,rect.TransformPoint(rect.rect.center))};
            var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
            var blocker=view.ActiveShopModal.GetComponent<Image>();
            string diagnostic=" target="+blocker.raycastTarget+" depth="+blocker.depth+" cull="+blocker.canvasRenderer.cull+" contains="+RectTransformUtility.RectangleContainsScreenPoint(blocker.rectTransform,pointer.position,canvas.worldCamera)+" filter="+blocker.Raycast(pointer.position,canvas.worldCamera)+" groups="+string.Join(",",blocker.GetComponentsInParent<CanvasGroup>(true).Select(group=>group.name+":"+group.blocksRaycasts));
            Assert.That(hits.Count,Is.GreaterThan(0));Assert.That(hits[0].gameObject.transform==view.ActiveShopModal||hits[0].gameObject.transform.IsChildOf(view.ActiveShopModal),Is.True,"The purchase overlay blocks the header. Hits: "+string.Join(", ",hits.Take(6).Select(hit=>hit.gameObject.name))+diagnostic);
            yield return Click(ActiveCommerceButton("Increase Quantity"));AssertShopModalNavigation(view.ActiveShopModal);yield return Click(ActiveCommerceButton("Confirm Purchase"));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));yield return ClickToDismiss(ActiveCommerceButton("Cancel Purchase"));
            Assert.That(view.ActiveShopModal,Is.Null);Assert.That(view.ListScroll.content.anchoredPosition.y,Is.EqualTo(scroll).Within(1f));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(tile.gameObject));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));

            yield return Click(tile);
            var confirm = ActiveCommerceButton("Confirm Purchase");
            yield return Click(confirm);
            var card = confirm.GetComponentInParent<AevarethCardEntrance>();
            yield return WaitFor(() => !card.IsPlaying, "The purchase sheet finishes its entrance.");
            Assert.That(view.CancelSelection(), Is.True);
            Assert.That(confirm.IsInteractable(), Is.False, "The closing sheet immediately locks its controls.");
            Assert.That(view.CancelSelection(), Is.True, "Repeated Back stays with the closing sheet.");
            yield return null;
            confirm.onClick.Invoke();
            yield return WaitFor(() => view.ActiveShopModal == null, "The purchase sheet finishes closing.");
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved), "A delayed submit cannot spend after Cancel.");
            Assert.That(host.IsOpen, Is.True);
            host.Close();host.OpenShop();yield return null;Assert.That(host.InventoryView,Is.SameAs(view));Assert.That(view.ActiveShopModal,Is.Null);
        }

        [UnityTest] public IEnumerator CleanInventoryIsReadOnlyAndKeepsModalNavigation()
        {
            File.WriteAllText(WorldPath,"{\"version\":15,\"coins\":10000,\"crystals\":100,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":10}]}");
            yield return LoadScene(HomePath);var host=SceneComponent<CommerceHost>();host.OpenInventory();yield return null;yield return null;
            var view=host.InventoryView;Assert.That(view.UsesCleanInventory,Is.True);
            Assert.That(view.ListScroll.content.GetComponentsInChildren<Button>(),Is.Empty);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.Not.Null);
            Assert.That(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(host.NavigationRoot),Is.True,"An empty bag still has usable header/dock navigation.");
            Assert.That(host.transform.Find("Commerce Overlay").GetComponentsInChildren<GameCloseButtonGraphic>(),Is.Empty);
            var world=AppRoot.Instance.World;var catalog=CommerceCatalog.Load();
            var heal=catalog.FindItem(ItemIds.VitalDraught);
            foreach(var item in catalog.Items)Assert.That(world.TryPurchaseItem(catalog,item.Id,item==heal?3:2,"inventory-style-"+item.Id),Is.True,world.LastError);
            string saved=File.ReadAllText(WorldPath);
            host.OpenInventory();yield return null;
            var alphabetical = catalog.Items.OrderBy(item => item.DisplayName, System.StringComparer.OrdinalIgnoreCase).ToArray();
            string[] Tiles() => view.ListScroll.content.GetComponentsInChildren<Button>().Select(button => button.name).ToArray();
            Assert.That(Tiles(), Is.EqualTo(alphabetical.Select(item => "CommerceItem_" + item.Id)));
            yield return Click(ActiveCommerceButton("Inventory Sort"));
            Assert.That(Tiles(), Is.EqualTo(alphabetical.OrderByDescending(item => world.Progress.GetItemCount(item.Id))
                .Select(item => "CommerceItem_" + item.Id)));
            foreach(var item in new[]{heal,catalog.Items.First(item=>item.IsPrism)})
            {
                var tile = ActiveCommerceButton("CommerceItem_" + item.Id);
                EventSystem.current.SetSelectedGameObject(tile.gameObject);
                CommerceUi.Reveal(view.ListScroll, tile.gameObject);
                yield return null;
                yield return Click(tile);yield return null;
                var modal=view.ActiveModal;Assert.That(modal,Is.Not.Null);AssertShopModalNavigation(modal);
                int count=item==heal?3:2;
                Assert.That(modal.GetComponentsInChildren<Text>().Single(text=>text.name=="Owned Count").text,Is.EqualTo(count.ToString()));
                var actions=modal.GetComponentsInChildren<Button>().Where(button=>button.IsInteractable()).ToArray();
                var expectedActions = item.IsPrism ? new[] { "Close Inventory Item" } :
                    new[] { "Choose Item Target", "Close Inventory Item" };
                Assert.That(actions.Select(button => button.name), Is.EquivalentTo(expectedActions));
                Assert.That(modal.GetComponentsInChildren<Image>().Any(image=>image.name=="Detail Artwork"),Is.True);
                yield return ClickToDismiss(ActiveCommerceButton("Close Inventory Item"));Assert.That(view.ActiveModal,Is.Null);
                Assert.That(world.Progress.GetItemCount(item.Id),Is.EqualTo(count));
                Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(item.Id),Is.EqualTo(count));
            }
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            var monster=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Single(item=>item.Id=="flampio");Assert.That(world.Progress.GetMonsterHp(monster),Is.EqualTo(10));
            host.Close();host.OpenInventory();yield return null;Assert.That(host.InventoryView,Is.SameAs(view));Assert.That(view.ActiveModal,Is.Null);
        }

        private static void AssertShopModalNavigation(Transform modal)
        {
            foreach(var control in modal.GetComponentsInChildren<Selectable>().Where(control=>control.IsInteractable()))
            {
                var navigation=control.navigation;Assert.That(navigation.mode,Is.EqualTo(Navigation.Mode.Explicit),control.name);
                foreach(var target in new[]{navigation.selectOnUp,navigation.selectOnDown,navigation.selectOnLeft,navigation.selectOnRight})
                    Assert.That(target==null||target.transform.IsChildOf(modal),Is.True,"Directional navigation stays in the purchase modal.");
            }
        }

        [UnityTest] public IEnumerator WayfarerSettingsControlsKeepTheirPreferenceActions()
        {
            yield return LoadScene(HomePath);
            var host=SceneComponent<CommerceHost>();host.OpenSettings();yield return null;
            var view=host.GetComponentsInChildren<SharedSettingsView>(true).Single();
            var toggle=view.GetComponentsInChildren<Toggle>().Single(item=>item.name=="Mute all sound");
            var slider=view.GetComponentsInChildren<Slider>().Single(item=>item.name=="Music Volume Slider");
            bool previousMute=AevarethUiPreferences.Muted;float previousVolume=AevarethUiPreferences.MusicVolume;
            try
            {
                toggle.isOn=!previousMute;
                Assert.That(AevarethUiPreferences.Muted,Is.EqualTo(!previousMute));
                slider.value=.37f;
                Assert.That(AevarethUiPreferences.MusicVolume,Is.EqualTo(.37f).Within(.01f));
                Assert.That(slider.handleRect.GetComponent<Image>().sprite.name,Is.EqualTo("wayfarer_medallion"));
                Assert.That(slider.transform.Find("Volume Track").GetComponent<Image>().sprite.name,Is.EqualTo("progress_track"));
            }
            finally { AevarethUiPreferences.Muted=previousMute;AevarethUiPreferences.MusicVolume=previousVolume;host.Close(); }
        }
    }
}
