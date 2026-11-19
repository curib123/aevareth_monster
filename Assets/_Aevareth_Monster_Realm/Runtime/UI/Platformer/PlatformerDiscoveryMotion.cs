using System;
using System.Collections;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Animates the authored elemental prop, concealed eyes and effects without moving its interaction socket.</summary>
    public sealed class PlatformerDiscoveryMotion : MonoBehaviour
    {
        [SerializeField] private Transform _artwork;
        [SerializeField] private SpriteRenderer[] _eyes = Array.Empty<SpriteRenderer>();
        [SerializeField] private SpriteRenderer _glow;
        [SerializeField] private ParticleSystem _idleParticles, _revealParticles;
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioClip _idleSound, _reactionSound, _revealSound;
        [SerializeField, Range(0f, 1f)] private float _volume = .32f;
        [SerializeField, Min(0f)] private float _idleAmplitude = .012f, _strongAmplitude = .07f;
        [SerializeField, Min(0f)] private float _rotationAmplitude = 1.2f, _verticalDrift;
        [SerializeField, Min(3f)] private float _idleCycle = 8f;
        [SerializeField, Min(.1f)] private float _shakeSeconds = .55f, _eyesSeconds = .28f, _revealSeconds = .45f;
        private Transform _capturedArtwork;
        private Vector3 _restPosition, _restScale;
        private Quaternion _restRotation;
        private Color[] _eyeColors;
        private Color _glowColor;
        private Coroutine _reaction;
        private Action _cancelled;
        private bool _settled;
        private bool _reducedMotion, _reducedFlash, _muted;
        private float _worldVolume;
        private int _lastTremble = -1;
        private float _clock, _phase;

        public bool IsPlaying => _reaction != null;

        private void OnEnable()
        {
            Capture();
            AevarethUiPreferences.Changed += ReadPreferences;
            ReadPreferences();
            _clock = 0f;
            _phase = Mathf.Repeat(transform.position.x * .173f + transform.position.y * .37f, 1f);
            _lastTremble = -1;
            ApplyEyes(0f, 1f);
        }

        private void Capture()
        {
            if (_artwork != null && _capturedArtwork != _artwork)
            {
                _capturedArtwork = _artwork;
                _restPosition = _artwork.localPosition;
                _restRotation = _artwork.localRotation;
                _restScale = _artwork.localScale;
            }
            if (_eyeColors == null || _eyeColors.Length != (_eyes?.Length ?? 0))
            {
                _eyeColors = new Color[_eyes?.Length ?? 0];
                for (int i = 0; i < _eyeColors.Length; i++)
                    if (_eyes[i] != null)
                    {
                        _eyeColors[i] = _eyes[i].color;
                        // Authored eyes start concealed; that saved alpha is their initial state, not their peak brightness.
                        if (_eyeColors[i].a <= .001f) _eyeColors[i].a = 1f;
                    }
                if (_glow != null) _glowColor = _glow.color;
            }
        }

        private void LateUpdate()
        {
            if (IsPlaying) return;
            Capture();
            if (_settled) { RestoreArtwork(); ApplyEyes(0f, 0f); SetIdleParticles(false); return; }
            _clock += Time.deltaTime;
            float cycle = Mathf.Max(3f, _idleCycle);
            float time = _clock + cycle * _phase;
            float phase = Mathf.Repeat(time / cycle, 1f);
            float tremble = Pulse(phase, .69f, .9f);
            float glimpse = Mathf.Max(Pulse(phase, .2f, .37f) * .48f, tremble * .82f);
            float blink = 1f - Pulse(Mathf.Repeat(time / 2.73f, 1f), .91f, .98f);
            bool reduced = _reducedMotion;
            float wave = Mathf.Sin(time * 3.2f) * .65f + Mathf.Sin(time * 5.7f) * .35f;
            float shake = Mathf.Sin(time * 31f) * tremble;
            Pose(reduced ? 0f : wave * _idleAmplitude + shake * _strongAmplitude * .42f,
                reduced ? 0f : Mathf.Sin(time * 2f) * _verticalDrift,
                reduced ? 0f : (wave * .22f + shake * .55f) * _rotationAmplitude);
            ApplyEyes(glimpse * blink, .45f + .18f * Mathf.Sin(time * 1.7f));
            bool visible = _artwork != null && _artwork.TryGetComponent<SpriteRenderer>(out var renderer) && renderer.isVisible;
            SetIdleParticles(visible && !_reducedFlash);
            int trembleNumber = Mathf.FloorToInt(time / cycle);
            if (phase >= .72f && phase < .9f && trembleNumber != _lastTremble)
            {
                _lastTremble = trembleNumber;
                if (visible) PlaySound(_idleSound, .3f);
            }
        }

        /// <summary>Runs anticipation, eye emphasis and the elemental reveal before handing back gameplay control.</summary>
        public bool PlayReaction(Action onReveal, Action onComplete, Action onCancelled = null)
        {
            if (!isActiveAndEnabled || IsPlaying || _settled) return false;
            Capture();
            _cancelled = onCancelled;
            _reaction = StartCoroutine(Reaction(onReveal, onComplete));
            return true;
        }

        private IEnumerator Reaction(Action onReveal, Action onComplete)
        {
            PlaySound(_reactionSound, 1f);
            float shakeDuration = Mathf.Max(.1f, _shakeSeconds);
            float eyesDuration = Mathf.Max(.1f, _eyesSeconds);
            float duration = shakeDuration + eyesDuration + Mathf.Max(.1f, _revealSeconds);
            float elapsed = 0f;
            bool revealed = false;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float anticipation = Mathf.Clamp01(elapsed / shakeDuration);
                float envelope = elapsed < shakeDuration ? Mathf.Sin(anticipation * Mathf.PI * .5f) :
                    Mathf.Clamp01(1f - (elapsed - shakeDuration) / eyesDuration);
                float shake = (Mathf.Sin(elapsed * 53f) * .72f + Mathf.Sin(elapsed * 37f) * .28f) * envelope;
                float movement = _reducedMotion ? 0f : 1f;
                Pose(shake * _strongAmplitude * movement, 0f, shake * _rotationAmplitude * 2.4f * movement);
                float eyes = Mathf.SmoothStep(.25f, 1f, anticipation);
                if (elapsed > shakeDuration + eyesDuration)
                    eyes *= Mathf.Clamp01(1f - (elapsed - shakeDuration - eyesDuration) / Mathf.Max(.1f, _revealSeconds));
                ApplyEyes(eyes, Mathf.Clamp01(.45f + anticipation * .5f));
                if (!revealed && elapsed >= shakeDuration + eyesDuration)
                {
                    revealed = true;
                    if (!_reducedFlash) _revealParticles?.Play(true);
                    PlaySound(_revealSound, 1f);
                    onReveal?.Invoke();
                }
                yield return null;
            }
            RestoreArtwork();
            ApplyEyes(0f, _settled ? 0f : .4f);
            _reaction = null;
            _cancelled = null;
            onComplete?.Invoke();
        }

        public void SetSettled(bool settled)
        {
            _settled = settled;
            if (!settled || IsPlaying) return;
            RestoreArtwork(); ApplyEyes(0f, 0f); SetIdleParticles(false);
        }

        public void CancelReaction()
        {
            Action cancelled = _reaction != null ? _cancelled : null;
            if (_reaction != null) StopCoroutine(_reaction);
            _reaction = null;
            _cancelled = null;
            RestoreArtwork(); ApplyEyes(0f, 0f);
            SetIdleParticles(false);
            if (_revealParticles != null) _revealParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_audio != null) _audio.Stop();
            cancelled?.Invoke();
        }

        private void Pose(float x, float y, float rotation)
        {
            if (_artwork == null) return;
            _artwork.localPosition = _restPosition + new Vector3(x, y, 0f);
            _artwork.localRotation = _restRotation * Quaternion.Euler(0f, 0f, rotation);
        }

        private void RestoreArtwork()
        {
            if (_artwork == null || _capturedArtwork != _artwork) return;
            _artwork.localPosition = _restPosition; _artwork.localRotation = _restRotation; _artwork.localScale = _restScale;
        }

        private void ApplyEyes(float amount, float glow)
        {
            Capture();
            float intensity = _reducedFlash ? Mathf.Min(.5f, amount) : amount;
            for (int i = 0; i < _eyeColors.Length; i++)
                if (_eyes[i] != null)
                {
                    Color color = _eyeColors[i]; color.a *= intensity; _eyes[i].color = color;
                }
            if (_glow != null)
            {
                Color color = _glowColor; color.a *= _reducedFlash ? Mathf.Min(.35f, glow) : glow;
                _glow.color = color;
            }
        }

        private void SetIdleParticles(bool play)
        {
            if (_idleParticles == null) return;
            if (play && !_idleParticles.isPlaying) _idleParticles.Play(true);
            else if (!play && _idleParticles.isPlaying) _idleParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void PlaySound(AudioClip clip, float volume)
        {
            if (_audio == null || clip == null) return;
            _audio.mute = _muted;
            _audio.volume = _volume * _worldVolume;
            _audio.PlayOneShot(clip, volume);
        }

        private void ReadPreferences()
        {
            _reducedMotion = AevarethUiPreferences.ReducedMotion;
            _reducedFlash = AevarethUiPreferences.ReducedFlash;
            _muted = AevarethUiPreferences.Muted;
            _worldVolume = AevarethUiPreferences.WorldSfxVolume;
            if (_audio == null) return;
            _audio.mute = _muted;
            _audio.volume = _volume * _worldVolume;
        }

        private static float Pulse(float value, float start, float end)
        {
            if (value <= start || value >= end) return 0f;
            return Mathf.Sin((value - start) / (end - start) * Mathf.PI);
        }

        private void OnDisable()
        {
            AevarethUiPreferences.Changed -= ReadPreferences;
            CancelReaction();
        }

        private void OnApplicationPause(bool paused) { if (paused) CancelReaction(); }
        private void OnApplicationFocus(bool focused) { if (!focused) CancelReaction(); }
    }
}
