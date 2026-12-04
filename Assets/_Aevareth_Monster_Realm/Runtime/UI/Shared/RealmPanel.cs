using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>Native safe portrait sheet with focus containment and one-frame cancel protection.</summary>
    public sealed class RealmPanel:MonoBehaviour,ICancelHandler
    {
        [SerializeField] private RectTransform _overlay,_frame;
        [SerializeField] private RectTransform _body;
        [SerializeField] private Text _title;
        private Canvas _canvas;
        [SerializeField] private Button _close;
        private GameObject _returnFocus;
        private Action _closed;
        private int _openedFrame,_cancelFrame=-1;
        private Func<bool> _backHandler;
        private Vector2 _lastCanvasSize,_lastDisplay;
        private Rect _lastSafe,_lastOwnerRect;
        private Matrix4x4 _lastCanvasToOwner;
        private int _layoutVersion,_revealedLayout=-1;
        private GameObject _lastFocus;
        private bool _hasLayout;
        private float _maximumLogicalHeight;
        public RectTransform Body => _body;
        public bool IsOpen=>_overlay!=null&&_overlay.gameObject.activeSelf;
        public void Open(string title,CommerceUiTheme theme,Action closed)
        {
            _canvas=GetComponentInParent<Canvas>();_closed=closed;_backHandler=null;_cancelFrame=-1;_lastFocus=null;
            if(!IsOpen)_returnFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
#if UNITY_EDITOR
            if(_overlay==null&&!Application.isPlaying)Author(theme);
#endif
            if(_overlay==null)throw new InvalidOperationException("RealmPanel requires its editor-authored hierarchy.");
            _overlay.gameObject.SetActive(true);_overlay.SetAsLastSibling();_openedFrame=Time.frameCount;
            _title.text=title;_close.onClick.RemoveListener(Close);_close.onClick.AddListener(Close);Fit(true);
            AevarethUiRuntime.PlayCue("sfx_ui_modal_open");
        }
#if UNITY_EDITOR
        public void Author(CommerceUiTheme theme)
        {
            if(_overlay!=null)return;
            _overlay=CommerceUi.Rect("Realm Modal Overlay",transform);var shade=_overlay.gameObject.AddComponent<Image>();shade.color=new Color(.025f,.08f,.08f,.82f);
            _frame=CommerceUi.Rect("Realm Safe Portrait",_overlay);
            CommerceUi.Surface("Realm Parchment",_frame,theme,.025f,.025f,.975f,.975f);
            _title=CommerceUi.Text("Realm Panel Title",_frame,"",theme,.075f,.885f,.81f,.96f,46,true);
            _close=CommerceUi.CloseButton("Close Realm Panel",_frame,theme,.82f,.89f,.96f,.97f,null);
            _body=CommerceUi.Rect("Realm Panel Content",_frame,.06f,.06f,.94f,.885f);
            _overlay.gameObject.SetActive(false);
        }
#endif
        private void OnEnable()=>Canvas.willRenderCanvases+=CheckLayout;
        private void CheckLayout(){if(IsOpen)Fit();}
        public void ApplyLayout()=>Fit(true);
        public void SetMaximumLogicalHeight(float cap)
        {
            cap=Mathf.Max(0,cap);if(Mathf.Approximately(cap,_maximumLogicalHeight))return;
            _maximumLogicalHeight=cap;Fit(true);
        }
        private void Fit(bool force=false)
        {
            if(_canvas==null||_overlay==null)return;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas,out var display,out var safe);
            var canvasRect=(RectTransform)_canvas.transform;var owner=_overlay.parent as RectTransform;
            if(owner==null)return;
            var matrix=owner.worldToLocalMatrix*canvasRect.localToWorldMatrix;
            if(!force&&_hasLayout&&canvasRect.rect.size==_lastCanvasSize&&display==_lastDisplay&&safe==_lastSafe&&owner.rect==_lastOwnerRect&&matrix==_lastCanvasToOwner)return;
            _lastCanvasSize=canvasRect.rect.size;_lastDisplay=display;_lastSafe=safe;_lastOwnerRect=owner.rect;_lastCanvasToOwner=matrix;_hasLayout=true;_layoutVersion++;
            // The owner can be a scaled/offset screen. Cover the actual canvas in
            // owner-local coordinates before applying device-safe portrait bounds.
            Vector2 localMin=owner.InverseTransformPoint(canvasRect.TransformPoint(canvasRect.rect.min));
            Vector2 localMax=owner.InverseTransformPoint(canvasRect.TransformPoint(canvasRect.rect.max));
            _overlay.anchorMin=_overlay.anchorMax=Vector2.zero;_overlay.pivot=Vector2.zero;
            _overlay.anchoredPosition=localMin-owner.rect.min;_overlay.sizeDelta=localMax-localMin;_overlay.localScale=Vector3.one;
            var metrics=PortraitResponsiveLayout.Calculate(_overlay.rect.size,display,safe);
            PortraitResponsiveLayout.ApplyRoot(_frame,metrics);
            if(_maximumLogicalHeight>0)_frame.sizeDelta=new Vector2(_frame.sizeDelta.x,Mathf.Min(_frame.sizeDelta.y,_maximumLogicalHeight));
            if(_close!=null&&_close.transform.parent==_frame)
            {
                var closeRect=(RectTransform)_close.transform;closeRect.anchorMin=closeRect.anchorMax=Vector2.one;closeRect.pivot=Vector2.one*.5f;
                closeRect.anchoredPosition=new Vector2(-94,-Mathf.Max(74,_frame.rect.height*.055f));closeRect.sizeDelta=new Vector2(144,144);
            }
        }
        public void SetBackHandler(Func<bool> handler)=>_backHandler=handler;
        public void Back()
        {if(_cancelFrame==Time.frameCount)return;_cancelFrame=Time.frameCount;if(_backHandler?.Invoke()!=true)Close();}
        public void Ready(){CommerceUi.Navigate(_frame);CommerceUi.Focus(_close);}
        /// <summary>Keep an explicitly restored scroll offset until the player changes focus.</summary>
        public void PreserveRestoredScroll()
        {
            _lastFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            _revealedLayout=_layoutVersion;
        }
        public void Close()
        {
            if(!IsOpen)return;AevarethUiRuntime.PlayCue("sfx_ui_modal_close");_overlay.gameObject.SetActive(false);var closed=_closed;_closed=null;_backHandler=null;closed?.Invoke();
            if(EventSystem.current!=null&&_returnFocus!=null&&_returnFocus.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(_returnFocus);
                if(isActiveAndEnabled)StartCoroutine(RestoreClosingFrameFocus(_returnFocus,_openedFrame));
            }
        }
        private IEnumerator RestoreClosingFrameFocus(GameObject target,int openedFrame)
        {
            // The owning screen deliberately disables navigation through the closing
            // frame. Unity clears a disabled Selectable, so restore after that guard.
            yield return null;yield return null;
            if(IsOpen||_openedFrame!=openedFrame||target==null||!target.activeInHierarchy||EventSystem.current==null)yield break;
            var selectable=target.GetComponent<Selectable>();
            if(selectable!=null&&(!selectable.isActiveAndEnabled||!selectable.IsInteractable()))yield break;
            var selected=EventSystem.current.currentSelectedGameObject;
            if(selected==null||selected==target)EventSystem.current.SetSelectedGameObject(target);
        }
        private void LateUpdate()
        {
            if(!IsOpen)return;Fit();if(EventSystem.current==null)return;
            var module=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if(_openedFrame!=Time.frameCount&&module?.cancel?.action!=null&&module.cancel.action.WasPerformedThisFrame()){Back();return;}
            var focus=EventSystem.current.currentSelectedGameObject;
            if(focus==null||!focus.activeInHierarchy||!focus.transform.IsChildOf(_frame)){CommerceUi.Focus(_close);return;}
            if(focus!=_lastFocus||_revealedLayout!=_layoutVersion)
            {
                _lastFocus=focus;_revealedLayout=_layoutVersion;
                var scroll=focus.GetComponentInParent<ScrollRect>();if(scroll!=null&&!CommerceUi.PointerIsPressed())CommerceUi.Reveal(scroll,focus);
            }
        }
        public void OnCancel(BaseEventData data){if(_openedFrame!=Time.frameCount)Back();data.Use();}
        private void OnDisable(){Canvas.willRenderCanvases-=CheckLayout;Close();}
    }
}
