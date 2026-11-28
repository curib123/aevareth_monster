using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Fades a card in and out at its responsive scale. Closing keeps the modal blocker in place
    /// until its owner dismisses it, and stops its controls from accepting another action.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public sealed class AevarethCardEntrance : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("Seconds. Zero uses the shared theme's transition duration.")]
        private float _seconds;
        [SerializeField, Range(.8f, 1f)] private float _startScale = .96f;
        [SerializeField, Range(0f, 1f)] private float _startAlpha;
        private CanvasGroup _group;
        private Vector3 _rest, _applied;
        private float _started, _duration;
        private bool _playing;
        private float _shown, _closeFrom;
        private bool _wasInteractable;
        private Action _closed;

        public bool IsPlaying => _playing;

        private void OnEnable()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            _shown = 1f;
            var theme = AevarethUiRuntime.ResolveTheme();
            _duration = _seconds > 0f ? _seconds : theme != null ? theme.TransitionDuration : .22f;
            if (!Application.isPlaying || AevarethUiPreferences.ReducedMotion || _duration <= 0f)
            {
                _group.alpha = 1f;
                return;
            }
            _rest = transform.localScale;
            _started = Time.unscaledTime;
            _playing = true;
            Apply(0f);
        }

        internal static void Dismiss(Component root, Action closed)
        {
            var card = root.GetComponentInChildren<AevarethCardEntrance>();
            if (card == null) closed();
            else card.BeginClose(closed);
        }

        internal static bool IsDismissing(Component root) =>
            root.GetComponentInChildren<AevarethCardEntrance>()?._closed != null;

        private void BeginClose(Action closed)
        {
            if (_closed != null) return;
            if (!isActiveAndEnabled || !Application.isPlaying || AevarethUiPreferences.ReducedMotion || _duration <= 0f || _shown <= 0f)
            {
                closed();
                return;
            }
            if (!_playing || transform.localScale != _applied) _rest = transform.localScale;
            _closed = closed;
            _wasInteractable = _group.interactable;
            _group.interactable = false;
            _closeFrom = _shown;
            _started = Time.unscaledTime;
            _playing = true;
        }

        private void LateUpdate()
        {
            if (!_playing) return;
            if (transform.localScale != _applied) _rest = transform.localScale;
            float progress = (Time.unscaledTime - _started) / _duration;
            if (progress >= 1f || AevarethUiPreferences.ReducedMotion)
            {
                var closed = _closed;
                Finish();
                closed?.Invoke();
                return;
            }
            float eased = AevarethMotion.EaseOutCubic(progress);
            Apply(_closed == null ? eased : _closeFrom * (1f - eased));
        }

        private void Apply(float eased)
        {
            _shown = eased;
            _group.alpha = Mathf.Lerp(_startAlpha, 1f, eased);
            _applied = _rest * Mathf.LerpUnclamped(_startScale, 1f, eased);
            transform.localScale = _applied;
        }

        private void Finish()
        {
            _playing = false;
            _shown = 1f;
            if (_closed != null) _group.interactable = _wasInteractable;
            _closed = null;
            _group.alpha = 1f;
            if (transform.localScale == _applied) transform.localScale = _rest;
        }

        private void OnDisable()
        {
            if (_playing) Finish();
        }
    }
}
