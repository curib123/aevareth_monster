using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Owns its CanvasGroup and focus only. The prefab supplies a raycast-blocking graphic.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public sealed class AevarethModal : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Selectable _initialFocus;
        private EventSystem _events;
        private GameObject _previousFocus;

        public bool IsShown { get; private set; }

        public void Configure(CanvasGroup group, Selectable initialFocus)
        {
            Hide();
            _group = group != null ? group : GetComponent<CanvasGroup>();
            _initialFocus = initialFocus;
            SetVisible(false);
        }

        public void Show()
        {
            if (IsShown || !enabled) return;
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_group == null) return;
            gameObject.SetActive(true);
            _group.gameObject.SetActive(true);
            _events = EventSystem.current;
            _previousFocus = _events != null ? _events.currentSelectedGameObject : null;
            IsShown = true;
            SetVisible(true);
            if (_events != null)
            {
                bool validInitial = _initialFocus != null && _initialFocus.IsActive() &&
                    _initialFocus.IsInteractable() && _initialFocus.transform.IsChildOf(_group.transform);
                _events.SetSelectedGameObject(validInitial ? _initialFocus.gameObject : _group.gameObject);
            }
        }

        public void Hide()
        {
            bool restoreFocus = IsShown && OwnsCurrentFocus();
            IsShown = false;
            SetVisible(false);
            if (restoreFocus)
                _events.SetSelectedGameObject(CanRestore(_previousFocus) ? _previousFocus : null);
            _previousFocus = null;
            _events = null;
        }

        private void OnDisable() => Hide();

        private bool OwnsCurrentFocus()
        {
            if (_events == null || EventSystem.current != _events || _group == null) return false;
            GameObject selected = _events.currentSelectedGameObject;
            if (selected == null || !selected.transform.IsChildOf(_group.transform)) return false;
            // A nested modal can own a descendant of our group; do not steal its focus.
            AevarethModal closest = selected.GetComponentInParent<AevarethModal>();
            return closest == null || closest == this || !closest.IsShown;
        }

        private void SetVisible(bool visible)
        {
            if (_group == null) return;
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = visible;
            _group.blocksRaycasts = visible;
        }

        private static bool CanRestore(GameObject target)
        {
            if (target == null || !target.activeInHierarchy) return false;
            Selectable selectable = target.GetComponent<Selectable>();
            return selectable == null || selectable.IsActive() && selectable.IsInteractable();
        }
    }
}
