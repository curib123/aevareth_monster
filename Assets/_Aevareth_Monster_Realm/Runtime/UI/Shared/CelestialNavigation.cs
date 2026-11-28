using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Destination highlighting is independent of Selectable keyboard focus.</summary>
    [DisallowMultipleComponent]
    public sealed class CelestialNavigation : MonoBehaviour
    {
        [SerializeField] private Button[] _buttons = Array.Empty<Button>();
        [SerializeField] private Image[] _markers = Array.Empty<Image>();
        [SerializeField] private Graphic[] _labels = Array.Empty<Graphic>();
        [SerializeField] private Graphic[] _icons = Array.Empty<Graphic>();
        [SerializeField] private HomeScreen _home;
        [SerializeField] private CompanionTrainingView _training;
        [SerializeField] private MonsterCodexView _codex;
        [SerializeField] private CompanionCollectionView _collection;
        [SerializeField] private WorldMapScreen _worldMap;
        [SerializeField] private bool _gilded;
        [SerializeField] private bool _ownsActions;
        [SerializeField] private int _activeDestination;
        public int ActiveDestination => _activeDestination;
        private void OnEnable() { Bind(); SetActiveDestination(_activeDestination); }
        private void OnDisable() => Unbind();
        private void Bind()
        {
            Unbind();
            if (!_ownsActions || _buttons.Length < 3) return;
            _buttons[0].onClick.AddListener(Home); _buttons[1].onClick.AddListener(Adventure);
            if (_buttons.Length == 4) _buttons[2].onClick.AddListener(Companions);
            _buttons[_buttons.Length - 1].onClick.AddListener(Codex);
        }
        private void Unbind()
        {
            if (_buttons.Length < 3) return;
            if (_buttons[0] != null) _buttons[0].onClick.RemoveListener(Home);
            if (_buttons[1] != null) _buttons[1].onClick.RemoveListener(Adventure);
            if (_buttons.Length == 4 && _buttons[2] != null) _buttons[2].onClick.RemoveListener(Companions);
            if (_buttons[_buttons.Length - 1] != null) _buttons[_buttons.Length - 1].onClick.RemoveListener(Codex);
        }
        private void CloseOwnedPages() { _codex?.Close(); _collection?.Close(); }
        private void Home() { CloseOwnedPages(); if (_worldMap != null) { _worldMap.GoHomeFromGildedUi(); return; } _home?.CloseCompanions(); _home?.GetComponent<HomeHubScreen>()?.ShowHome(); }
        private void Adventure()
        {
            bool restoringAtlas = _worldMap != null && _worldMap.IsWorldSelectionOpen &&
                (_codex?.IsOpen == true || _collection?.IsOpen == true);
            CloseOwnedPages();
            if (_worldMap == null) { _home?.OpenWorldAtlas(); return; }
            _worldMap.CommerceNavigationReady();
            if (!restoringAtlas) _worldMap.ShowWorldMap();
        }
        private void Companions() { _codex?.Close(); _home?.OpenCompanions(); }
        private void Codex() { if (_codex != null && _codex.IsOpen) return; _collection?.Close(); if (_worldMap != null) { _worldMap.OpenCodex(); return; } _home?.OpenCodex(); }
        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            int active = _codex != null && _codex.IsOpen ? _buttons.Length - 1 : _worldMap != null ? 1 : !_gilded && _collection != null && _collection.IsOpen ? 2 : 0;
            if (active != _activeDestination) SetActiveDestination(active);
        }
        public void SetActiveDestination(int destination)
        {
            _activeDestination = Mathf.Clamp(destination, 0, Mathf.Max(0, _buttons.Length - 1));
            Color gold = new Color(.94f, .79f, .49f), paper = new Color(.80f, .87f, .97f), ink = new Color(.035f, .065f, .13f);
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool active = i == _activeDestination;
                if (i < _markers.Length && _markers[i] != null) _markers[i].gameObject.SetActive(active);
                if (i < _labels.Length && _labels[i] != null) _labels[i].color = _gilded ? new Color(.063f,.173f,.188f) : active ? ink : paper;
                if (i < _icons.Length && _icons[i] != null) _icons[i].color = _gilded ? Color.white : active ? ink : gold;
                if (_gilded && i < _labels.Length && _labels[i] is Text caption)
                    caption.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                if (_gilded && i < _markers.Length && _markers[i] != null)
                {
                    var marker = _markers[i].rectTransform;
                    marker.anchorMin = new Vector2(.22f, .015f);
                    marker.anchorMax = new Vector2(.78f, .055f);
                    marker.offsetMin = marker.offsetMax = Vector2.zero;
                    marker.localRotation = Quaternion.identity;
                }
            }
        }
    }
}
