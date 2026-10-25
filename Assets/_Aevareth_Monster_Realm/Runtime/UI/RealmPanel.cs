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
        private RectTransform _overlay,_frame;
        private Canvas _canvas;
        private Button _close;
        private GameObject _returnFocus;
        private Action _closed;
        private int _openedFrame,_cancelFrame=-1;
        private Func<bool> _backHandler;
        public RectTransform Body {get;private set;}
        public bool IsOpen=>_overlay!=null&&_overlay.gameObject.activeSelf;
        public void Open(string title,CommerceUiTheme theme,Action closed)
        {
            _canvas=GetComponentInParent<Canvas>();_closed=closed;_backHandler=null;_cancelFrame=-1;
            if(!IsOpen)_returnFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            if(_overlay==null)
            {
                _overlay=CommerceUi.Rect("Realm Modal Overlay",transform);var shade=_overlay.gameObject.AddComponent<Image>();shade.color=new Color(.025f,.08f,.08f,.82f);
                _frame=CommerceUi.Rect("Realm Safe Portrait",_overlay);
            }
            _overlay.gameObject.SetActive(true);_overlay.SetAsLastSibling();CommerceUi.Clear(_frame);_openedFrame=Time.frameCount;
            CommerceUi.Surface("Realm Parchment",_frame,theme,.025f,.025f,.975f,.975f);
            CommerceUi.Text("Realm Panel Title",_frame,title,theme,.075f,.885f,.81f,.96f,46,true);
            _close=CommerceUi.Button("Close Realm Panel",_frame,"×",theme,.82f,.89f,.96f,.97f,Close,false,42);
            Body=CommerceUi.Rect("Realm Panel Content",_frame,.06f,.06f,.94f,.885f);Fit();
        }
        private void Fit()
        {
            if(_canvas==null||_overlay==null)return;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas,out var display,out var safe);
            PortraitResponsiveLayout.ApplyRoot(_frame,PortraitResponsiveLayout.Calculate(((RectTransform)_canvas.transform).rect.size,display,safe));
        }
        public void SetBackHandler(Func<bool> handler)=>_backHandler=handler;
        public void Back()
        {if(_cancelFrame==Time.frameCount)return;_cancelFrame=Time.frameCount;if(_backHandler?.Invoke()!=true)Close();}
        public void Ready(){CommerceUi.Navigate(_frame);CommerceUi.Focus(_close);}
        public void Close()
        {
            if(!IsOpen)return;_overlay.gameObject.SetActive(false);var closed=_closed;_closed=null;_backHandler=null;closed?.Invoke();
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
            var scroll=focus.GetComponentInParent<ScrollRect>();if(scroll!=null)CommerceUi.Reveal(scroll,focus);
        }
        public void OnCancel(BaseEventData data){if(_openedFrame!=Time.frameCount)Back();data.Use();}
        private void OnDisable(){Close();}
    }
}
