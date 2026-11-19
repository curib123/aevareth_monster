using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Interruptible presentation only. The owning screen acknowledges the saved notice.</summary>
    public sealed class WorldUnlockReveal : MonoBehaviour
    {
        private const float SealRelease = .24f;
        private const float FullColor = .50f;
        private const float RealmOpen = .51f;

        [SerializeField] private Button _skip;
        [SerializeField] private RectTransform _composition;
        [SerializeField] private RawImage _terrain;
        [SerializeField] private Image _continent;
        [SerializeField] private Image _scrim;
        [SerializeField] private CanvasGroup _fade;
        [SerializeField] private Text _title;
        [SerializeField] private Text _phase;
        [SerializeField] private WorldUnlockGraphic _runes;
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioClip _chargeCue;
        [FormerlySerializedAs("_chime")]
        [SerializeField] private AudioClip _sealBreakCue;
        [SerializeField] private AudioClip _resolveCue;
        [SerializeField, Range(0f, 1f)] private float _sfxGain = .65f;
        [SerializeField, Min(3f)] private float _duration = 5f;

        private Action<bool> _closed;
        private Action<float> _continentProgress;
        private WorldSelectionNodeView _node;
        private float _elapsed;
        private int _soundBeat;
        private bool _reducedMotion, _reducedFlash, _hasPresentationState;
        private Vector3 _continentScale;
        private Vector2 _continentPosition, _titlePosition;
        private Color _continentColor, _terrainColor, _scrimColor, _titleColor, _phaseColor;
        private Rect _terrainUv, _artUv;
        private float _fadeAlpha, _audioVolume;

        public bool IsOpen => gameObject.activeInHierarchy && _closed != null;
        private float Duration => Mathf.Max(3f, _duration);
        public float Progress => Mathf.Clamp01(_elapsed / Duration);

        public void Begin(MapDefinition map, WorldSelectionNodeView node, Action<bool> closed, Action<float> continentProgress = null, Sprite continentArtwork = null)
        {
            Interrupt();
            _closed = closed;
            _continentProgress = continentProgress;
            _node = node;
            _elapsed = 0f;
            _soundBeat = -1;
            _reducedMotion = AevarethUiPreferences.ReducedMotion;
            _reducedFlash = AevarethUiPreferences.ReducedFlash;
            CaptureAppearance();

            if (_title != null) _title.text = map.DisplayName;
            if (_continent != null)
            {
                _continent.sprite = continentArtwork;
                _continent.enabled = continentArtwork != null;
            }
            if (_terrain != null)
            {
                Sprite art = map.MapArt;
                _terrain.texture = art != null ? art.texture : null;
                float fraction = art != null ? Mathf.Min(1f, art.rect.width / art.rect.height) : 1f;
                _artUv = new Rect(0f, Mathf.Clamp(.46f - fraction * .5f, 0f, 1f - fraction), 1f, fraction);
            }
            if (_runes != null) _runes.color = MapElementGraphic.ElementColor(map.Element);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ApplyFrame(0f);
            UpdateAudio(0f);
            if (EventSystem.current != null && _skip != null) EventSystem.current.SetSelectedGameObject(_skip.gameObject);
        }

        private void CaptureAppearance()
        {
            if (_continent != null)
            {
                _continentScale = _continent.rectTransform.localScale;
                _continentPosition = _continent.rectTransform.anchoredPosition;
                _continentColor = _continent.color;
            }
            if (_terrain != null) { _terrainColor = _terrain.color; _terrainUv = _terrain.uvRect; }
            if (_title != null) { _titleColor = _title.color; _titlePosition = _title.rectTransform.anchoredPosition; }
            if (_phase != null) _phaseColor = _phase.color;
            if (_scrim != null) _scrimColor = _scrim.color;
            if (_fade != null) _fadeAlpha = _fade.alpha;
            if (_audio != null) _audioVolume = _audio.volume;
            _hasPresentationState = true;
        }

        private void OnEnable() { if (_skip != null) _skip.onClick.AddListener(Skip); }

        private void OnDisable()
        {
            if (_skip != null) _skip.onClick.RemoveListener(Skip);
            Action<bool> callback = _closed;
            _closed = null;
            RestoreAppearance();
            callback?.Invoke(false);
        }

        private void RestoreAppearance()
        {
            StopAudio();
            if (_hasPresentationState)
            {
                if (_continent != null)
                {
                    _continent.rectTransform.localScale = _continentScale;
                    _continent.rectTransform.anchoredPosition = _continentPosition;
                    _continent.color = _continentColor;
                }
                if (_terrain != null) { _terrain.color = _terrainColor; _terrain.uvRect = _terrainUv; }
                if (_title != null) { _title.color = _titleColor; _title.rectTransform.anchoredPosition = _titlePosition; }
                if (_phase != null) _phase.color = _phaseColor;
                if (_scrim != null) _scrim.color = _scrimColor;
                if (_fade != null) _fade.alpha = _fadeAlpha;
                if (_audio != null) _audio.volume = _audioVolume;
                _hasPresentationState = false;
            }
            if (_node != null) _node.RestoreAppearance();
            _node = null;
            _continentProgress?.Invoke(1f);
            _continentProgress = null;
        }

        public void Skip() => Close(true);
        public void Interrupt() { if (_closed != null) Close(false); }

        private void Close(bool acknowledged)
        {
            if (_closed == null) return;
            Action<bool> callback = _closed;
            _closed = null;
            RestoreAppearance();
            gameObject.SetActive(false);
            callback(acknowledged);
        }

        private void Update()
        {
            if (!IsOpen) return;
            var input = EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;
            if (input != null && input.cancel != null && input.cancel.action.WasPerformedThisFrame()) { Skip(); return; }
            _elapsed += Time.unscaledDeltaTime;
            ApplyFrame(_elapsed);
            if (_elapsed >= Duration) { Close(true); return; }
            UpdateAudio(Progress);
        }

        private void UpdateAudio(float progress)
        {
            if (!Application.isPlaying || _audio == null) return;
            int beat = _reducedMotion || progress >= RealmOpen ? 2 : progress >= SealRelease ? 1 : 0;
            float gain = AevarethUiPreferences.Muted ? 0f : _audioVolume * _sfxGain * AevarethUiPreferences.WorldSfxVolume;
            bool cueChanged = beat != _soundBeat;
            _soundBeat = beat;
            if (gain <= 0f) { StopAudio(); return; }
            _audio.volume = gain;
            if (!cueChanged) return;

            var clip = beat == 0 ? _chargeCue : beat == 1 ? _sealBreakCue : _resolveCue;
            if (clip == null) return;
            _audio.clip = clip;
            _audio.Play();
        }

        private void StopAudio()
        {
            if (_audio == null || _audio.clip == null) return;
            _audio.Stop();
            _audio.clip = null;
        }

        private void ApplyFrame(float elapsed)
        {
            float progress = Mathf.Clamp01(elapsed / Duration);
            float light = _reducedMotion ? 1f : Ease(SealRelease, FullColor, progress);
            float ripple = _reducedMotion || _reducedFlash ? 0f :
                Ease(SealRelease, .29f, progress) * (1f - Ease(.29f, .48f, progress));
            if (_terrain != null)
            {
                Color sealedBackdrop = _continent != null && _continent.enabled ? new Color(.23f, .27f, .35f) : Color.black;
                _terrain.color = Color.Lerp(sealedBackdrop, _terrainColor, light);
                Vector2 size = _artUv.size * (_reducedMotion ? 1f : Mathf.Lerp(.91f, 1f, Ease(.06f, .59f, progress)));
                _terrain.uvRect = new Rect(_artUv.center - size * .5f, size);
            }
            if (_continent != null && _continent.enabled)
            {
                _continent.color = Color.Lerp(Color.black, _continentColor, light);
                float scale = _reducedMotion ? 1f : Mathf.Lerp(.88f, 1f, Ease(0f, FullColor, progress)) +
                    .042f * Ease(SealRelease, .37f, progress) * (1f - Ease(.37f, .62f, progress));
                float lift = _reducedMotion ? 0f : Mathf.Lerp(-24f, 0f, Ease(.09f, .57f, progress));
                _continent.rectTransform.localScale = _continentScale * scale;
                _continent.rectTransform.anchoredPosition = _continentPosition + Vector2.up * lift;
            }
            if (_scrim != null)
            {
                Color tint = _scrimColor;
                tint.a *= _reducedMotion ? 1f : Mathf.Lerp(1f, .91f, Ease(FullColor, .76f, progress));
                _scrim.color = tint;
            }
            if (_fade != null)
                _fade.alpha = _fadeAlpha * (_reducedMotion ? 1f : Ease(0f, .095f, progress) * (1f - Ease(.86f, 1f, progress)));
            if (_node != null) _node.SetUnlockProgress(light);
            _continentProgress?.Invoke(light);
            ApplyTitles(progress);
            if (_runes != null) _runes.SetFrame(progress, light, ripple, _reducedMotion, _reducedFlash);
            if (_composition != null)
            {
                Vector2 bounds = ((RectTransform)transform).rect.size;
                float scale = Mathf.Min(bounds.x / 920f, bounds.y / 1100f);
                _composition.localScale = Vector3.one * scale;
            }
        }

        private void ApplyTitles(float progress)
        {
            bool opened = _reducedMotion || progress >= RealmOpen;
            if (_phase != null)
            {
                _phase.text = opened ? "A NEW REALM IS OPEN" : "THE ANCIENT SEAL AWAKENS";
                float alpha = _reducedMotion ? 1f : opened ? Ease(RealmOpen, .61f, progress) : 1f - Ease(.42f, RealmOpen, progress);
                _phase.color = WithOpacity(_phaseColor, alpha);
            }
            if (_title != null)
            {
                float settle = _reducedMotion ? 1f : Ease(.30f, .62f, progress);
                _title.rectTransform.anchoredPosition = _titlePosition + Vector2.down * Mathf.Lerp(15f, 0f, settle);
                _title.color = WithOpacity(_titleColor, Mathf.Lerp(.48f, 1f, settle));
            }
        }

        private static float Ease(float start, float end, float progress) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));

        private static Color WithOpacity(Color color, float opacity)
        {
            color.a *= opacity;
            return color;
        }
    }
}
