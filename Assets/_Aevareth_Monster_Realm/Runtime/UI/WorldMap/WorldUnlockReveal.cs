using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Interruptible presentation only. The owning screen alone acknowledges the saved notice.</summary>
    public sealed class WorldUnlockReveal : MonoBehaviour
    {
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
        [SerializeField] private AudioClip _chime;
        [SerializeField, Min(3f)] private float _duration = 5f;
        private Action<bool> _closed;
        private Action<float> _continentProgress;
        private WorldSelectionNodeView _node;
        private float _elapsed;
        private bool _reducedMotion;
        private bool _hasPresentationState;
        private Vector3 _continentScale;
        private Color _scrimColor;
        private float _fadeAlpha;
        public bool IsOpen => gameObject.activeInHierarchy && _closed != null;
        private float Duration => Mathf.Max(3f, _duration);
        public float Progress => Mathf.Clamp01(_elapsed / Duration);

        public void Begin(MapDefinition map, WorldSelectionNodeView node, Action<bool> closed, Action<float> continentProgress = null, Sprite continentArtwork = null)
        {
            Interrupt();
            _closed = closed;
            _continentProgress = continentProgress;
            _node = node;
            _elapsed = 0;
            _reducedMotion = AevarethUiPreferences.ReducedMotion;
            if (_continent != null)
            {
                _continentScale = _continent.rectTransform.localScale;
                _continent.sprite = continentArtwork;
                _continent.enabled = continentArtwork != null;
            }
            if (_scrim != null) _scrimColor = _scrim.color;
            if (_fade != null) _fadeAlpha = _fade.alpha;
            _hasPresentationState = true;
            if (_title != null) _title.text = map.DisplayName;
            if (_terrain != null)
            {
                Sprite art = map.MapArt;
                _terrain.texture = art != null ? art.texture : null;
                float fraction = art != null ? Mathf.Min(1, art.rect.width / art.rect.height) : 1;
                _terrain.uvRect = new Rect(0, .46f-fraction*.5f, 1, fraction);
            }
            if (_runes != null) _runes.color = MapElementGraphic.ElementColor(map.Element);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ApplyFrame(0);
            if (_audio != null && _chime != null && !AevarethUiPreferences.Muted)
                _audio.PlayOneShot(_chime, .36f);
            if (EventSystem.current != null && _skip != null) EventSystem.current.SetSelectedGameObject(_skip.gameObject);
        }

        private void OnEnable() { if (_skip != null) _skip.onClick.AddListener(Skip); }
        private void OnDisable()
        {
            if (_skip != null) _skip.onClick.RemoveListener(Skip);
            if (_audio != null) _audio.Stop();
            if (_hasPresentationState)
            {
                if (_continent != null) _continent.rectTransform.localScale = _continentScale;
                if (_scrim != null) _scrim.color = _scrimColor;
                if (_fade != null) _fade.alpha = _fadeAlpha;
                _hasPresentationState = false;
            }
            if (_node != null) _node.RestoreAppearance();
            _node = null;
            _continentProgress?.Invoke(1f);
            _continentProgress = null;
            Action<bool> callback = _closed;
            _closed = null;
            callback?.Invoke(false);
        }
        public void Skip() => Close(true);
        public void Interrupt() { if (_closed != null) Close(false); }
        private void Close(bool acknowledged)
        {
            if (_closed == null) return;
            Action<bool> callback = _closed;
            _closed = null;
            _continentProgress?.Invoke(1f);
            _continentProgress = null;
            gameObject.SetActive(false);
            callback(acknowledged);
        }
        private void Update()
        {
            if (!IsOpen) return;
            _elapsed += Time.unscaledDeltaTime;
            ApplyFrame(_elapsed);
            var input = EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;
            if (input != null && input.cancel != null && input.cancel.action.WasPerformedThisFrame()) { Skip(); return; }
            if (_elapsed >= Duration) Close(true);
        }
        private void ApplyFrame(float elapsed)
        {
            float light = _reducedMotion ? 1 : Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-.65f)/1.55f));
            if (_terrain != null)
            {
                Color sealedBackdrop = _continent != null && _continent.enabled ? new Color(.28f, .3f, .35f) : Color.black;
                _terrain.color = Color.Lerp(sealedBackdrop, Color.white, light);
            }
            if (_continent != null && _continent.enabled)
            {
                _continent.color = Color.Lerp(Color.black, Color.white, light);
                float arrival = _reducedMotion ? 1f : Mathf.SmoothStep(.92f, 1f, Mathf.Clamp01(elapsed / 1.1f));
                float glow = _reducedMotion ? 0f : Mathf.Sin(elapsed * 1.4f) * .012f * light;
                _continent.rectTransform.localScale = _continentScale * (arrival + glow);
            }
            if (_scrim != null)
            {
                Color color = _scrimColor;
                color.a *= _reducedMotion ? 1f : Mathf.Lerp(1f, .78f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 2.1f) / 1.4f)));
                _scrim.color = color;
            }
            if (_fade != null)
            {
                float start = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .35f));
                float end = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Duration - elapsed) / .4f));
                _fade.alpha = _fadeAlpha * (_reducedMotion ? 1f : Mathf.Min(start, end));
            }
            if (_node != null) _node.SetUnlockProgress(light);
            _continentProgress?.Invoke(light);
            if (_phase != null) _phase.text = elapsed < 1.25f && !_reducedMotion ? "THE ANCIENT SEAL AWAKENS" : "A NEW REALM IS OPEN";
            if (_runes != null) _runes.SetFrame(elapsed,light,_reducedMotion);
            if (_composition != null)
            {
                Vector2 bounds = ((RectTransform)transform).rect.size;
                float scale = Mathf.Min(bounds.x/920,bounds.y/1100);
                _composition.localScale = Vector3.one * scale;
            }
        }
    }
}
