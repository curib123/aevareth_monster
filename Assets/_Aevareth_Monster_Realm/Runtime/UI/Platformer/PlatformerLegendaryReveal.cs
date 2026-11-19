using System.Collections;
using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Plays the saved refuge's reveal after its authoritative discovery succeeds.</summary>
    public sealed class PlatformerLegendaryReveal : MonoBehaviour
    {
        [SerializeField] private Transform _artwork;
        [SerializeField] private ParticleSystem _particles;
        [SerializeField] private AudioSource _audio;
        [SerializeField] private PlatformerDiscoveryMotion _motion;
        [SerializeField, Range(0f, 1f)] private float _volume = .32f;
        [SerializeField, Min(.1f)] private float _duration = .8f;
        [SerializeField, Range(0f, .3f)] private float _emphasis = .12f;
        private Vector3 _restScale;
        private Coroutine _reveal;
        private Action _cancelled;

        public void PlayDiscovery() => PlayDiscovery(null);

        public bool PlayDiscovery(Action completed, Action cancelled = null)
        {
            if (!isActiveAndEnabled || _reveal != null) return false;
            if (_motion != null) return _motion.PlayReaction(null, completed, cancelled);
            _cancelled = cancelled;
            if (_artwork != null) _restScale = _artwork.localScale;
            _particles?.Play(true);
            if (_audio != null)
            {
                _audio.mute = AevarethUiPreferences.Muted;
                _audio.volume = _volume * AevarethUiPreferences.WorldSfxVolume;
                _audio.Play();
            }
            _reveal = StartCoroutine(Reveal(completed));
            return true;
        }

        private IEnumerator Reveal(Action completed)
        {
            float elapsed = 0f;
            while (elapsed < _duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (_artwork != null && !AevarethUiPreferences.ReducedMotion)
                    _artwork.localScale = _restScale * (1f + _emphasis * Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / _duration)));
                yield return null;
            }
            if (_artwork != null) _artwork.localScale = _restScale;
            _reveal = null;
            _cancelled = null;
            completed?.Invoke();
        }

        public void CancelDiscovery()
        {
            _motion?.CancelReaction();
            Action cancelled = _reveal != null ? _cancelled : null;
            _cancelled = null;
            if (_reveal != null)
            {
                StopCoroutine(_reveal);
                if (_artwork != null) _artwork.localScale = _restScale;
                _reveal = null;
            }
            if (_particles != null) _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_audio != null) _audio.Stop();
            cancelled?.Invoke();
        }

        private void OnDisable() => CancelDiscovery();
    }
}
