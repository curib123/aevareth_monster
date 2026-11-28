using UnityEngine;
using System.Collections.Generic;

namespace Aevareth.UI
{
    /// <summary>Moves an authored 2D adventurer in response to platformer input.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlatformerMotor : MonoBehaviour
    {
        [System.Flags]
        internal enum Movement { None = 0, Left = 1, Right = 2, Run = 4, Jump = 8, Slide = 16 }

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
        private readonly ContactPoint2D[] _groundContacts = new ContactPoint2D[8];
        private readonly RaycastHit2D[] _forwardHits = new RaycastHit2D[8];
        private readonly Collider2D[] _clearanceHits = new Collider2D[8];
        private readonly HashSet<Collider2D> _ladders = new HashSet<Collider2D>();
        private Collider2D _bodyCollider;
        private float _move, _vertical;
        private float _normalGravityScale;
        private bool _climbing;
        private bool _running;
        private float _jumpExpiresAt = float.NegativeInfinity;
        private float _lastGroundedAt = float.NegativeInfinity;
        private float _autoJumpBlockedUntil = float.NegativeInfinity;
        private float _slideUntil, _slideDirection;
        private bool _inputEnabled = true, _manualJump;
        private Vector2 _previousPosition;
        private Movement _previousMovement;
        internal Movement PerformedMovement { get; private set; }

        public bool Grounded
        {
            get
            {
                if (_body == null) return false;
                var filter = new ContactFilter2D { useLayerMask = true, layerMask = _groundLayers, useTriggers = false };
                int count = _body.GetContacts(filter, _groundContacts);
                Vector2 velocity = _body.linearVelocity;
                for (int i = 0; i < count; i++)
                {
                    var contact = _groundContacts[i];
                    if (contact.enabled && contact.normal.y > .5f && Vector2.Dot(velocity, contact.normal) <= .05f)
                        return true;
                }
                return false;
            }
        }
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
            if (!_inputEnabled || !HasGroundWithinJumpReach() || Mathf.Abs(direction) < .01f) return;
            _slideDirection = Mathf.Sign(direction);
            _slideUntil = Time.time + _slideSeconds;
        }
        public void RequestJump()
        {
            if (!_inputEnabled) return;
            _manualJump = true;
            _jumpExpiresAt = Time.time + _jumpBufferSeconds;
        }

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
            _manualJump = false;
            _previousMovement = Movement.None;
            _slideDirection = 0f;
            _slideUntil = 0f;
            StopHorizontal();
        }

        private void FixedUpdate()
        {
            if (_body == null) return;
            ObserveMovement();
            _ladders.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);
            if (_ladders.Count == 0) ExitClimb();
            if (_inputEnabled && _ladders.Count > 0 && Mathf.Abs(_vertical) > .1f) _climbing = true;
            if (_climbing && _ladders.Count > 0)
            {
                _body.gravityScale = 0f;
                if (_inputEnabled && Time.time <= _jumpExpiresAt)
                {
                    ExitClimb();
                    _jumpExpiresAt = _lastGroundedAt = float.NegativeInfinity;
                    _body.linearVelocity = new Vector2(_move * _moveSpeed, _jumpSpeed);
                    if (_manualJump) _previousMovement = Movement.Jump;
                    _manualJump = false;
                    return;
                }
                _body.linearVelocity = new Vector2(_move * _moveSpeed, _inputEnabled ? _vertical * _climbSpeed : 0f);
                return;
            }
            Vector2 velocity = _body.linearVelocity;
            float target = _move * _moveSpeed * (_running ? _runMultiplier : 1f);
            float rate = Mathf.Approximately(target, 0f) || Mathf.Sign(target) != Mathf.Sign(velocity.x) ? _braking : _acceleration;
            velocity.x = IsSliding ? _slideDirection * _slideSpeed : Mathf.MoveTowards(velocity.x, target, rate * Time.fixedDeltaTime);
            // Jump forgiveness can look ahead, while grounded presentation needs actual support.
            bool nearGround = HasGroundWithinJumpReach();
            if (nearGround) _lastGroundedAt = Time.time;
            if (_inputEnabled && _move > .01f && nearGround && Time.time > _jumpExpiresAt)
                TryRequestAutoJump();
            if (_inputEnabled && Time.time <= _jumpExpiresAt && Time.time - _lastGroundedAt <= _coyoteSeconds)
            {
                velocity.y = _jumpSpeed;
                _jumpExpiresAt = _lastGroundedAt = float.NegativeInfinity;
                if (_manualJump) _previousMovement = Movement.Jump;
                _manualJump = false;
            }
            if (IsSliding) _previousMovement |= Movement.Slide;
            else if (_running && Mathf.Abs(target) > 0f && Mathf.Abs(velocity.x) > _moveSpeed) _previousMovement |= Movement.Run;
            else if (!_running && _move != 0f && Mathf.Sign(_move) == Mathf.Sign(velocity.x))
                _previousMovement |= _move < 0f ? Movement.Left : Movement.Right;
            velocity.y = Mathf.Max(velocity.y, -_maximumFallSpeed);
            _body.linearVelocity = velocity;
        }

        private void ObserveMovement()
        {
            Vector2 position = _body.position;
            Vector2 travelled = position - _previousPosition;
            if ((_previousMovement & Movement.Jump) != 0 && travelled.y > .005f &&
                travelled.y <= _jumpSpeed * Time.fixedDeltaTime * 1.5f)
                PerformedMovement |= Movement.Jump;
            if (Mathf.Abs(travelled.x) > .005f && Mathf.Abs(travelled.x) <=
                Mathf.Max(_slideSpeed, _moveSpeed * _runMultiplier) * Time.fixedDeltaTime * 1.5f)
            {
                Movement horizontal = travelled.x < 0f ? Movement.Left : Movement.Right;
                PerformedMovement |= _previousMovement & (horizontal | Movement.Run | Movement.Slide);
            }
            _previousPosition = position;
            _previousMovement = Movement.None;
        }

        private bool HasGroundWithinJumpReach()
        {
            if (_body == null || _body.linearVelocity.y > .05f) return false;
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

        private void TryRequestAutoJump()
        {
            if (!_autoJumpLowBlockers || _bodyCollider == null || Time.time < _autoJumpBlockedUntil ||
                _autoJumpLookAhead <= 0f || _autoJumpMaximumHeight < _autoJumpMinimumHeight) return;

            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _groundLayers, useTriggers = false };
            int count = _bodyCollider.Cast(Vector2.right, filter, _forwardHits, _autoJumpLookAhead);
            float feet = _bodyCollider.bounds.min.y;
            for (int i = 0; i < count; i++)
            {
                var hit = _forwardHits[i];
                var blocker = hit.collider;
                if (blocker == null || blocker == _bodyCollider || hit.normal.x > -.5f) continue;
                Bounds bounds = blocker.bounds;
                float height = bounds.max.y - feet;
                if (height < _autoJumpMinimumHeight || height > _autoJumpMaximumHeight || !HasAutoJumpClearance(bounds)) continue;
                _autoJumpBlockedUntil = Time.time + _autoJumpCooldown;
                _manualJump = false;
                _jumpExpiresAt = Time.time + _jumpBufferSeconds;
                return;
            }
        }

        private bool HasAutoJumpClearance(Bounds blockerBounds)
        {
            Vector2 bodySize = _bodyCollider.bounds.size;
            Vector2 center = new Vector2(
                blockerBounds.max.x + bodySize.x * .5f + _autoJumpClearance,
                blockerBounds.max.y + bodySize.y * .5f + _autoJumpClearance);
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _groundLayers, useTriggers = false };
            int count = Physics2D.OverlapBox(center, bodySize, 0f, filter, _clearanceHits);
            for (int i = 0; i < count; i++)
            {
                var hit = _clearanceHits[i];
                if (hit != null && hit != _bodyCollider) return false;
            }
            return true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other != null && other.GetComponent<PlatformerLadder>() != null)
                _ladders.Add(other);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other != null) _ladders.Remove(other);
            if (_ladders.Count == 0) ExitClimb();
        }

        private void ExitClimb()
        {
            // Only climbing zeroes gravity; restoring otherwise could run before Awake and write a zero scale.
            if (!_climbing) return;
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
