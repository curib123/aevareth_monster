using System;
using UnityEngine;

namespace Aevareth.UI
{
    public enum PlatformerMotionCue { Walk, Run, Slide, Land }

    /// <summary>Plays the authored foot dust and announces movement beats for accompanying audio.</summary>
    public sealed class PlatformerFootstepEffects : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor _motor;
        [SerializeField] private Rigidbody2D _body;
        [SerializeField] private ParticleSystem _dust;
        [SerializeField, Min(.05f)] private float _walkInterval = .34f;
        [SerializeField, Min(.05f)] private float _runInterval = .23f;
        [SerializeField, Min(.05f)] private float _slideInterval = .1f;
        [SerializeField, Min(0f)] private float _runSpeedRatio = 1.12f;
        [SerializeField, Min(0f)] private float _landingSpeed = 1.5f;
        [SerializeField, Range(1, 8)] private int _walkDust = 1;
        [SerializeField, Range(1, 8)] private int _runDust = 2;
        [SerializeField, Range(1, 8)] private int _slideDust = 2;
        [SerializeField, Range(1, 12)] private int _landingDust = 5;
        [SerializeField] private Vector2 _footOffset = new Vector2(0f, .2f);
        [SerializeField, Min(0f)] private float _trailOffset = .45f;

        public event Action<PlatformerMotionCue> Cue;
        private readonly ContactPoint2D[] _contacts = new ContactPoint2D[8];
        private float _nextStep;
        private bool _wasSliding;

        private void OnEnable()
        {
            _nextStep = 0f;
            _wasSliding = false;
            if (_dust != null) _dust.Play();
        }

        private void Update()
        {
            if (_motor == null || _body == null) return;
            bool grounded = _motor.Grounded;
            bool sliding = _motor.IsSliding && grounded;
            if (sliding && !_wasSliding)
            {
                Cue?.Invoke(PlatformerMotionCue.Slide);
                _nextStep = 0f;
            }
            _wasSliding = sliding;
            float speed = Mathf.Abs(_body.linearVelocity.x);
            if (!grounded || (!sliding && speed < .1f))
            {
                _nextStep = 0f;
                return;
            }
            if (Time.time < _nextStep) return;
            bool running = speed > _motor.MoveSpeed * _runSpeedRatio;
            _nextStep = Time.time + (sliding ? _slideInterval : running ? _runInterval : _walkInterval);
            Emit(sliding ? _slideDust : running ? _runDust : _walkDust, Mathf.Sign(_body.linearVelocity.x));
            if (!sliding) Cue?.Invoke(running ? PlatformerMotionCue.Run : PlatformerMotionCue.Walk);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!enabled || _body == null) return;
            int count = collision.GetContacts(_contacts);
            for (int i = 0; i < count; i++)
            {
                Vector2 normal = _contacts[i].normal;
                if (normal.y <= .5f || Mathf.Abs(Vector2.Dot(collision.relativeVelocity, normal)) < _landingSpeed) continue;
                Emit(_landingDust, Mathf.Sign(_body.linearVelocity.x));
                Cue?.Invoke(PlatformerMotionCue.Land);
                break;
            }
        }

        private void Emit(int count, float direction)
        {
            if (_dust == null) return;
            var origin = (Vector2)transform.position + _footOffset;
            for (int i = 0; i < count; i++)
            {
                var particle = new ParticleSystem.EmitParams
                {
                    position = new Vector3(origin.x - direction * _trailOffset + UnityEngine.Random.Range(-.16f, .16f), origin.y, transform.position.z),
                    velocity = new Vector3(-direction * UnityEngine.Random.Range(.12f, .45f), UnityEngine.Random.Range(.1f, .35f), 0f)
                };
                _dust.Emit(particle, 1);
            }
        }

        private void OnDisable()
        {
            _wasSliding = false;
            if (_dust != null) _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
