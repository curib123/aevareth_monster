using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Follows the adventurer while keeping the camera inside authored level bounds.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PlatformerCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private Vector2 _offset;
        [SerializeField] private Rect _bounds;
        [SerializeField, Min(0.01f)] private float _smoothTime = .25f;
        [SerializeField, Min(0f), Tooltip("Minimum visible horizontal half-span on narrow viewports. Zero retains the authored camera size.")]
        private float _minimumHorizontalHalfSpan;
        [SerializeField] private SpriteRenderer _startBoundaryArtwork;
        [SerializeField] private SpriteRenderer _endBoundaryArtwork;
        [SerializeField, Min(0f)] private float _boundaryFramingPadding = .2f;
        [SerializeField, Min(0f)] private float _boundaryFramingDistance = 1.5f;
        [SerializeField, Min(0f)] private float _boundaryFramingBlend = 3f;
        private Camera _camera;
        private float _authoredOrthographicSize;
        private bool _hasAuthoredOrthographicSize;
        private Vector2 _velocity;
        private bool _arrivalReveal;
        private Vector2 _arrivalOffset;

        private void Awake() => _camera = GetComponent<Camera>();
        private void OnEnable() { _velocity = Vector2.zero; SnapToTarget(); }

        public void SnapToTarget()
        {
            if (_target == null || _camera == null) return;
            ApplyViewportSize();
            Vector2 point = DesiredPosition();
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            _velocity = Vector2.zero;
        }

        private void LateUpdate()
        {
            if (_target == null || _camera == null || _arrivalReveal) return;
            ApplyViewportSize();
            Vector2 point = Vector2.SmoothDamp(transform.position, DesiredPosition(), ref _velocity,
                Mathf.Max(.01f, _smoothTime));
            point = Constrain(point);
            transform.position = new Vector3(point.x, point.y, transform.position.z);
        }

        internal void BeginArrivalReveal(Vector2 offset)
        {
            _arrivalOffset = offset;
            _arrivalReveal = true;
        }

        internal void SampleArrivalReveal(float progress)
        {
            if (!_arrivalReveal || _target == null || _camera == null) return;
            ApplyViewportSize();
            Vector2 point = Constrain(DesiredPosition() + _arrivalOffset * (1f - Mathf.SmoothStep(0f, 1f, progress)));
            transform.position = new Vector3(point.x, point.y, transform.position.z);
        }

        internal void EndArrivalReveal()
        {
            _arrivalReveal = false;
            SnapToTarget();
        }

        private void ApplyViewportSize()
        {
            if (!_camera.orthographic || _minimumHorizontalHalfSpan <= 0f || _camera.aspect <= 0f) return;
            if (!_hasAuthoredOrthographicSize)
            {
                _authoredOrthographicSize = _camera.orthographicSize;
                _hasAuthoredOrthographicSize = true;
            }
            // Always start from the original lens, including after a tall-to-wide resize.
            _camera.orthographicSize = Mathf.Max(_authoredOrthographicSize, _minimumHorizontalHalfSpan / _camera.aspect);
        }

        private Vector2 DesiredPosition()
        {
            Vector2 point = Constrain((Vector2)_target.position + _offset);
            if (!_camera.orthographic) return point;
            float halfWidth = _camera.orthographicSize * _camera.aspect;
            point.x = FrameBoundary(point.x, _startBoundaryArtwork, true, halfWidth);
            point.x = FrameBoundary(point.x, _endBoundaryArtwork, false, halfWidth);
            return Constrain(point);
        }

        private float FrameBoundary(float x, SpriteRenderer artwork, bool start, float halfWidth)
        {
            if (artwork == null || !artwork.enabled || !artwork.gameObject.activeInHierarchy ||
                artwork.sprite == null || halfWidth <= 0f) return x;
            Bounds bounds = artwork.bounds;
            float targetX = _target.position.x;
            float distance = start ? targetX - bounds.max.x : bounds.min.x - targetX;
            float fullDistance = Mathf.Max(0f, _boundaryFramingDistance);
            float weight = _boundaryFramingBlend > 0f
                ? 1f - Mathf.SmoothStep(0f, 1f, (distance - fullDistance) / _boundaryFramingBlend)
                : distance <= fullDistance ? 1f : 0f;
            if (weight <= 0f) return x;
            float padding = Mathf.Max(0f, _boundaryFramingPadding);
            float framed = start ? Mathf.Min(x, bounds.min.x - padding + halfWidth)
                : Mathf.Max(x, bounds.max.x + padding - halfWidth);
            // An oversized authored sprite must not push the adventurer out of view.
            float targetMargin = Mathf.Min(padding, halfWidth * .5f);
            framed = Mathf.Clamp(framed, targetX - halfWidth + targetMargin, targetX + halfWidth - targetMargin);
            return Mathf.Lerp(x, framed, weight);
        }

        private Vector2 Constrain(Vector2 point)
        {
            if (!_camera.orthographic || _bounds.width <= 0f || _bounds.height <= 0f) return point;
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect;
            point.x = ClampAxis(point.x, _bounds.xMin, _bounds.xMax, halfWidth);
            point.y = ClampAxis(point.y, _bounds.yMin, _bounds.yMax, halfHeight);
            return point;
        }

        private static float ClampAxis(float value, float min, float max, float halfSize) =>
            max - min < halfSize * 2f ? (min + max) * .5f : Mathf.Clamp(value, min + halfSize, max - halfSize);
    }
}
