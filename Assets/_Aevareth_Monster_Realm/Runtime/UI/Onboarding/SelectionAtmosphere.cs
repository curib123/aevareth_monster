using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Animates a bounded set of authored UI motes and rings without affecting input.</summary>
    public sealed class SelectionAtmosphere : MonoBehaviour
    {
        [SerializeField] private Image[] _motes = Array.Empty<Image>();
        [SerializeField] private RectTransform[] _rings = Array.Empty<RectTransform>();
        [SerializeField] private CanvasGroup _entranceGroup;

        private const int MaximumMotes = 36;
        private const int MaximumRings = 2;
        private RectTransform[] _moteRects = Array.Empty<RectTransform>();
        private RectTransform[] _moteParents = Array.Empty<RectTransform>();
        private Image[] _cachedMotes = Array.Empty<Image>();
        private RectTransform[] _cachedRings = Array.Empty<RectTransform>();
        private Color[] _moteColors = Array.Empty<Color>();
        private Quaternion[] _ringRotations = Array.Empty<Quaternion>();
        private Vector3[] _ringScales = Array.Empty<Vector3>();
        private float _elapsed;
        private bool _entering;

        private void OnEnable()
        {
            CacheElements();
            _elapsed = 0f;
            _entering = _entranceGroup != null;
            if (_entering) _entranceGroup.alpha = 0f;
        }

        private void Start()
        {
            if (_cachedMotes != _motes || _cachedRings != _rings) CacheElements();
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            if (_entering && _entranceGroup != null)
            {
                float progress = Mathf.Clamp01(_elapsed / 0.35f);
                _entranceGroup.alpha = Mathf.SmoothStep(0f, 1f, progress);
                if (progress >= 1f) _entering = false;
            }

            for (int i = 0; i < _moteRects.Length; i++)
            {
                if (_moteRects[i] == null || _moteParents[i] == null || _cachedMotes[i] == null) continue;
                Vector2 bounds = _moteParents[i].rect.size;
                float phase = i * 0.173f;
                float x = Mathf.Repeat(i * 0.137f + 0.11f + _elapsed * (0.002f + i % 3 * 0.0008f) +
                    Mathf.Sin(_elapsed * 0.23f + i * 0.93f) * 0.018f, 1f);
                float y = Mathf.Repeat(phase + _elapsed * (0.018f + i % 5 * 0.004f), 1f);
                _moteRects[i].anchoredPosition = new Vector2(bounds.x * x, bounds.y * y);
                Color color = _moteColors[i];
                color.a *= Mathf.Sin(y * Mathf.PI) * (0.7f + Mathf.Sin(_elapsed * 0.7f + i * 1.7f) * 0.3f);
                _cachedMotes[i].color = color;
            }

            for (int i = 0; i < _ringRotations.Length; i++)
            {
                if (_cachedRings[i] == null) continue;
                float speed = i == 0 ? 1.4f : -0.9f;
                _cachedRings[i].localRotation = _ringRotations[i] * Quaternion.Euler(0f, 0f, _elapsed * speed);
                _cachedRings[i].localScale = _ringScales[i] *
                    (1f + Mathf.Sin(_elapsed * 0.6f + i * Mathf.PI) * 0.016f);
            }
        }

        private void OnDisable()
        {
            RestoreElements();
            if (_entranceGroup != null) _entranceGroup.alpha = 1f;
        }

        private void CacheElements()
        {
            RestoreElements();
            _cachedMotes = _motes;
            _cachedRings = _rings;
            int moteCount = _motes != null ? Mathf.Min(_motes.Length, MaximumMotes) : 0;
            _moteRects = new RectTransform[moteCount];
            _moteParents = new RectTransform[moteCount];
            _moteColors = new Color[moteCount];
            for (int i = 0; i < moteCount; i++)
            {
                if (_motes[i] == null) continue;
                _motes[i].raycastTarget = false;
                RectTransform rect = _motes[i].rectTransform;
                _moteRects[i] = rect;
                _moteParents[i] = rect.parent as RectTransform;
                _moteColors[i] = _motes[i].color;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
            }

            int ringCount = _rings != null ? Mathf.Min(_rings.Length, MaximumRings) : 0;
            _ringRotations = new Quaternion[ringCount];
            _ringScales = new Vector3[ringCount];
            for (int i = 0; i < ringCount; i++)
            {
                if (_rings[i] == null) continue;
                _ringRotations[i] = _rings[i].localRotation;
                _ringScales[i] = _rings[i].localScale;
            }
        }

        private void RestoreElements()
        {
            for (int i = 0; i < _moteColors.Length; i++)
                if (_cachedMotes[i] != null) _cachedMotes[i].color = _moteColors[i];
            for (int i = 0; i < _ringRotations.Length; i++)
            {
                if (_cachedRings[i] == null) continue;
                _cachedRings[i].localRotation = _ringRotations[i];
                _cachedRings[i].localScale = _ringScales[i];
            }
        }
    }
}
