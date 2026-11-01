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
        [SerializeField, Min(0.001f)] private float _groundDistance = 0.08f;
        [SerializeField] private LayerMask _groundLayers = ~0;

        private readonly RaycastHit2D[] _groundHits = new RaycastHit2D[8];
        private float _move;
        private bool _jumpRequested;
        private bool _inputEnabled = true;

        public bool Grounded => _body != null && _body.linearVelocity.y <= 0.05f && IsGrounded();
        public float MoveSpeed => _moveSpeed;
        internal Rigidbody2D Body => _body != null ? _body : GetComponent<Rigidbody2D>();

        private void Awake()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
        }

        public void SetMove(float direction) => _move = _inputEnabled ? Mathf.Clamp(direction, -1f, 1f) : 0f;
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
            StopHorizontal();
        }

        private void FixedUpdate()
        {
            if (_body == null) return;
            Vector2 velocity = _body.linearVelocity;
            velocity.x = _move * _moveSpeed;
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
                if (_groundHits[i].normal.y > 0.5f) return true;
            return false;
        }

        private void OnDisable()
        {
            _move = 0f;
            _jumpRequested = false;
            StopHorizontal();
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
