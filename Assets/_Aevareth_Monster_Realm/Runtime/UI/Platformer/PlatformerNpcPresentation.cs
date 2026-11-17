using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Animates an authored story character; story, battles and persistence remain with the existing owners.</summary>
    public sealed class PlatformerNpcPresentation : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private Transform _player;
        [SerializeField, Min(0)] private float _patrolDistance;
        [SerializeField, Min(.1f)] private float _walkSpeed = .65f;
        private Vector3 _rest;
        private int _direction = 1;
        private float _waitUntil;
        private static readonly int Walking = Animator.StringToHash("Walking"), Talking = Animator.StringToHash("Talking");

        private void Awake() => _rest = transform.localPosition;
        private void OnEnable() => _waitUntil = Time.time + 2f;

        private void Update()
        {
            if (_animator == null || _sprite == null) return;
            bool near = _player != null && Vector2.Distance(_player.position, transform.position) < 2f;
            bool walking = !near && _patrolDistance > 0 && Time.time >= _waitUntil;
            _animator.SetBool(Walking, walking);
            _animator.SetBool(Talking, near);
            if (near) _sprite.flipX = _player.position.x < transform.position.x;
            if (!walking) return;
            _sprite.flipX = _direction < 0;
            var position = transform.localPosition;
            position.x = Mathf.MoveTowards(position.x, _rest.x + _direction * _patrolDistance, _walkSpeed * Time.deltaTime);
            transform.localPosition = position;
            if (Mathf.Abs(position.x - (_rest.x + _direction * _patrolDistance)) < .001f)
            { _direction *= -1; _waitUntil = Time.time + 3f; }
        }
    }
}
