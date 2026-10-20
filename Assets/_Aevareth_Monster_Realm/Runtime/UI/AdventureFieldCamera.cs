using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A portrait camera over the native terrain; drag browsing never changes the player's location.</summary>
    public sealed class AdventureFieldCamera : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IScrollHandler
    {
        [SerializeField] private ScrollRect _scroll;
        [SerializeField, Min(0.01f)] private float _easeTime = 0.24f;
        private Vector2 _target;
        private Vector2 _velocity;
        private bool _following;
        private bool _dragging;
        private bool _travelFollow;

        public void Configure(ScrollRect scroll) => _scroll = scroll;

        public void Focus(Vector2 worldPoint, bool immediate = false)
        {
            _travelFollow = false;
            if (_scroll == null || _scroll.content == null || _scroll.viewport == null) return;
            RectTransform content = _scroll.content;
            Vector2 viewport = _scroll.viewport.rect.size;
            Vector2 scale = content.localScale;
            Vector2 size = Vector2.Scale(content.rect.size, scale);
            Vector2 point = Vector2.Scale(worldPoint, scale);
            Vector2 desired = Vector2.Scale(viewport, new Vector2(0.5f, 0.46f)) - point;
            _target = new Vector2(Mathf.Clamp(desired.x, Mathf.Min(0f, viewport.x - size.x), 0f),
                Mathf.Clamp(desired.y, Mathf.Min(0f, viewport.y - size.y), 0f));
            _following = !immediate;
            if (!immediate) return;
            _scroll.StopMovement();
            content.anchoredPosition = _target;
            _velocity = Vector2.zero;
        }

        public void Follow(Vector2 worldPoint, Vector2 direction)
        {
            Focus(worldPoint + direction.normalized * 175f);
            // Travel locks manual ScrollRect input while the camera still follows the moving adventurer.
            _travelFollow = true;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _dragging = true;
            ReleaseFocus();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) _dragging = false;
        }

        public void OnScroll(PointerEventData eventData) => ReleaseFocus();

        private void ReleaseFocus()
        {
            _following = false;
            _travelFollow = false;
            _velocity = Vector2.zero;
        }

        private void LateUpdate()
        {
            if (!_following || _dragging || _scroll == null || _scroll.content == null) return;
            if (!_scroll.isActiveAndEnabled && !_travelFollow) { ReleaseFocus(); return; }
            _scroll.StopMovement();
            _scroll.content.anchoredPosition = Vector2.SmoothDamp(_scroll.content.anchoredPosition, _target,
                ref _velocity, _easeTime, Mathf.Infinity, Time.unscaledDeltaTime);
            if ((_scroll.content.anchoredPosition - _target).sqrMagnitude < 0.01f)
            {
                _scroll.content.anchoredPosition = _target;
                ReleaseFocus();
            }
        }

        private void OnDisable()
        {
            _following = false;
            _travelFollow = false;
            _dragging = false;
            _velocity = Vector2.zero;
            if (_scroll != null) _scroll.StopMovement();
        }
    }
}
