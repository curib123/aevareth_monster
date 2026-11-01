using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Moves an authored 2D adventurer in response to platformer input.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlatformerMotor : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D _body;
        [SerializeField, Min(0f)] private float _moveSpeed = 5f;
        [SerializeField, Min(0f)] private float _jumpSpeed = 8f;
        [SerializeField, Min(1f)] private float _runMultiplier = 1.4f;
        [SerializeField, Min(0f)] private float _slideSpeed = 7f;
        [SerializeField, Min(0f)] private float _slideSeconds = .3f;
        [SerializeField, Min(0.001f)] private float _groundDistance = 0.08f;
        [SerializeField] private LayerMask _groundLayers = ~0;

        private readonly RaycastHit2D[] _groundHits = new RaycastHit2D[8];
        private Collider2D _bodyCollider;
        private float _move;
        private bool _jumpRequested, _running;
        private float _slideUntil, _slideDirection;
        private bool _inputEnabled = true;

        public bool Grounded => _body != null && _body.linearVelocity.y <= 0.05f && IsGrounded();
        public float MoveSpeed => _moveSpeed;
        public bool IsSliding => _inputEnabled && _slideDirection != 0f && Time.time < _slideUntil;
        internal Rigidbody2D Body => _body != null ? _body : GetComponent<Rigidbody2D>();

        private void Awake()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            if (_body != null) _bodyCollider = _body.GetComponent<Collider2D>();
        }

        public void SetMove(float direction) => _move = _inputEnabled ? Mathf.Clamp(direction, -1f, 1f) : 0f;
        public void SetRunning(bool running) => _running = _inputEnabled && running;
        public void RequestSlide(float direction)
        {
            if (!_inputEnabled || !Grounded || Mathf.Abs(direction) < .01f) return;
            _slideDirection = Mathf.Sign(direction);
            _slideUntil = Time.time + _slideSeconds;
        }
        public void RequestJump() { if (_inputEnabled) _jumpRequested = true; }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (enabled) return;
            ClearInput();
        }

        public void ClearInput()
        {
            _move = 0f;
            _jumpRequested = false;
            _running = false;
            _slideDirection = 0f;
            _slideUntil = 0f;
            StopHorizontal();
        }

        private void FixedUpdate()
        {
            if (_body == null) return;
            Vector2 velocity = _body.linearVelocity;
            velocity.x = IsSliding ? _slideDirection * _slideSpeed : _move * _moveSpeed * (_running ? _runMultiplier : 1f);
            if (_jumpRequested && _inputEnabled && velocity.y <= 0.05f && IsGrounded())
                velocity.y = _jumpSpeed;
            _jumpRequested = false;
            _body.linearVelocity = velocity;
        }

        private bool IsGrounded()
        {
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _groundLayers, useTriggers = false };
            int count = _body.Cast(Vector2.down, filter, _groundHits, _groundDistance);
            for (int i = 0; i < count; i++)
            {
                var hit = _groundHits[i];
                if (hit.normal.y <= 0.5f) continue;
                var collider = hit.collider;
                if (_bodyCollider != null && collider != null && collider.usedByEffector &&
                    Vector2.Dot(collider.transform.up, Vector2.up) > .999f &&
                    collider.TryGetComponent<PlatformEffector2D>(out var platform) && platform.useOneWay &&
                    _bodyCollider.bounds.min.y < collider.bounds.max.y - .02f) continue;
                return true;
            }
            return false;
        }

        private void OnDisable()
        {
            ClearInput();
        }

        private void StopHorizontal()
        {
            if (_body == null) return;
            Vector2 velocity = _body.linearVelocity;
            velocity.x = 0f;
            _body.linearVelocity = velocity;
        }
    }
}
