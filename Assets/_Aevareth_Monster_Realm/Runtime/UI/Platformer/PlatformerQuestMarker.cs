using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// The small floating question mark over the one character or story object that the current main-story objective needs.
    /// It is a world-space sprite authored in the course prefab. <see cref="PlatformerQuestGuide"/> decides where it belongs, from the
    /// same objective that aims the arrow, and calls <see cref="Present"/> every frame. This component only places, floats and fades it;
    /// it holds no story state, never moves the player and never saves.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class PlatformerQuestMarker : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _icon;
        [SerializeField, Min(0f)] private float _gap = .14f;
        [SerializeField, Min(0f)] private float _bob = .07f;
        [SerializeField, Min(.1f)] private float _bobSpeed = 2.2f;
        [SerializeField, Range(0f, .3f)] private float _pulse = .05f;
        [SerializeField, Min(.05f)] private float _fadeSeconds = .2f;

        private Vector3 _baseScale = Vector3.one;
        private Vector2 _anchor;
        private bool _hasAnchor;
        private float _alpha;
        private bool _want;
        private int _lastPresentFrame = -10;

        public bool IsShowing => _icon != null && _icon.enabled && _alpha > .5f && _want;
        /// <summary>The anchor the marker currently floats over (the top centre of the target), for tests and diagnostics.</summary>
        public Vector2 Anchor => _anchor;
        public SpriteRenderer Icon => _icon;

        private void Awake()
        {
            if (_icon != null) _baseScale = _icon.transform.localScale;
            ApplyAlpha(0f);
        }

        private void OnDisable() => ClearTarget();

        public void ClearTarget()
        {
            _want = false;
            _alpha = 0f;
            _hasAnchor = false;
            ApplyAlpha(0f);
        }

        /// <summary>Show the marker over <paramref name="target"/> (world bounds of the character or prop), or fade it away.</summary>
        public void Present(bool show, Bounds target)
        {
            _lastPresentFrame = Time.frameCount;
            _want = show && _icon != null;
            if (!_want) { ClearTarget(); return; }
            Vector2 anchor = new Vector2(target.center.x, target.max.y);
            // Set the new location in the presenting frame, regardless of LateUpdate order.
            if (!_hasAnchor || (anchor - _anchor).sqrMagnitude > 1.5f * 1.5f)
            {
                _anchor = anchor;
                _alpha = 1f;
                PlaceIcon();
                ApplyAlpha(_alpha);
            }
            else _anchor = anchor;
            _hasAnchor = true;
        }

        /// <summary>Places the marker fully visible over <paramref name="target"/> at once. For editor previews and tests only.</summary>
        public void PreviewAt(Bounds target)
        {
            if (_icon == null) return;
            _baseScale = _icon.transform.localScale;
            _anchor = new Vector2(target.center.x, target.max.y);
            _hasAnchor = true; _want = true; _alpha = 1f;
            _lastPresentFrame = Time.frameCount;
            float halfHeight = _icon.sprite != null ? _icon.sprite.bounds.extents.y * _baseScale.y : 0f;
            _icon.transform.position = new Vector3(_anchor.x, _anchor.y + _gap + halfHeight, _icon.transform.position.z);
            ApplyAlpha(1f);
        }

        private void LateUpdate()
        {
            if (_icon == null) return;
            // The guide stopped presenting (it was disabled or the course closed): fade out.
            if (Time.frameCount - _lastPresentFrame > 1) _want = false;
            float step = Time.unscaledDeltaTime / _fadeSeconds;
            _alpha = Mathf.MoveTowards(_alpha, _want ? 1f : 0f, step);
            if (_alpha <= 0f && !_want) _hasAnchor = false;
            if (_icon.enabled != (_alpha > 0f)) _icon.enabled = _alpha > 0f;
            if (_alpha <= 0f) return;
            PlaceIcon();
            ApplyAlpha(_alpha);
        }

        private void PlaceIcon()
        {
            float t = AevarethUiPreferences.ReducedMotion ? 0f : Time.unscaledTime;
            float halfHeight = _icon.sprite != null ? _icon.sprite.bounds.extents.y * _baseScale.y : 0f;
            _icon.transform.position = new Vector3(_anchor.x, _anchor.y + _gap + halfHeight + Mathf.Sin(t * _bobSpeed) * _bob, _icon.transform.position.z);
            _icon.transform.localScale = _baseScale * (1f + Mathf.Sin(t * _bobSpeed * .5f) * _pulse);
        }

        private void ApplyAlpha(float alpha)
        {
            if (_icon == null) return;
            var c = _icon.color;
            c.a = alpha;
            _icon.color = c;
            _icon.enabled = alpha > 0f;
        }
    }
}
