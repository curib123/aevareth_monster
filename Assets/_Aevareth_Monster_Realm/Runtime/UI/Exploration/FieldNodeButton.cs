using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Resolves overlapping generous touch targets to the landing closest to the actual tap.</summary>
    public sealed class FieldNodeButton : Button
    {
        private AdventureFieldView _field;
        public string PointerNodeId { get; private set; }
        public void Configure(AdventureFieldView field) => _field = field;

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !IsActive() || !IsInteractable() || _field == null) return;
            PointerNodeId = _field.ResolvePointerNode(eventData.position);
            if (string.IsNullOrEmpty(PointerNodeId)) return;
            try { base.OnPointerClick(eventData); }
            finally { PointerNodeId = null; }
        }
    }
}
