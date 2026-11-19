using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Presentation only: the authored sleeping overlay for one monster portrait (three floating Z glyphs, gentle green
    /// recovery motes, a recovery burst with a floating "+HP", and a full-recovery halo and confirmation). Every graphic is a
    /// fixed authored pool; this script only animates it from the owner's sleep blend, reveal and recovery events, with no
    /// allocations per frame. Reduced Motion keeps the cues readable but still; Reduced Flash softens the bursts and halo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SleepRecoveryFx : MonoBehaviour
    {
        [Header("Authored graphics")]
        [Tooltip("Stretched over the portrait; motes, bursts and texts are placed in its space.")]
        [SerializeField] private RectTransform _area;
        [SerializeField] private Text[] _zs = new Text[0];
        [SerializeField] private Image[] _motes = new Image[0];
        [SerializeField] private Image[] _burst = new Image[0];
        [SerializeField] private Image _halo;
        [SerializeField] private Text _gain, _recovered;
        [Header("Zzz")]
        [SerializeField, Min(.5f)] private float _zPeriod = 2.6f;
        [SerializeField] private Vector2 _zTravel = new Vector2(26f, 78f);
        [SerializeField] private Color _zColor = new Color(1f, .97f, .88f, 1f);
        [Header("Recovery motes")]
        [SerializeField] private Color _moteColor = new Color(.46f, 1f, .6f, 1f);
        [SerializeField, Range(0f, 1f)] private float _moteOpacity = .7f;
        [SerializeField, Range(.02f, .2f)] private float _moteSize = .07f;
        [SerializeField, Range(.1f, .8f)] private float _moteRise = .42f;
        [Header("Recovery events")]
        [SerializeField, Min(.2f)] private float _burstSeconds = .85f, _gainSeconds = 1.4f, _recoveredSeconds = 1.9f;
        [SerializeField, Range(.05f, .6f)] private float _burstReach = .3f;
        [SerializeField] private Color _haloColor = new Color(.55f, 1f, .7f, 1f);

        private Vector2[] _zOrigins;
        private Vector3[] _zScales;
        private float _burstStart = -100f, _burstStrength = 1f, _gainStart = -100f, _recoveredStart = -100f;
        private Vector2 _gainOrigin;

        public bool IsShowingGain => _gain != null && _gain.enabled;
        public string GainText => _gain != null ? _gain.text : string.Empty;
        public bool IsShowingRecovered => _recovered != null && _recovered.enabled;
        public int VisibleMotes { get; private set; }
        public int VisibleBurstMotes { get; private set; }
        public float ZOpacity { get; private set; }

        /// <summary>A real recovery event: the actual HP gained since the last one, and whether it completed the recovery.</summary>
        public void Pulse(int gained, bool recovered, float now)
        {
            if (gained <= 0 && !recovered) return;
            _burstStart = now; _burstStrength = recovered ? 1.6f : 1f;
            if (gained > 0 && _gain != null) { _gainStart = now; _gain.text = "+" + gained + " HP"; }
            if (recovered) _recoveredStart = now;
        }

        public bool HasRecoveryFeedback(float now) => now - _recoveredStart < _recoveredSeconds;

        /// <param name="blend">0 awake .. 1 asleep.</param>
        /// <param name="reveal">Recovered share of HP, as drawn by the portrait.</param>
        /// <param name="visible">The sprite's visible body in normalized portrait coordinates.</param>
        public void Present(float blend, float reveal, Rect visible, float now, bool reducedMotion, bool reducedFlash)
        {
            CacheOrigins();
            if (!(visible.width > 0f && visible.height > 0f)) visible = new Rect(0f, 0f, 1f, 1f);
            Vector2 size = _area != null ? _area.rect.size : Vector2.zero;
            // Sizes and distances follow the visible body, not the portrait rect and its transparent padding.
            float body = Mathf.Max(1f, visible.height * size.y);
            PresentZs(blend, now, reducedMotion);
            PresentMotes(blend, visible, size, body, now, reducedMotion);
            float feedback = HasRecoveryFeedback(now) ? 1f : blend;
            PresentBurst(feedback, reveal, visible, size, body, now, reducedMotion, reducedFlash);
            PresentTexts(feedback, reveal, visible, size, body, now, reducedMotion);
        }

        /// <summary>Hides every graphic and forgets pending events (disable, owner change, pooling).</summary>
        public void Hide()
        {
            _burstStart = _gainStart = _recoveredStart = -100f;
            foreach (var z in _zs) if (z != null) z.enabled = false;
            foreach (var mote in _motes) if (mote != null) mote.enabled = false;
            foreach (var mote in _burst) if (mote != null) mote.enabled = false;
            if (_halo != null) _halo.enabled = false;
            if (_gain != null) _gain.enabled = false;
            if (_recovered != null) _recovered.enabled = false;
            VisibleMotes = VisibleBurstMotes = 0; ZOpacity = 0f;
            RestoreZs();
        }

        private void OnDisable() => Hide();

        private void CacheOrigins()
        {
            if (_zOrigins != null && _zOrigins.Length == _zs.Length) return;
            _zOrigins = new Vector2[_zs.Length]; _zScales = new Vector3[_zs.Length];
            for (int i = 0; i < _zs.Length; i++)
                if (_zs[i] != null) { _zOrigins[i] = _zs[i].rectTransform.anchoredPosition; _zScales[i] = _zs[i].rectTransform.localScale; }
        }

        private void RestoreZs()
        {
            if (_zOrigins == null) return;
            for (int i = 0; i < _zs.Length && i < _zOrigins.Length; i++)
                if (_zs[i] != null) { _zs[i].rectTransform.anchoredPosition = _zOrigins[i]; _zs[i].rectTransform.localScale = _zScales[i]; }
        }

        private void PresentZs(float blend, float now, bool reduced)
        {
            ZOpacity = 0f;
            for (int i = 0; i < _zs.Length; i++)
            {
                var z = _zs[i];
                if (z == null) continue;
                z.enabled = blend > .01f;
                if (!z.enabled) continue;
                var rect = z.rectTransform;
                // Three glyphs share one loop a third apart: each rises, grows, sways and fades in turn.
                float phase = reduced ? .35f + .2f * i : Mathf.Repeat(now / _zPeriod + i / (float)Mathf.Max(1, _zs.Length), 1f);
                float sway = reduced ? 0f : Mathf.Sin(phase * Mathf.PI * 1.6f + i * 1.3f) * .18f;
                rect.anchoredPosition = _zOrigins[i] + new Vector2((phase * .55f + sway) * _zTravel.x, phase * _zTravel.y);
                rect.localScale = _zScales[i] * (reduced ? .9f : Mathf.Lerp(.62f, 1.12f, phase));
                float fade = reduced ? .9f : Mathf.Clamp01(phase / .18f) * Mathf.Clamp01((1f - phase) / .32f);
                Color color = _zColor; color.a *= fade * blend; z.color = color;
                // The staggered loop keeps at least one glyph fully faded in at any moment.
                ZOpacity = Mathf.Max(ZOpacity, color.a);
            }
        }

        private void PresentMotes(float blend, Rect visible, Vector2 size, float body, float now, bool reduced)
        {
            VisibleMotes = 0;
            bool show = blend > .01f && !reduced && size.x > 0f;
            for (int i = 0; i < _motes.Length; i++)
            {
                var mote = _motes[i];
                if (mote == null) continue;
                mote.enabled = show;
                if (!show) continue;
                // Deterministic per-mote rhythm: varied period, column, sway and size, never synchronized.
                float period = 2.3f + Hash(i, 1) * 1.4f;
                float phase = Mathf.Repeat(now / period + Hash(i, 2), 1f);
                float column = Mathf.Lerp(visible.xMin + visible.width * .12f, visible.xMax - visible.width * .12f, Hash(i, 3));
                float x = column + Mathf.Sin(phase * Mathf.PI * 2f + i) * visible.width * .04f;
                float y = visible.yMin + visible.height * (.08f + phase * _moteRise * (1.1f - .4f * Hash(i, 4)));
                var rect = mote.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2((x - .5f) * size.x, (y - .5f) * size.y);
                float diameter = body * _moteSize * (.65f + .7f * Hash(i, 5)) * Mathf.Lerp(.7f, 1f, Mathf.Sin(phase * Mathf.PI));
                rect.sizeDelta = new Vector2(diameter, diameter);
                Color color = _moteColor; color.a = _moteOpacity * blend * Mathf.Sin(phase * Mathf.PI); mote.color = color;
                VisibleMotes++;
            }
        }

        private void PresentBurst(float blend, float reveal, Rect visible, Vector2 size, float body, float now, bool reduced, bool reducedFlash)
        {
            VisibleBurstMotes = 0;
            float t = (now - _burstStart) / (_burstSeconds * (_burstStrength > 1f ? 1.3f : 1f));
            bool active = t >= 0f && t < 1f && blend > .01f && size.x > 0f;
            Vector2 center = new Vector2((visible.center.x - .5f) * size.x, (Mathf.Lerp(visible.yMin, visible.yMax, Mathf.Clamp01(reveal)) - .5f) * size.y);
            for (int i = 0; i < _burst.Length; i++)
            {
                var mote = _burst[i];
                if (mote == null) continue;
                mote.enabled = active && !reduced;
                if (!mote.enabled) continue;
                float angle = (i / (float)_burst.Length + Hash(i, 6) * .08f) * Mathf.PI * 2f;
                float reach = body * _burstReach * _burstStrength * (.7f + .5f * Hash(i, 7)) * (1f - (1f - t) * (1f - t));
                var rect = mote.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = center + new Vector2(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach * .7f + t * body * .08f);
                float diameter = body * _moteSize * 1.2f * (1f - .6f * t);
                rect.sizeDelta = new Vector2(diameter, diameter);
                Color color = _moteColor; color.a = (reducedFlash ? .45f : .9f) * (1f - t) * blend; mote.color = color;
                VisibleBurstMotes++;
            }
            if (_halo != null)
            {
                float h = (now - _recoveredStart) / _recoveredSeconds;
                _halo.enabled = h >= 0f && h < 1f && blend > .01f;
                if (_halo.enabled)
                {
                    Color color = _haloColor; color.a = (reducedFlash ? .18f : .42f) * Mathf.Sin(h * Mathf.PI) * blend; _halo.color = color;
                    _halo.rectTransform.localScale = Vector3.one * (reduced ? 1f : Mathf.Lerp(.92f, 1.08f, h));
                }
            }
        }

        private void PresentTexts(float blend, float reveal, Rect visible, Vector2 size, float body, float now, bool reduced)
        {
            // The words stay upright and readable while the sleeping portrait tilts.
            Quaternion upright = transform.root.rotation;
            float centerX = (visible.center.x - .5f) * size.x;
            float headY = (visible.yMax - .5f) * size.y;
            bool confirming = false;
            if (_recovered != null)
            {
                float t = (now - _recoveredStart) / _recoveredSeconds;
                _recovered.enabled = t >= 0f && t < 1f && blend > .01f;
                confirming = _recovered.enabled;
                if (_recovered.enabled)
                {
                    var rect = _recovered.rectTransform;
                    rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                    rect.rotation = upright;
                    rect.anchoredPosition = new Vector2(centerX, headY + _recovered.fontSize * .9f + (reduced ? 0f : body * .03f * t));
                    rect.localScale = Vector3.one * (reduced ? 1f : Mathf.Lerp(.92f, 1f, Mathf.Clamp01(t / .2f)));
                    Color color = _recovered.color; color.a = Mathf.Clamp01(t / .15f) * Mathf.Clamp01((1f - t) / .3f) * blend; _recovered.color = color;
                }
            }
            if (_gain != null)
            {
                float t = (now - _gainStart) / _gainSeconds;
                _gain.enabled = t >= 0f && t < 1f && blend > .01f;
                if (_gain.enabled)
                {
                    var rect = _gain.rectTransform;
                    rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                    rect.rotation = upright;
                    float line = (Mathf.Lerp(visible.yMin, visible.yMax, Mathf.Clamp01(reveal)) - .5f) * size.y;
                    float y = line + (reduced ? .08f : .08f + .12f * t) * body;
                    // During the full-recovery confirmation the gain sits just beneath it, never on top of it.
                    if (confirming) y = _recovered.rectTransform.anchoredPosition.y - (_recovered.fontSize + _gain.fontSize) * .62f;
                    rect.anchoredPosition = new Vector2(centerX, y);
                    Color color = _gain.color; color.a = Mathf.Clamp01(t / .12f) * Mathf.Clamp01((1f - t) / .35f) * blend; _gain.color = color;
                }
            }
        }

        // Stable pseudo-random 0..1 per mote and channel; no Random state, no allocations.
        private static float Hash(int index, int channel)
        {
            unchecked
            {
                uint h = (uint)(index * 374761393 + channel * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
            }
        }
    }
}
