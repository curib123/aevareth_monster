using UnityEngine;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Lets a manual map gesture take over from automatic camera focus.</summary>
    public sealed class MapScrollInput : MonoBehaviour, IBeginDragHandler, IScrollHandler
    {
        [SerializeField] private WorldMapScreen _screen;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && _screen != null)
                _screen.CancelFocus();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_screen != null) _screen.CancelFocus();
        }
    }
}
