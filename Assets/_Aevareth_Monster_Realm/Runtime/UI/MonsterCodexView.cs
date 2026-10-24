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
        [SerializeField] private MonsterCodexCard[] _cards=Array.Empty<MonsterCodexCard>();
        [SerializeField] private Text _progress, _pageLabel, _empty, _resultLabel;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private Button _close, _clear, _previous, _next, _detailBack, _backArt, _overview, _skillsTab, _readMore;
        [SerializeField] private Button[] _forms=Array.Empty<Button>();
        [SerializeField] private Image _monsterArt;
        [SerializeField] private Text _detailTitle, _detailElement, _formLabel, _detailBody;
        [SerializeField] private ScrollRect _detailScroll;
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
        private int _page,_form,_cancelFrame=-1;
        private bool _back,_skills,_popupWasOpen;
        private Vector2 _lastSize;
        private Rect _lastSafe;
        private Vector2 _lastDisplay;
        private Canvas _layoutCanvas;
        private Vector2 _detailArtGround = new Vector2(540f, 1115f);
        private Vector2 _detailArtMaximum = new Vector2(440f, 420f);
        public bool IsOpen { get; private set; }
        public bool IsDetailOpen=>IsOpen&&_detail!=null&&_detail.activeSelf;
        public int ResultCount=>_results.Count;
        public int PageCount=>Math.Max(1,(_results.Count+_cards.Length-1)/Math.Max(1,_cards.Length));

        private void OnEnable()
        {
            Listen(_close,Close);Listen(_clear,ClearFilters);Listen(_previous,()=>Page(-1));Listen(_next,()=>Page(1));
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
            _closed=closed;IsOpen=true;_page=0;_entry=null;_popupWasOpen=false;
            gameObject.SetActive(true);_library.SetActive(true);_detail.SetActive(false);
            _search.SetTextWithoutNotify(string.Empty);_element.SetValueWithoutNotify(0);_discovery.SetValueWithoutNotify(0);
            _progress.text=_index.DiscoveredCount+" / "+_index.Entries.Count+" discovered   ·   "+_index.OwnedCount+" bonded";
            _progressFill.anchorMax=new Vector2(_index.Entries.Count==0?0:(float)_index.DiscoveredCount/_index.Entries.Count,1);
            RefreshResults();ApplyLayout();if(Application.isPlaying)StartCoroutine(Reveal());else if(_surface!=null)_surface.alpha=1;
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
        private void SearchChanged(string _) { _page=0;RefreshResults(); }
        private void SearchEnded(string _)
        {
            if(!IsOpen||EventSystem.current==null)return;
            var input=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            // InputField handles Escape before the parent's LateUpdate. Consume that same Cancel.
            if(input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame())
            {_cancelFrame=Time.frameCount;Select(_close);}
        }
        private void FilterChanged(int _) { _page=0;RefreshResults(); }
        private void ClearFilters()
        { SetFilter(string.Empty,-1,CodexDiscovery.All);FocusFirst(); }
        public void SetFilter(string search,int element,CodexDiscovery discovery)
        { _search.SetTextWithoutNotify(search??string.Empty);_element.SetValueWithoutNotify(Mathf.Clamp(element+1,0,10));_discovery.SetValueWithoutNotify((int)discovery);_page=0;RefreshResults(); }
        public void SelectForm(int index)
        {if(_entry==null||!_entry.Discovered)return;_form=Mathf.Clamp(index,0,_entry.Forms.Count-1);_back=false;RefreshDetail();}
        public void SetTab(bool skills)
        {if(_entry==null||!_entry.Discovered)return;_skills=skills;RefreshDetail();}
        private void Page(int direction)
        { _page=Mathf.Clamp(_page+direction,0,PageCount-1);RefreshResults();FocusFirst(); }
        private void RefreshResults()
        {
            if(_index==null)return;
            _results=_index.Query(_search.text,_element.value-1,(CodexDiscovery)_discovery.value);
            _page=Mathf.Clamp(_page,0,PageCount-1);
            for(int i=0;i<_cards.Length;i++)
            {
                int index=_page*_cards.Length+i;bool visible=index<_results.Count;_cards[i].gameObject.SetActive(visible);
                if(!visible)continue;
                MonsterCodexEntry entry=_results[index];_cards[i].Bind(entry,OpenEntry);
                if (_cards[i].Panel == null) Art(_cards[i].Art,entry.Monster.GetFrontForLevel(1),new Vector2(150,80),new Vector2(210,166));
                if(!entry.Discovered)_cards[i].Art.color=Color.black;
            }
            _empty.gameObject.SetActive(_results.Count==0);
            _pageLabel.text="PAGE "+(_page+1)+" / "+PageCount;
            _resultLabel.text=_results.Count+" field entr"+(_results.Count==1?"y":"ies")+"   ·   tap a portrait to inspect";
            _previous.interactable=_page>0;_next.interactable=_page+1<PageCount;
        }
        private void OpenEntry(MonsterCodexEntry entry)
        {
            _entry=entry;_form=0;_back=false;_skills=false;
            foreach(var card in _cards)if(card.gameObject.name=="CodexEntry_"+entry.Id)_returnCard=card.Button;
            _library.SetActive(false);_detail.SetActive(true);RefreshDetail();
            Select(_detailBack);if(Application.isPlaying)StartCoroutine(Reveal());
        }
        public void BackToLibrary()
        {
            _detail.SetActive(false);_library.SetActive(true);_cancelFrame=Time.frameCount;
            Select(_returnCard!=null&&_returnCard.gameObject.activeInHierarchy?_returnCard:_close);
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
            _lastSize = ((RectTransform)transform).rect.size; _lastSafe = safe; _lastDisplay = display;
        }

        private void LayoutLibrary(Vector2 size)
        {
            if (_library == null) return;
            RectTransform root = (RectTransform)_library.transform;
            PortraitResponsiveLayout.Stretch(root);
            float width = size.x, height = size.y, inner = width - 120f;
            if (_cards.Length > 0 && _cards[0].Panel != null)
            {
                LayoutSharedCards(root, width, height, inner);
                return;
            }
            CodexPlace(root, "CodexEyebrow", 64f + (width - 490f) * .5f, height - 90f, width - 490f, 54f);
            CodexPlace(root, "CodexTitle", width * .5f, height - 200f, inner, 100f);
            CodexPlace(root, "CodexProgress", width * .5f, height - 290f, inner, 55f);
            CodexPlace(root, "Discovery Track", width * .5f, height - 335f, inner, 8f);
            CodexPlace(root, "CodexSearch", 60f + (inner - 200f) * .5f, height - 425f, inner - 200f, 132f);
            CodexPlace(root, "CodexClearSearch", width - 150f, height - 425f, 180f, 132f);
            float filterWidth = (inner - 24f) * .5f;
            CodexPlace(root, "CodexElementFilter", 60f + filterWidth * .5f, height - 580f, filterWidth, 132f);
            CodexPlace(root, "CodexDiscoveryFilter", width - 60f - filterWidth * .5f, height - 580f, filterWidth, 132f);
            CodexPlace(root, "CodexResults", width * .5f, height - 680f, inner, 46f);
            float cardWidth = (width - 100f - 48f) / 3f;
            float cardHeight = (height - 1080f - 48f) / 3f;
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] == null) continue;
                RectTransform card = (RectTransform)_cards[i].transform;
                PortraitResponsiveLayout.Place(card, 50f + cardWidth * .5f + (i % 3) * (cardWidth + 24f),
                    height - 730f - cardHeight * .5f - (i / 3) * (cardHeight + 24f), cardWidth, cardHeight);
                CodexPlace(card, "Codex Number", cardWidth * .5f, cardHeight - 26f, cardWidth - 24f, 32f);
                CodexPlace(card, "Codex Name", cardWidth * .5f, 59f, cardWidth - 22f, 46f);
                CodexPlace(card, "Codex State", cardWidth * .5f, 18f, cardWidth - 22f, 24f);
                if (_cards[i].Art != null && _cards[i].Art.sprite != null)
                {
                    Color tint = _cards[i].Art.color;
                    Art(_cards[i].Art, _cards[i].Art.sprite, Vector2.zero, Vector2.one);
                    _cards[i].Art.color = tint;
                }
            }
            CodexPlace(root, "CodexEmptyState", width * .5f, (height - 730f + 350f) * .5f, inner, 220f);
            CodexPlace(root, "CodexPreviousPage", 215f, 252f, 310f, 132f);
            CodexPlace(root, "CodexNextPage", width - 215f, 252f, 310f, 132f);
            CodexPlace(root, "CodexPage", width * .5f, 252f, width - 760f, 80f);
            CodexPlace(root, "CodexHint", width * .5f, 105f, inner, 110f);
            CodexPlace(_frame, "CodexCloseButton", width - 205f, height - 90f, 290f, 132f);
        }

        private void LayoutSharedCards(RectTransform root, float width, float height, float inner)
        {
            CodexPlace(root,"CodexEyebrow",width*.5f,height-70,inner-240,44);
            CodexPlace(root,"CodexTitle",width*.5f,height-155,inner,90);
            CodexPlace(root,"CodexProgress",width*.5f,height-235,inner,48);
            CodexPlace(root,"Discovery Track",width*.5f,height-280,inner,8);
            CodexPlace(root,"CodexSearch",60+(inner-200)*.5f,height-360,inner-200,104);
            CodexPlace(root,"CodexClearSearch",width-150,height-360,180,104);
            float filter=(inner-24)*.5f;
            CodexPlace(root,"CodexElementFilter",60+filter*.5f,height-485,filter,104);
            CodexPlace(root,"CodexDiscoveryFilter",width-60-filter*.5f,height-485,filter,104);
            CodexPlace(root,"CodexResults",width*.5f,height-560,inner,44);
            float cardHeight=Mathf.Min((height-610-330-24)*.5f,(inner-24)*.5f*1.25f);
            float cardWidth=cardHeight*.8f;
            for(int i=0;i<_cards.Length;i++)
            {
                var card=(RectTransform)_cards[i].transform;
                PortraitResponsiveLayout.Place(card,width*(i%2==0?.27f:.73f),height-610-cardHeight*.5f-(i/2)*(cardHeight+24),cardWidth,cardHeight);
                _cards[i].Panel.FitPortrait();
            }
            CodexPlace(root,"CodexEmptyState",width*.5f,(height-610+330)*.5f,inner,220);
            CodexPlace(root,"CodexPreviousPage",215,235,310,120);
            CodexPlace(root,"CodexNextPage",width-215,235,310,120);
            CodexPlace(root,"CodexPage",width*.5f,235,width-760,80);
            CodexPlace(root,"CodexHint",width*.5f,95,inner,100);
            CodexPlace(_frame,"CodexCloseButton",width-205,height-70,290,104);
        }

        private void LayoutDetails(Vector2 size)
        {
            if (_detail == null) return;
            RectTransform root = (RectTransform)_detail.transform;
            PortraitResponsiveLayout.Stretch(root);
            float width = size.x, height = size.y, inner = width - 120f;
            CodexPlace(root, "CodexDetailBack", 235f, height - 90f, 350f, 132f);
            CodexPlace(root, "CodexDetailTitle", width * .5f, height - 210f, inner, 100f);
            CodexPlace(root, "CodexDetailElement", width * .5f, height - 295f, inner, 60f);
            float notesTop = height * .39f + 40f;
            float portraitBottom = notesTop + 400f, portraitTop = height - 340f;
            float portraitHeight = Mathf.Max(220f, portraitTop - portraitBottom);
            float portraitCenter = (portraitBottom + portraitTop) * .5f;
            float discSize = Mathf.Min(570f, portraitHeight);
            CodexPlace(root, "Portrait Disc", width * .5f, portraitCenter, discSize, discSize);
            CodexPlace(root, "Codex Alchemy", width * .5f, portraitCenter, discSize + 30f, discSize + 30f);
            _detailArtGround = new Vector2(width * .5f, portraitBottom + 10f);
            _detailArtMaximum = new Vector2(Mathf.Min(440f, width * .42f), portraitHeight - 20f);
            if (_monsterArt != null && _monsterArt.sprite != null)
            {
                Color tint = _monsterArt.color;
                Art(_monsterArt, _monsterArt.sprite, _detailArtGround, _detailArtMaximum);
                _monsterArt.color = tint;
            }
            CodexPlace(root, "CodexBackArtButton", width - 190f, portraitBottom + 66f, 260f, 132f);
            CodexPlace(root, "CodexFormLabel", width * .5f, notesTop + 330f, inner, 65f);
            float formWidth = (inner - 48f) / 5f;
            for (int i = 0; i < _forms.Length; i++)
                if (_forms[i] != null) PortraitResponsiveLayout.Place((RectTransform)_forms[i].transform,
                    60f + formWidth * .5f + i * (formWidth + 12f), notesTop + 225f, formWidth, 132f);
            float tabWidth = (inner - 24f) * .5f;
            CodexPlace(root, "CodexOverviewTab", 60f + tabWidth * .5f, notesTop + 70f, tabWidth, 132f);
            CodexPlace(root, "CodexSkillsTab", width - 60f - tabWidth * .5f, notesTop + 70f, tabWidth, 132f);
            CodexPlace(root, "Codex Reading Area", width * .5f, (220f + notesTop - 14f) * .5f, inner, notesTop - 234f);
            CodexPlace(root, "CodexReadMore", width * .5f, 130f, inner, 132f);
            CodexPlace(root, "CodexReferenceHint", width * .5f, 31f, width - 90f, 45f);
        }

        private static void CodexPlace(RectTransform parent, string name, float x, float y, float width, float height) =>
            PortraitResponsiveLayout.Place(parent.Find(name) as RectTransform, x, y, width, height);
        private void LateUpdate()
        {
            if(!IsOpen)return;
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
            if(focus==null||(focus!=_close.gameObject&&!focus.transform.IsChildOf(page)))
            {if(IsDetailOpen)Select(_detailBack);else FocusFirst();}
        }
        private void Cancel()
        {
            if(_cancelFrame==Time.frameCount)return;_cancelFrame=Time.frameCount;
            if(_search.isFocused){_search.DeactivateInputField();Select(_close);return;}
            if(IsDetailOpen)BackToLibrary();else Close();
        }
        public void OnCancel(BaseEventData eventData){Cancel();eventData.Use();}
        private void FocusFirst(){if(_results.Count>0&&_cards.Length>0)Select(_cards[0].Button);else Select(_clear);}
        private static void Select(Selectable control)
        {if(control!=null&&control.isActiveAndEnabled&&EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(control.gameObject);}
    }
}
