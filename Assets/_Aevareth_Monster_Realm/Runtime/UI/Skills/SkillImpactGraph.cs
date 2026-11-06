using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

namespace Aevareth.UI
{
    /// <summary>Optional GPU glints sampled by the existing skill clock. Core impacts use Particle Systems.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillImpactGraph : MonoBehaviour
    {
        [SerializeField] private VisualEffect _effect;
        [SerializeField] private Renderer _renderer;
        [SerializeField] private RectTransform _referenceRoot;
        [SerializeField] private Vector3 _referenceScale = Vector3.one;
        [SerializeField, Range(.1f, .5f)] private float _duration = .4f;
        private float _previousAge = -1;

        public VisualEffect Effect => _effect;
        public float Duration => _duration;
        public static bool Supported => SystemInfo.supportsComputeShaders &&
            SystemInfo.maxComputeBufferInputsVertex > 0 &&
            QualitySettings.activeColorSpace == ColorSpace.Linear &&
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null &&
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES3;

        public void Configure(VisualEffect effect)
        {
            _effect = effect;
            _renderer = effect != null ? effect.GetComponent<Renderer>() : null;
            _referenceRoot = transform.parent as RectTransform;
            _referenceScale = transform.localScale;
            ResetEffect();
        }

        public void Sample(Vector2 localPoint, float ageSeconds, bool visible, bool reducedFlash)
        {
            if (_effect == null || _effect.visualEffectAsset == null) return;
            if (!visible || reducedFlash || !Supported || ageSeconds < 0 || ageSeconds >= _duration)
            {
                ResetEffect();
                return;
            }
            transform.localPosition = new Vector3(localPoint.x, localPoint.y, -.15f);
            if (_referenceRoot != null)
                transform.localScale = Vector3.Scale(_referenceScale,
                    new Vector3(_referenceRoot.rect.width / 1080f, _referenceRoot.rect.height / 1920f, 1));
            bool restart = _previousAge < 0 || ageSeconds < _previousAge;
            if (restart)
            {
                _effect.enabled = true;
                _effect.Reinit();
                _effect.pause = true;
                if (_renderer != null) _renderer.enabled = true;
            }
            // One tiny initial step makes the burst visible on the contact sample.
            // Holds advance by zero, so hit-stop cannot launch a second burst.
            float delta = restart ? ageSeconds + .001f : ageSeconds - _previousAge;
            if (delta > 0)
            {
                uint steps = (uint)Mathf.Clamp(Mathf.CeilToInt(delta * 120), 1, 60);
                _effect.Simulate(delta / steps, steps);
            }
            _previousAge = ageSeconds;
        }

        public void ResetEffect()
        {
            if (_effect != null)
            {
                if (_previousAge >= 0) _effect.Stop();
                _effect.pause = true;
                _effect.enabled = false;
            }
            if (_renderer != null) _renderer.enabled = false;
            _previousAge = -1;
        }

        private void OnDisable() => ResetEffect();
    }
}
