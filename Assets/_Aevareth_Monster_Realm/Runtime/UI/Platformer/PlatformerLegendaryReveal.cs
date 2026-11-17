using System.Collections;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Plays the saved refuge's reveal after its authoritative discovery succeeds.</summary>
    public sealed class PlatformerLegendaryReveal : MonoBehaviour
    {
        [SerializeField] private Transform _artwork;
        [SerializeField] private ParticleSystem _particles;
        [SerializeField] private AudioSource _audio;
        [SerializeField, Range(0f, 1f)] private float _volume = .32f;
        [SerializeField, Min(.1f)] private float _duration = .8f;
        [SerializeField, Range(0f, .3f)] private float _emphasis = .12f;
        [SerializeField] private SpriteRenderer _hidingSprite;
        [SerializeField] private GameObject _revealedCreature;
        [SerializeField, Range(0, 9)] private int _elementMotion;
        [SerializeField] private ParticleSystem _ambient;
        private Vector3 _restScale;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private bool _hasRest;
        private Coroutine _reveal;

        private void OnEnable()
        {
            RememberRest();
            if (_hidingSprite != null) _hidingSprite.enabled = true;
            if (_revealedCreature != null) _revealedCreature.SetActive(false);
        }

        private void RememberRest()
        {
            if (_artwork == null || _hasRest) return;
            _restScale = _artwork.localScale; _restPosition = _artwork.localPosition;
            _restRotation = _artwork.localRotation; _hasRest = true;
        }

        private void LateUpdate()
        {
            if (_hidingSprite == null || _artwork == null || _reveal != null) return;
            if (!_hidingSprite.isVisible || !_hidingSprite.enabled)
            { if (_ambient != null && _ambient.isPlaying) _ambient.Stop(); return; }
            RememberRest();
            float t = Time.time, clue = Mathf.Max(0, Mathf.Sin(t * 1.1f)) * Mathf.Max(0, Mathf.Sin(t * .27f));
            float sway = Mathf.Sin(t * (4f + _elementMotion)) * clue;
            bool floats = _elementMotion == 3 || _elementMotion == 7 || _elementMotion == 9;
            _artwork.localPosition = _restPosition + Vector3.up * (floats ? Mathf.Sin(t * 1.7f) * .07f : 0);
            _artwork.localRotation = _restRotation * Quaternion.Euler(0, 0, sway * (_elementMotion == 9 ? 5f : 1.8f));
            _artwork.localScale = Vector3.Scale(_restScale, new Vector3(1f + sway * .012f, 1f + Mathf.Sin(t * 2f) * .012f, 1));
            if (_ambient != null && !_ambient.isPlaying) _ambient.Play();
        }

        public void PlayDiscovery()
        {
            if (!isActiveAndEnabled || _reveal != null) return;
            RememberRest();
            if (_revealedCreature != null) _revealedCreature.SetActive(true);
            _particles?.Play(true);
            if (_audio != null)
            {
                _audio.mute = AevarethUiPreferences.Muted;
                _audio.volume = _volume * AevarethUiPreferences.WorldSfxVolume;
                _audio.Play();
            }
            _reveal = StartCoroutine(Reveal());
        }

        private IEnumerator Reveal()
        {
            float elapsed = 0f;
            while (elapsed < _duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (_artwork != null)
                {
                    _artwork.localScale = _restScale * (1f + _emphasis * Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / _duration)));
                    if (_hidingSprite != null) _artwork.localRotation = _restRotation * Quaternion.Euler(0, 0,
                        Mathf.Sin(elapsed * (12 + _elementMotion * 2)) * (3 + _elementMotion));
                }
                yield return null;
            }
            if (_artwork != null) _artwork.localScale = _restScale;
            if (_hidingSprite != null) _hidingSprite.enabled = false;
            _reveal = null;
        }

        private void OnDisable()
        {
            if (_reveal != null)
            {
                StopCoroutine(_reveal);
                if (_artwork != null) _artwork.localScale = _restScale;
                _reveal = null;
            }
            if (_particles != null) _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_ambient != null) _ambient.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_audio != null) _audio.Stop();
            if (_artwork != null && _hasRest)
            { _artwork.localPosition = _restPosition; _artwork.localScale = _restScale; _artwork.localRotation = _restRotation; }
        }
    }
}
