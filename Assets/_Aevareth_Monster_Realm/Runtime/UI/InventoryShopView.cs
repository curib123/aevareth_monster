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
        private RectTransform _page, _list, _detail;
        private ScrollRect _scroll;
        private Text _title, _status;
        private Button _switch, _itemsTab, _monstersTab;
        private ItemDefinition _item;
        private MonsterDefinition _monster;
        private int _quantity=1, _lastActionFrame=-1;
        private bool _shop, _monsterTab, _confirmation, _targets;
        public bool IsShop => _shop;
        public int Quantity => _quantity;
        public ScrollRect ListScroll => _scroll;
        public void Open(WorldSession session,string starter,MonsterDefinition[] monsters,MapDefinition[] maps,CommerceCatalog catalog,CommerceUiTheme theme,Action changed)
        {
            _session=session;_starter=starter;_monsters=monsters??Array.Empty<MonsterDefinition>();_maps=maps??Array.Empty<MapDefinition>();_catalog=catalog;_theme=theme;_changed=changed;
            _shop=false;_monsterTab=false;_item=null;_monster=null;_quantity=1;_confirmation=false;_targets=false;_lastActionFrame=-1;
            CommerceUi.Clear(transform);_page=CommerceUi.Rect("Inventory and Shop",transform);
            _title=CommerceUi.Text("Commerce Title",_page,"Inventory",theme,.12f,.83f,.70f,.92f,52,true);
            _switch=CommerceUi.Button("Inventory Shop Switch",_page,"Shop",theme,.73f,.84f,.96f,.91f,()=>ShowShop(!_shop),false,28);
            _itemsTab=CommerceUi.Button("Shop Items Tab",_page,"Items",theme,.16f,.76f,.5f,.82f,()=>ShowMonsters(false),false);
            _monstersTab=CommerceUi.Button("Shop Monsters Tab",_page,"Monsters",theme,.5f,.76f,.84f,.82f,()=>ShowMonsters(true),false);
            _scroll=CommerceUi.Scroll("Commerce Products",_page,.045f,.37f,.955f,.75f,out _list);
            _detail=CommerceUi.Rect("Selection Sheet",_page,.015f,.11f,.985f,.365f);
            _status=CommerceUi.Text("Commerce Status",_page,"",theme,.06f,.105f,.94f,.14f,25);
            RefreshProducts();ShowDetail();CommerceUi.Focus(_switch);
        }
        public void ShowShop(bool shop)
        { _shop=shop;_monsterTab=false;ResetSelection();RefreshProducts();ShowDetail();CommerceUi.Focus(_switch); }
        public void ShowMonsters(bool monsters)
        { _monsterTab=monsters;ResetSelection();RefreshProducts();ShowDetail();CommerceUi.Focus(monsters?_monstersTab:_itemsTab); }
        private void ResetSelection()
        { _item=null;_monster=null;_quantity=1;_confirmation=_targets=false;_transaction=Guid.NewGuid().ToString("N");if(_status!=null)_status.text=""; }
        public void SelectItem(ItemDefinition item)
        { ResetSelection();_item=item;ShowDetail(); }
        public void SelectMonster(MonsterDefinition monster)
        { ResetSelection();_monster=monster;ShowDetail(); }
        public void ChangeQuantity(int delta)
        { _quantity=(int)Math.Max(1L,Math.Min(99L,(long)_quantity+delta));_confirmation=false;_transaction=Guid.NewGuid().ToString("N");ShowDetail(); }
        private void RefreshProducts()
        {
            _title.text=_shop?"Shop":"Inventory";_switch.GetComponentInChildren<Text>().text=_shop?"Inventory":"Shop";
            _itemsTab.gameObject.SetActive(_shop);_monstersTab.gameObject.SetActive(_shop);StyleShopTab(_itemsTab,!_monsterTab);StyleShopTab(_monstersTab,_monsterTab);CommerceUi.Clear(_list);
            CommerceUi.Region((RectTransform)_scroll.transform,.045f,.37f,.955f,_shop?.75f:.79f);
            int index=0;const float width=418,height=360,gap=18;
            if(_shop&&_monsterTab)
            {
                var entries=new MonsterCodexIndex(_monsters,_maps,_session.Progress,_starter).Entries;
                foreach(var entry in entries)
                {
                    var species=entry.Monster;string reason=_session.MonsterPurchaseError(_catalog,species,_starter,_maps);
                    var button=Product("ShopMonster_"+species.Id,index++,width,height,gap,()=>SelectMonster(species));
                    var art=CommerceUi.Art("Canonical Base Form",button.transform,species.GetFrontForLevel(1),.08f,.25f,.92f,.96f);if(!entry.Discovered)art.color=Color.black;
                    CommerceUi.Text("Monster Name",button.transform,entry.Discovered?species.DisplayName:"???",_theme,.04f,.17f,.96f,.30f,31,true);
                    CommerceUi.Text("Monster Product State",button.transform,entry.Owned?"Owned":!string.IsNullOrEmpty(reason)?"Locked":_catalog.MonsterPrice+" coins · Lv. 1",_theme,.05f,.035f,.95f,.16f,26);
                }
            }
            else if(_catalog!=null)
            {
                foreach(var item in _catalog.Items)
                {
                    if(item==null)continue;int count=_session.Progress.GetItemCount(item.Id);if(!_shop&&count<=0)continue;
                    ItemDefinition selected=item;var button=Product("CommerceItem_"+item.Id,index++,width,height,gap,()=>SelectItem(selected));
                    if(item.IsPrism)PrismIconGraphic.Create(button.transform,item,.08f,.20f,.92f,.97f);else CommerceUi.Art("Item Artwork",button.transform,item.Icon,.08f,.20f,.92f,.97f);
                    CommerceUi.Text("Item Name",button.transform,item.DisplayName,_theme,.03f,.10f,.97f,.26f,30,true);
                    CommerceUi.Text("Item Quantity or Price",button.transform,_shop?item.Price+" coins":"×"+count,_theme,.06f,.015f,.94f,.11f,28);
                }
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(index==0?500:1,Mathf.CeilToInt(index/2f)*(height+gap)-gap));
            if(index==0)CommerceUi.Text("Empty Inventory",_list,"Your bag is empty. Find items while exploring, or visit the Shop.",_theme,.08f,.1f,.92f,.9f,32);
            _scroll.StopMovement();_scroll.verticalNormalizedPosition=1;CommerceUi.Navigate(transform);
        }
        private void StyleShopTab(Button button,bool selected)
        {var image=button.image;image.sprite=selected?_theme.Primary:_theme.Paper;image.overrideSprite=null;image.pixelsPerUnitMultiplier=selected?5:3;var frame=button.transform.Find("Gilded Frame");if(frame!=null)frame.gameObject.SetActive(!selected);button.GetComponentInChildren<Text>().color=selected?new Color(.96f,.89f,.68f):CommerceUi.Ink;}
        private Button Product(string name,int index,float width,float height,float gap,Action action)
        {var button=CommerceUi.Button(name,_list,"",_theme,0,0,1,1,action,false);CommerceUi.GridCell((RectTransform)button.transform,index,2,width,height,gap);return button;}
        private void ShowDetail()
        {
            string previousFocus=EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject!=null?EventSystem.current.currentSelectedGameObject.name:string.Empty;
            CommerceUi.Clear(_detail);if(_item==null&&_monster==null){CommerceUi.Text("Selection Hint",_detail,"Select an item or monster to inspect it.",_theme,.1f,.25f,.9f,.75f,30);CommerceUi.Navigate(transform);return;}
            var face=CommerceUi.Surface("Commerce Detail",_detail,_theme);var parent=face.transform;
            CommerceUi.Button("Close Selection",parent,"×",_theme,.90f,.82f,.985f,.98f,()=>{ResetSelection();ShowDetail();CommerceUi.Focus(_switch);},false,40);
            Sprite sprite=_item!=null?_item.Icon:_monster.GetFrontForLevel(1);
            var artwork=CommerceUi.Art("Detail Artwork",parent,sprite,.02f,.13f,.38f,.94f);if(_item!=null&&_item.IsPrism){artwork.enabled=false;PrismIconGraphic.Create(parent,_item,.02f,.13f,.38f,.94f);}
            bool seen=_monster==null||_session.Progress.HasSeenMonster(_monster.Id)||IsOwned(_monster.Id);if(!seen)artwork.color=Color.black;
            CommerceUi.Text("Detail Name",parent,_item!=null?_item.DisplayName:seen?_monster.DisplayName:"???",_theme,.39f,.70f,.89f,.95f,38,true);
            string description=_item!=null?_item.Description:seen?Elements.DisplayName(_monster.Element)+" · Lv. 1\n"+(_session.MonsterPurchaseError(_catalog,_monster,_starter,_maps) is string error&&error.Length>0?error:"Habitat unlocked"):"Discover this species in an unlocked habitat.";
            CommerceUi.Text("Detail Effect",parent,description,_theme,.40f,.43f,.94f,.73f,27);
            if(_shop)
            {
                if(_item!=null)
                {
                    CommerceUi.Button("Decrease Quantity",parent,"−",_theme,.53f,.28f,.63f,.43f,()=>ChangeQuantity(-1),true,36);
                    CommerceUi.Text("Purchase Quantity",parent,_quantity.ToString(),_theme,.63f,.28f,.77f,.43f,32);
                    CommerceUi.Button("Increase Quantity",parent,"+",_theme,.77f,.28f,.87f,.43f,()=>ChangeQuantity(1),true,36);
                }
                long price=_item!=null?(long)_item.Price*_quantity:_catalog.MonsterPrice;
                CommerceUi.Text("Purchase Total",parent,"Total: "+price+" coins",_theme,.40f,.18f,.94f,.29f,27);
                var buy=CommerceUi.Button("Confirm Purchase",parent,_confirmation?"Confirm purchase":"Buy",_theme,.38f,.035f,.95f,.18f,ConfirmPurchase,true,31);
                string reason=_monster!=null?_session.MonsterPurchaseError(_catalog,_monster,_starter,_maps):string.Empty;
                buy.interactable=_session.Progress.Coins>=price&&string.IsNullOrEmpty(reason);
                if(!buy.interactable)_status.text=!string.IsNullOrEmpty(reason)?reason:"Not enough coins.";
                else if(_status.text=="Not enough coins.")_status.text=string.Empty;
            }
            else if(_targets){foreach(var text in parent.GetComponentsInChildren<Text>())if(text.name=="Detail Effect")text.gameObject.SetActive(false);BuildTargets(parent);}
            else
            {
                CommerceUi.Text("Owned Count",parent,"Owned: "+_session.Progress.GetItemCount(_item.Id),_theme,.40f,.28f,.94f,.43f,28);
                var choose=CommerceUi.Button("Choose Item Target",parent,_item.Effect==ItemEffect.Heal?"Choose monster":"Battle item",_theme,.38f,.055f,.95f,.25f,()=>{_targets=true;ShowDetail();},true,30);
                choose.interactable=_item.Effect==ItemEffect.Heal&&_session.Progress.GetItemCount(_item.Id)>0;
                if(!choose.interactable)CommerceUi.Text("Battle Item Guidance",parent,"Use during your turn in battle.",_theme,.39f,.02f,.96f,.09f,22);
            }
            CommerceUi.Navigate(transform);
            foreach(var control in _detail.GetComponentsInChildren<Button>())if(control.name==previousFocus&&control.interactable){CommerceUi.Focus(control);break;}
        }
        private bool IsOwned(string id){foreach(var m in _session.GetOwnedMonsters(_starter,_monsters))if(m.Id==id)return true;return false;}
        private void BuildTargets(Transform parent)
        {
            // Target list replaces the sheet text, with its own clipped scroll for large collections.
            var scroll=CommerceUi.Scroll("Owned Item Targets",parent,.39f,.04f,.95f,.68f,out var content);int index=0;
            foreach(var monster in _session.GetOwnedMonsters(_starter,_monsters))
            {
                var target=monster;string reason=_session.InventoryItemUseError(_item,target.Id,_starter,_monsters);
                string hp=_session.Progress.GetMonsterHp(target)+"/"+_session.Progress.GetMonsterStats(target).MaxHp+" HP";
                var button=CommerceUi.Button("HealTarget_"+target.Id,content,target.DisplayName+" · "+hp+(string.IsNullOrEmpty(reason)?"":"\n"+reason),_theme,0,0,1,1,()=>UseTarget(target),true,25);
                CommerceUi.GridCell((RectTransform)button.transform,index++,1,500,90,10);button.interactable=string.IsNullOrEmpty(reason);
            }
            content.sizeDelta=new Vector2(0,index*100);scroll.verticalNormalizedPosition=1;
        }
        private void UseTarget(MonsterDefinition target)
        {
            if(_lastActionFrame==Time.frameCount)return;_lastActionFrame=Time.frameCount;
            bool success=_session.TryUseInventoryItem(_catalog,_item.Id,target.Id,_starter,_monsters,_transaction);
            _status.text=success?"Used "+_item.DisplayName+" on "+target.DisplayName+".":_session.LastError;
            if(success){_changed?.Invoke();ResetAfterWrite();}else ShowDetail();
        }
        public void ConfirmPurchase()
        {
            if(!_shop||(_item==null&&_monster==null))return;
            if(!_confirmation){_confirmation=true;ShowDetail();return;}
            if(_lastActionFrame==Time.frameCount)return;_lastActionFrame=Time.frameCount;
            bool success=_item!=null?_session.TryPurchaseItem(_catalog,_item.Id,_quantity,_transaction):_session.TryPurchaseMonster(_catalog,_monster,_starter,_maps,_transaction);
            _status.text=success?"Purchase saved.":_session.LastError;
            if(success){_changed?.Invoke();ResetAfterWrite();}else ShowDetail();
        }
        private void ResetAfterWrite()
        { _item=null;_monster=null;_confirmation=_targets=false;RefreshProducts();ShowDetail();CommerceUi.Focus(_switch); }
        public bool CancelSelection()
        { if(_item==null&&_monster==null)return false;if(_confirmation||_targets){_confirmation=_targets=false;ShowDetail();}else{ResetSelection();ShowDetail();}CommerceUi.Focus(_switch);return true; }
    }
}
