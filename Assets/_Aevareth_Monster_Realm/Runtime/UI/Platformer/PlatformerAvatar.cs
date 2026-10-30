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

        private readonly ContactPoint2D[] _contacts = new ContactPoint2D[8];
        private float _nextImpactTime;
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
            if (_view != null) _view.SetWalking(false);
        }
    }
}
