using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// The small floating question mark over the one character or story object that the current main-story objective needs.
    /// The course prefab owns the artwork. <see cref="PlatformerQuestGuide"/> chooses its target.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class PlatformerQuestMarker : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _icon;
        [SerializeField] private TextMesh _label;
        [SerializeField] private SpriteRenderer _backing;
        [SerializeField, Min(0f)] private float _gap = .14f;
        [SerializeField, Min(0f)] private float _bob = .07f;
        [SerializeField, Min(.1f)] private float _bobSpeed = 2.2f;
        [SerializeField, Range(0f, .3f)] private float _pulse = .05f;
        [SerializeField, Min(.05f)] private float _fadeSeconds = .2f;
        [SerializeField, Range(0f, 20f)] private float _shakeDegrees = 12f;
        [SerializeField, Min(.1f)] private float _shakeDuration = .55f;
        [SerializeField, Min(.1f)] private float _shakePeriod = 2.3f;

        private Vector3 _baseScale = Vector3.one;
        private Quaternion _baseRotation = Quaternion.identity;
        private float _artworkHalfHeight, _shownAt;
        private Vector2 _anchor;
        private bool _hasAnchor;
        private float _alpha;
        private bool _want;
        private int _lastPresentFrame = -10;
        private MeshRenderer _labelRenderer;

        private bool UsesSprite => _icon != null && _icon.sprite != null;
        private Transform Artwork => UsesSprite ? _icon.transform : _label != null ? _label.transform : null;
        private Renderer ArtworkRenderer
        {
            get
            {
                if (UsesSprite) return _icon;
                if (_labelRenderer == null && _label != null) _labelRenderer = _label.GetComponent<MeshRenderer>();
                return _labelRenderer;
            }
        }
        public bool HasArtwork => UsesSprite || _label != null && _label.font != null && !string.IsNullOrEmpty(_label.text);
        public bool IsShowing => HasArtwork && ArtworkRenderer != null && ArtworkRenderer.enabled && _alpha > .5f && _want;
        /// <summary>The anchor the marker currently floats over (the top centre of the target), for tests and diagnostics.</summary>
        public Vector2 Anchor => _anchor;
        public SpriteRenderer Icon => _icon;
        public TextMesh Label => _label;

        private void Awake()
        {
            ReadArtworkPose();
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
            _want = show && HasArtwork;
            if (!_want) { ClearTarget(); return; }
            Vector2 anchor = new Vector2(target.center.x, target.max.y);
            if (!_hasAnchor) _shownAt = Time.unscaledTime;
            // Set the new location in the presenting frame, regardless of LateUpdate order.
            if (!_hasAnchor || (anchor - _anchor).sqrMagnitude > 1.5f * 1.5f)
            {
                _anchor = anchor;
                _alpha = 1f;
                PlaceIcon(AevarethUiPreferences.ReducedMotion);
                ApplyAlpha(_alpha);
            }
            else _anchor = anchor;
            _hasAnchor = true;
        }

        /// <summary>Places the marker fully visible over <paramref name="target"/> at once. For editor previews and tests only.</summary>
        public void PreviewAt(Bounds target)
        {
            if (!HasArtwork) return;
            ReadArtworkPose();
            _anchor = new Vector2(target.center.x, target.max.y);
            _hasAnchor = true; _want = true; _alpha = 1f;
            _lastPresentFrame = Time.frameCount;
            PlaceIcon(true);
            ApplyAlpha(1f);
        }

        private void LateUpdate()
        {
            if (!HasArtwork || ArtworkRenderer == null) return;
            // The guide stopped presenting (it was disabled or the course closed): fade out.
            if (Time.frameCount - _lastPresentFrame > 1) _want = false;
            float step = Time.unscaledDeltaTime / _fadeSeconds;
            _alpha = Mathf.MoveTowards(_alpha, _want ? 1f : 0f, step);
            if (_alpha <= 0f && !_want) _hasAnchor = false;
            if (_alpha > 0f) PlaceIcon(AevarethUiPreferences.ReducedMotion);
            else if (!ArtworkRenderer.enabled && (_backing == null || !_backing.enabled)) return;
            ApplyAlpha(_alpha);
        }

        private void ReadArtworkPose()
        {
            if (Artwork == null) return;
            _baseScale = Artwork.localScale;
            _baseRotation = Artwork.localRotation;
            var badge = UsesSprite ? _icon : _backing;
            _artworkHalfHeight = badge != null && badge.sprite != null
                ? badge.sprite.bounds.extents.y * Mathf.Abs(badge.transform.lossyScale.y)
                : 0f;
        }

        private void PlaceIcon(bool still)
        {
            float time = still ? 0f : Time.unscaledTime;
            float phase = still ? 0f : Mathf.Clamp01(Mathf.Repeat(time - _shownAt, _shakePeriod) / _shakeDuration);
            float shake = Mathf.Sin(phase * 4f * Mathf.PI) * Mathf.Sin(phase * Mathf.PI) * _shakeDegrees;
            var art = Artwork;
            art.position = new Vector3(_anchor.x, _anchor.y + _gap + _artworkHalfHeight + Mathf.Sin(time * _bobSpeed) * _bob, art.position.z);
            art.localRotation = _baseRotation * Quaternion.AngleAxis(shake, Vector3.forward);
            art.localScale = _baseScale * (1f + Mathf.Sin(time * _bobSpeed * .5f) * _pulse);
        }

        private void ApplyAlpha(float alpha)
        {
            if (!HasArtwork) return;
            var c = UsesSprite ? _icon.color : _label.color;
            c.a = alpha;
            if (UsesSprite) _icon.color = c; else _label.color = c;
            if (ArtworkRenderer != null) ArtworkRenderer.enabled = alpha > 0f;
            if (_backing == null) return;
            var parchment = _backing.color;
            parchment.a = alpha;
            _backing.color = parchment;
            _backing.enabled = alpha > 0f;
        }
    }
}
