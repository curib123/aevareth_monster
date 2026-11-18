using UnityEngine;
using Aevareth.Adventure;

namespace Aevareth.UI
{
    /// <summary>Moves a resident and its touch target along one inspected, supported strip of ground.</summary>
    public sealed class PlatformerResidentPatrol : MonoBehaviour
    {
        [SerializeField] private Transform _visual, _player;
        [SerializeField] private PlatformerStoryPoint _point;
        [SerializeField] private PlatformerAdventureView _course;
        [SerializeField] private BoxCollider2D _support;
        [SerializeField] private string _restoredStep;
        [SerializeField, Min(0f)] private float _left = .9f, _right = 1.2f;
        [SerializeField, Min(.05f)] private float _pace = .45f, _pause = 1.7f;
        [SerializeField] private SpriteRenderer _body;
        private Vector3 _visualStart, _triggerStart;
        private float _offset, _wait;
        private int _direction = 1;
        private bool _facesLeft;
        private bool _restored;
        private WorldProgress _progress;
        private WorldMapScreen _owner;
        private PhysicsScene2D _physics;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[4];
        private ContactFilter2D _solids = new ContactFilter2D { useTriggers = false };

        public void Bind(WorldMapScreen owner) { _owner = owner; _progress = null; }

        private void Awake()
        {
            _physics = gameObject.scene.GetPhysicsScene2D();
            if (_visual != null) _visualStart = _visual.position;
            if (_point != null) _triggerStart = _point.transform.position;
            if (_body != null) _facesLeft = _body.flipX;
            _wait = _pause;
        }

        private void Update()
        {
            if (_owner == null || _support == null || !_support.enabled || _point == null || _player == null ||
                _course == null || _visual == null || !_visual.gameObject.activeInHierarchy || _owner.IsModalOpen || _course.IsPauseOpen) return;
            float distance = Vector2.Distance(_player.position, _visual.position);
            if (distance > 15f || distance < 1.8f || AevarethUiPreferences.ReducedMotion) return;
            if ((_wait -= Time.deltaTime) > 0f) return;
            var progress = _owner.PlatformerProgress;
            if (progress == null) return;
            if (!ReferenceEquals(progress, _progress))
            {
                _progress = progress;
                _restored = string.IsNullOrEmpty(_restoredStep) || _owner.IsStoryStepComplete(_restoredStep);
            }
            float extent = _restored ? 1f : .4f;
            float target = _direction > 0 ? _right * extent : -_left * extent;
            float next = Mathf.MoveTowards(_offset, target, _pace * (_restored ? 1f : .65f) * Time.deltaTime);
            float x = _visualStart.x + next;
            Bounds ground = _support.bounds;
            Vector2 ahead = new Vector2(x, ground.max.y + .32f);
            bool safe = x > ground.min.x + .3f && x < ground.max.x - .3f &&
                _physics.Linecast(ahead, ahead + Vector2.right * (.32f * _direction), _solids, _hits) == 0;
            if (safe)
            {
                _offset = next;
                _visual.position = _visualStart + Vector3.right * next;
                _point.transform.position = _triggerStart + Vector3.right * next;
                if (_body != null) _body.flipX = _direction < 0 ? !_facesLeft : _facesLeft;
            }
            if (!safe || Mathf.Approximately(next, target))
            {
                _direction = -_direction;
                _wait = _pause * (_restored ? 1f : 1.8f);
            }
        }
    }
}
