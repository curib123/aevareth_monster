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
        [SerializeField] private CommerceUiTheme _theme;
        [SerializeField] private CommerceCatalog _catalog;
        [SerializeField] private MonsterDefinition[] _monsters=Array.Empty<MonsterDefinition>();
        [SerializeField] private MapDefinition[] _maps=Array.Empty<MapDefinition>();
        [SerializeField] private HomeScreen _home;
        [SerializeField] private WorldMapScreen _worldMap;
        private RectTransform _overlay,_frame,_body,_identityPanel;
        private GameObject _header,_dock;
        private GameObject _returnFocus,_revealedFocus;
        private InventoryShopView _inventory;
        private SharedSettingsView _settings;
        private Text _coins;
        private Button _close;
        private WorldSession _session;
        private string _starter;
        private int _openedFrame=-1,_cancelFrame=-1,_lastCoins=int.MinValue;
        private Vector2 _lastSize;
        private Rect _lastSafe;
        private Vector2 _lastDisplay;
        private string _page;
        private WorldSession _previewSession;
        private JourneyProfile _previewProfile;
        public bool IsOpen => _overlay!=null&&_overlay.gameObject.activeSelf;
        public bool CoversInput => IsOpen||_cancelFrame==Time.frameCount;
        public InventoryShopView InventoryView => _inventory;
        public Transform NavigationRoot => IsOpen?_frame:null;
        public bool CanOpen => (!Application.isPlaying && _previewSession != null)||IsOpen||(_worldMap!=null?_worldMap.CanOpenCommerce:_home!=null?_home.CanOpenCommerce:false);
        public void OpenInventory() { if(!Prepare("Inventory"))return;_inventory=_body.gameObject.AddComponent<InventoryShopView>();_inventory.Open(_session,_starter,_monsters,_maps,_catalog,_theme,Changed); }
        public void OpenIdentity()
        {
            if(!Prepare("Identity"))return;var root=AppRoot.Instance;var profile=_previewProfile??(root!=null?root.SavedProfile:null);
            var face=CommerceUi.Surface("Saved Identity",_body,_theme,.045f,.11f,.955f,.88f);_identityPanel=face.rectTransform;FitIdentity();
            CommerceUi.Text("Profile Title",face.transform,"Player Profile",_theme,.07f,.86f,.80f,.98f,46,true).alignment=TextAnchor.MiddleLeft;
            CommerceUi.CloseButton("Close Identity",face.transform,_theme,.82f,.86f,.97f,.98f,Close);
            string name=profile!=null?(profile.HasCharacterDetails?profile.CharacterName:profile.CharacterId=="wayfarer"?"Wayfarer":"Wanderer"):"Adventurer";
            Sprite portrait=profile!=null&&profile.CharacterId=="wayfarer"?_theme.Wayfarer:_theme.Wanderer;
            var identity=CommerceUi.Rect("Saved Character",face.transform,.06f,.50f,.94f,.82f);
            Avatar(identity,portrait,.04f,.14f,.43f,.91f);
            CommerceUi.Text("Saved Name",identity,name,_theme,.49f,.50f,.96f,.88f,42,true).alignment=TextAnchor.MiddleLeft;
            string identityDetails=profile!=null&&profile.CharacterId=="wayfarer"?"Wayfarer":"Wanderer";
            if(profile!=null&&profile.CharacterAge>0)identityDetails+="\nAge "+profile.CharacterAge;
            CommerceUi.Text("Saved Identity Details",identity,identityDetails,_theme,.49f,.16f,.96f,.48f,40).alignment=TextAnchor.MiddleLeft;
            string savedStarter=profile!=null?profile.StarterId:_starter;
            MonsterDefinition first=null;foreach(var m in _monsters)if(m!=null&&m.Id==savedStarter){first=m;break;}
            var card=CommerceUi.Surface("Permanent First Bond",face.transform,_theme,.06f,.07f,.94f,.46f);
            CommerceUi.Art("Original First Bond Sprite",card.transform,first?.GetFrontForLevel(1),.035f,.12f,.46f,.90f);
            CommerceUi.Text("First Bond Label",card.transform,"First bond",_theme,.51f,.65f,.95f,.83f,38).alignment=TextAnchor.MiddleLeft;
            CommerceUi.Text("First Bond Name",card.transform,first?.DisplayName??"First bond",_theme,.51f,.31f,.95f,.65f,42,true).alignment=TextAnchor.MiddleLeft;
            FocusClose();
        }
        public void OpenSettings()
        {
            if(!Prepare("Settings"))return;
            _settings=_body.gameObject.AddComponent<SharedSettingsView>();_settings.Open(_theme,Close,ReturnToTitle);FocusClose();
        }
        private bool Prepare(string page)
        {
            if(!CanOpen)return false;
            var app=AppRoot.Instance;if(_previewSession!=null&&!Application.isPlaying){_session=_previewSession;_starter=_previewProfile.StarterId;}else{if(app==null)return false;_session=app.World;_starter=app.Profile.StarterId;}
            if(_theme==null)_theme=CommerceUiTheme.Load();if(_catalog==null)_catalog=CommerceCatalog.Load();if(_theme==null||_catalog==null)return false;
            if(!IsOpen)
            {
                _returnFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
                _worldMap?.CommerceOpened();
            }
            if(_overlay==null)
            {
                _overlay=CommerceUi.Rect("Commerce Overlay",transform);var shade=_overlay.gameObject.AddComponent<Image>();shade.sprite=_theme.Terrace;shade.preserveAspect=false;shade.color=Color.white;
                _frame=CommerceUi.Rect("Commerce Portrait",_overlay);_frame.anchorMin=_frame.anchorMax=Vector2.one*.5f;_frame.pivot=Vector2.one*.5f;
                var art=CommerceUi.Art("Independent Commerce Terrace",_frame,_theme.Terrace,0,0,1,1);art.preserveAspect=false;
                BuildChrome();
            }
            _overlay.gameObject.SetActive(true);_overlay.SetAsLastSibling();_page=page;
            if(_body!=null){_body.gameObject.SetActive(false);if(Application.isPlaying)Destroy(_body.gameObject);else DestroyImmediate(_body.gameObject);}
            _body=CommerceUi.Rect("Commerce Page "+page,_frame);_body.SetSiblingIndex(1);
            _close.gameObject.SetActive(page=="Inventory");
            _header.SetActive(page=="Inventory");_dock.SetActive(page=="Inventory");
            _inventory=null;_settings=null;_identityPanel=null;_openedFrame=Time.frameCount;_lastCoins=int.MinValue;
            _revealedFocus=null;
            _home?.RefreshPresentationModalState();Fit();RefreshBalance();AevarethUiRuntime.PlayCue("sfx_ui_modal_open");return true;
        }
        private void BuildChrome()
        {
            var header=CommerceUi.Surface("Shared Commerce Header",_frame,_theme,0,.91f,1,1);
            _header=header.gameObject;
            var app=AppRoot.Instance;var profile=_previewProfile??(app!=null?app.SavedProfile:null);Sprite portrait=profile!=null&&profile.CharacterId=="wayfarer"?_theme.Wayfarer:_theme.Wanderer;
            var avatar=CommerceUi.Button("Commerce Avatar",header.transform,"",_theme,.015f,.04f,.18f,.96f,OpenIdentity,false);Avatar(avatar.transform,portrait,.03f,.03f,.97f,.97f);
            Unframe(avatar);
            var wallet=CommerceUi.Surface("Real Coin Wallet",header.transform,_theme,.23f,.22f,.62f,.80f);
            CommerceUi.Art("Coin",wallet.transform,_theme.Coin,.025f,.13f,.22f,.87f);_coins=CommerceUi.Text("Saved Coin Balance",wallet.transform,"",_theme,.22f,.1f,.95f,.9f,38);
            var bag=CommerceUi.Button("Commerce Bag",header.transform,"",_theme,.71f,.04f,.85f,.96f,OpenInventory,false);CommerceUi.Art("Bag Icon",bag.transform,_theme.Bag,.20f,.20f,.80f,.80f);
            var gear=CommerceUi.Button("Commerce Gear",header.transform,"",_theme,.85f,.04f,.99f,.96f,OpenSettings,false);CommerceUi.Art("Settings Icon",gear.transform,_theme.Gear,.20f,.20f,.80f,.80f);
            Unframe(bag);Unframe(gear);
            var dock=CommerceUi.Surface("Shared Three Destination Dock",_frame,_theme,0,0,1,.10f);
            _dock=dock.gameObject;
            string[] labels={"Home","Adventure","Codex"};
            for(int i=0;i<3;i++)
            {
                int index=i;var button=CommerceUi.Button("Commerce Dock "+labels[i],dock.transform,"",_theme,i/3f,.03f,(i+1)/3f,.97f,()=>Navigate(index),false);
                Unframe(button);var medallion=CommerceUi.Art("Destination Medallion",button.transform,_theme.Circle,.34f,.31f,.66f,.91f);medallion.color=CommerceUi.Ink;
                CommerceUi.Art("Destination Icon",button.transform,_theme.Dock[i],.39f,.42f,.61f,.80f).color=new Color(.96f,.89f,.68f);CommerceUi.Text("Destination",button.transform,labels[i],_theme,.02f,0,.98f,.32f,28,true);
            }
            _close=CommerceUi.CloseButton("Close Commerce",_frame,_theme,.90f,.915f,.985f,.99f,Close);
            // The close is in the content title band, leaving the one header wallet and gear readable.
            CommerceUi.PositionCloseButton(_close,.83f,.82f,.97f,.90f);
        }
        public static void Avatar(Transform parent,Sprite portrait,float left,float bottom,float right,float top)
        {
            // Fit inside a dedicated slot: a fitter on the regional rect itself would expand to its entire parent.
            if(portrait==null)return;var slot=CommerceUi.Rect("Adventurer Portrait Slot",parent,left,bottom,right,top);var mask=CommerceUi.Rect("Circular Adventurer Frame",slot);var aspect=mask.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=1;var circle=mask.gameObject.AddComponent<Image>();circle.sprite=CommerceUiTheme.Load()?.Circle;circle.color=CommerceUi.Gold;circle.raycastTarget=false;mask.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            var rect=CommerceUi.Rect("Saved Adventurer Head",mask,.045f,.045f,.955f,.955f);var raw=rect.gameObject.AddComponent<RawImage>();raw.texture=portrait.texture;raw.raycastTarget=false;
            bool wayfarer=portrait.name.ToLowerInvariant().Contains("wayfarer");Rect crop=wayfarer?new Rect(.465f,.793f,.305f,.2033f):new Rect(.350f,.793f,.305f,.2033f);Rect sr=portrait.rect;
            raw.uvRect=new Rect((sr.x+crop.x*sr.width)/portrait.texture.width,(sr.y+crop.y*sr.height)/portrait.texture.height,crop.width*sr.width/portrait.texture.width,crop.height*sr.height/portrait.texture.height);
        }
        public void Preview(WorldSession session,JourneyProfile profile,int page)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Preview is edit-mode only.");
            _previewSession=session;_previewProfile=profile;
            if(page==3)OpenIdentity();else if(page==4)OpenSettings();else{OpenInventory();if(page>0)_inventory.ShowShop(true);if(page==2)_inventory.ShowMonsters(true);}
        }
        public void ApplyLayout() => Fit();
        private void Navigate(int destination)
        {
            Close();_cancelFrame=-1;_worldMap?.CommerceNavigationReady();
            DismissOwnedPages();
            if(destination==0){if(_worldMap!=null)_worldMap.GoHomeFromGildedUi();else{foreach(var c in GetComponentsInChildren<MonsterCodexView>(true))c.Close();_home?.GetComponent<HomeHubScreen>()?.ShowHome();}}
            else if(destination==1){if(_worldMap!=null){foreach(var c in GetComponentsInChildren<MonsterCodexView>(true))c.Close();}else _home?.Explore();}
            else{if(_worldMap!=null)_worldMap.OpenCodex();else _home?.OpenCodex();}
        }
        private void DismissOwnedPages()
        {foreach(var training in GetComponentsInChildren<CompanionTrainingView>(true))training.Close();foreach(var codex in GetComponentsInChildren<MonsterCodexView>(true))codex.Close();foreach(var collection in GetComponentsInChildren<CompanionCollectionView>(true))collection.Close();}
        private void ReturnToTitle()
        { Close();_cancelFrame=-1;_worldMap?.CommerceNavigationReady();DismissOwnedPages();if(_home!=null)_home.ReturnToTitle();else GildedLoadingScreen.LoadSceneAsync(JourneyStartup.TitleScene,LoadSceneMode.Single); }
        public void Close()
        {
            if(!IsOpen)return;AevarethUiRuntime.PlayCue("sfx_ui_modal_close");_overlay.gameObject.SetActive(false);_cancelFrame=Time.frameCount;
            _home?.RefreshPresentationModalState();_worldMap?.CommerceClosed();
            if(_returnFocus!=null&&_returnFocus.activeInHierarchy&&EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(_returnFocus);
        }
        private void Changed()
        { RefreshBalance();_home?.RefreshParty();foreach(var h in GetComponentsInChildren<CelestialHeader>(true))h.RefreshBalances(); }
        private void RefreshBalance(){if(_coins!=null&&_session!=null&&_session.Progress.Coins!=_lastCoins){_lastCoins=_session.Progress.Coins;_coins.text=_lastCoins.ToString();}}
        private void Fit()
        {
            if(_overlay==null)return;var canvas=GetComponent<Canvas>();PortraitResponsiveLayout.GetDisplayBounds(canvas,out var display,out var safe);
            var metrics=PortraitResponsiveLayout.Calculate(_overlay.rect.size,display,safe);PortraitResponsiveLayout.ApplyRoot(_frame,metrics);
            _lastSize=_overlay.rect.size;_lastSafe=safe;_lastDisplay=display;
            _inventory?.ApplyLayout();
            FitIdentity();
            _revealedFocus=null;
        }
        private void FitIdentity()
        {
            if(_identityPanel==null||_frame==null)return;
            _identityPanel.anchorMin=_identityPanel.anchorMax=Vector2.one*.5f;
            _identityPanel.anchoredPosition=Vector2.zero;
            _identityPanel.sizeDelta=new Vector2(_frame.rect.width*.91f,Mathf.Min(1320f,_frame.rect.height*.77f));
        }
        private static void Unframe(Button button)
        {button.image.sprite=null;button.image.color=Color.clear;var border=button.transform.Find("Gilded Frame");if(border!=null)border.gameObject.SetActive(false);var colors=button.colors;colors.normalColor=Color.clear;colors.highlightedColor=colors.selectedColor=new Color(.12f,.35f,.36f,.13f);button.colors=colors;}
        private void FocusClose(){CommerceUi.Navigate(_frame);if(_close.IsActive())CommerceUi.Focus(_close);else foreach(var control in _body.GetComponentsInChildren<Selectable>())if(control.IsInteractable()){CommerceUi.Focus(control);break;}}
        private void LateUpdate()
        {
            if(!IsOpen)return;PortraitResponsiveLayout.GetDisplayBounds(GetComponent<Canvas>(),out var display,out var safe);if(_lastSize!=_overlay.rect.size||_lastSafe!=safe||_lastDisplay!=display)Fit();RefreshBalance();
            if(EventSystem.current==null)return;var input=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if(_openedFrame!=Time.frameCount&&input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame()){Cancel();return;}
            var focus=EventSystem.current.currentSelectedGameObject;if(focus==null||!focus.activeInHierarchy||!focus.transform.IsChildOf(_frame))FocusClose();
            else if(focus!=_revealedFocus)
            {
                // Reveal keyboard/controller movement once, allowing touch dragging and inertia between focus changes.
                _revealedFocus=focus;var scroll=focus.GetComponentInParent<ScrollRect>();if(scroll!=null)CommerceUi.Reveal(scroll,focus);
            }
        }
        private void Cancel(){if(_cancelFrame==Time.frameCount||_openedFrame==Time.frameCount)return;_cancelFrame=Time.frameCount;if(_settings!=null&&_settings.Back())return;if(_inventory!=null&&_inventory.CancelSelection())return;Close();}
        public void OnCancel(BaseEventData data){Cancel();data.Use();}
        private void OnDisable(){Close();}
    }
}
