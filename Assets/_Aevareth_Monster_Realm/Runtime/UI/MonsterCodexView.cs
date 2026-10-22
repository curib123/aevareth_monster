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
                Art(_cards[i].Art,entry.Monster.GetFrontForLevel(1),new Vector2(150,80),new Vector2(210,166));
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
            if(_bounds.Count==0)for(int i=0;i<Math.Min(_sprites.Length,_visibleRects.Length);i++)if(_sprites[i]!=null)_bounds[_sprites[i]]=_visibleRects[i];
            Rect bounds=sprite!=null&&_bounds.TryGetValue(sprite,out Rect value)?value:new Rect(0,0,1,1);
            MonsterSilhouetteLayout.Fit(image,sprite,bounds,ground,maximum);
        }
        public void ApplyLayout()
        {
            if(_frame==null)return;
            Canvas canvas=GetComponentInParent<Canvas>();Vector2 size=((RectTransform)canvas.transform).rect.size;
            RenderTexture target=canvas.worldCamera!=null?canvas.worldCamera.targetTexture:null;
            Vector2 display=target!=null?new Vector2(target.width,target.height):new Vector2(Screen.width,Screen.height);
            if(display.x<=0||display.y<=0)return;
            Rect safe=target!=null?new Rect(Vector2.zero,display):Screen.safeArea;if(safe.width<=0||safe.height<=0)safe=new Rect(Vector2.zero,display);
            Vector2 origin=Vector2.Scale(size,safe.min/display),available=Vector2.Scale(size,safe.size/display);
            _frame.anchorMin=_frame.anchorMax=Vector2.zero;_frame.pivot=Vector2.one*.5f;_frame.sizeDelta=new Vector2(1080,1920);
            _frame.anchoredPosition=origin+available*.5f;_frame.localScale=Vector3.one*Mathf.Min(available.x/1080,available.y/1920);
            _lastSize=size;_lastSafe=Screen.safeArea;
        }
        private void LateUpdate()
        {
            if(!IsOpen)return;
            if(((RectTransform)transform).rect.size!=_lastSize||Screen.safeArea!=_lastSafe)ApplyLayout();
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
