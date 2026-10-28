using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Native catalog and selection sheets. All writes are delegated to WorldSession.</summary>
    public sealed class InventoryShopView : MonoBehaviour
    {
        private CommerceUiTheme _theme;
        private CommerceCatalog _catalog;
        private WorldSession _session;
        private MonsterDefinition[] _monsters;
        private MapDefinition[] _maps;
        private string _starter, _transaction;
        private Action _changed;
        [SerializeField] private RectTransform _page, _list, _detail;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private Text _title, _status;
        [SerializeField] private Button _switch, _itemsTab, _monstersTab;
        private ScrollRect _effectScroll;
        private Text _effect;
        private ItemDefinition _item;
        private MonsterDefinition _monster;
        private int _quantity=1, _lastActionFrame=-1;
        private const float ProductHeight=286, ProductGap=18;
        private bool _shop, _monsterTab, _confirmation, _targets;
        public bool IsShop => _shop;
        public int Quantity => _quantity;
        public ScrollRect ListScroll => _scroll;
        public void Open(WorldSession session,string starter,MonsterDefinition[] monsters,MapDefinition[] maps,CommerceCatalog catalog,CommerceUiTheme theme,Action changed)
        {
            _session=session;_starter=starter;_monsters=monsters??Array.Empty<MonsterDefinition>();_maps=maps??Array.Empty<MapDefinition>();_catalog=catalog;_theme=theme;_changed=changed;
            _shop=false;_monsterTab=false;_item=null;_monster=null;_quantity=1;_confirmation=false;_targets=false;_lastActionFrame=-1;
            _switch.onClick.RemoveListener(SwitchShop);_switch.onClick.AddListener(SwitchShop);
            _itemsTab.onClick.RemoveListener(ShowItems);_itemsTab.onClick.AddListener(ShowItems);
            _monstersTab.onClick.RemoveListener(ShowMonsterShop);_monstersTab.onClick.AddListener(ShowMonsterShop);
            RefreshProducts();ShowDetail();CommerceUi.Focus(_switch);
        }
        private void SwitchShop()=>ShowShop(!_shop);
        private void ShowItems()=>ShowMonsters(false);
        private void ShowMonsterShop()=>ShowMonsters(true);
#if UNITY_EDITOR
        public void Author(CommerceUiTheme theme)
        {
            if(_page!=null)return;
            _theme=theme;_page=CommerceUi.Rect("Inventory and Shop",transform);
            _title=CommerceUi.Text("Commerce Title",_page,"Inventory",theme,.055f,.82f,.57f,.90f,48,true);_title.alignment=TextAnchor.MiddleLeft;
            _switch=CommerceUi.Button("Inventory Shop Switch",_page,"Shop",theme,.59f,.82f,.82f,.90f,null,false,32);
            _itemsTab=CommerceUi.Button("Shop Items Tab",_page,"Items",theme,.055f,.735f,.49f,.805f,null,false,34);
            _monstersTab=CommerceUi.Button("Shop Monsters Tab",_page,"Monsters",theme,.51f,.735f,.945f,.805f,null,false,34);
            _scroll=CommerceUi.Scroll("Commerce Products",_page,.045f,.15f,.955f,.72f,out _list);
            _detail=CommerceUi.Rect("Selection Sheet",_page,.025f,.15f,.975f,.50f);
            _status=CommerceUi.Text("Commerce Status",_page,"",theme,.06f,.105f,.94f,.14f,36);
        }
#endif
        public void ShowShop(bool shop)
        { bool changed=_shop!=shop||_monsterTab;_shop=shop;_monsterTab=false;ResetSelection();RefreshProducts();ShowDetail();CommerceUi.Focus(_switch);if(changed)AevarethUiRuntime.PlayCue("sfx_ui_tab_switch"); }
        public void ShowMonsters(bool monsters)
        { bool changed=_monsterTab!=monsters;_monsterTab=monsters;ResetSelection();RefreshProducts();ShowDetail();CommerceUi.Focus(monsters?_monstersTab:_itemsTab);if(changed)AevarethUiRuntime.PlayCue("sfx_ui_tab_switch"); }
        private void ResetSelection()
        { _item=null;_monster=null;_quantity=1;_confirmation=_targets=false;_transaction=Guid.NewGuid().ToString("N");if(_status!=null)_status.text=""; }
        public void SelectItem(ItemDefinition item)
        { bool changed=item!=null&&(_item==null||_item.Id!=item.Id);ResetSelection();_item=item;ShowDetail();FocusSelectionAction();if(changed)AevarethUiRuntime.PlayCue("ui_item"); }
        public void SelectMonster(MonsterDefinition monster)
        { bool changed=monster!=null&&(_monster==null||_monster.Id!=monster.Id);ResetSelection();_monster=monster;ShowDetail();FocusSelectionAction();if(changed)AevarethUiRuntime.PlayCue("sfx_monster_card_select"); }
        private void FocusSelectionAction()
        {
            Button close=null;string action=_shop?"Confirm Purchase":"Choose Item Target";
            foreach(var control in _detail.GetComponentsInChildren<Button>())
            {
                if(control.name=="Close Selection")close=control;
                if(control.name==action&&control.IsInteractable()){CommerceUi.Focus(control);return;}
            }
            CommerceUi.Focus(close);
        }
        public void ChangeQuantity(int delta)
        { _quantity=(int)Math.Max(1L,Math.Min(99L,(long)_quantity+delta));_confirmation=false;_transaction=Guid.NewGuid().ToString("N");ShowDetail(); }
        private void RefreshProducts()
        {
            _title.text=_shop?"Shop":"Inventory";_switch.GetComponentInChildren<Text>().text=_shop?"Inventory":"Shop";
            _itemsTab.gameObject.SetActive(_shop);_monstersTab.gameObject.SetActive(_shop);StyleShopTab(_itemsTab,!_monsterTab);StyleShopTab(_monstersTab,_monsterTab);CommerceUi.Clear(_list);
            int index=0;const float width=418,height=ProductHeight,gap=ProductGap;
            if(_shop&&_monsterTab)
            {
                var entries=new MonsterCodexIndex(_monsters,_maps,_session.Progress,_starter).Entries;
                foreach(var entry in entries)
                {
                    var species=entry.Monster;string reason=_session.MonsterPurchaseError(_catalog,species,_starter,_maps);
                    var button=Product("ShopMonster_"+species.Id,index++,width,height,gap,()=>SelectMonster(species));
                    var art=CommerceUi.Art("Canonical Base Form",button.transform,species.GetFrontForLevel(1),.08f,.43f,.92f,.96f);if(!entry.Discovered)art.color=Color.black;
                    CommerceUi.Text("Monster Name",button.transform,entry.Discovered?species.DisplayName:"???",_theme,.055f,.25f,.945f,.43f,40,true);
                    string state=entry.Owned?"Owned":!string.IsNullOrEmpty(reason)?"Locked":_session.Progress.Coins<_catalog.MonsterPrice?"Not enough coins":"Lv. 1";
                    CommerceUi.Text("Monster Product State",button.transform,_catalog.MonsterPrice+" coins · "+state,_theme,.055f,.035f,.945f,.24f,28);
                }
            }
            else if(_catalog!=null)
            {
                foreach(var item in _catalog.Items)
                {
                    if(item==null)continue;int count=_session.Progress.GetItemCount(item.Id);if(!_shop&&count<=0)continue;
                    ItemDefinition selected=item;var button=Product("CommerceItem_"+item.Id,index++,width,height,gap,()=>SelectItem(selected));
                    if(item.IsPrism)PrismIconGraphic.Create(button.transform,item,.20f,.43f,.80f,.95f);else CommerceUi.Art("Item Artwork",button.transform,item.Icon,.20f,.43f,.80f,.95f);
                    CommerceUi.Text("Item Name",button.transform,item.DisplayName,_theme,.055f,.23f,.945f,.43f,40,true);
                    bool affordable=_session.Progress.Coins>=item.Price;
                    CommerceUi.Text("Item Quantity or Price",button.transform,_shop?item.Price+" coins"+(affordable?"":"\nNot enough coins"):"×"+count,_theme,.055f,.025f,.945f,.23f,_shop&&!affordable?26:34,true);
                }
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(index==0?420:1,Mathf.CeilToInt(index/2f)*(height+gap)-gap));
            if(index==0)CommerceUi.Text(_shop?"Empty Shop Category":"Empty Inventory",_list,_shop?"No products available in this category.":"Your bag is empty. Find items while exploring, or visit the Shop.",_theme,.08f,.1f,.92f,.9f,34);
            ApplyLayout();
            _scroll.StopMovement();_scroll.verticalNormalizedPosition=1;CommerceUi.Navigate(transform);
        }
        private void StyleShopTab(Button button,bool selected)
        {var image=button.image;image.sprite=selected?_theme.Primary:_theme.Paper;image.overrideSprite=null;image.pixelsPerUnitMultiplier=selected?5:3;var frame=button.transform.Find("Gilded Frame");if(frame!=null)frame.gameObject.SetActive(!selected);button.GetComponentInChildren<Text>().color=selected?new Color(.96f,.89f,.68f):CommerceUi.Ink;}
        private Button Product(string name,int index,float width,float height,float gap,Action action)
        {var button=CommerceUi.Button(name,_list,"",_theme,0,0,1,1,action,false);CommerceUi.GridCell((RectTransform)button.transform,index,2,width,height,gap);return button;}
        public void ApplyLayout()
        {
            if(_scroll==null)return;
            bool selected=_item!=null||_monster!=null;
            CommerceUi.Region((RectTransform)_scroll.transform,.045f,selected?.515f:.15f,.955f,_shop?.72f:.805f);
            _detail.gameObject.SetActive(selected);
            foreach(var button in _list.GetComponentsInChildren<Button>())
            {
                bool active=(_item!=null&&button.name=="CommerceItem_"+_item.Id)||(_monster!=null&&button.name=="ShopMonster_"+_monster.Id);
                var colors=button.colors;colors.normalColor=active?new Color(.90f,.81f,.61f):Color.white;button.colors=colors;
            }
            FitEffectText();
        }
        private void FitEffectText()
        {
            if(_effect==null||_effectScroll==null)return;
            // Keep the reading size; long descriptions grow their own scroll content instead of shrinking.
            Canvas.ForceUpdateCanvases();
            float height=Mathf.Max(_effectScroll.viewport.rect.height,_effect.preferredHeight+12f);
            _effectScroll.content.sizeDelta=new Vector2(0,height);
        }
        private void ShowDetail()
        {
            string previousFocus=EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject!=null?EventSystem.current.currentSelectedGameObject.name:string.Empty;
            _effect=null;_effectScroll=null;CommerceUi.Clear(_detail);ApplyLayout();if(_item==null&&_monster==null){CommerceUi.Navigate(transform);return;}
            var face=CommerceUi.Surface("Commerce Detail",_detail,_theme);var parent=face.transform;
            CommerceUi.CloseButton("Close Selection",parent,_theme,.83f,.74f,.98f,.98f,()=>{ResetSelection();ShowDetail();CommerceUi.Focus(_switch);});
            Sprite sprite=_item!=null?_item.Icon:_monster.GetFrontForLevel(1);
            var artwork=CommerceUi.Art("Detail Artwork",parent,sprite,.025f,.76f,.27f,.98f);if(_item!=null&&_item.IsPrism){artwork.enabled=false;PrismIconGraphic.Create(parent,_item,.025f,.76f,.27f,.98f);}
            bool seen=_monster==null||_session.Progress.HasSeenMonster(_monster.Id)||IsOwned(_monster.Id);if(!seen)artwork.color=Color.black;
            CommerceUi.Text("Detail Name",parent,_item!=null?_item.DisplayName:seen?_monster.DisplayName:"???",_theme,.30f,.78f,.82f,.96f,42,true).alignment=TextAnchor.MiddleLeft;
            string description=_item!=null?_item.Description:seen?Elements.DisplayName(_monster.Element)+" · Lv. 1\n"+(_session.MonsterPurchaseError(_catalog,_monster,_starter,_maps) is string error&&error.Length>0?error:"Habitat unlocked"):"Discover this species in an unlocked habitat.";
            _effectScroll=CommerceUi.Scroll("Item Effect Scroll",parent,.04f,_shop?.38f:.43f,.96f,.72f,out var effectContent);
            _effect=CommerceUi.Text("Detail Effect",effectContent,description,_theme,0,0,1,1,40);_effect.alignment=TextAnchor.UpperLeft;_effect.resizeTextForBestFit=false;
            FitEffectText();_effectScroll.verticalNormalizedPosition=1;
            if(_shop)
            {
                if(_item!=null)
                {
                    var decrease=CommerceUi.Button("Decrease Quantity",parent,"−",_theme,.035f,.035f,.18f,.275f,()=>ChangeQuantity(-1),true,38);decrease.interactable=_quantity>1;
                    CommerceUi.Text("Purchase Quantity",parent,_quantity.ToString(),_theme,.18f,.035f,.32f,.275f,40);
                    var increase=CommerceUi.Button("Increase Quantity",parent,"+",_theme,.32f,.035f,.465f,.275f,()=>ChangeQuantity(1),true,38);increase.interactable=_quantity<99;
                }
                long price=_item!=null?(long)_item.Price*_quantity:_catalog.MonsterPrice;
                CommerceUi.Text("Purchase Total",parent,"Total: "+price+" coins",_theme,.035f,.29f,.96f,.37f,40);
                var buy=CommerceUi.Button("Confirm Purchase",parent,_confirmation?"Confirm purchase":"Buy",_theme,_item!=null?.51f:.38f,.035f,.95f,.275f,ConfirmPurchase,true,38);
                string reason=_monster!=null?_session.MonsterPurchaseError(_catalog,_monster,_starter,_maps):string.Empty;
                buy.interactable=_session.Progress.Coins>=price&&string.IsNullOrEmpty(reason);
                if(!buy.interactable)_status.text=!string.IsNullOrEmpty(reason)?reason:"Not enough coins.";
                else if(_status.text=="Not enough coins.")_status.text=string.Empty;
            }
            else if(_targets){_effectScroll.gameObject.SetActive(false);BuildTargets(parent);}
            else
            {
                CommerceUi.Text("Owned Count",parent,"Owned\n"+_session.Progress.GetItemCount(_item.Id),_theme,.035f,.035f,.34f,.27f,40);
                var choose=CommerceUi.Button("Choose Item Target",parent,_item.Effect==ItemEffect.Heal?"Choose monster":"Battle item",_theme,.38f,.035f,.95f,.28f,()=>{_targets=true;ShowDetail();},true,38);
                choose.interactable=_item.Effect==ItemEffect.Heal&&_session.Progress.GetItemCount(_item.Id)>0;
                if(!choose.interactable)CommerceUi.Text("Battle Item Guidance",parent,"Use during your turn in battle.",_theme,.04f,.29f,.96f,.42f,38);
            }
            CommerceUi.Navigate(transform);
            foreach(var control in _detail.GetComponentsInChildren<Button>())if(control.name==previousFocus&&control.interactable){CommerceUi.Focus(control);return;}
            if(_targets)
            {
                foreach(var control in _detail.GetComponentsInChildren<Button>())if(control.name.StartsWith("HealTarget_",StringComparison.Ordinal)&&control.IsInteractable()){CommerceUi.Focus(control);return;}
                FocusSelectionAction();
            }
        }
        private bool IsOwned(string id){foreach(var m in _session.GetOwnedMonsters(_starter,_monsters))if(m.Id==id)return true;return false;}
        private void BuildTargets(Transform parent)
        {
            // Target list replaces the sheet text, with its own clipped scroll for large collections.
            var scroll=CommerceUi.Scroll("Owned Item Targets",parent,.04f,.04f,.96f,.72f,out var content);int index=0;
            foreach(var monster in _session.GetOwnedMonsters(_starter,_monsters))
            {
                var target=monster;string reason=_session.InventoryItemUseError(_item,target.Id,_starter,_monsters);
                string hp=_session.Progress.GetMonsterHp(target)+"/"+_session.Progress.GetMonsterStats(target).MaxHp+" HP";
                var button=CommerceUi.Button("HealTarget_"+target.Id,content,target.DisplayName+" · "+hp+(string.IsNullOrEmpty(reason)?"":"\n"+reason),_theme,0,0,1,1,()=>UseTarget(target),true,36);
                CommerceUi.GridCell((RectTransform)button.transform,index++,1,500,144,12);button.interactable=string.IsNullOrEmpty(reason);
            }
            content.sizeDelta=new Vector2(0,index*156);scroll.verticalNormalizedPosition=1;
        }
        private void UseTarget(MonsterDefinition target)
        {
            if(_lastActionFrame==Time.frameCount)return;_lastActionFrame=Time.frameCount;
            bool success=_session.TryUseInventoryItem(_catalog,_item.Id,target.Id,_starter,_monsters,_transaction);
            _status.text=success?"Used "+_item.DisplayName+" on "+target.DisplayName+".":_session.LastError;
            if(success){AevarethUiRuntime.PlayCue("sfx_inventory_use");_changed?.Invoke();ResetAfterWrite();}else ShowDetail();
        }
        public void ConfirmPurchase()
        {
            if(!_shop||(_item==null&&_monster==null))return;
            if(!_confirmation){_confirmation=true;ShowDetail();return;}
            if(_lastActionFrame==Time.frameCount)return;_lastActionFrame=Time.frameCount;
            bool success=_item!=null?_session.TryPurchaseItem(_catalog,_item.Id,_quantity,_transaction):_session.TryPurchaseMonster(_catalog,_monster,_starter,_maps,_transaction);
            _status.text=success?"Purchase saved.":_session.LastError;
            if(success){AevarethUiRuntime.PlayCue("ui_purchase");_changed?.Invoke();ResetAfterWrite();}else{AevarethUiRuntime.PlayCue("sfx_shop_buy_reject");ShowDetail();}
        }
        private void ResetAfterWrite()
        { _item=null;_monster=null;_confirmation=_targets=false;RefreshProducts();ShowDetail();CommerceUi.Focus(_switch); }
        public bool CancelSelection()
        { if(_item==null&&_monster==null)return false;if(_confirmation||_targets){_confirmation=_targets=false;ShowDetail();}else{ResetSelection();ShowDetail();}CommerceUi.Focus(_switch);return true; }
    }
}
