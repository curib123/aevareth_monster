using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>Scrollable prism and regular-item sheets. Only the battle owner accepts and commits turns.</summary>
    public sealed class BattleItemView:MonoBehaviour,ICancelHandler
    {
        [SerializeField] private BattleScreen _owner;
        [SerializeField] private Button _launcher;
        [SerializeField] private RectTransform _content;
        [SerializeField] private CommerceUiTheme _theme;
        [SerializeField] private CommerceCatalog _catalog;
        private RectTransform _drawer,_detail,_products;
        private ScrollRect _scroll;
        private Button _close;
        private ItemDefinition _selected;
        private bool _prisms;
        private int _openedFrame=-1,_usedFrame=-1;
        private WorldSession _previewSession;
        private BattleState _previewBattle;
        private readonly List<Button> _buttons=new List<Button>();
        private GameObject _returnFocus,_revealedFocus;
        public bool IsOpen=>_drawer!=null&&_drawer.gameObject.activeSelf;
        public bool IsPrismSelection=>IsOpen&&_prisms;
        private void OnEnable(){_launcher?.onClick.AddListener(Open);}
        private void OnDisable(){_launcher?.onClick.RemoveListener(Open);Close();}
        public void Open()=>OpenPage(false);
        public void OpenPrisms()=>OpenPage(true);
        private void OpenPage(bool prisms)
        {
            if(_owner==null||(_previewSession==null&&!_owner.CanOpenItems)||IsOpen)return;
            if(_theme==null)_theme=CommerceUiTheme.Load();if(_catalog==null)_catalog=CommerceCatalog.Load();if(_theme==null||_catalog==null)return;
            _returnFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            _prisms=prisms;_selected=null;_openedFrame=Time.frameCount;_revealedFocus=null;
            if(_previewSession==null)_owner.SetItemMenuOpen(true);
            if(_drawer==null)_drawer=CommerceUi.Rect("Battle Items Drawer",_content,0,0,1,.52f);else CommerceUi.Clear(_drawer);
            _drawer.gameObject.SetActive(true);_drawer.SetAsLastSibling();_buttons.Clear();
            var face=CommerceUi.Surface("Battle Items Paper",_drawer,_theme);
            CommerceUi.Text("Battle Items Title",face.transform,prisms?"Capture Prisms":"Battle Items",_theme,.05f,.87f,.75f,.99f,39,true);
            _close=CommerceUi.CloseButton("Close Battle Items",face.transform,_theme,.85f,.86f,.99f,.995f,Close);
            _scroll=CommerceUi.Scroll("Battle Item Products",face.transform,.025f,.34f,.975f,.86f,out _products);
            int index=0;foreach(var item in _catalog.Items)
            {
                if(item==null||item.IsPrism!=prisms||item.Id==ItemIds.CaptureSigil)continue;
                var selected=item;var button=CommerceUi.Button("BattleItem_"+item.Id,_products,"",_theme,0,0,1,1,()=>Select(selected),false);
                CommerceUi.GridCell((RectTransform)button.transform,index++,2,486,164,16);
                if(item.IsPrism)PrismIconGraphic.Create(button.transform,item,.02f,.16f,.31f,.94f);else CommerceUi.Art("Item Icon",button.transform,item.Icon,.02f,.16f,.31f,.94f);
                CommerceUi.Text("Item Name",button.transform,item.DisplayName,_theme,.32f,.44f,.98f,.94f,29,true);
                CommerceUi.Text("Item Quantity",button.transform,"Owned: "+Count(item),_theme,.32f,.05f,.98f,.43f,27);_buttons.Add(button);
            }
            _products.sizeDelta=new Vector2(0,Mathf.Max(164,Mathf.CeilToInt(index/2f)*180-16));
            _detail=CommerceUi.Rect("Battle Item Detail",face.transform,.02f,.025f,.98f,.33f);
            CommerceUi.Text("Battle Item Guidance",_detail,prisms?"Choose any Prism for this wild monster. Each accepted attempt uses one Prism and your turn.":"Choose an item. Accepted use takes one turn.",_theme,.04f,.12f,.96f,.91f,28);
            _owner.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();Navigate();CommerceUi.Focus(_buttons.Count>0?_buttons[0]:_close);AevarethUiRuntime.PlayCue("sfx_ui_modal_open");
            _revealedFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
        }
        private int Count(ItemDefinition item)=>_previewSession!=null?_previewSession.Progress.GetItemCount(item.Id):AppRoot.Instance!=null?AppRoot.Instance.World.Progress.GetItemCount(item.Id):0;
        public void Select(ItemDefinition item)
        {
            if(!IsOpen||item==null||item.IsPrism!=_prisms)return;_selected=item;CommerceUi.Clear(_detail);
            var face=CommerceUi.Surface("Battle Selected Item",_detail,_theme);
            if(item.IsPrism)PrismIconGraphic.Create(face.transform,item,.01f,.13f,.23f,.96f);else CommerceUi.Art("Selected Item Artwork",face.transform,item.Icon,.01f,.13f,.23f,.96f);
            CommerceUi.Text("Selected Item Name",face.transform,item.DisplayName+" · "+Count(item)+" remaining",_theme,.24f,.70f,.98f,.98f,30,true);
            string target=item.Effect==ItemEffect.Capture||item.Effect==ItemEffect.Weaken?"enemy":"active companion";
            string effect=item.IsPrism?Mathf.RoundToInt((float)(_previewSession!=null?_previewBattle.PrismChance(item.PrismElement):_owner.PrismCaptureChance(item))*100f)+"% capture chance · Works on every legal wild":item.Description;
            CommerceUi.Text("Selected Item Effect",face.transform,effect,_theme,.24f,.36f,.98f,.73f,26);
            string error=_previewSession!=null?(Count(item)<=0?"No items remaining.":_previewBattle.ItemUseError(item)):_owner.ItemUseError(item);
            var use=CommerceUi.Button("Use Battle Item",face.transform,item.IsPrism?"Use this Prism":"Use on "+target,_theme,.26f,.02f,.98f,.36f,UseSelected,true,29);
            use.interactable=string.IsNullOrEmpty(error);use.gameObject.SetActive(use.interactable);
            if(!string.IsNullOrEmpty(error))CommerceUi.Text("Battle Item Rejection",face.transform,error,_theme,.24f,.015f,.98f,.36f,25);
            Navigate();CommerceUi.Focus(use.interactable?use:_close);
        }
        public void UseSelected()
        {
            if(_previewSession!=null||!IsOpen||_selected==null||_usedFrame==Time.frameCount)return;
            var item=_selected;if(!string.IsNullOrEmpty(_owner.ItemUseError(item))){Select(item);return;}
            _usedFrame=Time.frameCount;Close();
            // Failure stays retryable and the owner exposes the authoritative save/availability message.
            if(!_owner.TryUseItem(item)){OpenPage(item.IsPrism);Select(item);}
        }
        public void Preview(WorldSession session,BattleState battle)
        {if(Application.isPlaying)throw new InvalidOperationException("Preview is edit-mode only.");_previewSession=session;_previewBattle=battle;Open();}
        public void PreviewPrisms(WorldSession session,BattleState battle)
        {if(Application.isPlaying)throw new InvalidOperationException("Preview is edit-mode only.");_previewSession=session;_previewBattle=battle;OpenPrisms();}
        public void Close()
        {
            if(!IsOpen)return;AevarethUiRuntime.PlayCue("sfx_ui_modal_close");_drawer.gameObject.SetActive(false);_owner.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();
            if(_previewSession==null)_owner.SetItemMenuOpen(false);
            if(EventSystem.current!=null&&_returnFocus!=null&&_returnFocus.activeInHierarchy)EventSystem.current.SetSelectedGameObject(_returnFocus);else CommerceUi.Focus(_launcher);
        }
        private void Navigate()
        {
            CommerceUi.Navigate(_drawer);
            for(int i=0;i<_buttons.Count;i++)
            {
                var b=_buttons[i];int left=i%2==1?i-1:i,right=i%2==0&&i+1<_buttons.Count?i+1:i;
                b.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=_buttons[left],selectOnRight=_buttons[right],selectOnUp=i>=2?_buttons[i-2]:_close,selectOnDown=i+2<_buttons.Count?_buttons[i+2]:_detail.GetComponentInChildren<Button>()??_close};
            }
            var nav=_close.navigation;nav.selectOnDown=_buttons.Count>0?_buttons[0]:null;_close.navigation=nav;
        }
        private void LateUpdate()
        {
            if(_launcher!=null)_launcher.interactable=IsOpen||(_owner!=null&&_owner.CanOpenItems);
            if(!IsOpen||EventSystem.current==null)return;
            var input=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if(_openedFrame!=Time.frameCount&&input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame()){Close();return;}
            var focus=EventSystem.current.currentSelectedGameObject;
            if(focus==null||!focus.activeInHierarchy||!focus.transform.IsChildOf(_drawer))CommerceUi.Focus(_close);
            else if(focus!=_revealedFocus){_revealedFocus=focus;CommerceUi.Reveal(_scroll,focus);}
        }
        public void OnCancel(BaseEventData data){if(_openedFrame!=Time.frameCount)Close();data.Use();}
    }
}
