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
        [SerializeField] private Text _title;
        [SerializeField] private Text _phase;
        [SerializeField] private WorldUnlockGraphic _runes;
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioClip _chime;
        private Action<bool> _closed;
        private Action<float> _continentProgress;
        private WorldSelectionNodeView _node;
        private float _elapsed;
        private bool _reducedMotion;
        public bool IsOpen => gameObject.activeInHierarchy && _closed != null;
        public float Progress => Mathf.Clamp01(_elapsed / 4.2f);

        public void Begin(MapDefinition map, WorldSelectionNodeView node, Action<bool> closed, Action<float> continentProgress = null)
        {
            Interrupt();
            _closed = closed;
            _continentProgress = continentProgress;
            _node = node;
            _elapsed = 0;
            _reducedMotion = AevarethUiPreferences.ReducedMotion;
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
            if (_elapsed >= 4.2f) Close(true);
        }
        private void ApplyFrame(float elapsed)
        {
            float light = _reducedMotion ? 1 : Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-.65f)/1.55f));
            if (_terrain != null) _terrain.color = Color.Lerp(Color.black,Color.white,light);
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
