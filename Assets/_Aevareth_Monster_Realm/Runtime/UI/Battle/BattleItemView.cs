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
    /// <summary>Scrollable battle-item sheet. Only the battle owner accepts and commits turns.</summary>
    public sealed class BattleItemView:MonoBehaviour,ICancelHandler
    {
        [SerializeField] private BattleScreen _owner;
        [SerializeField] private Button _launcher;
        [SerializeField] private RectTransform _content;
        [SerializeField] private CommerceUiTheme _theme;
        [SerializeField] private CommerceCatalog _catalog;
        [SerializeField] private RectTransform _drawer,_detail,_products;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private Button _close;
        [SerializeField] private Button _productTemplate,_use;
        [SerializeField] private Text _title,_guidance,_selectedName,_selectedEffect,_rejection;
        [SerializeField] private Image _selectedIcon;
        [SerializeField] private PrismIconGraphic _selectedPrism;
        [SerializeField] private GameObject _selection;
        [SerializeField,Min(1)] private int _productColumns=2;
        [SerializeField,Min(1f)] private float _productWidth=486,_productHeight=164;
        [SerializeField,Min(0f)] private float _productGap=16;
        private readonly List<Button> _pool=new List<Button>();
        private ItemDefinition _selected;
        private int _openedFrame=-1,_usedFrame=-1;
        private WorldSession _previewSession;
        private BattleState _previewBattle;
        private readonly List<Button> _buttons=new List<Button>();
        private GameObject _returnFocus,_revealedFocus;
        public bool IsOpen=>_drawer!=null&&_drawer.gameObject.activeSelf;
        public bool IsPrismSelection=>IsOpen&&_selected!=null&&_selected.IsPrism;
        /// <summary>The item whose details are shown, or null (read-only access for lessons).</summary>
        public ItemDefinition SelectedItem=>IsOpen?_selected:null;
        public Button UseButton=>IsOpen&&_use!=null&&_use.gameObject.activeInHierarchy?_use:null;
        public Button CloseButton=>IsOpen?_close:null;
        /// <summary>Scrolls an item row into view, as keyboard focus does (used before a lesson highlights it).</summary>
        public void Reveal(Button row){if(IsOpen&&row!=null&&_scroll!=null&&row.transform.IsChildOf(_products))CommerceUi.Reveal(_scroll,row.gameObject);}
        /// <summary>The visible row for an item id, or null when the drawer is closed.</summary>
        public Button RowFor(string itemId)
        {
            if(!IsOpen||string.IsNullOrEmpty(itemId))return null;
            foreach(var row in _buttons)if(row!=null&&row.gameObject.activeInHierarchy&&row.name=="BattleItem_"+itemId)return row;
            return null;
        }
        private void OnEnable(){_launcher?.onClick.AddListener(Open);}
        private void OnDisable(){_launcher?.onClick.RemoveListener(Open);Close();}
        public void OpenPrisms()=>Open();
        public void Open()
        {
            if(_owner==null||(_previewSession==null&&!_owner.CanOpenItems)||IsOpen)return;
            if(_theme==null)_theme=CommerceUiTheme.Load();if(_catalog==null)_catalog=CommerceCatalog.Load();if(_theme==null||_catalog==null)return;
            _returnFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            _selected=null;_openedFrame=Time.frameCount;_revealedFocus=null;
            if(_previewSession==null)_owner.SetItemMenuOpen(true);
            if(_drawer==null || _productTemplate==null)
            {
#if UNITY_EDITOR
                if(!Application.isPlaying)Author();
#endif
                if(_drawer==null || _productTemplate==null){Debug.LogError("Battle items require their authored drawer.",this);if(_previewSession==null)_owner.SetItemMenuOpen(false);return;}
            }
            _drawer.gameObject.SetActive(true);_drawer.SetAsLastSibling();_buttons.Clear();
            _title.text="Battle Items";
            _close.onClick.RemoveListener(Close);_close.onClick.AddListener(Close);
            _use.onClick.RemoveListener(UseSelected);_use.onClick.AddListener(UseSelected);
            foreach(var row in _pool)row.gameObject.SetActive(false);
            int index=0;foreach(var item in _catalog.Items)
            {
                if(item==null||item.Id==ItemIds.CaptureSigil||item.IsFieldOnly)continue;
                Button button;
                if(index<_pool.Count)button=_pool[index];
                else {button=Instantiate(_productTemplate,_products,false);_pool.Add(button);}
                button.name="BattleItem_"+item.Id;button.gameObject.SetActive(true);button.onClick.RemoveAllListeners();
                var selected=item;button.onClick.AddListener(()=>Select(selected));
                CommerceUi.GridCell((RectTransform)button.transform,index++,Mathf.Max(1,_productColumns),_productWidth,_productHeight,_productGap);
                var prism=button.GetComponentInChildren<PrismIconGraphic>(true);
                if(prism!=null){prism.gameObject.SetActive(item.IsPrism&&item.Icon==null);if(item.IsPrism&&item.Icon==null)prism.Element=item.PrismElement;}
                var icon=button.transform.Find("Item Icon").GetComponent<Image>();icon.gameObject.SetActive(item.Icon!=null);icon.sprite=item.Icon;icon.enabled=item.Icon!=null;
                button.transform.Find("Item Name").GetComponent<Text>().text=item.DisplayName;
                button.transform.Find("Item Quantity").GetComponent<Text>().text="Owned: "+Count(item);_buttons.Add(button);
            }
            _products.sizeDelta=new Vector2(0,Mathf.Max(_productHeight,Mathf.CeilToInt(index/(float)Mathf.Max(1,_productColumns))*(_productHeight+_productGap)-_productGap));
            _selection.SetActive(false);_guidance.gameObject.SetActive(true);
            _guidance.text = "Choose an item. Accepted use takes one turn.";
            _scroll.StopMovement();_scroll.verticalNormalizedPosition=1;
            _owner.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();Navigate();CommerceUi.Focus(_buttons.Count>0?_buttons[0]:_close);AevarethUiRuntime.PlayCue("sfx_ui_modal_open");
            _revealedFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
        }
#if UNITY_EDITOR
        public void Author()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Author battle items outside Play Mode.");
            if(_drawer!=null)return;
            if(_theme==null)_theme=CommerceUiTheme.Load();if(_catalog==null)_catalog=CommerceCatalog.Load();
            _drawer=CommerceUi.Rect("Battle Items Drawer",_content,0,0,1,.52f);
            var face=CommerceUi.Surface("Battle Items Paper",_drawer,_theme);
            _title=CommerceUi.Text("Battle Items Title",face.transform,"Battle Items",_theme,.05f,.87f,.75f,.99f,39,true);
            _close=CommerceUi.CloseButton("Close Battle Items",face.transform,_theme,.85f,.86f,.99f,.995f,null);
            _scroll=CommerceUi.Scroll("Battle Item Products",face.transform,.025f,.34f,.975f,.86f,out _products);
            _productTemplate=CommerceUi.Button("Battle Item Template",_products,"",_theme,0,0,1,1,null,false);
            ItemDefinition prism=null;foreach(var item in _catalog.Items)if(item!=null&&item.IsPrism){prism=item;break;}
            if(prism==null)throw new InvalidOperationException("The battle catalog needs its existing Prisms.");
            PrismIconGraphic.Create(_productTemplate.transform,prism,.02f,.16f,.31f,.94f);
            CommerceUi.Art("Item Icon",_productTemplate.transform,null,.02f,.16f,.31f,.94f);
            CommerceUi.Text("Item Name",_productTemplate.transform,"",_theme,.32f,.44f,.98f,.94f,29,true);
            CommerceUi.Text("Item Quantity",_productTemplate.transform,"",_theme,.32f,.05f,.98f,.43f,27);
            _productTemplate.gameObject.SetActive(false);
            _detail=CommerceUi.Rect("Battle Item Detail",face.transform,.02f,.025f,.98f,.33f);
            _guidance=CommerceUi.Text("Battle Item Guidance",_detail,"Choose an item. Accepted use takes one turn.",_theme,.04f,.12f,.96f,.91f,28);
            var selection=CommerceUi.Surface("Battle Selected Item",_detail,_theme);_selection=selection.gameObject;
            _selectedPrism=PrismIconGraphic.Create(selection.transform,prism,.01f,.13f,.23f,.96f);
            _selectedIcon=CommerceUi.Art("Selected Item Artwork",selection.transform,null,.01f,.13f,.23f,.96f);
            _selectedName=CommerceUi.Text("Selected Item Name",selection.transform,"",_theme,.24f,.70f,.98f,.98f,30,true);
            _selectedEffect=CommerceUi.Text("Selected Item Effect",selection.transform,"",_theme,.24f,.36f,.98f,.73f,26);
            _use=CommerceUi.Button("Use Battle Item",selection.transform,"Use",_theme,.26f,.02f,.98f,.36f,null,true,29);
            _rejection=CommerceUi.Text("Battle Item Rejection",selection.transform,"",_theme,.24f,.015f,.98f,.36f,25);
            _selection.SetActive(false);_drawer.gameObject.SetActive(false);
        }
#endif
        private int Count(ItemDefinition item)=>_previewSession!=null?_previewSession.Progress.GetItemCount(item.Id):AppRoot.Instance!=null?AppRoot.Instance.World.Progress.GetItemCount(item.Id):0;
        public void Select(ItemDefinition item)
        {
            if(!IsOpen||item==null)return;_selected=item;
            _guidance.gameObject.SetActive(false);_selection.SetActive(true);
            if(_selectedPrism!=null){_selectedPrism.gameObject.SetActive(item.IsPrism&&item.Icon==null);if(item.IsPrism&&item.Icon==null)_selectedPrism.Element=item.PrismElement;}
            _selectedIcon.gameObject.SetActive(item.Icon!=null);_selectedIcon.sprite=item.Icon;_selectedIcon.enabled=item.Icon!=null;
            _selectedName.text=item.DisplayName+" \u00b7 "+Count(item)+" remaining";
            string target=item.Effect==ItemEffect.Capture||item.Effect==ItemEffect.Weaken?"enemy":
                item.Effect==ItemEffect.Revive||item.Effect==ItemEffect.RestoreSkills?"companion":"active companion";
            string error=_previewSession!=null?(Count(item)<=0?"No items remaining.":_previewBattle.ItemUseError(item)):_owner.ItemUseError(item);
            _selectedEffect.text = item.Description;
            if (item.IsPrism)
            {
                float chance = _previewSession != null ? (float)_previewBattle.PrismChance(item.PrismElement) : _owner.PrismCaptureChance(item);
                var battle = _previewSession != null ? _previewBattle : _owner.State;
                string percent = battle?.EnemyMonster?.Kind == MonsterKind.Divine
                    ? (chance * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                    : Mathf.RoundToInt(chance * 100f).ToString();
                _selectedEffect.text = percent + "% capture chance";
                if (chance > 0 && string.IsNullOrEmpty(error) && battle?.DivinePrismMissesUntilGuarantee is int misses)
                {
                    if (chance >= 1f) _selectedEffect.text += "\nGuaranteed";
                    else if (item.PrismElement != battle.EnemyElement)
                        _selectedEffect.text += "\nUse a " + Elements.DisplayName(battle.EnemyElement) + " Prism";
                    else if (battle.MeetsDivinePrismGuaranteeHealth)
                        _selectedEffect.text += "\nGuaranteed after " + misses + (misses == 1 ? " more miss" : " more misses");
                    else if (misses == 0)
                        _selectedEffect.text += "\nGuaranteed at " + GameBalance.DivineCaptureGuaranteeHpPercent + "% HP or less";
                    else _selectedEffect.text += "\nLower HP for better odds";
                }
            }
            bool chooseTarget = _previewSession == null && _owner.State != null && _owner.State.PlayerPartyCount > 1 &&
                item.TargetsCompanion;
            _use.GetComponentInChildren<Text>(true).text=item.IsPrism?"Use this Prism":chooseTarget?"Choose companion":"Use on "+target;
            _use.interactable=string.IsNullOrEmpty(error);_use.gameObject.SetActive(_use.interactable);
            _rejection.text=error??string.Empty;_rejection.gameObject.SetActive(!string.IsNullOrEmpty(error));
            Navigate();CommerceUi.Focus(_use.interactable?_use:_close);
        }
        public void UseSelected()
        {
            if(_previewSession!=null||!IsOpen||_selected==null||_usedFrame==Time.frameCount)return;
            var item=_selected;if(!string.IsNullOrEmpty(_owner.ItemUseError(item))){Select(item);return;}
            _usedFrame=Time.frameCount;Close();
            if (_owner.State != null && _owner.State.PlayerPartyCount > 1 && item.TargetsCompanion)
            { _owner.ChooseItemTarget(item); return; }
            // Failure stays retryable and the owner exposes the authoritative save/availability message.
            if(!_owner.TryUseItem(item)){Open();Select(item);}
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
            int columns=Mathf.Max(1,_productColumns);
            for(int i=0;i<_buttons.Count;i++)
            {
                var b=_buttons[i];int left=i%columns>0?i-1:i,right=i%columns<columns-1&&i+1<_buttons.Count?i+1:i;
                b.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=_buttons[left],selectOnRight=_buttons[right],selectOnUp=i>=columns?_buttons[i-columns]:_close,selectOnDown=i+columns<_buttons.Count?_buttons[i+columns]:_detail.GetComponentInChildren<Button>()??_close};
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
            else if(focus!=_revealedFocus){_revealedFocus=focus;if(!CommerceUi.PointerIsPressed())CommerceUi.Reveal(_scroll,focus);}
        }
        public void OnCancel(BaseEventData data){if(_openedFrame!=Time.frameCount)Close();data.Use();}
    }
}
