using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Cycles one element's authored climate variants with timed cross-fades. Visual only: it reads no
    /// gameplay state and follows the scene lifecycle and pause (scaled time) through ordinary particle timing.
    /// </summary>
    public sealed class PlatformerClimate : MonoBehaviour
    {
        [Serializable]
        public sealed class Variant
        {
            public string Name;
            [Min(0f), Tooltip("Relative chance of being chosen next; gentle climates carry the larger weights.")]
            public float Weight = 1f;
            [Tooltip("This climate contains pulsing light. Suppress it when reduced flash is enabled.")]
            public bool Pulses;
            public ParticleSystem[] Systems = Array.Empty<ParticleSystem>();
        }

        [SerializeField] private Variant[] _variants = Array.Empty<Variant>();
        [SerializeField, Tooltip("Seconds a climate stays before the next one fades in.")]
        private Vector2 _holdSeconds = new Vector2(45f, 120f);
        [SerializeField, Tooltip("Seconds the cross-fade between two climates takes.")]
        private Vector2 _blendSeconds = new Vector2(3f, 5f);

        private float[][] _rates;
        private float[] _weights;
        private int _current = -1, _incoming = -1;
        private float _hold, _blend, _blendLength = 1f;
        private bool _reducedMotion, _reducedFlash;

        public string ActiveClimate => _current >= 0 ? _variants[_current].Name : null;
        public string IncomingClimate => _incoming >= 0 ? _variants[_incoming].Name : null;
        public int VariantCount => _variants.Length;

        /// <summary>Weighted choice that skips the previous index whenever another weighted option exists. Returns -1 when none.</summary>
        public static int Pick(float[] weights, int previous, float roll)
        {
            if (weights == null) return -1;
            bool alternative = false;
            for (int i = 0; i < weights.Length; i++)
                if (weights[i] > 0f && i != previous) { alternative = true; break; }
            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
                if (weights[i] > 0f && !(alternative && i == previous)) total += weights[i];
            if (total <= 0f) return -1;
            float cursor = Mathf.Clamp01(roll) * total;
            int last = -1;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0f || (alternative && i == previous)) continue;
                last = i;
                cursor -= weights[i];
                if (cursor < 0f) return i;
            }
            return last;
        }

        private void Awake()
        {
            _weights = new float[_variants.Length];
            _rates = new float[_variants.Length][];
            for (int i = 0; i < _variants.Length; i++)
            {
                _weights[i] = _variants[i].Weight;
                var systems = _variants[i].Systems;
                _rates[i] = new float[systems.Length];
                for (int j = 0; j < systems.Length; j++)
                    if (systems[j] != null) _rates[i][j] = systems[j].emission.rateOverTimeMultiplier;
            }
        }

        private void OnEnable()
        {
            if (_weights == null) Awake();
            AevarethUiPreferences.Changed += PreferencesChanged;
            ApplyPreferences();
        }

        private void OnDisable()
        {
            AevarethUiPreferences.Changed -= PreferencesChanged;
            ClearWeather();
        }

        private void ClearWeather()
        {
            for (int i = 0; i < _variants.Length; i++)
                foreach (var system in _variants[i].Systems)
                    if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _current = _incoming = -1;
        }

        private void PreferencesChanged()
        {
            if (_reducedMotion != AevarethUiPreferences.ReducedMotion || _reducedFlash != AevarethUiPreferences.ReducedFlash)
                ApplyPreferences();
        }

        private void ApplyPreferences()
        {
            _reducedMotion = AevarethUiPreferences.ReducedMotion;
            _reducedFlash = AevarethUiPreferences.ReducedFlash;
            for (int i = 0; i < _variants.Length; i++)
                _weights[i] = _reducedFlash && _variants[i].Pulses ? 0f : _variants[i].Weight;
            ClearWeather();
            if (!_reducedMotion) Begin(Pick(_weights, -1, UnityEngine.Random.value));
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (_incoming >= 0)
            {
                _blend += delta;
                float t = Mathf.Clamp01(_blend / _blendLength);
                float eased = t * t * (3f - 2f * t);
                SetLevel(_incoming, eased);
                if (_current >= 0) SetLevel(_current, 1f - eased);
                if (t < 1f) return;
                if (_current >= 0) Halt(_current);
                _current = _incoming;
                _incoming = -1;
                _hold = Range(_holdSeconds, 45f);
            }
            else if (_current >= 0 && _variants.Length > 1)
            {
                _hold -= delta;
                if (_hold <= 0f) Begin(Pick(_weights, _current, UnityEngine.Random.value));
            }
        }

        private void Begin(int next)
        {
            if (next < 0 || next == _current) return;
            _incoming = next;
            _blend = 0f;
            _blendLength = Mathf.Max(.1f, Range(_blendSeconds, 3f));
            SetLevel(next, 0f);
            foreach (var system in _variants[next].Systems)
                if (system != null) system.Play(true);
        }

        private void SetLevel(int variant, float level)
        {
            var systems = _variants[variant].Systems;
            for (int j = 0; j < systems.Length; j++)
            {
                if (systems[j] == null) continue;
                var emission = systems[j].emission;
                emission.rateOverTimeMultiplier = _rates[variant][j] * level;
            }
        }

        /// <summary>Stops emitting only; live particles finish their own fade so nothing pops.</summary>
        private void Halt(int variant)
        {
            foreach (var system in _variants[variant].Systems)
                if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private static float Range(Vector2 seconds, float fallback)
        {
            float min = Mathf.Max(0f, Mathf.Min(seconds.x, seconds.y)), max = Mathf.Max(seconds.x, seconds.y);
            return max <= 0f ? fallback : UnityEngine.Random.Range(min, max);
        }

        private void OnValidate()
        {
            _holdSeconds = new Vector2(Mathf.Max(1f, _holdSeconds.x), Mathf.Max(_holdSeconds.x, _holdSeconds.y));
            _blendSeconds = new Vector2(Mathf.Max(.1f, _blendSeconds.x), Mathf.Max(_blendSeconds.x, _blendSeconds.y));
        }
    }
}
