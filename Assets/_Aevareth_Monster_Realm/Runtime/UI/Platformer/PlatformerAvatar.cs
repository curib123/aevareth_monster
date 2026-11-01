using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Connects player motion and contact events to the authored adventurer animations.</summary>
    public sealed class PlatformerAvatar : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D _body;
        [SerializeField] private ExplorationAvatarView _view;
        [SerializeField] private PlatformerMotor _motor;
        [SerializeField] private Animator _animator;
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private RuntimeAnimatorController _wandererController;
        [SerializeField] private RuntimeAnimatorController _wayfarerController;
        [SerializeField, Range(0f, 30f)] private float _slideLeanDegrees = 12f;

        private readonly ContactPoint2D[] _contacts = new ContactPoint2D[8];
        private float _nextImpactTime;
        private Quaternion _restingRotation;
        private bool _slideLeanActive;
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");
        private static readonly int Grounded = Animator.StringToHash("Grounded");
        private static readonly int WalkRate = Animator.StringToHash("WalkRate");
        private static readonly int Landing = Animator.StringToHash("Landing");
        private static readonly int BumpWall = Animator.StringToHash("BumpWall");
        private static readonly int BumpCeiling = Animator.StringToHash("BumpCeiling");
        private static readonly int Interact = Animator.StringToHash("Interact");

        private bool HasAnimation => _animator != null && _animator.runtimeAnimatorController != null;

        private void OnEnable()
        {
            var app = AppRoot.Instance;
            string character = app != null ? app.Profile.CharacterId : "wanderer";
            if (_animator != null && _wandererController != null && _wayfarerController != null)
            {
                _animator.runtimeAnimatorController = character == "wayfarer" ? _wayfarerController : _wandererController;
                _animator.Rebind();
                if (_renderer != null) _renderer.flipX = false;
            }
            else if (_view != null)
            {
                _view.Configure(character);
                _view.SetFacing(NodeFacing.Right);
            }
            _nextImpactTime = 0f;
            _slideLeanActive = false;
            if (_animator != null) _restingRotation = _animator.transform.localRotation;
        }

        private void Update()
        {
            if (_body == null) return;
            float speed = _body.linearVelocity.x;
            if (HasAnimation)
            {
                float magnitude = Mathf.Abs(speed);
                if (_renderer != null && magnitude > 0.05f) _renderer.flipX = speed < 0f;
                _animator.SetFloat(Speed, magnitude);
                _animator.SetFloat(VerticalSpeed, _body.linearVelocity.y);
                _animator.SetBool(Grounded, _motor != null && _motor.Grounded);
                _animator.SetFloat(WalkRate, _motor != null && _motor.MoveSpeed > 0f
                    ? Mathf.Clamp(magnitude / _motor.MoveSpeed, .2f, 1.5f) : 1f);
                return;
            }
            if (_view == null) return;
            if (Mathf.Abs(speed) > 0.05f)
                _view.SetFacing(speed < 0f ? NodeFacing.Left : NodeFacing.Right);
            _view.SetWalking(Mathf.Abs(speed) > 0.05f);
        }

        private void LateUpdate()
        {
            if (_animator == null) return;
            if (HasAnimation && _motor != null && _motor.IsSliding)
            {
                float direction = _body != null && Mathf.Abs(_body.linearVelocity.x) > .05f
                    ? Mathf.Sign(_body.linearVelocity.x)
                    : _renderer != null && _renderer.flipX ? -1f : 1f;
                _animator.transform.localRotation = _restingRotation * Quaternion.Euler(0f, 0f, -direction * _slideLeanDegrees);
                _slideLeanActive = true;
            }
            else RestoreSlidePose();
        }

        private void RestoreSlidePose()
        {
            if (!_slideLeanActive || _animator == null) return;
            _animator.transform.localRotation = _restingRotation;
            _slideLeanActive = false;
        }

        public void PlayInteraction()
        {
            if (HasAnimation) _animator.SetTrigger(Interact);
            else if (_view != null) _view.PlayInteraction();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!HasAnimation || Time.time < _nextImpactTime) return;
            int trigger = 0;
            int count = collision.GetContacts(_contacts);
            for (int i = 0; i < count; i++)
            {
                Vector2 normal = _contacts[i].normal;
                if (Mathf.Abs(Vector2.Dot(collision.relativeVelocity, normal)) < 1f) continue;
                if (normal.y > .5f) { trigger = Landing; break; }
                if (normal.y < -.5f) trigger = BumpCeiling;
                else if (Mathf.Abs(normal.x) > .5f && trigger == 0) trigger = BumpWall;
            }
            if (trigger == 0) return;
            _animator.SetTrigger(trigger);
            _nextImpactTime = Time.time + .1f;
        }

        private void OnDisable()
        {
            RestoreSlidePose();
            if (_view != null) _view.SetWalking(false);
        }
    }
}
