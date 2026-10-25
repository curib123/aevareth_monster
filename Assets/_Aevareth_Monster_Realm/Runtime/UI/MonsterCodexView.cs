using System;
using System.Collections;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Read-only field journal. It never calls a WorldSession mutation or save API.</summary>
    public sealed partial class MonsterCodexView : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private MonsterDefinition[] _catalog=Array.Empty<MonsterDefinition>();
        [SerializeField] private MapDefinition[] _maps=Array.Empty<MapDefinition>();
        [SerializeField] private RectTransform _frame;
        [SerializeField] private GameObject _library, _detail;
        [SerializeField] private CanvasGroup _surface;
        [SerializeField] private InputField _search;
        [SerializeField] private Dropdown _element, _discovery;
        [SerializeField] private Button _filterToggle;
        [SerializeField] private GameObject _filterPanel;
        [SerializeField] private MonsterCodexCard[] _cards=Array.Empty<MonsterCodexCard>();
        [SerializeField] private Text _progress, _pageLabel, _empty, _resultLabel;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private Button _close, _clear, _previous, _next, _detailBack, _backArt, _overview, _skillsTab, _readMore;
        [SerializeField] private Button[] _forms=Array.Empty<Button>();
        [SerializeField] private Image _monsterArt;
        [SerializeField] private Text _detailTitle, _detailElement, _formLabel, _detailBody;
        [SerializeField] private ScrollRect _detailScroll, _monsterScroll;
        [SerializeField] private RectTransform _equippedRoot;
        [SerializeField] private Text _stats, _equippedLabel;
        [SerializeField] private SkillCardPanel[] _equippedPanels=Array.Empty<SkillCardPanel>();
        [SerializeField] private SkillCardPanel[] _skillPanels=Array.Empty<SkillCardPanel>();
        [SerializeField] private ProgressionCelebrationGraphic _runes;
        [SerializeField] private Sprite[] _sprites=Array.Empty<Sprite>();
        [SerializeField] private Rect[] _visibleRects=Array.Empty<Rect>();
        private readonly Dictionary<Sprite,Rect> _bounds=new Dictionary<Sprite,Rect>();
        private readonly List<KeyValuePair<Button,UnityAction>> _listeners=new List<KeyValuePair<Button,UnityAction>>();
        private MonsterCodexIndex _index;
        private IReadOnlyList<MonsterCodexEntry> _results=Array.Empty<MonsterCodexEntry>();
        private MonsterCodexEntry _entry;
        private Action _closed;
        private Button _returnCard;
        private int _form,_cancelFrame=-1;
        private Vector2 _libraryOffset;
        private GameObject _lastFocus;
        private bool _back,_popupWasOpen,_filtersOpen;
        [SerializeField] private bool _gilded;
        private Vector2 _lastSize;
        private Rect _lastSafe;
        private Vector2 _lastDisplay;
        private Canvas _layoutCanvas;
        private CommerceHost _commerceHost;
        private Vector2 _detailArtGround = new Vector2(540f, 1115f);
        private Vector2 _detailArtMaximum = new Vector2(440f, 420f);
        public bool IsOpen { get; private set; }
        public bool IsDetailOpen=>IsOpen&&_detail!=null&&_detail.activeSelf;
        public int ResultCount=>_results.Count;
        public int PageCount=>1;
        public RectTransform LibraryRoot=>_library!=null?(RectTransform)_library.transform:null;
        public RectTransform DetailRoot=>_detail!=null?(RectTransform)_detail.transform:null;
        public RectTransform Frame=>_frame;

        private void OnEnable()
        {
            Listen(_close,Close);Listen(_clear,ClearFilters);
            Listen(_filterToggle,()=>SetFiltersOpen(!_filtersOpen));
            Listen(_detailBack,BackToLibrary);Listen(_backArt,()=>{_back=!_back;RefreshDetail();});
            Listen(_overview,()=>SetTab(false));Listen(_skillsTab,()=>SetTab(true));
            Listen(_readMore,AdvanceReading);
            for(int i=0;i<_forms.Length;i++){int form=i;Listen(_forms[i],()=>SelectForm(form));}
            if(_search!=null)_search.onValueChanged.AddListener(SearchChanged);
            if(_search!=null)_search.onEndEdit.AddListener(SearchEnded);
            if(_element!=null)_element.onValueChanged.AddListener(FilterChanged);
            if(_discovery!=null)_discovery.onValueChanged.AddListener(FilterChanged);
            if(_bounds.Count==0)for(int i=0;i<Math.Min(_sprites.Length,_visibleRects.Length);i++)if(_sprites[i]!=null)_bounds[_sprites[i]]=_visibleRects[i];
            ApplyLayout();
        }
        private void OnDisable()
        {
            foreach(var pair in _listeners)if(pair.Key!=null)pair.Key.onClick.RemoveListener(pair.Value);_listeners.Clear();
            if(_search!=null)_search.onValueChanged.RemoveListener(SearchChanged);
            if(_search!=null)_search.onEndEdit.RemoveListener(SearchEnded);
            if(_element!=null)_element.onValueChanged.RemoveListener(FilterChanged);
            if(_discovery!=null)_discovery.onValueChanged.RemoveListener(FilterChanged);
            StopAllCoroutines();if(_surface!=null)_surface.alpha=1;
            if(!IsOpen)return;
            IsOpen=false;Action callback=_closed;_closed=null;callback?.Invoke();
        }
        public void Open(WorldSession session,string starterId,Action closed)
        {
            _index=new MonsterCodexIndex(_catalog,_maps,session?.Progress,starterId);
            _closed=closed;IsOpen=true;_entry=null;_popupWasOpen=false;_lastFocus=null;_returnCard=null;
            gameObject.SetActive(true);_library.SetActive(true);_detail.SetActive(false);
            _filtersOpen=false;if(_filterPanel!=null)_filterPanel.SetActive(false);
            _search.SetTextWithoutNotify(string.Empty);_element.SetValueWithoutNotify(0);_discovery.SetValueWithoutNotify(0);
            _progress.text=_index.DiscoveredCount+" / "+_index.Entries.Count+" discovered" + (_gilded ? string.Empty : "   ·   "+_index.OwnedCount+" bonded");
            _progressFill.anchorMax=new Vector2(_index.Entries.Count==0?0:(float)_index.DiscoveredCount/_index.Entries.Count,1);
            RefreshResults();ApplyLayout();FocusFirst();if(Application.isPlaying)StartCoroutine(Reveal());else if(_surface!=null)_surface.alpha=1;
        }
        public void Close()
        {
            if(!IsOpen)return;
            IsOpen=false;Action callback=_closed;_closed=null;
            gameObject.SetActive(false);callback?.Invoke();
        }
        private IEnumerator Reveal()
        {
            bool still=PlayerPrefs.GetInt("Aevareth.Presentation.ReducedMotion",0)!=0;
            if(_surface==null||still)yield break;
            for(float age=0;age<.16f;age+=Time.unscaledDeltaTime){_surface.alpha=Mathf.Lerp(.55f,1,age/.16f);yield return null;}
            _surface.alpha=1;
        }
        private void Listen(Button button,UnityAction action)
        {if(button==null)return;button.onClick.AddListener(action);_listeners.Add(new KeyValuePair<Button,UnityAction>(button,action));}
        private void AdvanceReading()
        {
            if(_detailScroll==null||_detailScroll.content==null||_detailScroll.viewport==null)return;
            _detailScroll.StopMovement();
            float overflow=Mathf.Max(0,_detailScroll.content.rect.height-_detailScroll.viewport.rect.height);
            float page=Mathf.Max(1,_detailScroll.viewport.rect.height-40);
            _detailScroll.verticalNormalizedPosition=_detailScroll.verticalNormalizedPosition<.001f?1:
                Mathf.Max(0,_detailScroll.verticalNormalizedPosition-page/Mathf.Max(1,overflow));
        }
        private void SearchChanged(string _) { RefreshResults(); }
        private void SearchEnded(string _)
        {
            if(!IsOpen||EventSystem.current==null)return;
            var input=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            // InputField handles Escape before the parent's LateUpdate. Consume that same Cancel.
            if(input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame())
            {_cancelFrame=Time.frameCount;Select(_close);}
        }
        private void FilterChanged(int _) { RefreshResults(); }
        private void ClearFilters()
        { SetFilter(string.Empty,-1,CodexDiscovery.All);FocusFirst(); }
        private void SetFiltersOpen(bool open)
        {
            _filtersOpen=open;
            if(!open){_element.Hide();_discovery.Hide();}
            if(_filterPanel!=null)_filterPanel.SetActive(open);
            if(_frame!=null)LayoutLibrary(_frame.rect.size);
            ConfigureNavigation();
            Select(open?(Selectable)_element:_filterToggle);
            _lastFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
        }
        public void SetFilter(string search,int element,CodexDiscovery discovery)
        { _search.SetTextWithoutNotify(search??string.Empty);_element.SetValueWithoutNotify(Mathf.Clamp(element+1,0,10));_discovery.SetValueWithoutNotify((int)discovery);RefreshResults(); }
        public void SelectForm(int index)
        {if(_entry==null||!_entry.Discovered)return;_form=Mathf.Clamp(index,0,_entry.Forms.Count-1);_back=false;RefreshDetail();}
        public void SetTab(bool skills)
        {if(_entry==null||!_entry.Discovered)return;if(skills&&_skillPanels.Length>0)Select(_skillPanels[0].GetComponent<Button>());else Select(_detailBack);}
        private void RefreshResults()
        {
            if(_index==null)return;
            _results=_index.Query(_search.text,_element.value-1,(CodexDiscovery)_discovery.value);
            for(int i=0;i<_cards.Length;i++)
            {
                bool visible=i<_results.Count;_cards[i].gameObject.SetActive(visible);
                if(!visible){_cards[i].Unbind(i);continue;}
                MonsterCodexEntry entry=_results[i];_cards[i].Bind(entry,OpenEntry);
                _cards[i].SetSelected(_entry!=null&&_entry.Id==entry.Id);
            }
            _empty.gameObject.SetActive(_results.Count==0);
            if(_pageLabel!=null)_pageLabel.gameObject.SetActive(false);
            if(_previous!=null)_previous.gameObject.SetActive(false);
            if(_next!=null)_next.gameObject.SetActive(false);
            _resultLabel.text=_results.Count+" field entr"+(_results.Count==1?"y":"ies")+" \u00b7 select a creature to inspect";
            if(_filterToggle!=null&&_filterToggle.targetGraphic!=null)
                _filterToggle.targetGraphic.color=_element.value>0||_discovery.value>0?new Color(.83f,.68f,.39f):new Color(.32f,.43f,.59f,.9f);
            if(_frame!=null)LayoutLibrary(_frame.rect.size);
            if(_monsterScroll!=null){_monsterScroll.StopMovement();_monsterScroll.verticalNormalizedPosition=1;}
            ConfigureNavigation();
        }
        private void OpenEntry(MonsterCodexEntry entry)
        {
            _entry=entry;_form=0;_back=false;_returnCard=null;
            if(entry.Owned)for(int i=0;i<entry.Forms.Count;i++)if(entry.Forms[i].Level<=entry.CompanionLevel)_form=i;
            foreach(var card in _cards)
            {
                bool selected=card.gameObject.activeSelf&&card.gameObject.name=="CodexEntry_"+entry.Id;
                card.SetSelected(selected);if(selected)_returnCard=card.Button;
            }
            if(_monsterScroll!=null){_monsterScroll.StopMovement();_libraryOffset=_monsterScroll.content.anchoredPosition;}
            _library.SetActive(false);_detail.SetActive(true);RefreshDetail();ConfigureNavigation();
            if(_detailScroll!=null){Canvas.ForceUpdateCanvases();_detailScroll.StopMovement();_detailScroll.verticalNormalizedPosition=1;}
            Select(_detailBack);_lastFocus=_detailBack!=null?_detailBack.gameObject:null;
            if(Application.isPlaying)StartCoroutine(Reveal());
        }
        public void BackToLibrary()
        {
            _detail.SetActive(false);_library.SetActive(true);_cancelFrame=Time.frameCount;
            ConfigureNavigation();
            if(_monsterScroll!=null){Canvas.ForceUpdateCanvases();_monsterScroll.StopMovement();_monsterScroll.content.anchoredPosition=_libraryOffset;}
            var target=_returnCard!=null&&_returnCard.gameObject.activeInHierarchy?_returnCard:_cards.Length>0?_cards[0].Button:_close;
            Select(target);_lastFocus=target!=null?target.gameObject:null;
        }
        private void Art(Image image,Sprite sprite,Vector2 ground,Vector2 maximum)
        {
            if (image == _monsterArt) { ground = _detailArtGround; maximum = _detailArtMaximum; }
            else if (image != null && image.transform.parent is RectTransform card)
            {
                // Fixed text reservations keep short-tablet cards legible. Only the art band flexes.
                ground = new Vector2(card.rect.width * .5f, 92f);
                maximum = new Vector2(card.rect.width * .70f, Mathf.Max(1f, card.rect.height - 150f));
            }
            if(_bounds.Count==0)for(int i=0;i<Math.Min(_sprites.Length,_visibleRects.Length);i++)if(_sprites[i]!=null)_bounds[_sprites[i]]=_visibleRects[i];
            Rect bounds=sprite!=null&&_bounds.TryGetValue(sprite,out Rect value)?value:new Rect(0,0,1,1);
            MonsterSilhouetteLayout.Fit(image,sprite,bounds,ground,maximum);
        }
        public void ApplyLayout()
        {
            if (_frame == null) return;
            if (_layoutCanvas == null) _layoutCanvas = GetComponentInParent<Canvas>();
            Canvas canvas = _layoutCanvas;
            RectTransform parent = _frame.parent as RectTransform;
            if (canvas == null || parent == null) return;
            RectTransform canvasRect = (RectTransform)canvas.transform;
            PortraitResponsiveLayout.GetDisplayBounds(canvas, out Vector2 display, out Rect safe);
            if (display.x <= 0f || display.y <= 0f) return;
            var canvasMetrics = PortraitResponsiveLayout.Calculate(canvasRect.rect.size, display, safe);
            Vector2 localMin = (Vector2)parent.InverseTransformPoint(canvasRect.TransformPoint(canvasRect.rect.min + canvasMetrics.SafeRect.min)) - parent.rect.min;
            Vector2 localMax = (Vector2)parent.InverseTransformPoint(canvasRect.TransformPoint(canvasRect.rect.min + canvasMetrics.SafeRect.max)) - parent.rect.min;
            var metrics = PortraitResponsiveLayout.Calculate(parent.rect.size, parent.rect.size, new Rect(localMin, localMax - localMin));
            PortraitResponsiveLayout.ApplyRoot(_frame, metrics);
            LayoutLibrary(metrics.LogicalSize);
            LayoutDetails(metrics.LogicalSize);
            _lastFocus=null;
            _lastSize = ((RectTransform)transform).rect.size; _lastSafe = safe; _lastDisplay = display;
        }

        private void LayoutLibrary(Vector2 size)
        {
            if(_library==null)return;
            RectTransform root=(RectTransform)_library.transform;PortraitResponsiveLayout.Stretch(root);
            float width=size.x,height=size.y,inner=width-96f;
            if (_gilded) { LayoutGildedLibrary(size); return; }
            // The fixed app header and dock belong to the library, outside both clipped lists.
            CodexPlace(root,"CodexTitle",width*.5f-85f,height-215f,inner-170f,90f);
            CodexPlace(root,"CodexCloseButton",width-116f,height-225f,136f,132f);
            CodexPlace(root,"CodexProgress",width*.5f,height-280f,inner,42f);
            if(_progressFill!=null)_progressFill.parent.gameObject.SetActive(false);
            if(_resultLabel!=null)_resultLabel.gameObject.SetActive(false);
            float searchWidth=inner-216f;
            CodexPlace(root,"CodexSearch",48f+searchWidth*.5f,height-360f,searchWidth,96f);
            CodexPlace(root,"CodexClearSearch",width-204f,height-360f,96f,96f);
            CodexPlace(root,"CodexFilterToggle",width-96f,height-360f,96f,96f);
            CodexPlace(root,"Codex Filter Panel",width*.5f,height-488f,inner,96f);
            if(_filterPanel!=null)
            {
                var filterRoot=(RectTransform)_filterPanel.transform;float filterWidth=(inner-16f)*.5f;
                CodexPlace(filterRoot,"CodexElementFilter",filterWidth*.5f,48f,filterWidth,96f);
                CodexPlace(filterRoot,"CodexDiscoveryFilter",inner-filterWidth*.5f,48f,filterWidth,96f);
            }
            float bottom=200f,top=height-430f-(_filtersOpen?120f:0f);
            CodexPlace(root,"Codex Monster Scroll",width*.5f,(bottom+top)*.5f,inner,Mathf.Max(1f,top-bottom));
            CodexPlace(root,"CodexEmptyState",width*.5f,(bottom+top)*.5f,inner-40f,220f);
            if(_monsterScroll==null||_monsterScroll.content==null)return;
            float cardWidth=inner-26f,cardHeight=Mathf.Min(400f,cardWidth*.42f),gap=24f;
            SetContentSize(_monsterScroll.content,Mathf.Max(0,_results.Count*(cardHeight+gap)-gap));
            for(int i=0;i<_cards.Length;i++)if(_cards[i]!=null&&_cards[i].gameObject.activeSelf)
            {
                PlaceTop((RectTransform)_cards[i].transform,cardWidth*.5f,i*(cardHeight+gap),cardWidth,cardHeight);
                _cards[i].FitPortrait();
            }
        }
        private void LayoutDetails(Vector2 size)
        {
            if(_detail==null)return;
            RectTransform root=(RectTransform)_detail.transform;PortraitResponsiveLayout.Stretch(root);
            float width=size.x,height=size.y,inner=width-96f;
            CodexPlace(root,"CodexDetailTitle",width*.5f-70f,height-88f,inner-180f,112f);
            CodexPlace(root,"CodexDetailBack",width-110f,height-88f,132f,132f);
            CodexPlace(root,"CodexDetailElement",width*.5f,height-176f,inner,48f);
            float artHeight=Mathf.Clamp(height-1430f,290f,420f),artTop=height-218f,artBottom=artTop-artHeight;
            CodexPlace(root,"Portrait Disc",width*.5f,(artTop+artBottom)*.5f,artHeight,artHeight);
            CodexPlace(root,"Codex Alchemy",width*.5f,(artTop+artBottom)*.5f,artHeight-30f,artHeight-30f);
            _detailArtGround=new Vector2(width*.5f,artBottom+6f);_detailArtMaximum=new Vector2(inner*.65f,artHeight-12f);
            if(_monsterArt!=null&&_monsterArt.sprite!=null){Color tint=_monsterArt.color;Art(_monsterArt,_monsterArt.sprite,_detailArtGround,_detailArtMaximum);_monsterArt.color=tint;}
            CodexPlace(root,"CodexBackArtButton",width-155f,artBottom+64f,215f,112f);
            CodexPlace(root,"CodexDetailBody",width*.5f,artBottom-54f,inner,88f);
            CodexPlace(root,"CodexFormLabel",width*.5f,artBottom-126f,inner,44f);
            float formWidth=(inner-48f)/5f;
            for(int i=0;i<_forms.Length;i++)if(_forms[i]!=null)PortraitResponsiveLayout.Place((RectTransform)_forms[i].transform,48f+formWidth*.5f+i*(formWidth+12f),artBottom-200f,formWidth,92f);
            CodexPlace(root,"CodexDetailStats",width*.5f,artBottom-306f,inner,100f);
            CodexPlace(root,"CodexEquippedLabel",width*.5f,artBottom-394f,inner,42f);
            CodexPlace(root,"Codex Equipped Skills",width*.5f,artBottom-552f,inner,264f);
            if(_equippedRoot!=null)
                for(int i=0;i<_equippedPanels.Length;i++)if(_equippedPanels[i]!=null)
                    PortraitResponsiveLayout.Place((RectTransform)_equippedPanels[i].transform,(inner-16f)*.25f+(i%2)*(inner+16f)*.5f,202f-(i/2)*140f,(inner-16f)*.5f,124f);
            float skillTop=artBottom-748f,bottom=82f;
            CodexPlace(root,"CodexSkillLibraryLabel",width*.5f,skillTop+34f,inner,42f);
            CodexPlace(root,"Codex Skill Library",width*.5f,(bottom+skillTop)*.5f,inner,Mathf.Max(1f,skillTop-bottom));
            CodexPlace(root,"CodexReferenceHint",width*.5f,35f,inner,42f);
            if(_detailScroll!=null&&_detailScroll.content!=null)
            {
                const float rowHeight=196f,gap=18f;float rowWidth=inner-26f;
                SetContentSize(_detailScroll.content,_skillPanels.Length*(rowHeight+gap)-gap);
                for(int i=0;i<_skillPanels.Length;i++)if(_skillPanels[i]!=null)PlaceTop((RectTransform)_skillPanels[i].transform,rowWidth*.5f,i*(rowHeight+gap),rowWidth,rowHeight);
            }
        }
        private static void SetContentSize(RectTransform rect,float height)
        {rect.anchorMin=new Vector2(0,1);rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,1);rect.sizeDelta=new Vector2(0,height);}
        private static void PlaceTop(RectTransform rect,float x,float top,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=new Vector2(x,-top);rect.sizeDelta=new Vector2(width,height);}
        private static void CodexPlace(RectTransform parent, string name, float x, float y, float width, float height) =>
            PortraitResponsiveLayout.Place(parent.Find(name) as RectTransform, x, y, width, height);
        private void LateUpdate()
        {
            if(!IsOpen)return;
            if (_commerceHost == null) _commerceHost = GetComponentInParent<CommerceHost>();
            if (_commerceHost != null && _commerceHost.CoversInput) return;
            if (_layoutCanvas == null) _layoutCanvas = GetComponentInParent<Canvas>();
            PortraitResponsiveLayout.GetDisplayBounds(_layoutCanvas, out Vector2 display, out Rect safe);
            if(((RectTransform)transform).rect.size!=_lastSize||safe!=_lastSafe||display!=_lastDisplay)ApplyLayout();
            if(IsDetailOpen&&_monsterArt!=null&&_monsterArt.enabled)
                _monsterArt.rectTransform.localScale=Vector3.one*(1+(PlayerPrefs.GetInt("Aevareth.Presentation.ReducedMotion",0)!=0?0:Mathf.Sin(Time.unscaledTime*1.6f)*.009f));
            bool popup=(_element as CodexDropdown)?.IsOpen==true||(_discovery as CodexDropdown)?.IsOpen==true;
            if(popup||_popupWasOpen){_popupWasOpen=popup;return;}
            if(EventSystem.current==null)return;
            var input=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if(input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame()){Cancel();return;}
            GameObject focus=EventSystem.current.currentSelectedGameObject;
            Transform page=IsDetailOpen?_detail.transform:_library.transform;
            if(focus==null||!focus.activeInHierarchy||!focus.transform.IsChildOf(page))
            {if(IsDetailOpen)Select(_detailBack);else FocusFirst();focus=EventSystem.current.currentSelectedGameObject;}
            if(focus!=_lastFocus)
            {
                _lastFocus=focus;
                if(focus!=null)RevealFocus(IsDetailOpen?_detailScroll:_monsterScroll,focus.transform as RectTransform);
            }
        }
        private void ConfigureNavigation()
        {
            GameObject page=IsDetailOpen?_detail:_library;if(page==null)return;
            var controls=new List<Selectable>();
            foreach(var control in page.GetComponentsInChildren<Selectable>())if(control.IsInteractable())controls.Add(control);
            for(int i=0;i<controls.Count;i++)
            {
                var nav=new Navigation{mode=Navigation.Mode.Explicit};
                nav.selectOnUp=nav.selectOnLeft=controls[(i+controls.Count-1)%controls.Count];
                nav.selectOnDown=nav.selectOnRight=controls[(i+1)%controls.Count];
                controls[i].navigation=nav;
            }
        }
        private static void RevealFocus(ScrollRect scroll,RectTransform rect)
        {
            if(scroll==null||scroll.content==null||scroll.viewport==null||rect==null||!rect.IsChildOf(scroll.content))return;
            Canvas.ForceUpdateCanvases();
            Bounds bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,rect);
            Rect viewport=scroll.viewport.rect;float offset=scroll.content.anchoredPosition.y;
            if(bounds.max.y>viewport.yMax)offset-=bounds.max.y-viewport.yMax;
            else if(bounds.min.y<viewport.yMin)offset+=viewport.yMin-bounds.min.y;
            scroll.StopMovement();scroll.content.anchoredPosition=new Vector2(scroll.content.anchoredPosition.x,Mathf.Clamp(offset,0,Mathf.Max(0,scroll.content.rect.height-viewport.height)));
        }
        private void Cancel()
        {
            if(_cancelFrame==Time.frameCount)return;_cancelFrame=Time.frameCount;
            if(_search.isFocused){_search.DeactivateInputField();Select(_close);return;}
            if(IsDetailOpen)BackToLibrary();else if(_filtersOpen)SetFiltersOpen(false);else Close();
        }
        public void OnCancel(BaseEventData eventData){Cancel();eventData.Use();}
        private void FocusFirst(){if(_results.Count>0&&_cards.Length>0)Select(_cards[0].Button);else Select(_clear);}
        private static void Select(Selectable control)
        {if(control!=null&&control.isActiveAndEnabled&&EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(control.gameObject);}
    }
}
