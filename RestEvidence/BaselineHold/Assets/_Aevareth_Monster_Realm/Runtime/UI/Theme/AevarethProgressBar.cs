using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Animates a supplied normalized display value without publishing state changes.</summary>
    [DisallowMultipleComponent]
    public sealed class AevarethProgressBar : MonoBehaviour
    {
        [SerializeField] private Image _fill;
        [SerializeField] private AevarethUiTheme _theme;
        private Coroutine _transition;
        private float _targetValue;
        private float _displayedValue;

        public float DisplayedValue => _displayedValue;
        public float TargetValue => _targetValue;

        public void Configure(Image fill, AevarethUiTheme theme)
        {
            StopTransition();
            _fill = fill;
            _theme = theme;
            _targetValue = Normalize(fill != null ? fill.fillAmount : _targetValue);
            if (_fill != null)
            {
                _fill.type = Image.Type.Filled;
                _fill.fillMethod = Image.FillMethod.Horizontal;
                _fill.fillOrigin = 0;
            }
            ApplyValue(_targetValue);
        }

        public void SetValue(float normalized, bool animate = true)
        {
            _targetValue = Normalize(normalized);
            StopTransition();
            float duration = _theme != null ? _theme.MotionDuration : 0.14f;
            if (!animate || !Application.isPlaying || !isActiveAndEnabled || _fill == null ||
                AevarethUiPreferences.ReducedMotion || duration <= 0f ||
                Mathf.Approximately(_displayedValue, _targetValue))
            {
                ApplyValue(_targetValue);
                return;
            }
            _transition = StartCoroutine(Transition(duration));
        }

        private IEnumerator Transition(float duration)
        {
            float from = _displayedValue;
            float elapsed = 0f;
            while (elapsed < duration && _fill != null)
            {
                if (AevarethUiPreferences.ReducedMotion) break;
                elapsed += Time.unscaledDeltaTime;
                ApplyValue(Mathf.Lerp(from, _targetValue,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration))));
                yield return null;
            }
            ApplyValue(_targetValue);
            _transition = null;
        }

        private void ApplyValue(float value)
        {
            _displayedValue = Normalize(value);
            if (_fill != null) _fill.fillAmount = _displayedValue;
        }

        private void OnDisable()
        {
            StopTransition();
            ApplyValue(_targetValue);
        }

        private void StopTransition()
        {
            if (_transition != null) StopCoroutine(_transition);
            _transition = null;
        }

        private static float Normalize(float value) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp01(value);
    }
}
