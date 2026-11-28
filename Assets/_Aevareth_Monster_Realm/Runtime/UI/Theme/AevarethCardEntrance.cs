using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Fades and settles a card each time it is shown. Presentation only: it never changes interactable or raycast
    /// state, so the card accepts input at once. A responsive layout may also scale the card; that scale becomes the
    /// rest scale. Reduced motion and edit-time previews show the card immediately.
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

        public bool IsPlaying => _playing;

        private void OnEnable()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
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

        private void LateUpdate()
        {
            if (!_playing) return;
            if (transform.localScale != _applied) _rest = transform.localScale;
            float progress = (Time.unscaledTime - _started) / _duration;
            if (progress >= 1f) Finish();
            else Apply(AevarethMotion.EaseOutCubic(progress));
        }

        private void Apply(float eased)
        {
            _group.alpha = Mathf.Lerp(_startAlpha, 1f, eased);
            _applied = _rest * Mathf.LerpUnclamped(_startScale, 1f, eased);
            transform.localScale = _applied;
        }

        private void Finish()
        {
            _playing = false;
            _group.alpha = 1f;
            if (transform.localScale == _applied) transform.localScale = _rest;
        }

        private void OnDisable()
        {
            if (_playing) Finish();
        }
    }
}
