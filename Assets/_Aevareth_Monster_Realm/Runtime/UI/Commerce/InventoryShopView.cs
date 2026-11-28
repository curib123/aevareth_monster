using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Native catalog and selection sheets. All writes are delegated to WorldSession.</summary>
    public sealed partial class InventoryShopView : MonoBehaviour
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
        [SerializeField] private Image _switchIcon;
        [SerializeField] private Sprite _shopIcon, _inventoryIcon;
        [SerializeField] private Sprite[] _monsterElementIcons=Array.Empty<Sprite>();
        [SerializeField] private Sprite _selectedTabSprite;
        [SerializeField] private float _selectedTabPixelsPerUnit=5f;
        [SerializeField] private Color _selectedTabTextColor=new Color(.96f,.89f,.68f);
        [SerializeField] private bool _showSelectedTabFrame;
        [SerializeField] private Button _productTemplate, _targetTemplate;
        [SerializeField] private RectTransform _detailTemplate;
        [SerializeField] private GameObject _shopBackdrop, _shopModalRoot;
        [SerializeField] private GameObject _inventoryBackdrop, _inventoryModalRoot;
        [SerializeField] private InventoryShopView _dedicatedShop;
        [SerializeField] private bool _unifiedShop;
        [SerializeField] private bool _cleanInventory;
        [SerializeField] private float _inventoryTileAspect=1.45f;
        [SerializeField] private Vector2 _inventoryModalSize=new Vector2(880,1000);
        [SerializeField] private Text _inventoryModalStatus;
        [SerializeField] private float _shopTileAspect=1.45f;
        [SerializeField] private Vector2 _shopModalSize=new Vector2(880,1000);
        [SerializeField] private Text _shopQuantityLabel;
        [SerializeField] private float _productHeight=240f, _productGap=18f;
        [SerializeField] private float _listLeft=.10f, _listRight=.90f, _listBottom=.16f, _inventoryListTop=.80f, _shopListTop=.72f;
        public InventoryShopView DedicatedShop => _dedicatedShop;
        public bool UsesUnifiedShop => _unifiedShop;
        public bool UsesCleanInventory => _cleanInventory;
        public Transform ActiveModal => ActiveShopModal != null ? ActiveShopModal :
            _inventoryModalRoot != null && _inventoryModalRoot.activeInHierarchy ? _inventoryModalRoot.transform : null;
        internal bool IsDetailOpen => ActiveModal != null || _detail != null && _detail.gameObject.activeInHierarchy;
        [SerializeField] private RectTransform _shopModalSheet;
        [SerializeField] private Text _shopModalStatus;
        public Transform ActiveShopModal => _shopModalRoot != null && _shopModalRoot.activeInHierarchy ? _shopModalRoot.transform : null;
        private bool UsesShopModal => _shop && _shopModalRoot != null && _shopModalSheet != null;
        private Transform ActiveDetail => UsesShopModal ? _shopModalSheet : _detail;
        [SerializeField] private Text _empty;
        private readonly Dictionary<string, Button> _productPool = new Dictionary<string, Button>(StringComparer.Ordinal);
        private ScrollRect _effectScroll;
        private Text _effect;
        private ItemDefinition _item;
        private MonsterDefinition _monster;
        private Button _selectionOrigin;
        private int _quantity=1, _lastActionFrame=-1;
        
        private bool _shop, _monsterTab, _confirmation;
        private TabAppearance _itemsIdle, _monstersIdle;
        private bool _tabAppearanceCaptured;
        private struct TabAppearance
        {
            public Sprite Sprite;
            public float PixelsPerUnit;
            public Color TextColor;
            public bool FrameVisible;
        }
        public bool IsShop => _shop;
        public int Quantity => _quantity;
        public ScrollRect ListScroll => _scroll;
        public void Open(WorldSession session,string starter,MonsterDefinition[] monsters,MapDefinition[] maps,CommerceCatalog catalog,CommerceUiTheme theme,Action changed)
        {
            _session=session;_starter=starter;_monsters=monsters??Array.Empty<MonsterDefinition>();_maps=maps??Array.Empty<MapDefinition>();_catalog=catalog;_theme=theme;_changed=changed;
            _shop=false;_monsterTab=false;_item=null;_monster=null;_selectionOrigin=null;_quantity=1;_confirmation=false;_lastActionFrame=-1;
            _category=CatalogCategory.All;BindCategories();
            _switch.onClick.RemoveListener(SwitchShop);_switch.onClick.AddListener(SwitchShop);
            _itemsTab.onClick.RemoveListener(ShowItems);_itemsTab.onClick.AddListener(ShowItems);
            _monstersTab.onClick.RemoveListener(ShowMonsterShop);_monstersTab.onClick.AddListener(ShowMonsterShop);
            RefreshProducts();ShowDetail();FocusDefault();
        }
        private void FocusDefault()
        {
            if(_selectionOrigin!=null&&_selectionOrigin.IsActive()){CommerceUi.Focus(_selectionOrigin);return;}
            if(_switch!=null&&_switch.IsActive()){CommerceUi.Focus(_switch);return;}
            foreach(var button in _list.GetComponentsInChildren<Button>())if(button.IsInteractable()){CommerceUi.Focus(button);return;}
            if(_shop&&_itemsTab.IsActive())CommerceUi.Focus(_itemsTab);
        }
        public void ClosePresentation()
        {
            _item=null;_monster=null;_confirmation=false;
            if(_shopModalRoot!=null)_shopModalRoot.SetActive(false);
            if(_inventoryModalRoot!=null)_inventoryModalRoot.SetActive(false);
        }
        private void OnDisable(){ClosePresentation();SettleCategoryTransition();SettlePurchase();}
        private void SwitchShop()=>ShowShop(!_shop);
        private void ShowItems()=>ShowMonsters(false);
        private void ShowMonsterShop()=>ShowMonsters(true);
#if UNITY_EDITOR
        public void Author(CommerceUiTheme theme)
        {
            if(_page!=null){AuthorTemplates(theme);return;}
            _theme=theme;_page=CommerceUi.Rect("Inventory and Shop",transform);
            _title=CommerceUi.Text("Commerce Title",_page,"Inventory",theme,.055f,.82f,.57f,.90f,48,true);_title.alignment=TextAnchor.MiddleLeft;
            _switch=CommerceUi.Button("Inventory Shop Switch",_page,"Shop",theme,.59f,.82f,.82f,.90f,null,false,32);
            _itemsTab=CommerceUi.Button("Shop Items Tab",_page,"Items",theme,.055f,.735f,.49f,.805f,null,false,34);
            _monstersTab=CommerceUi.Button("Shop Monsters Tab",_page,"Monsters",theme,.51f,.735f,.945f,.805f,null,false,34);
            _scroll=CommerceUi.Scroll("Commerce Products",_page,.045f,.15f,.955f,.72f,out _list);
            _detail=CommerceUi.Rect("Selection Sheet",_page,.025f,.15f,.975f,.45f);
            _status=CommerceUi.Text("Commerce Status",_page,"",theme,.06f,.105f,.94f,.14f,36);
            AuthorTemplates(theme);
        }
#endif
        public void ShowShop(bool shop)
        { bool changed=_shop!=shop||_monsterTab;_shop=shop;_monsterTab=false;ResetSelection();RefreshProducts();ShowDetail();FocusDefault();if(changed)AevarethUiRuntime.PlayCue("sfx_ui_tab_switch"); }
        public void ShowMonsters(bool monsters)
        {
            if(_unifiedShop&&HasCategories){ShowCategory(monsters?CatalogCategory.Companions:CatalogCategory.All);return;}
            bool changed=_monsterTab!=monsters;_monsterTab=monsters;ResetSelection();RefreshProducts();ShowDetail();
            if(_unifiedShop)
            {
                foreach(var button in _list.GetComponentsInChildren<Button>())
                    if(!monsters||button.name.StartsWith("ShopMonster_",StringComparison.Ordinal)){CommerceUi.Focus(button);CommerceUi.Reveal(_scroll,button.gameObject);break;}
            }
            else CommerceUi.Focus(monsters?_monstersTab:_itemsTab);
            if(changed)AevarethUiRuntime.PlayCue("sfx_ui_tab_switch");
        }
        private void ResetSelection()
        { _item=null;_monster=null;_quantity=1;_confirmation=false;_transaction=Guid.NewGuid().ToString("N");if(_status!=null)_status.text=""; }
        public void SelectItem(ItemDefinition item)
        { bool changed=item!=null&&(_item==null||_item.Id!=item.Id);ResetSelection();_item=item;if(item!=null)_productPool.TryGetValue("CommerceItem_"+item.Id,out _selectionOrigin);ShowDetail();FocusSelectionAction();if(changed)AevarethUiRuntime.PlayCue("ui_item"); }
        public void SelectMonster(MonsterDefinition monster)
        { bool changed=monster!=null&&(_monster==null||_monster.Id!=monster.Id);ResetSelection();_monster=monster;if(monster!=null)_productPool.TryGetValue("ShopMonster_"+monster.Id,out _selectionOrigin);ShowDetail();FocusSelectionAction();if(changed)AevarethUiRuntime.PlayCue("sfx_monster_card_select"); }
        private void FocusSelectionAction()
        {
            Button close=null;string action=_shop?"Confirm Purchase":"Close Inventory Item";
            foreach(var control in ActiveDetail.GetComponentsInChildren<Button>())
            {
                if(control.name=="Close Selection"||control.name=="Cancel Purchase"||control.name=="Close Inventory Item")close=control;
                if(control.name==action&&control.IsInteractable()){CommerceUi.Focus(control);return;}
            }
            CommerceUi.Focus(close);
        }
        /// <summary>How many more of the selected item the bag can take (at most 99 per purchase).</summary>
        private int PurchaseRoom=>_item==null||_session==null?99:(int)Math.Max(0L,Math.Min(99L,(long)GameBalance.Current.MaxItemStack-_session.Progress.GetItemCount(_item.Id)));
        public void ChangeQuantity(int delta)
        { _quantity=(int)Math.Max(1L,Math.Min(Math.Max(1,PurchaseRoom),(long)_quantity+delta));_confirmation=false;_transaction=Guid.NewGuid().ToString("N");ShowDetail(); }
        private void RefreshProducts()
        {
            if(_shopBackdrop!=null)_shopBackdrop.SetActive(_shop);
            if(_inventoryBackdrop!=null)_inventoryBackdrop.SetActive(!_shop);
            if (_inventorySort != null)
            {
                _inventorySort.gameObject.SetActive(!_shop);
                _inventorySortLabel.text = _sortByQuantity ? "By quantity" : "By name";
            }
            _title.text=_shop?"Shop":"Inventory";_switch.GetComponentInChildren<Text>(true).text=_shop?"Inventory":"Shop";
            if(_switchIcon!=null)_switchIcon.sprite=_shop?_inventoryIcon:_shopIcon;
            _itemsTab.gameObject.SetActive(_shop&&!_unifiedShop);_monstersTab.gameObject.SetActive(_shop&&!_unifiedShop);
            if(!_unifiedShop){StyleShopTab(_itemsTab,!_monsterTab);StyleShopTab(_monstersTab,_monsterTab);}
            foreach(var product in _productPool.Values)if(product!=null)product.gameObject.SetActive(false);
            int index=0;float width=418,height=_productHeight,gap=_productGap;
            if(_catalog!=null&&(!_shop||!_monsterTab||_unifiedShop))
            {
                foreach(var (item, count) in VisibleItems())
                {
                    ItemDefinition selected=item;var button=Product("CommerceItem_"+item.Id,index++,width,height,gap,()=>SelectItem(selected));
                    SetMonsterElementIcon(button.transform,null,false,"Product");
                    var art=button.transform.Find("Product Artwork").GetComponent<Image>();SetMonsterMotion(art,false);art.sprite=item.Icon;art.enabled=art.sprite!=null;art.gameObject.SetActive(item.Icon!=null);art.color=Color.white;
                    var prism=button.GetComponentInChildren<PrismIconGraphic>(true);if(prism!=null){prism.gameObject.SetActive(item.IsPrism&&item.Icon==null);if(item.IsPrism&&item.Icon==null)prism.Element=item.PrismElement;}
                    button.transform.Find("Product Name").GetComponent<Text>().text=item.DisplayName;
                    bool crystalPriced=item.PriceCurrency==Currency.Crystals;string currencyWord=crystalPriced?"crystals":"coins";
                    bool affordable=(crystalPriced?_session.Progress.Crystals:_session.Progress.Coins)>=item.Price;
                    var state=button.transform.Find("Product State").GetComponent<Text>();state.text=_shop?item.Price+" "+currencyWord+(affordable?"":"\nNot enough "+currencyWord):"×"+count;
                    if(_unifiedShop)BindShopTilePrice(button,item.Price,affordable?string.Empty:"Not enough "+currencyWord,crystalPriced);
                }
            }
            if(_shop&&(_monsterTab||_unifiedShop)&&ShowsCompanions)
            {
                var entries=new MonsterCodexIndex(_monsters,_maps,_session.Progress,_starter).Entries;
                foreach(var entry in entries)
                {
                    var species=entry.Monster;
                    if(!CommerceCatalog.CanListMonster(species))continue;
                    string reason=_session.MonsterPurchaseError(_catalog,species,_starter,_maps,_monsters);
                    int price=_catalog.MonsterPriceFor(species);
                    bool monsterCrystalPriced=_catalog.MonsterPriceCurrencyFor(species)==Currency.Crystals;string monsterCurrencyWord=monsterCrystalPriced?"crystals":"coins";
                    int monsterBalance=monsterCrystalPriced?_session.Progress.Crystals:_session.Progress.Coins;
                    bool revealed=entry.Discovered||CommerceCatalog.HasConfiguredShopOffer(species);
                    var button=Product("ShopMonster_"+species.Id,index++,width,height,gap,()=>SelectMonster(species));
                    SetMonsterElementIcon(button.transform,species,revealed&&!_unifiedShop,"Product");
                    int stage=species.GetEvolutionStage(_catalog.MonsterPurchaseLevelFor(species));
                    var art=button.transform.Find("Product Artwork").GetComponent<Image>();SetMonsterMotion(art,true);art.sprite=species.GetFrontForStage(stage);art.enabled=art.sprite!=null;art.color=revealed?Color.white:Color.black;
                    button.GetComponentInChildren<PrismIconGraphic>(true).gameObject.SetActive(false);
                    if(!_unifiedShop)
                    {
                        CommerceUi.Region(art.rectTransform,.08f,.43f,.92f,.96f);
                        CommerceUi.Region(button.transform.Find("Product Name").GetComponent<RectTransform>(),.055f,.25f,.945f,.43f);
                        CommerceUi.Region(button.transform.Find("Product State").GetComponent<RectTransform>(),.055f,.035f,.945f,.24f);
                    }
                    button.transform.Find("Product Name").GetComponent<Text>().text=revealed?species.GetFormName(stage):"???";
                    string state=entry.Owned?"Owned":!string.IsNullOrEmpty(reason)?"Locked":monsterBalance<price?"Not enough "+monsterCurrencyWord:"Lv. "+_catalog.MonsterPurchaseLevelFor(species);
                    button.transform.Find("Product State").GetComponent<Text>().text=price+" "+monsterCurrencyWord+" · "+state;
                    if(_unifiedShop)BindShopTilePrice(button,price,state,monsterCrystalPriced);
                }
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(index==0?420:1,Mathf.CeilToInt(index/2f)*(height+gap)-gap));
            _empty.gameObject.SetActive(index==0);_empty.name=_shop?"Empty Shop Category":"Empty Inventory";
            _empty.text=_shop?"No products available in this category.":_category==CatalogCategory.All||!HasBagItems()?"Your bag is empty. Find items while exploring, or visit the Shop.":"Nothing of this kind in your bag yet.";
            RefreshCategoryTabs();
            ApplyLayout();
            // A purchase or item use keeps the player's place in the grid; opening and changing categories start at the top.
            if(!_keepScroll){_scroll.StopMovement();_scroll.verticalNormalizedPosition=1;}
            _keepScroll=false;CommerceUi.Navigate(transform);
        }
        private bool HasBagItems()
        {
            if(_catalog==null||_session==null)return false;
            foreach(var item in _catalog.Items)if(item!=null&&_session.Progress.GetItemCount(item.Id)>0)return true;
            return false;
        }
        private void StyleShopTab(Button button,bool selected)
        {
            if(!_tabAppearanceCaptured)
            {
                _itemsIdle=CaptureTabAppearance(_itemsTab);_monstersIdle=CaptureTabAppearance(_monstersTab);
                _tabAppearanceCaptured=true;
            }
            var idle=button==_itemsTab?_itemsIdle:_monstersIdle;
            var image=button.image;image.sprite=selected?(_selectedTabSprite!=null?_selectedTabSprite:_theme.Primary):idle.Sprite;
            image.overrideSprite=null;image.pixelsPerUnitMultiplier=selected?_selectedTabPixelsPerUnit:idle.PixelsPerUnit;
            var frame=button.transform.Find("Gilded Frame");if(frame!=null)frame.gameObject.SetActive(selected?_showSelectedTabFrame:idle.FrameVisible);
            button.GetComponentInChildren<Text>().color=selected?_selectedTabTextColor:idle.TextColor;
        }
        private static TabAppearance CaptureTabAppearance(Button button)
        {
            var image=button.image;var frame=button.transform.Find("Gilded Frame");
            return new TabAppearance{Sprite=image.sprite,PixelsPerUnit=image.pixelsPerUnitMultiplier,
                TextColor=button.GetComponentInChildren<Text>().color,FrameVisible=frame!=null&&frame.gameObject.activeSelf};
        }
        private Button Product(string name,int index,float width,float height,float gap,Action action)
        {
            // Stable authored catalog identities bound the pool and retain each card's designer styling.
            if(!_productPool.TryGetValue(name,out var button)||button==null)
            {button=Instantiate(_productTemplate,_list);button.name=name;_productPool[name]=button;}
            button.transform.SetAsLastSibling();button.transform.localScale=Vector3.one;button.gameObject.SetActive(true);button.onClick.RemoveAllListeners();button.onClick.AddListener(()=>action());
            CommerceUi.GridCell((RectTransform)button.transform,index,2,width,height,gap);return button;
        }
        public void ApplyLayout()
        {
            if(_scroll==null)return;
            bool selected=_item!=null||_monster!=null;
            CommerceUi.Region((RectTransform)_scroll.transform,_listLeft,selected&&!UsesShopModal&&_inventoryModalRoot==null?_detail.anchorMax.y+.015f:_listBottom,_listRight,_shop?_shopListTop:_inventoryListTop);
            if(_unifiedShop)LayoutShopProducts();
            if(_cleanInventory&&!_shop)LayoutInventoryProducts();
            _detail.gameObject.SetActive(selected&&!UsesShopModal);
            if(_shopModalRoot!=null)_shopModalRoot.SetActive(selected&&UsesShopModal);
            if(_inventoryModalRoot!=null)_inventoryModalRoot.SetActive(selected&&!_shop);
            foreach(var button in _list.GetComponentsInChildren<Button>())
            {
                bool active=(_item!=null&&button.name=="CommerceItem_"+_item.Id)||(_monster!=null&&button.name=="ShopMonster_"+_monster.Id);
                var colors=button.colors;colors.normalColor=_unifiedShop||_cleanInventory?(active?new Color(.73f,.58f,.33f,.12f):Color.clear):active?new Color(.90f,.81f,.61f):Color.white;button.colors=colors;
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
            if(_detailTemplate==null||_detailTemplate.parent!=_detail)
                throw new InvalidOperationException("Inventory requires its saved selection sheet under the selection container. Run explicit commerce authoring.");
            string previousFocus=EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject!=null?EventSystem.current.currentSelectedGameObject.name:string.Empty;
            _effect=null;_effectScroll=null;
            bool selected=_item!=null||_monster!=null;_detailTemplate.gameObject.SetActive(selected&&!UsesShopModal);
            if(_shopModalSheet!=null)_shopModalSheet.gameObject.SetActive(selected&&UsesShopModal);
            if(UsesShopModal&&_status!=null)_status.gameObject.SetActive(!selected);   // the sheet shows its own status
            ApplyLayout();if(!selected){CommerceUi.Navigate(transform);return;}
            var parent=UsesShopModal?(Transform)_shopModalSheet:_detailTemplate.transform;
            SetMonsterElementIcon(parent,_monster,!_unifiedShop&&_monster!=null&&(_session.Progress.HasSeenMonster(_monster.Id)||IsOwned(_monster.Id)||
                _shop&&CommerceCatalog.HasConfiguredShopOffer(_monster)),"Detail");
            if(!UsesShopModal&&!_cleanInventory&&parent.Find("Detail Monster Element")!=null)
                CommerceUi.Region((RectTransform)parent.Find("Detail Name"),_monster!=null?.45f:.30f,.78f,.82f,.96f);
            BindButton(parent,"Close Selection",DismissSelection);
            if(_cleanInventory&&!_shop)BindButton(parent,"Close Inventory Item",()=>CancelSelection());
            if(UsesShopModal)BindButton(parent,"Cancel Purchase",()=>CancelSelection());
            int stage=_monster!=null?_monster.GetEvolutionStage(_catalog.MonsterPurchaseLevelFor(_monster)):1;
            var artwork=parent.Find("Detail Artwork").GetComponent<Image>();SetMonsterMotion(artwork,_item==null);artwork.sprite=_item!=null?_item.Icon:_monster.GetFrontForStage(stage);artwork.enabled=artwork.sprite!=null;artwork.gameObject.SetActive(artwork.sprite!=null);
            var prism=parent.GetComponentInChildren<PrismIconGraphic>(true);if(prism!=null){bool fallback=_item!=null&&_item.IsPrism&&_item.Icon==null;prism.gameObject.SetActive(fallback);if(fallback)prism.Element=_item.PrismElement;}
            bool seen=_monster==null||_session.Progress.HasSeenMonster(_monster.Id)||IsOwned(_monster.Id)||_shop&&CommerceCatalog.HasConfiguredShopOffer(_monster);artwork.color=seen?Color.white:Color.black;
            if(_unifiedShop)FitShopArtwork(artwork,"Detail Artwork Bounds",_monster!=null);
            parent.Find("Detail Name").GetComponent<Text>().text=_item!=null?_item.DisplayName:seen?_monster.GetFormName(stage):"???";
            // The Shop sheet names the element once; its status line alone explains a locked companion.
            string description=_item!=null?_item.UsageDescription:!seen?"Discover this species in an unlocked habitat.":_unifiedShop?Elements.DisplayName(_monster.Element):
                Elements.DisplayName(_monster.Element)+" · Lv. "+_catalog.MonsterPurchaseLevelFor(_monster)+"\n"+(_session.MonsterPurchaseError(_catalog,_monster,_starter,_maps,_monsters) is string error&&error.Length>0?error:CommerceCatalog.HasConfiguredShopOffer(_monster)?"Available in shop":"Habitat unlocked");
            _effectScroll=parent.Find("Item Effect Scroll").GetComponent<ScrollRect>();_effectScroll.gameObject.SetActive(true);
            _effect=_effectScroll.content.GetComponentInChildren<Text>(true);_effect.text=description;
            if(!UsesShopModal&&!_cleanInventory)CommerceUi.Region((RectTransform)_effectScroll.transform,.04f,_shop?.38f:.43f,.96f,.72f);
            if(_unifiedShop)LayoutShopDescription();
            FitEffectText();_effectScroll.verticalNormalizedPosition=1;
            var decrease=BindButton(parent,"Decrease Quantity",()=>ChangeQuantity(-1));decrease.gameObject.SetActive(_shop&&_item!=null);decrease.interactable=_quantity>1;
            var increase=BindButton(parent,"Increase Quantity",()=>ChangeQuantity(1));increase.gameObject.SetActive(_shop&&_item!=null);increase.interactable=_quantity<PurchaseRoom;
            var quantity=parent.Find("Purchase Quantity").GetComponent<Text>();quantity.gameObject.SetActive(_shop&&(_item!=null||_unifiedShop&&_monster!=null));quantity.text=_unifiedShop&&_monster!=null?_catalog.MonsterPurchaseLevelFor(_monster).ToString():_quantity.ToString();
            if(_shopQuantityLabel!=null)_shopQuantityLabel.text=_item!=null?"Quantity":"Level";
            var total=parent.Find("Purchase Total").GetComponent<Text>();total.gameObject.SetActive(_shop);
            var buy=BindButton(parent,"Confirm Purchase",ConfirmPurchase);buy.gameObject.SetActive(_shop);
            Text owned=null;
            if(!UsesShopModal)
            {
                owned=parent.Find("Owned Count").GetComponent<Text>();owned.gameObject.SetActive(!_shop);
                var choose=parent.Find("Choose Item Target").GetComponent<Button>();
                choose.onClick.RemoveAllListeners();choose.gameObject.SetActive(false);
                parent.Find("Battle Item Guidance").gameObject.SetActive(false);
                parent.Find("Owned Item Targets").gameObject.SetActive(false);
            }
            if(_shop)
            {
                long price=_item!=null?(long)_item.Price*_quantity:_catalog.MonsterPriceFor(_monster);
                bool selectionCrystalPriced=(_item!=null?_item.PriceCurrency:_catalog.MonsterPriceCurrencyFor(_monster))==Currency.Crystals;
                string selectionCurrencyWord=selectionCrystalPriced?"crystals":"coins";
                long selectionBalance=selectionCrystalPriced?_session.Progress.Crystals:_session.Progress.Coins;
                total.text=_unifiedShop?price.ToString():"Total: "+price+" "+selectionCurrencyWord;
                BindCurrencyIcon(parent.Find("Purchase Coin"),selectionCrystalPriced);
                buy.GetComponentInChildren<Text>().text=_confirmation?(_unifiedShop?"Confirm":"Confirm purchase"):"Buy";
                if(!UsesShopModal)CommerceUi.Region((RectTransform)buy.transform,_item!=null?.51f:.38f,.035f,.95f,.275f);
                string reason=_monster!=null?_session.MonsterPurchaseError(_catalog,_monster,_starter,_maps,_monsters):string.Empty;
                string bagFull=_item!=null&&PurchaseRoom<_quantity?"Your bag is full: it carries at most "+GameBalance.Current.MaxItemStack+" of each item.":string.Empty;
                string notEnough="Not enough "+selectionCurrencyWord+".";
                buy.interactable=selectionBalance>=price&&string.IsNullOrEmpty(reason)&&bagFull.Length==0;
                if(!buy.interactable)_status.text=!string.IsNullOrEmpty(reason)?reason:bagFull.Length>0?bagFull:notEnough;
                else if(_status.text=="Not enough coins."||_status.text=="Not enough crystals.")_status.text=string.Empty;
            }
            else owned.text=(_cleanInventory?string.Empty:"Owned\n")+_session.Progress.GetItemCount(_item.Id);
            if(UsesShopModal&&_shopModalStatus!=null)_shopModalStatus.text=_status.text;
            if (_cleanInventory && !_shop)
            {
                if (_inventoryModalStatus != null) _inventoryModalStatus.text = _status.text;
                BindInventoryMonsterItems();
            }
            CommerceUi.Navigate(ActiveModal??transform);
            foreach(var control in ActiveDetail.GetComponentsInChildren<Button>())if(control.name==previousFocus&&control.interactable){CommerceUi.Focus(control);return;}
        }
        private static Button BindButton(Transform parent,string name,Action action)
        {var button=parent.Find(name).GetComponent<Button>();button.onClick.RemoveAllListeners();button.onClick.AddListener(()=>action());return button;}
        private static void SetMonsterMotion(Image image,bool enabled)
        {if(image.TryGetComponent<MonsterIdleMotion>(out var motion))motion.SetMotionEnabled(enabled);}
        private void SetMonsterElementIcon(Transform parent,MonsterDefinition monster,bool visible,string prefix)
        {
            var element=parent.Find(prefix+" Monster Element")?.GetComponent<Image>();
            int e=visible&&monster!=null?(int)monster.Element:-1;
            if(element!=null){element.sprite=e>=0&&e<_monsterElementIcons.Length?_monsterElementIcons[e]:null;element.gameObject.SetActive(element.sprite!=null);}
        }
        private bool IsOwned(string id){foreach(var m in _session.GetOwnedMonsters(_starter,_monsters))if(m.Id==id)return true;return false;}
        public void ConfirmPurchase()
        {
            if(!_shop||(_item==null&&_monster==null)||AevarethCardEntrance.IsDismissing(ActiveDetail))return;
            if(!_confirmation){_confirmation=true;ShowDetail();return;}
            if(_lastActionFrame==Time.frameCount)return;_lastActionFrame=Time.frameCount;
            bool success=_item!=null?_session.TryPurchaseItem(_catalog,_item.Id,_quantity,_transaction):_session.TryPurchaseMonster(_catalog,_monster,_starter,_maps,_transaction,_monsters);
            if(!success){_status.text=_session.LastError;AevarethUiRuntime.PlayCue("sfx_shop_buy_reject");ShowDetail();return;}
            // Saved first; the confirmation line, rolling wallet and tile pop only present it.
            _status.text=_item!=null?"+"+_quantity+" "+_item.DisplayName:_monster.GetFormName(_monster.GetEvolutionStage(_catalog.MonsterPurchaseLevelFor(_monster)))+" joined your collection.";
            var purchased=_selectionOrigin;
            AevarethUiRuntime.PlayCue("ui_purchase");_changed?.Invoke();
            DismissAfterWrite(() => CelebratePurchase(purchased));
        }
        private bool _keepScroll;
        private void DismissAfterWrite(Action finished)
        {
            AevarethCardEntrance.Dismiss(ActiveDetail, () =>
            {
                _item=null;_monster=null;_confirmation=false;_keepScroll=true;
                RefreshProducts();ShowDetail();FocusDefault();
                finished();
            });
        }
        private void DismissSelection()
        {
            AevarethCardEntrance.Dismiss(ActiveDetail, () => { ResetSelection(); ShowDetail(); FocusDefault(); });
        }
        public bool CancelSelection()
        {
            if(CancelMonsterItemTargets())return true;
            if(_item==null&&_monster==null)return false;
            if(_confirmation&&!_unifiedShop)
            {
                _confirmation=false;ShowDetail();
                if(UsesShopModal)FocusSelectionAction();else FocusDefault();
            }
            else DismissSelection();
            return true;
        }
    }
}
