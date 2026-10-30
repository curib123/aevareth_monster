using UnityEngine;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Shows a location caption on pointer hover without changing travel or scroll input.</summary>
    public sealed class FieldNodeView : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private AdventureFieldView _field;
        private string _nodeId;
        private string _hovered;
        public void Configure(AdventureFieldView field, string nodeId) { _field = field; _nodeId = nodeId; }
        public void OnSelect(BaseEventData eventData) { if (_field != null) _field.SetFocusedNode(_nodeId); }
        public void OnDeselect(BaseEventData eventData) { if (_field != null) _field.ClearFocusedNode(_nodeId); }
        private void OnDisable() { if (_field != null) { _field.ClearFocusedNode(_nodeId); _field.ClearHoveredNode(_hovered ?? _nodeId); } _hovered=null; }
        public void OnPointerEnter(PointerEventData eventData) => OnPointerMove(eventData);
        public void OnPointerMove(PointerEventData eventData)
        {
            if (_field == null) return;
            string node = _field.ResolvePointerNode(eventData.position) ?? _nodeId;
            if (node == _hovered) return;
            if (_hovered != null) _field.ClearHoveredNode(_hovered);
            _hovered=node; _field.SetHoveredNode(node);
        }
        public void OnPointerExit(PointerEventData eventData) { if (_field != null) _field.ClearHoveredNode(_hovered ?? _nodeId); _hovered=null; }
    }
}
