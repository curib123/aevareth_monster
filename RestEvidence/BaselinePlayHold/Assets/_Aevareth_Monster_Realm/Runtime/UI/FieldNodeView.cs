using UnityEngine;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Shows a location caption on pointer hover without changing travel or scroll input.</summary>
    public sealed class FieldNodeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private AdventureFieldView _field;
        private string _nodeId;
        public void Configure(AdventureFieldView field, string nodeId) { _field = field; _nodeId = nodeId; }
        public void OnSelect(BaseEventData eventData) { if (_field != null) _field.SetFocusedNode(_nodeId); }
        public void OnDeselect(BaseEventData eventData) { if (_field != null) _field.ClearFocusedNode(_nodeId); }
        private void OnDisable() { if (_field != null) { _field.ClearFocusedNode(_nodeId); _field.ClearHoveredNode(_nodeId); } }
        public void OnPointerEnter(PointerEventData eventData) { if (_field != null) _field.SetHoveredNode(_nodeId); }
        public void OnPointerExit(PointerEventData eventData) { if (_field != null) _field.ClearHoveredNode(_nodeId); }
    }
}
