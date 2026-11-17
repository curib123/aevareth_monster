using UnityEngine;
using System.Collections.Generic;

namespace Aevareth.UI
{
    /// <summary>Moves an authored 2D adventurer in response to platformer input.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlatformerMotor : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D _body;
        [SerializeField, Min(0f)] private float _moveSpeed = 3f;
        [SerializeField, Min(0f)] private float _jumpSpeed = 8.3f;
        [SerializeField, Min(1f)] private float _runMultiplier = 1.2f;
        [SerializeField, Min(0f)] private float _slideSpeed = 4.2f;
        [SerializeField, Min(0f)] private float _slideSeconds = .22f;
        [SerializeField, Min(.1f)] private float _acceleration = 32f;
        [SerializeField, Min(.1f)] private float _braking = 48f;
        [SerializeField, Range(0f, .2f)] private float _coyoteSeconds = .1f;
        [SerializeField, Range(0f, .2f)] private float _jumpBufferSeconds = .12f;
        [SerializeField, Min(1f)] private float _maximumFallSpeed = 12f;
        [SerializeField, Min(.1f)] private float _climbSpeed = 2.4f;
        [SerializeField, Min(0.001f)] private float _groundDistance = 0.08f;
        [SerializeField] private bool _autoJumpLowBlockers = true;
        [SerializeField, Min(0f)] private float _autoJumpLookAhead = 0.16f;
        [SerializeField, Min(0f)] private float _autoJumpMinimumHeight = 0.08f;
        [SerializeField, Min(0f)] private float _autoJumpMaximumHeight = 0.75f;
        [SerializeField, Min(0f)] private float _autoJumpClearance = 0.03f;
        [SerializeField, Min(0f)] private float _autoJumpCooldown = 0.18f;
        [SerializeField] private LayerMask _groundLayers = ~0;

        private readonly RaycastHit2D[] _groundHits = new RaycastHit2D[8];
        private readonly RaycastHit2D[] _forwardHits = new RaycastHit2D[8];
        private readonly Collider2D[] _clearanceHits = new Collider2D[8];
        private readonly HashSet<Collider2D> _ladders = new HashSet<Collider2D>();
        private Collider2D _bodyCollider;
        private float _move, _vertical;
        private float _normalGravityScale;
        private bool _climbing;
        private PlatformerLadder _automaticLadder;
        private float _autoClimbBlockedUntil;
        private bool _running;
        private float _jumpExpiresAt = float.NegativeInfinity;
        private float _lastGroundedAt = float.NegativeInfinity;
        private float _autoJumpBlockedUntil = float.NegativeInfinity;
        private float _slideUntil, _slideDirection;
        private bool _inputEnabled = true;

        public bool Grounded => _body != null && _body.linearVelocity.y <= 0.05f && IsGrounded();
        public float MoveSpeed => _moveSpeed;
        public bool NearLadder => _ladders.Count > 0;
        public bool IsClimbing => _climbing;
        public bool IsSliding => _inputEnabled && _slideDirection != 0f && Time.time < _slideUntil;
        internal Rigidbody2D Body => _body != null ? _body : GetComponent<Rigidbody2D>();

        private void Awake()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            if (_body != null)
            {
                _bodyCollider = _body.GetComponent<Collider2D>();
                _normalGravityScale = _body.gravityScale;
            }
        }

        public void SetMove(float direction) => _move = _inputEnabled ? Mathf.Clamp(direction, -1f, 1f) : 0f;
        public void SetRunning(bool running) => _running = _inputEnabled && running;
        public void SetVertical(float direction) => _vertical = _inputEnabled ? Mathf.Clamp(direction, -1f, 1f) : 0f;
        public void RequestSlide(float direction)
        {
            if (!_inputEnabled || !Grounded || Mathf.Abs(direction) < .01f) return;
            _slideDirection = Mathf.Sign(direction);
            _slideUntil = Time.time + _slideSeconds;
        }
        public void RequestJump() { if (_inputEnabled) _jumpExpiresAt = Time.time + _jumpBufferSeconds; }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (enabled) return;
            ClearInput();
        }

        public void ClearInput()
        {
            _move = 0f;
            _vertical = 0f;
            ExitClimb();
            _jumpExpiresAt = _lastGroundedAt = float.NegativeInfinity;
            _autoJumpBlockedUntil = float.NegativeInfinity;
            _running = false;
            _slideDirection = 0f;
            _slideUntil = 0f;
            StopHorizontal();
        }

        private void FixedUpdate()
        {
            if (_body == null) return;
            _ladders.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy ||
                !item.TryGetComponent<PlatformerLadder>(out var ladder) || !ladder.isActiveAndEnabled);
            if (_ladders.Count == 0) ExitClimb();
            if (_automaticLadder != null && _inputEnabled && Time.time <= _jumpExpiresAt)
            {
                ExitClimb();
                _autoClimbBlockedUntil = Time.time + .3f;
                _jumpExpiresAt = _lastGroundedAt = float.NegativeInfinity;
                _body.linearVelocity = new Vector2(_move * _moveSpeed, _jumpSpeed);
                return;
            }
            if (_inputEnabled && Time.time >= _autoClimbBlockedUntil && Mathf.Abs(_vertical) < .1f &&
                Time.time > _jumpExpiresAt && TryAutomaticClimb(out Vector2 climbVelocity))
            {
                _climbing = true;
                _body.gravityScale = 0f;
                _body.linearVelocity = climbVelocity;
                return;
            }
            if (_automaticLadder != null) ExitClimb();
            if (_inputEnabled && _ladders.Count > 0 && Mathf.Abs(_vertical) > .1f) _climbing = true;
            if (_climbing && _ladders.Count > 0)
            {
                _body.gravityScale = 0f;
                if (_inputEnabled && Time.time <= _jumpExpiresAt)
                {
                    ExitClimb();
                    _jumpExpiresAt = _lastGroundedAt = float.NegativeInfinity;
                    _body.linearVelocity = new Vector2(_move * _moveSpeed, _jumpSpeed);
                    return;
                }
                _body.linearVelocity = new Vector2(_move * _moveSpeed, _inputEnabled ? _vertical * _climbSpeed : 0f);
                return;
            }
            Vector2 velocity = _body.linearVelocity;
            float target = _move * _moveSpeed * (_running ? _runMultiplier : 1f);
            float rate = Mathf.Approximately(target, 0f) || Mathf.Sign(target) != Mathf.Sign(velocity.x) ? _braking : _acceleration;
            velocity.x = IsSliding ? _slideDirection * _slideSpeed : Mathf.MoveTowards(velocity.x, target, rate * Time.fixedDeltaTime);
            if (velocity.y <= .05f && IsGrounded()) _lastGroundedAt = Time.time;
            if (_inputEnabled && Mathf.Abs(_move) > .01f && velocity.y <= .05f && IsGrounded())
                TryRequestAutoJump();
            if (_inputEnabled && Time.time <= _jumpExpiresAt && Time.time - _lastGroundedAt <= _coyoteSeconds)
            {
                velocity.y = _jumpSpeed;
                _jumpExpiresAt = _lastGroundedAt = float.NegativeInfinity;
            }
            velocity.y = Mathf.Max(velocity.y, -_maximumFallSpeed);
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

        private bool TryAutomaticClimb(out Vector2 velocity)
        {
            velocity = Vector2.zero;
            if (_automaticLadder != null && _automaticLadder.TryAutomaticVelocity(_body.position, _move, _climbSpeed, true, out velocity)) return true;
            foreach (var volume in _ladders)
            {
                var ladder = volume.GetComponent<PlatformerLadder>();
                if (ladder != null && ladder.TryAutomaticVelocity(_body.position, _move, _climbSpeed, false, out velocity))
                { _automaticLadder = ladder; return true; }
            }
            return false;
        }

        private void TryRequestAutoJump()
        {
            if (!_autoJumpLowBlockers || _bodyCollider == null || Time.time < _autoJumpBlockedUntil ||
                _autoJumpLookAhead <= 0f || _autoJumpMaximumHeight < _autoJumpMinimumHeight) return;

            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _groundLayers, useTriggers = false };
            float direction = Mathf.Sign(_move);
            int count = _bodyCollider.Cast(Vector2.right * direction, filter, _forwardHits, _autoJumpLookAhead);
            float feet = _bodyCollider.bounds.min.y;
            for (int i = 0; i < count; i++)
            {
                var hit = _forwardHits[i];
                var blocker = hit.collider;
                if (blocker == null || blocker == _bodyCollider || hit.normal.x * direction > -.5f) continue;
                Bounds bounds = blocker.bounds;
                float height = bounds.max.y - feet;
                if (height < _autoJumpMinimumHeight || height > _autoJumpMaximumHeight || !HasAutoJumpClearance(bounds, direction)) continue;
                _autoJumpBlockedUntil = Time.time + _autoJumpCooldown;
                RequestJump();
                return;
            }
        }

        private bool HasAutoJumpClearance(Bounds blockerBounds, float direction)
        {
            Vector2 bodySize = _bodyCollider.bounds.size;
            // Validate the near landing edge, not the far side of an arbitrarily wide terrace.
            float edge = direction > 0f ? blockerBounds.min.x : blockerBounds.max.x;
            Vector2 center = new Vector2(
                edge + direction * (bodySize.x * .5f + _autoJumpClearance),
                blockerBounds.max.y + bodySize.y * .5f + _autoJumpClearance);
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _groundLayers, useTriggers = false };
            float gravity = Mathf.Abs(Physics2D.gravity.y * _body.gravityScale);
            if (gravity <= 0f) return false;
            float rise = _jumpSpeed * _jumpSpeed / (2f * gravity);
            if (rise < blockerBounds.max.y - _bodyCollider.bounds.min.y + _autoJumpClearance) return false;
            // A low ceiling must not turn a held direction into repeated head impacts.
            int overhead = _bodyCollider.Cast(Vector2.up, filter, _groundHits, rise);
            for (int i = 0; i < overhead; i++)
                if (_groundHits[i].collider != null && _groundHits[i].normal.y < -.5f &&
                    !_groundHits[i].collider.usedByEffector) return false;
            int count = Physics2D.OverlapBox(center, bodySize, 0f, filter, _clearanceHits);
            if (count == _clearanceHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var hit = _clearanceHits[i];
                if (hit != null && hit != _bodyCollider) return false;
            }
            return true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other != null && other.TryGetComponent<PlatformerLadder>(out var ladder) && ladder.isActiveAndEnabled)
                _ladders.Add(other);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other != null) _ladders.Remove(other);
            if (_ladders.Count == 0) ExitClimb();
        }

        private void ExitClimb()
        {
            _automaticLadder = null;
            _climbing = false;
            if (_body != null) _body.gravityScale = _normalGravityScale;
        }

        private void OnDisable()
        {
            ClearInput();
            _ladders.Clear();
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
