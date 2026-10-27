using UnityEngine;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Preview after a changed drag or keyboard adjustment, rather than every drag frame.</summary>
    public sealed class SharedSettingsVolumeFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IMoveHandler
    {
        private bool _changed, _dragging;
        public void MarkChanged() { _changed=true; }
        public void OnPointerDown(PointerEventData eventData) { _dragging=true; }
        public void OnPointerUp(PointerEventData eventData) { _dragging=false;PlayChanged(); }
        public void OnMove(AxisEventData eventData) { if(!_dragging)PlayChanged(); }
        private void PlayChanged() { if(!_changed)return;_changed=false;AevarethUiRuntime.PlayCue("sfx_ui_slider_release"); }
        private void OnDisable() { _changed=false;_dragging=false; }
    }

}
