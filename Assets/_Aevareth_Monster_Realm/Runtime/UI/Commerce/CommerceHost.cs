using System;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>One scene-local owner for commerce, identity and shared preferences; preserves the underlying journey.</summary>
    [DisallowMultipleComponent]
    public sealed class CommerceHost : MonoBehaviour, ICancelHandler
    {
        private const string DrawPage = "Draws";
        [SerializeField] private CommerceUiTheme _theme;
        [SerializeField] private CommerceCatalog _catalog;
        [SerializeField] private MonsterDefinition[] _monsters=Array.Empty<MonsterDefinition>();
        [SerializeField] private MapDefinition[] _maps=Array.Empty<MapDefinition>();
        [SerializeField] private HomeScreen _home;
        [SerializeField] private WorldMapScreen _worldMap;
        [SerializeField] private RectTransform _overlay,_frame;
        [SerializeField] private AdBannerSlot _adBanner;
        [SerializeField] private GameObject _header,_dock;
        [SerializeField] private Text _coins;
        /// <summary>Optional: the Crystal Wallet is authored alongside the Coin wallet once art exists. Null is safe; the balance simply stays hidden until then.</summary>
        [SerializeField] private Text _crystals;
        [SerializeField] private Button _close,_avatar,_bag,_shop,_gear;
        [SerializeField] private Button _homeDrawButton;
        [SerializeField] private GameObject _homeDrawBackdrop;
        private Image _commerceBackdrop;
        private bool _commerceBackdropEnabled;
        [SerializeField] private Button[] _destinations=Array.Empty<Button>();
        [SerializeField] private RawImage _adventurerHead;
        private RectTransform _body;
        [SerializeField] private RectTransform _identityPanel;
        [SerializeField] private Text _identityName,_identityDetails,_firstBondName;
        [SerializeField] private Image _firstBondArt;
        private MonsterArtworkSlot _firstBondSlot;
        [SerializeField] private RawImage _identityHead;
        [SerializeField] private Button _identityClose;
        private GameObject _returnFocus,_revealedFocus;
        [SerializeField] private InventoryShopView _inventory;
        [SerializeField] private WayfarerDrawView _drawHub;
        [SerializeField] private SharedSettingsView _settings;
        private bool _chromeBound;
        private WorldSession _session;
        private string _starter;
        private int _openedFrame=-1,_cancelFrame=-1;
        private AevarethRollingNumber _coinRoll,_crystalRoll;
        private Vector2 _lastSize;
        private Rect _lastSafe;
        private Vector2 _lastDisplay;
        private string _page;
        private WorldSession _previewSession;
        private JourneyProfile _previewProfile;
        public bool IsOpen => _overlay!=null&&_overlay.gameObject.activeSelf;
        /// <summary>The visible commerce page, or empty when closed.</summary>
        public string PageName => IsOpen&&_page!=null?_page:string.Empty;
        public bool AdDetailOpen => InventoryView != null && InventoryView.IsDetailOpen;
        internal bool IsDrawOpen => PageName == DrawPage;
        internal bool IsDrawDetailsOpen => IsDrawOpen && _drawHub != null && _drawHub.HasDetails;
        internal bool IsDrawResultOpen => IsDrawOpen && _drawHub != null && _drawHub.HasResult;
        public bool CoversInput => IsOpen||_cancelFrame==Time.frameCount;
        public InventoryShopView InventoryView => _page=="Shop"&&_inventory!=null&&_inventory.DedicatedShop!=null?_inventory.DedicatedShop:_inventory;
        public Transform NavigationRoot => !IsOpen ? null :
            (_page == DrawPage ? _drawHub?.ActiveModal : InventoryView?.ActiveModal) ?? _frame;
        public bool CanOpen => (!Application.isPlaying && _previewSession != null)||IsOpen||(_worldMap!=null?_worldMap.CanOpenCommerce:_home!=null?_home.CanOpenCommerce:false);
        public void OpenInventory() { if(!Prepare("Inventory"))return;_inventory.Open(_session,_starter,_monsters,_maps,_catalog,_theme,Changed); }
        public void OpenShop() { if (!Prepare("Shop")) return; InventoryView.Open(_session,_starter,_monsters,_maps,_catalog,_theme,Changed); InventoryView.ShowShop(true); }
        public void OpenDrawHub()
        {
            if (_drawHub == null || IsOpen && _page == DrawPage) return;
            if (_drawHub.UsesHomeModal && (IsOpen || _home == null || !_home.CanOpenPresentationSettings)) return;
            if (!Prepare(DrawPage)) return;
            if (_drawHub.UsesHomeModal && _homeDrawButton != null) _returnFocus = _homeDrawButton.gameObject;
            _drawHub.Open(_session, _starter, _maps, _monsters, _catalog, _theme, ReturnFromDrawHub, Changed);
        }
        private void ReturnFromDrawHub()
        {
            if (_drawHub.UsesHomeModal) { AevarethCardEntrance.Dismiss(_drawHub, Close); return; }
            OpenShop();
            CommerceUi.Focus(_drawHub.ShopEntry);
        }
        public void OpenIdentity()
        {
            if(!Prepare("Identity"))return;var root=AppRoot.Instance;var profile=_previewProfile??(root!=null?root.SavedProfile:null);
            FitIdentity();
            string name=profile!=null?(profile.HasCharacterDetails?profile.CharacterName:profile.CharacterId=="wayfarer"?"Wayfarer":"Wanderer"):"Adventurer";
            Sprite portrait=profile!=null&&profile.CharacterId=="wayfarer"?_theme.Wayfarer:_theme.Wanderer;
            SetAvatarPortrait(_identityHead,portrait);_identityName.text=name;
            string identityDetails=profile!=null&&profile.CharacterId=="wayfarer"?"Wayfarer":"Wanderer";
            if(profile!=null&&profile.CharacterAge>0)identityDetails+="\nAge "+profile.CharacterAge;
            _identityDetails.text=identityDetails;
            string savedStarter=profile!=null?profile.StarterId:_starter;
            MonsterDefinition first=null;foreach(var m in _monsters)if(m!=null&&m.Id==savedStarter){first=m;break;}
            _firstBondArt.sprite=first!=null?first.GetFrontForStage(_session.Progress.GetMonsterStage(first)):null;_firstBondArt.enabled=_firstBondArt.sprite!=null;
            FitFirstBond();
            _firstBondName.text=first?.DisplayName??"First bond";
            FocusClose();
        }
        public void OpenSettings()
        {
            if(!Prepare("Settings"))return;
            _settings.Open(_theme,Close,ReturnToTitle,ReplayHomeTutorial,ReplayOpening);FocusClose();
        }
        private FirstJourneyFlow _openingReplay;

        private void ReplayOpening()
        {
            if (_openingReplay != null) return;
            var profile = AppRoot.Instance?.SavedProfile;
            if (profile == null || !profile.IsComplete) return;
            _openingReplay = FirstJourneyFlow.CreateOverlay();
            if (_openingReplay == null) return;
            Sprite hero = profile.CharacterId == "wayfarer" ? _theme.Wayfarer : _theme.Wanderer;
            var starter = Array.Find(_monsters, monster => monster != null && monster.Id == profile.StarterId);
            var overlay = _openingReplay;
            overlay.Introduction.Play(() =>
            {
                Destroy(overlay.gameObject);
                if (_openingReplay == overlay) _openingReplay = null;
                _cancelFrame = Time.frameCount;
                if (IsOpen) _settings.FocusOpeningReplay();
            }, () => isActiveAndEnabled && !GildedLoadingScreen.IsVisible, hero, starter?.GetFrontForStage(1));
        }
        /// <summary>Settings &gt; Help &gt; Replay Home Tutorial: Home replays in place, other screens return Home first.</summary>
        private void ReplayHomeTutorial()
        {
            Close();_cancelFrame=-1;
            if(HomeTutorialLauncher.RequestReplay())return;
            // Not on Home: leave a one-shot request that the Home tutorial controller consumes after the scene loads.
            HomeTutorialLauncher.ReplayPending=true;
            DismissOwnedPages();_worldMap?.CommerceNavigationReady();
            if(_worldMap!=null)_worldMap.GoHomeFromGildedUi();else HomeTutorialLauncher.ReplayPending=false;
        }
        private bool Prepare(string page)
        {
            if(!CanOpen)return false;
            if(IsOpen && _page!=page)InventoryView?.ClosePresentation();
            var app=AppRoot.Instance;if(_previewSession!=null&&!Application.isPlaying){_session=_previewSession;_starter=_previewProfile.StarterId;}else{if(app==null)return false;_session=app.World;_starter=app.Profile.StarterId;}
            if(_theme==null)_theme=CommerceUiTheme.Load();if(_catalog==null)_catalog=CommerceCatalog.Load();if(_theme==null||_catalog==null)return false;
            if(!HasAuthoredShell())
            {Debug.LogError("Commerce requires its saved shell and control bindings. Author it in the isolated validation project.",this);return false;}
            BindChrome();
            var profile=_previewProfile??(app!=null?app.SavedProfile:null);
            SetAvatarPortrait(_adventurerHead,profile!=null&&profile.CharacterId=="wayfarer"?_theme.Wayfarer:_theme.Wanderer);
            if(!IsOpen)
            {
                _returnFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
                _worldMap?.CommerceOpened();
            }
            _overlay.gameObject.SetActive(true);_overlay.SetAsLastSibling();_page=page;
            _inventory.gameObject.SetActive(page=="Inventory" || page=="Shop"&&_inventory.DedicatedShop==null);if(_inventory.DedicatedShop!=null)_inventory.DedicatedShop.gameObject.SetActive(page=="Shop");_settings.gameObject.SetActive(page=="Settings");_identityPanel.gameObject.SetActive(page=="Identity");
            if (_drawHub != null) _drawHub.gameObject.SetActive(page == DrawPage);
            _body=(RectTransform)(page==DrawPage?_drawHub.transform:
                (page=="Inventory"||page=="Shop")?InventoryView.transform:page=="Settings"?_settings.transform:_identityPanel);
            _close.gameObject.SetActive(page=="Inventory"&&!_inventory.UsesCleanInventory||page=="Shop"&&!InventoryView.UsesUnifiedShop);
            bool homeDraw = page == DrawPage && _drawHub.UsesHomeModal;
            bool showCommerceChrome = page == "Inventory" || page == "Shop" || page == DrawPage && !homeDraw;
            _header.SetActive(showCommerceChrome);_dock.SetActive(showCommerceChrome);
            SetHomeDrawBackdrop(homeDraw);
            _openedFrame=Time.frameCount;_coinRoll.Reset();_crystalRoll.Reset();
            _revealedFocus=null;
            _home?.RefreshPresentationModalState();Fit();RefreshBalance();AevarethUiRuntime.PlayCue("sfx_ui_modal_open");return true;
        }
        private bool HasAuthoredShell()
        {
            if(_overlay==null||_frame==null||_header==null||_dock==null||_coins==null||_close==null||_avatar==null||_bag==null||_gear==null||_adventurerHead==null||_destinations==null||_destinations.Length!=3||_inventory==null||_settings==null||_identityPanel==null||_identityClose==null||_identityName==null||_identityHead==null||_identityDetails==null||_firstBondArt==null||_firstBondName==null)return false;
            foreach(var button in _destinations)if(button==null)return false;
            return true;
        }
        private void OnEnable()=>BindChrome();
        private void BindChrome()
        {
            if(_chromeBound||!HasAuthoredShell())return;
            _avatar.onClick.AddListener(OpenIdentity);_bag.onClick.AddListener(OpenInventory);_gear.onClick.AddListener(OpenSettings);_close.onClick.AddListener(Close);
            if(_shop!=null)_shop.onClick.AddListener(OpenShop);
            if (_homeDrawButton != null) _homeDrawButton.onClick.AddListener(OpenDrawHub);
            if (_drawHub != null && !_drawHub.UsesHomeModal && _drawHub.ShopEntry != null) _drawHub.ShopEntry.onClick.AddListener(OpenDrawHub);
            _identityClose.onClick.AddListener(Close);
            _destinations[0].onClick.AddListener(NavigateHome);_destinations[1].onClick.AddListener(NavigateAdventure);_destinations[2].onClick.AddListener(NavigateCodex);_chromeBound=true;
        }
        private void UnbindChrome()
        {
            if(!_chromeBound)return;
            if(_identityClose!=null)_identityClose.onClick.RemoveListener(Close);
            if(_avatar!=null)_avatar.onClick.RemoveListener(OpenIdentity);if(_bag!=null)_bag.onClick.RemoveListener(OpenInventory);if(_gear!=null)_gear.onClick.RemoveListener(OpenSettings);if(_close!=null)_close.onClick.RemoveListener(Close);
            if(_shop!=null)_shop.onClick.RemoveListener(OpenShop);
            if (_homeDrawButton != null) _homeDrawButton.onClick.RemoveListener(OpenDrawHub);
            if (_drawHub != null && _drawHub.ShopEntry != null) _drawHub.ShopEntry.onClick.RemoveListener(OpenDrawHub);
            if(_destinations[0]!=null)_destinations[0].onClick.RemoveListener(NavigateHome);if(_destinations[1]!=null)_destinations[1].onClick.RemoveListener(NavigateAdventure);if(_destinations[2]!=null)_destinations[2].onClick.RemoveListener(NavigateCodex);_chromeBound=false;
        }
        private void NavigateHome()=>Navigate(0);
        private void NavigateAdventure()=>Navigate(1);
        private void NavigateCodex()=>Navigate(2);
#if UNITY_EDITOR
        public static void Avatar(Transform parent,Sprite portrait,float left,float bottom,float right,float top)
        {
            // Fit inside a dedicated slot: a fitter on the regional rect itself would expand to its entire parent.
            if(portrait==null)return;var slot=CommerceUi.Rect("Adventurer Portrait Slot",parent,left,bottom,right,top);var mask=CommerceUi.Rect("Circular Adventurer Frame",slot);var aspect=mask.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=1;var circle=mask.gameObject.AddComponent<Image>();circle.sprite=CommerceUiTheme.Load()?.Circle;circle.color=CommerceUi.Gold;circle.raycastTarget=false;mask.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            var rect=CommerceUi.Rect("Saved Adventurer Head",mask,.045f,.045f,.955f,.955f);var raw=rect.gameObject.AddComponent<RawImage>();raw.raycastTarget=false;SetAvatarPortrait(raw,portrait);
        }
#endif
        private static void SetAvatarPortrait(RawImage raw,Sprite portrait)
        {
            if(raw==null||portrait==null)return;raw.texture=portrait.texture;
            bool wayfarer=portrait.name.ToLowerInvariant().Contains("wayfarer");Rect crop=wayfarer?new Rect(.465f,.793f,.305f,.2033f):new Rect(.350f,.793f,.305f,.2033f);Rect sr=portrait.rect;
            raw.uvRect=new Rect((sr.x+crop.x*sr.width)/portrait.texture.width,(sr.y+crop.y*sr.height)/portrait.texture.height,crop.width*sr.width/portrait.texture.width,crop.height*sr.height/portrait.texture.height);
        }
        public void Preview(WorldSession session,JourneyProfile profile,int page)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Preview is edit-mode only.");
            _previewSession=session;_previewProfile=profile;
            if(page==3)OpenIdentity();else if(page==4)OpenSettings();else if (page==5) OpenDrawHub();else{if(page>0)OpenShop();else OpenInventory();if(page==2)InventoryView.ShowMonsters(true);}
        }
        public void ApplyLayout() => Fit();
        private void Navigate(int destination)
        {
            Close();_cancelFrame=-1;
            DismissOwnedPages();
            _worldMap?.CommerceNavigationReady();
            if(destination==0){if(_worldMap!=null)_worldMap.GoHomeFromGildedUi();else _home?.GetComponent<HomeHubScreen>()?.ShowHome();}
            else if(destination==1){if(_worldMap!=null)_worldMap.ShowWorldMap();else _home?.OpenWorldAtlas();}
            else{if(_worldMap!=null)_worldMap.OpenCodex();else _home?.OpenCodex();}
        }
        private void DismissOwnedPages()
        {foreach(var codex in GetComponentsInChildren<MonsterCodexView>(true))codex.Close();foreach(var collection in GetComponentsInChildren<CompanionCollectionView>(true))collection.Close();}
        private void ReturnToTitle()
        { Close();_cancelFrame=-1;_worldMap?.CommerceNavigationReady();DismissOwnedPages();if(_home!=null)_home.ReturnToTitle();else GildedLoadingScreen.LoadSceneAsync(JourneyStartup.TitleScene,LoadSceneMode.Single); }
        public void Close()
        {
            if(!IsOpen)return;InventoryView?.ClosePresentation();AevarethUiRuntime.PlayCue("sfx_ui_modal_close");_overlay.gameObject.SetActive(false);_cancelFrame=Time.frameCount;
            SetHomeDrawBackdrop(false);
            _home?.RefreshPresentationModalState();_worldMap?.CommerceClosed();
            if(_returnFocus!=null&&_returnFocus.activeInHierarchy&&EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(_returnFocus);
            if (_home != null && (_page == "Shop" || _page == "Inventory"))
                Aevareth.Core.Advertising.AdvertisingService.Instance?.QueueHomeTransition(Aevareth.Core.Advertising.AdTransition.MenuClosed);
        }
        private void SetHomeDrawBackdrop(bool shown)
        {
            if (_commerceBackdrop == null && _overlay != null)
            {
                _commerceBackdrop = _overlay.GetComponent<Image>();
                if (_commerceBackdrop != null) _commerceBackdropEnabled = _commerceBackdrop.enabled;
            }
            if (_commerceBackdrop != null) _commerceBackdrop.enabled = !shown && _commerceBackdropEnabled;
            if (_homeDrawBackdrop != null) _homeDrawBackdrop.SetActive(shown);
        }
        private void Changed()
        { RefreshBalance();_home?.RefreshParty();foreach(var h in GetComponentsInChildren<CelestialHeader>(true))h.RefreshBalances(); }
        private void RefreshBalance()
        {
            // Opening shows the saved balances at once; later spending and rewards roll toward the new totals.
            if(_session==null)return;
            _coinRoll.Show(_coins,_session.Progress.Coins);_crystalRoll.Show(_crystals,_session.Progress.Crystals);
        }
        private void Fit()
        {
            if(_overlay==null)return;var canvas=GetComponent<Canvas>();PortraitResponsiveLayout.GetDisplayBounds(canvas,out var display,out var safe);
            var metrics=PortraitResponsiveLayout.Calculate(_overlay.rect.size,display,safe);PortraitResponsiveLayout.ApplyRoot(_frame,metrics);
            if (_adBanner != null && _adBanner.ReservedPixels > 0 && _frame != null)
            {
                float reserve = _adBanner.ReservedPixels / Mathf.Max(.01f, canvas != null ? canvas.scaleFactor : 1f);
                _frame.sizeDelta -= new Vector2(0, reserve / Mathf.Max(.01f, _frame.localScale.y));
                _frame.anchoredPosition += new Vector2(0, reserve * .5f);
            }
            _lastSize=_overlay.rect.size;_lastSafe=safe;_lastDisplay=display;
            InventoryView?.ApplyLayout();
            FitIdentity();
            _revealedFocus=null;
        }
        private void FitIdentity()
        {
            if(_identityPanel==null||_frame==null)return;
            _identityPanel.anchorMin=_identityPanel.anchorMax=Vector2.one*.5f;
            _identityPanel.anchoredPosition=Vector2.zero;
            _identityPanel.sizeDelta=new Vector2(_frame.rect.width*.91f,Mathf.Min(1320f,_frame.rect.height*.77f));
            FitFirstBond();
        }
        private void FitFirstBond()
        {
            if (_firstBondArt == null || _firstBondArt.sprite == null) return;
            MonsterSilhouetteLayout.FitInRect(_firstBondArt, _firstBondArt.sprite, new Rect(0, 0, 1, 1),
                _firstBondSlot.Resolve(_firstBondArt.rectTransform), MonsterSizeContext.Identity);
        }
        private void FocusClose()
        {
            CommerceUi.Navigate(_frame);
            if(_close.IsActive()){CommerceUi.Focus(_close);return;}
            foreach(var control in _body.GetComponentsInChildren<Selectable>())if(control.IsInteractable()){CommerceUi.Focus(control);return;}
            foreach(var control in _frame.GetComponentsInChildren<Selectable>())if(control.IsInteractable()){CommerceUi.Focus(control);return;}
        }
        private void LateUpdate()
        {
            if(!IsOpen || _openingReplay!=null)return;PortraitResponsiveLayout.GetDisplayBounds(GetComponent<Canvas>(),out var display,out var safe);if(_lastSize!=_overlay.rect.size||_lastSafe!=safe||_lastDisplay!=display)Fit();RefreshBalance();
            if(EventSystem.current==null)return;var input=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if(_openedFrame!=Time.frameCount&&input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame()){Cancel();return;}
            var navigation = NavigationRoot;
            var focus=EventSystem.current.currentSelectedGameObject;if(focus==null||!focus.activeInHierarchy||!focus.transform.IsChildOf(navigation)){if(navigation!=_frame){CommerceUi.Navigate(navigation);foreach(var control in navigation.GetComponentsInChildren<Selectable>())if(control.IsInteractable()){CommerceUi.Focus(control);break;}}else FocusClose();}
            else if(focus!=_revealedFocus)
            {
                // Reveal keyboard/controller movement once, allowing touch dragging and inertia between focus changes.
                _revealedFocus=focus;var scroll=focus.GetComponentInParent<ScrollRect>();if(scroll!=null&&!CommerceUi.PointerIsPressed())CommerceUi.Reveal(scroll,focus);
            }
        }
        private void Cancel()
        {
            if (_cancelFrame == Time.frameCount || _openedFrame == Time.frameCount) return;
            _cancelFrame = Time.frameCount;
            if (_page == DrawPage)
            {
                if (!_drawHub.CancelResult()) ReturnFromDrawHub();
                return;
            }
            if (_page == "Settings" && _settings.Back()) return;
            if ((_page == "Inventory" || _page == "Shop") && InventoryView.CancelSelection()) return;
            Close();
        }
        public void OnCancel(BaseEventData data){Cancel();data.Use();}
        private void OnDisable()
        {
            if (_openingReplay != null) Destroy(_openingReplay.gameObject);
            _openingReplay = null;
            Close();
            UnbindChrome();
        }
    }
}
