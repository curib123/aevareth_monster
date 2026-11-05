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
        private Camera _camera;
        private float _authoredOrthographicSize;
        private bool _hasAuthoredOrthographicSize;
        private Vector2 _velocity;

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
            if (_target == null || _camera == null) return;
            ApplyViewportSize();
            Vector2 point = Vector2.SmoothDamp(transform.position, DesiredPosition(), ref _velocity,
                Mathf.Max(.01f, _smoothTime));
            point = Constrain(point);
            transform.position = new Vector3(point.x, point.y, transform.position.z);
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

        private Vector2 DesiredPosition() => Constrain((Vector2)_target.position + _offset);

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
