using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Small unscaled feedback for native battle controls, including keyboard selection.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class BattleButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private Button _button;
        private bool _hovered;
        private bool _selected;
        private bool _pressed;
        private Vector3 _originalScale = Vector3.one;

        private void Awake() { _button = GetComponent<Button>(); _originalScale = transform.localScale; }
        private void Update()
        {
            if (AevarethUiPreferences.ReducedMotion)
            {
                transform.localScale = _originalScale;
                return;
            }
            float target = _button != null && _button.IsInteractable() ? _pressed ? 0.96f : _hovered || _selected ? 1.025f : 1f : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, _originalScale * target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }
        private void OnDisable() { if (_button != null) transform.localScale = _originalScale; _hovered = _selected = _pressed = false; }
        public void OnPointerEnter(PointerEventData data) { _hovered = true; }
        public void OnPointerExit(PointerEventData data) { _hovered = false; _pressed = false; }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) _pressed = true; }
        public void OnPointerUp(PointerEventData data) { _pressed = false; }
        public void OnSelect(BaseEventData data) { _selected = true; }
        public void OnDeselect(BaseEventData data) { _selected = _pressed = false; }
    }
}
