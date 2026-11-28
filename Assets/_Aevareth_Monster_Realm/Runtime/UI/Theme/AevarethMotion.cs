using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Shared easing and the underline tween for menus. Callers own the rest state, restore it when they reset, and
    /// skip motion when <see cref="AevarethUiPreferences.ReducedMotion"/> is set.
    /// </summary>
    public static class AevarethMotion
    {
        public static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        /// <summary>Settles with one small overshoot, matching the Victory card's cue pop.</summary>
        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float overshoot = 1.70158f;
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        /// <summary>Grows an underline from its pivot along X and always ends at full width.</summary>
        public static IEnumerator GrowX(Transform target, float seconds)
        {
            seconds = Mathf.Max(.01f, seconds);
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                if (target == null) yield break;
                target.localScale = new Vector3(EaseOutCubic(elapsed / seconds), 1f, 1f);
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
        }
    }

    /// <summary>
    /// Rolls a displayed balance or quantity toward its saved value. The first value, edit-time previews and reduced
    /// motion show at once; the saved value itself is never animated.
    /// </summary>
    public struct AevarethRollingNumber
    {
        private int _shown, _from, _to;
        private float _started;
        private bool _ready;

        /// <summary>Call on change and every frame while visible; writes the label only when the shown number moves.</summary>
        public void Show(Text label, int value, float seconds = .45f)
        {
            if (label == null) return;
            if (!_ready || !Application.isPlaying || AevarethUiPreferences.ReducedMotion)
            {
                if (_ready && _shown == value && _to == value) return;
                _ready = true;
                _shown = _from = _to = value;
                label.text = value.ToString();
                return;
            }
            if (value != _to) { _from = _shown; _to = value; _started = Time.unscaledTime; }
            if (_shown == _to) return;
            float progress = (Time.unscaledTime - _started) / Mathf.Max(.01f, seconds);
            _shown = progress >= 1f ? _to : Mathf.RoundToInt(Mathf.Lerp(_from, _to, AevarethMotion.EaseOutCubic(progress)));
            label.text = _shown.ToString();
        }

        /// <summary>The next value shows at once, for example when a screen opens.</summary>
        public void Reset() => _ready = false;
    }
}
