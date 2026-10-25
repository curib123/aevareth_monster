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
        private RectTransform _overlay,_frame,_body;
        private GameObject _returnFocus;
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
            var face=CommerceUi.Surface("Saved Identity",_body,_theme,.035f,.57f,.965f,.91f);
            string name=profile!=null?(profile.HasCharacterDetails?profile.CharacterName:profile.CharacterId=="wayfarer"?"Wayfarer":"Wanderer"):"Adventurer";
            CommerceUi.Text("Saved Name",face.transform,name,_theme,.12f,.79f,.88f,.98f,48,true);
            Sprite portrait=profile!=null&&profile.CharacterId=="wayfarer"?_theme.Wayfarer:_theme.Wanderer;
            Avatar(face.transform,portrait,.06f,.23f,.47f,.79f);
            CommerceUi.Text("Saved Identity Details",face.transform,"Saved adventurer\n"+(profile!=null&&profile.CharacterAge>0?"Age "+profile.CharacterAge:"Age —"),_theme,.06f,.08f,.47f,.27f,29);
            MonsterDefinition first=null;foreach(var m in _monsters)if(m!=null&&m.Id==_starter){first=m;break;}
            var card=CommerceUi.Surface("Permanent First Bond",face.transform,_theme,.51f,.16f,.94f,.77f);
            CommerceUi.Art("Original First Bond Sprite",card.transform,first?.GetFrontForLevel(1),.05f,.18f,.95f,.95f);
            CommerceUi.Text("First Bond Name",card.transform,first?.DisplayName??"First bond",_theme,.04f,.03f,.96f,.22f,32,true);
            CommerceUi.Text("Permanent Choice",face.transform,"Your choices are saved.",_theme,.2f,.005f,.8f,.10f,26);
            CommerceUi.Button("Close Identity",face.transform,"×",_theme,.89f,.87f,.98f,.98f,Close,false,36);FocusClose();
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
            _inventory=null;_settings=null;_openedFrame=Time.frameCount;_lastCoins=int.MinValue;
            _home?.RefreshPresentationModalState();Fit();RefreshBalance();return true;
        }
        private void BuildChrome()
        {
            var header=CommerceUi.Surface("Shared Commerce Header",_frame,_theme,0,.91f,1,1);
            var app=AppRoot.Instance;var profile=_previewProfile??(app!=null?app.Profile:null);Sprite portrait=profile!=null&&profile.CharacterId=="wayfarer"?_theme.Wayfarer:_theme.Wanderer;
            var avatar=CommerceUi.Button("Commerce Avatar",header.transform,"",_theme,.015f,.10f,.16f,.90f,OpenIdentity,false);Avatar(avatar.transform,portrait,.03f,.03f,.97f,.97f);
            Unframe(avatar);
            var wallet=CommerceUi.Surface("Real Coin Wallet",header.transform,_theme,.25f,.22f,.65f,.80f);
            CommerceUi.Art("Coin",wallet.transform,_theme.Coin,.025f,.13f,.22f,.87f);_coins=CommerceUi.Text("Saved Coin Balance",wallet.transform,"",_theme,.22f,.1f,.95f,.9f,38);
            var bag=CommerceUi.Button("Commerce Bag",header.transform,"",_theme,.72f,.18f,.82f,.82f,OpenInventory,false);CommerceUi.Art("Bag Icon",bag.transform,_theme.Bag,.16f,.12f,.84f,.88f);
            var gear=CommerceUi.Button("Commerce Gear",header.transform,"",_theme,.87f,.18f,.97f,.82f,OpenSettings,false);CommerceUi.Art("Settings Icon",gear.transform,_theme.Gear,.13f,.12f,.87f,.88f);
            Unframe(bag);Unframe(gear);
            var dock=CommerceUi.Surface("Shared Three Destination Dock",_frame,_theme,0,0,1,.10f);
            string[] labels={"Home","Adventure","Codex"};
            for(int i=0;i<3;i++)
            {
                int index=i;var button=CommerceUi.Button("Commerce Dock "+labels[i],dock.transform,"",_theme,i/3f,.03f,(i+1)/3f,.97f,()=>Navigate(index),false);
                Unframe(button);var medallion=CommerceUi.Art("Destination Medallion",button.transform,_theme.Circle,.34f,.31f,.66f,.91f);medallion.color=CommerceUi.Ink;
                CommerceUi.Art("Destination Icon",button.transform,_theme.Dock[i],.39f,.42f,.61f,.80f).color=new Color(.96f,.89f,.68f);CommerceUi.Text("Destination",button.transform,labels[i],_theme,.02f,0,.98f,.32f,28,true);
            }
            _close=CommerceUi.Button("Close Commerce",_frame,"×",_theme,.90f,.915f,.985f,.99f,Close,false,42);
            // The close is in the content title band, leaving the one header wallet and gear readable.
            CommerceUi.Region((RectTransform)_close.transform,.91f,.785f,.985f,.83f);
        }
        public static void Avatar(Transform parent,Sprite portrait,float left,float bottom,float right,float top)
        {
            if(portrait==null)return;var mask=CommerceUi.Rect("Circular Adventurer Frame",parent,left,bottom,right,top);var aspect=mask.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=1;var circle=mask.gameObject.AddComponent<Image>();circle.sprite=CommerceUiTheme.Load()?.Circle;circle.color=CommerceUi.Gold;circle.raycastTarget=false;mask.gameObject.AddComponent<Mask>().showMaskGraphic=true;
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
            if(!IsOpen)return;_overlay.gameObject.SetActive(false);_cancelFrame=Time.frameCount;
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
            // Child coordinates use the same 941 by 1672 reference as the approved art.
            Vector2 logical=metrics.LogicalSize;float scale=Mathf.Min(logical.x/941f,logical.y/1672f);_frame.sizeDelta=new Vector2(941,1672);_frame.localScale*=scale;
            _lastSize=_overlay.rect.size;_lastSafe=safe;_lastDisplay=display;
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
            else{CommerceUi.Reveal(_inventory?.ListScroll,focus);var scroll=focus.GetComponentInParent<ScrollRect>();if(scroll!=null)CommerceUi.Reveal(scroll,focus);}
        }
        private void Cancel(){if(_cancelFrame==Time.frameCount||_openedFrame==Time.frameCount)return;_cancelFrame=Time.frameCount;if(_settings!=null&&_settings.Back())return;if(_inventory!=null&&_inventory.CancelSelection())return;Close();}
        public void OnCancel(BaseEventData data){Cancel();data.Use();}
        private void OnDisable(){Close();}
    }
}
