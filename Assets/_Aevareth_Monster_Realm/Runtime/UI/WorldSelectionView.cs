using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Read-only world discovery; its owner commits a destination after the avatar arrives.</summary>
    public sealed class WorldSelectionView : MonoBehaviour
    {
        [SerializeField] private WorldSelectionNodeView[] _nodes = Array.Empty<WorldSelectionNodeView>();
        [SerializeField] private CanvasGroup _controls;
        [SerializeField] private CanvasGroup _fade;
        [SerializeField] private Text _title;
        [SerializeField] private Text _description;
        [SerializeField] private Text _status;
        [SerializeField] private Text _feedback;
        [SerializeField] private Text _discovery;
        [SerializeField] private Image[] _portraits = Array.Empty<Image>();
        [SerializeField] private Text[] _names = Array.Empty<Text>();
        [SerializeField] private RectTransform _avatar;
        [SerializeField] private Image _avatarPortrait;
        [SerializeField] private Button _enterButton;
        [SerializeField] private Button _homeButton;
        [SerializeField] private Button _companionsButton;
        private WorldMapScreen _owner;
        private WorldSession _session;
        private MapDefinition _current, _inspected;
        private bool _revealMonsters, _available = true, _walking;
        private float _avatarTime;

        public bool IsOpen => gameObject.activeSelf;
        public MapDefinition InspectedMap => _inspected;
        public RectTransform Avatar => _avatar;
        public Vector2 AvatarPosition => _avatar != null ? _avatar.anchoredPosition : Vector2.zero;

        private void OnEnable()
        {
            if (_enterButton != null) _enterButton.onClick.AddListener(EnterInspected);
            if (_homeButton != null) _homeButton.onClick.AddListener(Home);
            if (_companionsButton != null) _companionsButton.onClick.AddListener(Companions);
        }
        private void OnDisable()
        {
            if (_owner != null) _owner.CancelWorldSelectionTravel();
            if (_enterButton != null) _enterButton.onClick.RemoveListener(EnterInspected);
            if (_homeButton != null) _homeButton.onClick.RemoveListener(Home);
            if (_companionsButton != null) _companionsButton.onClick.RemoveListener(Companions);
            _walking = false;
        }

        public void Open(WorldMapScreen owner, WorldSession session, MapDefinition current, MapDefinition inspected, Sprite avatar, bool revealMonsters = false)
        {
            _owner = owner;
            _session = session;
            _current = current;
            _revealMonsters = revealMonsters;
            if (_avatarPortrait != null) { _avatarPortrait.sprite = avatar; _avatarPortrait.enabled = avatar != null; }
            foreach (WorldSelectionNodeView node in _nodes)
            {
                if (node == null) continue;
                MapDefinition map = node.Map;
                // Authored maps are assigned by the builder before the first open.
                if (map == null) continue;
                bool unlocked = IsUnlocked(map);
                string state = !unlocked ? "LOCKED" : current != null && current.Id == map.Id ? "CURRENT" :
                    _session != null && _session.IsWorldCompleted(map) ? "COMPLETED" : "AVAILABLE";
                node.Configure(this, map, state, !unlocked);
            }
            SetFade(0f);
            SetInteraction(true);
            SetWalking(false);
            SetAvatarPosition(ArrivalPosition(current));
            gameObject.SetActive(true);
            Inspect(inspected != null ? inspected : current);
            ConfigureNavigation();
            ShowFeedback("Hover or focus a world to discover it. Select an open world to travel.");
        }

        public void Inspect(MapDefinition map)
        {
            if (map == null || !_available || (_owner != null && _owner.IsSelectingWorld)) return;
            _inspected = map;
            if (_title != null) _title.text = map.DisplayName;
            if (_description != null) _description.text = string.IsNullOrWhiteSpace(map.Description) ? map.Subtitle : map.Description;
            bool unlocked = IsUnlocked(map);
            if (_status != null) _status.text = unlocked ? (_session != null && _session.IsWorldCompleted(map) ? "WORLD COMPLETED  /  RETURN TO EXPLORE" :
                _current != null && _current.Id == map.Id ? "YOUR CURRENT WORLD" : "AVAILABLE TO EXPLORE") : LockedReason(map);
            if (_enterButton != null)
            {
                _enterButton.interactable = unlocked && _available;
                Text label = _enterButton.GetComponentInChildren<Text>(true);
                if (label != null) label.text = unlocked ? "EXPLORE WORLD" : "WORLD LOCKED";
            }
            int discovered = 0;
            for (int i = 0; i < _portraits.Length; i++)
            {
                MonsterDefinition monster = map.EncounterPool != null && i < map.EncounterPool.Length ? map.EncounterPool[i] : null;
                bool seen = monster != null && (_revealMonsters || (_session != null && _session.Progress.HasSeenMonster(monster.Id)));
                if (seen) discovered++;
                if (_portraits[i] != null)
                {
                    _portraits[i].sprite = monster != null ? monster.Front : null;
                    _portraits[i].enabled = monster != null && monster.Front != null;
                    _portraits[i].color = seen ? Color.white : Color.black;
                }
                if (i < _names.Length && _names[i] != null) _names[i].text = seen ? monster.DisplayName : "???";
            }
            if (_discovery != null) _discovery.text = "WORLD COMPANIONS  /  " + discovered + " OF 5 DISCOVERED";
            foreach (WorldSelectionNodeView node in _nodes) if (node != null) node.SetInspected(node.Map == map);
        }

        public void Choose(MapDefinition map)
        {
            if (!_available || map == null || _owner == null) return;
            Inspect(map);
            _owner.SelectWorld(map.Id);
        }

        public void Close() => gameObject.SetActive(false);
        public void SetInteraction(bool available)
        {
            _available = available;
            if (_controls != null) { _controls.interactable = available; _controls.blocksRaycasts = available; }
            foreach (WorldSelectionNodeView node in _nodes) if (node != null) node.SetInteraction(available);
            if (_homeButton != null) _homeButton.interactable = available;
            if (_companionsButton != null) _companionsButton.interactable = available;
            if (_enterButton != null) _enterButton.interactable = available && _inspected != null && IsUnlocked(_inspected);
        }
        public void ShowFeedback(string message) { if (_feedback != null) _feedback.text = message ?? string.Empty; }
        public void SetAvatarPosition(Vector2 position) { if (_avatar != null) _avatar.anchoredPosition = position; }
        public void SetWalking(bool value) => _walking = value;
        public void SetFade(float opacity)
        {
            if (_fade == null) return;
            _fade.alpha = Mathf.Clamp01(opacity);
            // Keep the arrival overlay active only while it contributes to the rendered frame.
            _fade.gameObject.SetActive(_fade.alpha > 0f);
        }

        public Vector2 ArrivalPosition(MapDefinition map)
        {
            foreach (WorldSelectionNodeView node in _nodes)
                if (node != null && node.Map != null && map != null && node.Map.Id == map.Id)
                    return node.Position + new Vector2(96f, -88f);
            return _nodes.Length > 0 && _nodes[0] != null ? _nodes[0].Position + new Vector2(96f, -88f) : new Vector2(440f, 820f);
        }

        public Vector2[] TravelPath(MapDefinition destination)
        {
            var points = new List<Vector2> { AvatarPosition };
            int from = -1, to = -1;
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (_nodes[i] == null || _nodes[i].Map == null) continue;
                if (_current != null && _nodes[i].Map.Id == _current.Id) from = i;
                if (destination != null && _nodes[i].Map.Id == destination.Id) to = i;
            }
            if (from >= 0 && to >= 0 && from != to)
            {
                int direction = to > from ? 1 : -1;
                for (int i = from + direction; i != to + direction; i += direction)
                {
                    Vector2 start = points[points.Count - 1], end = ArrivalPosition(_nodes[i].Map);
                    for (int sample = 1; sample <= 24; sample++)
                        points.Add(MapRoutePath.Evaluate(start, end, sample / 24f));
                }
            }
            else
            {
                Vector2 end = ArrivalPosition(destination);
                points.Add(end + new Vector2(-54f, 34f));
                points.Add(end);
            }
            return points.ToArray();
        }

        public void RestoreFocus(MapDefinition map = null)
        {
            if (!Application.isPlaying || !IsOpen || !_available || EventSystem.current == null) return;
            MapDefinition target = map != null ? map : _inspected != null ? _inspected : _current;
            foreach (WorldSelectionNodeView node in _nodes)
                if (node != null && node.Map == target && node.Button != null)
                { EventSystem.current.SetSelectedGameObject(node.Button.gameObject); return; }
            if (_homeButton != null) EventSystem.current.SetSelectedGameObject(_homeButton.gameObject);
        }

        private bool IsUnlocked(MapDefinition map) => _session != null ? _session.IsWorldUnlocked(map) : map != null && string.IsNullOrWhiteSpace(map.RequiredWorldId);
        private string LockedReason(MapDefinition map)
        {
            if (_session != null) return _session.GetWorldLockedReason(map);
            foreach (WorldSelectionNodeView node in _nodes)
                if (node != null && node.Map != null && node.Map.Id == map.RequiredWorldId)
                    return "LOCKED  /  Defeat the guardian of " + node.Map.DisplayName + " to enter.";
            return "LOCKED  /  Complete the previous world's guardian to enter.";
        }
        private void EnterInspected() => Choose(_inspected);
        private void Home() { if (_available && _owner != null) _owner.GoHome(); }
        private void Companions() { if (_available && _owner != null) _owner.OpenCompanions(); }

        private void Update()
        {
            if (_avatarPortrait == null) return;
            _avatarTime += Time.unscaledDeltaTime;
            float wave = Mathf.Sin(_avatarTime * (_walking ? 11f : 2.3f));
            _avatarPortrait.rectTransform.anchoredPosition = new Vector2(0f, 65f + wave * (_walking ? 5f : 1.6f));
            _avatarPortrait.rectTransform.localRotation = Quaternion.Euler(0f, 0f, wave * (_walking ? 4f : 0.5f));
        }

        private void ConfigureNavigation()
        {
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (_nodes[i] == null || _nodes[i].Button == null) continue;
                Navigation nav = _nodes[i].Button.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = i + 1 < _nodes.Length ? _nodes[i + 1].Button : _nodes[0].Button;
                nav.selectOnDown = i > 0 ? _nodes[i - 1].Button : _enterButton;
                nav.selectOnLeft = _homeButton;
                nav.selectOnRight = _companionsButton;
                _nodes[i].Button.navigation = nav;
            }
            Button first = _nodes.Length > 0 && _nodes[0] != null ? _nodes[0].Button : null;
            Button[] footer = { _homeButton, _enterButton, _companionsButton };
            for (int i = 0; i < footer.Length; i++)
            {
                if (footer[i] == null) continue;
                Navigation nav = footer[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = first;
                nav.selectOnDown = first;
                nav.selectOnLeft = footer[(i + footer.Length - 1) % footer.Length];
                nav.selectOnRight = footer[(i + 1) % footer.Length];
                footer[i].navigation = nav;
            }
        }
    }
}
