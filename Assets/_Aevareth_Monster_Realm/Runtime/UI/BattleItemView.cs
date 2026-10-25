using System;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Lower drawer. The battle owner alone validates, commits and resolves accepted item turns.</summary>
    public sealed class BattleItemView : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private BattleScreen _owner;
        [SerializeField] private Button _launcher;
        [SerializeField] private RectTransform _content;
        [SerializeField] private CommerceUiTheme _theme;
        [SerializeField] private CommerceCatalog _catalog;
        private RectTransform _drawer,_detail;
        private Button _close;
        private Text _status;
        private ItemDefinition _selected;
        private int _openedFrame=-1,_usedFrame=-1;
        private WorldSession _previewSession;
        private BattleState _previewBattle;
        public bool IsOpen => _drawer!=null&&_drawer.gameObject.activeSelf;
        private void OnEnable(){_launcher?.onClick.AddListener(Open);}
        private void OnDisable(){_launcher?.onClick.RemoveListener(Open);Close();}
        public void Open()
        {
            if(_owner==null||(_previewSession==null&&!_owner.CanOpenItems)||IsOpen)return;
            if(_theme==null)_theme=CommerceUiTheme.Load();if(_catalog==null)_catalog=CommerceCatalog.Load();if(_theme==null||_catalog==null)return;
            if(_previewSession==null)_owner.SetItemMenuOpen(true);_openedFrame=Time.frameCount;_selected=null;
            if(_drawer==null)_drawer=CommerceUi.Rect("Battle Items Drawer",_content,0,0,1,.28f);else CommerceUi.Clear(_drawer);
            _drawer.gameObject.SetActive(true);_drawer.SetAsLastSibling();var face=CommerceUi.Surface("Battle Items Paper",_drawer,_theme);
            CommerceUi.Text("Battle Items Title",face.transform,"Items",_theme,.25f,.85f,.75f,.99f,36,true);
            _close=CommerceUi.Button("Close Battle Items",face.transform,"×",_theme,.90f,.86f,.985f,.99f,Close,false,40);
            int i=0;foreach(var item in _catalog.Items)
            {
                if(item==null)continue;var selected=item;float left=.025f+i*.245f;
                var button=CommerceUi.Button("BattleItem_"+item.Id,face.transform,"",_theme,left,.43f,left+.235f,.84f,()=>Select(selected),false);
                CommerceUi.Art("Item Icon",button.transform,item.Icon,.06f,.20f,.94f,.97f);
                int count=_previewSession!=null?_previewSession.Progress.GetItemCount(item.Id):AppRoot.Instance!=null?AppRoot.Instance.World.Progress.GetItemCount(item.Id):0;
                CommerceUi.Text("Item Quantity",button.transform,"×"+count,_theme,.62f,.16f,.96f,.36f,27);
                CommerceUi.Text("Item Name",button.transform,item.DisplayName,_theme,.02f,.01f,.98f,.23f,23,true);i++;
            }
            _detail=CommerceUi.Rect("Battle Item Detail",face.transform,.015f,.025f,.985f,.42f);
            _status=CommerceUi.Text("Battle Item Guidance",_detail,"Select an item. Uses your turn when accepted.",_theme,.08f,.15f,.92f,.85f,27);
            _owner.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();CommerceUi.Navigate(_drawer);CommerceUi.Focus(_close);
        }
        public void Select(ItemDefinition item)
        {
            if(!IsOpen||item==null)return;_selected=item;CommerceUi.Clear(_detail);var face=CommerceUi.Surface("Battle Selected Item",_detail,_theme);
            CommerceUi.Art("Selected Item Artwork",face.transform,item.Icon,.01f,.05f,.30f,.98f);
            CommerceUi.Text("Selected Item Name",face.transform,item.DisplayName,_theme,.30f,.65f,.98f,.98f,31,true);
            string target=item.Effect==ItemEffect.Capture||item.Effect==ItemEffect.Weaken?"enemy":"active companion";
            CommerceUi.Text("Selected Item Effect",face.transform,item.Description+"\nTarget: "+target+" · Uses your turn",_theme,.31f,.42f,.97f,.73f,24);
            string error=_previewSession!=null?(_previewSession.Progress.GetItemCount(item.Id)<=0?"No items remaining.":_previewBattle.ItemUseError(item)):_owner.ItemUseError(item);var use=CommerceUi.Button("Use Battle Item",face.transform,"Use on "+target,_theme,.37f,.025f,.96f,.40f,UseSelected,true,26);use.interactable=string.IsNullOrEmpty(error);use.gameObject.SetActive(use.interactable);
            if(!string.IsNullOrEmpty(error))CommerceUi.Text("Battle Item Rejection",face.transform,error,_theme,.30f,.025f,.99f,.40f,23);
            CommerceUi.Navigate(_drawer);if(use.interactable)CommerceUi.Focus(use);else CommerceUi.Focus(_close);
        }
        public void UseSelected()
        {
            if(_previewSession!=null||!IsOpen||_selected==null||_usedFrame==Time.frameCount)return;
            var item=_selected;if(!string.IsNullOrEmpty(_owner.ItemUseError(item))){Select(item);return;}
            _usedFrame=Time.frameCount;
            // Restores the battle owner's action gate before accepting the turn, per its bridge contract.
            Close();_owner.TryUseItem(item);
        }
        public void Preview(WorldSession session,BattleState battle)
        {if(Application.isPlaying)throw new InvalidOperationException("Preview is edit-mode only.");_previewSession=session;_previewBattle=battle;Open();}
        public void Close()
        {if(!IsOpen)return;_drawer.gameObject.SetActive(false);_owner.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();if(_previewSession==null)_owner?.SetItemMenuOpen(false);CommerceUi.Focus(_launcher);}
        private void LateUpdate()
        {
            if(_launcher!=null)_launcher.interactable=IsOpen||(_owner!=null&&_owner.CanOpenItems);
            if(!IsOpen||EventSystem.current==null)return;var input=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if(_openedFrame!=Time.frameCount&&input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame()){Close();return;}
            var focus=EventSystem.current.currentSelectedGameObject;if(focus==null||!focus.transform.IsChildOf(_drawer))CommerceUi.Focus(_close);
        }
        public void OnCancel(BaseEventData data){if(_openedFrame!=Time.frameCount)Close();data.Use();}
    }
}
