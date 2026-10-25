using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Permanent exploration locations over the selected world's painted terrain.</summary>
    public sealed partial class AdventureFieldView : MonoBehaviour
    {
        private const float FieldWidth = 3200f;
        private static readonly float[] CaptionOffsets = { 197f, 245f, 300f, -197f, -245f, -300f };
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Sprite[] _fieldSprites = Array.Empty<Sprite>();
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private AdventureFieldCamera _camera;
        [SerializeField] private ExplorationAvatarView _avatar;
        [SerializeField] private RectTransform _content;
        [SerializeField] private Image _environment;
        [SerializeField] private Text _mapTitle;
        [SerializeField] private Text _locationTitle;
        [SerializeField] private Text _status;
        [SerializeField] private Button _returnButton;
        [SerializeField] private Button _worldButton;
        [SerializeField] private Button _exploreButton;
        [SerializeField] private Button _companionsButton;
        [SerializeField] private Button _codexButton;
        [SerializeField] private Button _objectiveButton;
        [SerializeField] private Text _objectiveLabel;
        [SerializeField] private Button _guideButton;
        [SerializeField] private Text _guideLabel;
        [SerializeField] private Image _minimapTerrain;
        [SerializeField] private RectTransform _minimapHeading;
        [SerializeField] private RectTransform _minimapFrame;
        [SerializeField] private RectTransform _navigation;
        [SerializeField] private RectTransform _feedbackRoot;
        [SerializeField] private RectTransform _heroRoot;
        [SerializeField] private Image _heroPortrait;
        [SerializeField] private Image _companionPortrait;
        [SerializeField] private RectTransform[] _stopRoots = Array.Empty<RectTransform>();
        [SerializeField] private Button[] _stopButtons = Array.Empty<Button>();
        [SerializeField] private Text[] _stopLabels = Array.Empty<Text>();
        [SerializeField] private Image[] _stopRings = Array.Empty<Image>();
        [SerializeField] private Image[] _stopPortraits = Array.Empty<Image>();
        [SerializeField] private MapElementGraphic[] _stopSymbols = Array.Empty<MapElementGraphic>();
        [SerializeField] private MapRouteGraphic[] _routes = Array.Empty<MapRouteGraphic>();
        [SerializeField] private Sprite[] _groundSprites = Array.Empty<Sprite>();
        [SerializeField] private Rect[] _visibleRects = Array.Empty<Rect>();
        [SerializeField, Min(1f)] private float _fieldHeight = 5688.889f;

        private MapNodeDefinition[] _displayedNodes = Array.Empty<MapNodeDefinition>();
        private UnityAction[] _stopActions = Array.Empty<UnityAction>();
        private Text[] _stopTypes = Array.Empty<Text>();
        private Image[] _stopHalos = Array.Empty<Image>();
        private readonly List<MapRouteDefinition> _links = new List<MapRouteDefinition>();
        private readonly Dictionary<string, MonsterDefinition> _wildModels = new Dictionary<string, MonsterDefinition>();
        private readonly Dictionary<string, int> _wildSeeds = new Dictionary<string, int>();
        private readonly HashSet<string> _reportedWild = new HashSet<string>();
        private MapDefinition _map;
        private WorldSession _session;
        private MapNodeDefinition _current;
        private MapNodeDefinition _nextNode;
        private MapNodeDefinition _travelDestination;
        private string _hoveredNode;
        private string _focusedNode;
        private Vector2[] _travelPath;
        private bool _travelling;
        private bool _controlsAvailable;
        private float _idleTime;
        private Rect _lastSafeArea;
        private Vector2 _lastViewport;

        public bool IsOpen => gameObject.activeSelf;
        public bool IsTravelling => _travelling;
        public Vector2 HeroMapPosition => _heroRoot != null ? _heroRoot.anchoredPosition : Vector2.zero;
        public ScrollRect Scroll => _scroll;
        private Vector2 ContentSize => _content != null ? _content.sizeDelta : new Vector2(FieldWidth, _fieldHeight);

        public void ConfigureSession(WorldSession session) => _session = session;
        public void ApplyLayout() => ApplyOverlayLayout();
        public void SetFacing(NodeFacing facing)
        {
            if (_avatar != null) _avatar.SetFacing(facing);
            Vector2 direction = facing == NodeFacing.Left ? Vector2.left : facing == NodeFacing.Right ? Vector2.right
                : facing == NodeFacing.Backward ? Vector2.down : Vector2.up;
            UpdateMinimap(HeroMapPosition, direction);
        }
        public void PlayInteraction() { if (_avatar != null) _avatar.PlayInteraction(); }

        public void SetFocusedNode(string id) { _focusedNode=id; RefreshCaptions(); }
        public void ClearFocusedNode(string id) { if(_focusedNode==id) { _focusedNode=null; RefreshCaptions(); } }
        public void SetHoveredNode(string nodeId) { _hoveredNode = nodeId; RefreshCaptions(); }
        public void ClearHoveredNode(string nodeId) { if (_hoveredNode == nodeId) { _hoveredNode = null; RefreshCaptions(); } }

        /// <summary>Baked from source alpha at authoring time; runtime textures stay unreadable.</summary>
        public void ConfigureSpriteBounds(Sprite[] sprites, Rect[] visibleRects)
        {
            if (sprites == null || visibleRects == null || sprites.Length != visibleRects.Length)
                throw new ArgumentException("Every field character sprite needs its visible bounds.");
            _groundSprites = (Sprite[])sprites.Clone();
            _visibleRects = (Rect[])visibleRects.Clone();
        }

        public Sprite GetEnvironmentSprite(MapElement element)
        {
            int index = (int)element;
            return _fieldSprites != null && index >= 0 && index < _fieldSprites.Length ? _fieldSprites[index] : null;
        }

        public Vector2 GetNodePosition(string id) => MapRoutePath.FieldNodePosition(_map, FindNode(id), ContentSize);

        public void FocusNode(string id, bool immediate = false)
        {
            if (!IsOpen || FindNode(id) == null) return;
            if (_camera == null) return;
            if (!Application.isPlaying) _camera.Focus(GetNodePosition(id), true);
            else if (CanVisitStop(FindNode(id))) FocusPositions(HeroMapPosition, GetNodePosition(id), immediate);
            else FocusCurrentAndNext();
        }

        public Button GetStopButton(string id)
        {
            for (int i = 0; i < _displayedNodes.Length && i < _stopButtons.Length; i++)
                if (_displayedNodes[i] != null && _displayedNodes[i].Id == id) return _stopButtons[i];
            return null;
        }

        private void OnEnable()
        {
            BindButtons();
            SetInteraction(CanInteract());
        }

        private void OnDisable()
        {
            if (_returnButton != null) _returnButton.onClick.RemoveListener(Close);
            if (_worldButton != null) _worldButton.onClick.RemoveListener(OpenWorlds);
            if (_exploreButton != null) _exploreButton.onClick.RemoveListener(ResumeExploration);
            if (_companionsButton != null) _companionsButton.onClick.RemoveListener(OpenCompanions);
            if (_codexButton != null) _codexButton.onClick.RemoveListener(OpenCodex);
            if (_objectiveButton != null) _objectiveButton.onClick.RemoveListener(OpenJournal);
            if (_guideButton != null) _guideButton.onClick.RemoveListener(ShowNextStop);
            for (int i = 0; i < _stopButtons.Length && i < _stopActions.Length; i++)
                if (_stopButtons[i] != null && _stopActions[i] != null)
                    _stopButtons[i].onClick.RemoveListener(_stopActions[i]);
            if (_scroll != null) _scroll.StopMovement();
            _travelling = false;
            if (_avatar != null) _avatar.SetWalking(false);
            _travelPath = null;
            PlaceHeroAtCurrent();
        }

        public void Open(MapDefinition map, MapNodeDefinition current, Sprite character, MonsterDefinition companion)
        {
            Refresh(map, current, character, companion);
            gameObject.SetActive(true);
            FocusCurrentAndNext(true);
            SelectCurrent();
        }

        public void Refresh(MapDefinition map, MapNodeDefinition current, Sprite character, MonsterDefinition companion)
        {
            bool changedLocation = _map != map || _current != current;
            if (_map != map) { _wildModels.Clear(); _wildSeeds.Clear(); _reportedWild.Clear(); }
            _map = map;
            _current = current;
            if (_mapTitle != null) _mapTitle.text = map != null ? map.DisplayName : "Exploration";
            if (_locationTitle != null) _locationTitle.text = current != null ? current.Title : "Choose a world to explore";
            if (_avatar != null)
            {
                _avatar.Configure(character != null && character.name.IndexOf("wayfarer", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "wayfarer" : "wanderer");
                if (_session != null && map != null) _avatar.SetFacing(_session.Progress.GetFacing(map.Id));
            }
            else SetGroundedPortrait(_heroPortrait, character, Vector2.zero, new Vector2(162f, 162f));
            // Older authored scenes retain this serialized reference, but exploration has one player avatar.
            if (_companionPortrait != null) _companionPortrait.gameObject.SetActive(false);
            SetEnvironment();
            if (_travelling) return;
            BuildStops();
            RefreshGuidance();
            string health = companion != null && _session != null
                ? companion.DisplayName + " · " + _session.Progress.GetMonsterHp(companion) + "/" +
                    _session.Progress.GetMonsterStats(companion).MaxHp + " HP. " : string.Empty;
            ShowFeedback(health + "You are at " + (current != null ? current.Title : "the trail") + ". Tap the glowing NEXT stop.");
            SetInteraction(CanInteract());
            if (changedLocation && IsOpen)
            {
                FocusCurrentAndNext();
                SelectCurrent();
            }
        }

        public void Close()
        {
            if (!CanInteract()) return;
            gameObject.SetActive(false);
            if (_owner != null) _owner.OnFieldClosed();
        }

        public void ShowFeedback(string message)
        {
            if (_status != null) _status.text = message ?? string.Empty;
        }

        public void RestoreFocus()
        {
            if (!IsOpen) return;
            bool available = CanInteract();
            SetInteraction(available);
            if (available) EnsureFieldFocus();
        }

        public void BeginTravel(string targetId)
        {
            MapNodeDefinition target = FindNode(targetId);
            if (!IsOpen || _heroRoot == null || _current == null || target == null ||
                !HasNeighbor(_current, target.Id) || !HasNeighbor(target, _current.Id)) return;
            _travelDestination = target;
            _nextNode = target;
            for (int i = 0; i < _displayedNodes.Length && i < _stopRoots.Length; i++)
                if (_displayedNodes[i] != null && _stopRoots[i] != null) ConfigureStop(i, _displayedNodes[i]);
            RefreshCaptions();
            _travelPath = MapRoutePath.BuildField(_map, _current, target, ContentSize);
            _travelling = true;
            if (_avatar != null) _avatar.SetWalking(true);
            SetInteraction(false);
            ShowFeedback("Travelling to " + target.Title + "...");
            FocusPositions(GetNodePosition(_current.Id), GetNodePosition(target.Id));
        }

        public void SetTravelProgress(float t)
        {
            if (!_travelling || _heroRoot == null) return;
            Vector2 previous = _heroRoot.anchoredPosition;
            _heroRoot.anchoredPosition = MapRoutePath.Evaluate(_travelPath, Mathf.Clamp01(t));
            Vector2 direction = _heroRoot.anchoredPosition - previous;
            UpdateMinimap(_heroRoot.anchoredPosition, direction);
            if (_avatar != null && direction.sqrMagnitude > 0.01f) _avatar.SetFacing(Facing(direction));
            if (_camera != null) _camera.FollowPair(_heroRoot.anchoredPosition,
                _travelDestination != null ? GetNodePosition(_travelDestination.Id) : _heroRoot.anchoredPosition);
            else FocusPositions(_heroRoot.anchoredPosition, _heroRoot.anchoredPosition);
        }

        public void EndTravel()
        {
            _travelling = false;
            if(_session!=null&&_map!=null)_current=_session.GetCurrentNode(_map);
            if (_avatar != null)
            {
                _avatar.SetWalking(false);
                if (_session != null && _map != null) _avatar.SetFacing(_session.Progress.GetFacing(_map.Id));
            }
            _travelPath = null;
            _travelDestination = null;
            BuildStops();
            SetInteraction(CanInteract());
            if (IsOpen) FocusCurrentAndNext();
        }

        private void Update()
        {
            ApplyOverlayLayout();
            ReportVisibleWilds();
            bool available = CanInteract();
            if (available != _controlsAvailable) SetInteraction(available);
            if (available) EnsureFieldFocus();
            var input = EventSystem.current != null
                ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;
            if (available && input != null)
            {
                if (input.cancel != null && input.cancel.action != null && input.cancel.action.WasPerformedThisFrame())
                    Close();
                else if (input.move != null && input.move.action != null && input.move.action.WasPerformedThisFrame())
                    FocusSelection();
            }
            _idleTime += Time.unscaledDeltaTime;
            PulseNextStop();
            if (_avatar == null) Breathe(_heroPortrait, _idleTime * (_travelling ? 10f : 2.2f), 0.008f);
        }

        private bool CanInteract() => !_travelling && _owner != null && _owner.isActiveAndEnabled &&
            !_owner.IsTravelling && !_owner.IsLoading && !_owner.IsModalOpen;

        private void SetInteraction(bool available)
        {
            _controlsAvailable = available;
            if (_returnButton != null) _returnButton.interactable = available;
            if (_worldButton != null) _worldButton.interactable = available;
            if (_exploreButton != null) _exploreButton.interactable = available;
            if (_companionsButton != null) _companionsButton.interactable = available;
            if (_codexButton != null) _codexButton.interactable = available;
            if (_objectiveButton != null) _objectiveButton.interactable = available;
            if (_guideButton != null) _guideButton.interactable = available && ExplorationGuidance.NextStep(_session, _map) != null;
            SetGildedInteraction(available);
            for (int i = 0; i < _stopButtons.Length; i++)
                if (_stopButtons[i] != null)
                    _stopButtons[i].interactable = available && i < _displayedNodes.Length && CanVisitStop(_displayedNodes[i]);
            if (_camera != null) _camera.SetPaused(_owner == null || !_owner.isActiveAndEnabled ||
                _owner.IsModalOpen || _owner.IsLoading);
            if (_scroll == null) return;
            _scroll.StopMovement();
            _scroll.enabled = available;
        }

        private void BindButtons()
        {
            if (_returnButton != null)
            {
                _returnButton.onClick.RemoveListener(Close);
                _returnButton.onClick.AddListener(Close);
            }
            Bind(_worldButton, OpenWorlds);
            Bind(_exploreButton, ResumeExploration);
            Bind(_companionsButton, OpenCompanions);
            Bind(_codexButton,OpenCodex);
            Bind(_objectiveButton, OpenJournal);
            Bind(_guideButton, ShowNextStop);
            Array.Resize(ref _stopActions, _stopButtons.Length);
            for (int i = 0; i < _stopButtons.Length; i++)
            {
                if (_stopButtons[i] == null) continue;
                int index = i;
                if (_stopActions[i] == null) _stopActions[i] = () => VisitStop(index);
                _stopButtons[i].onClick.RemoveListener(_stopActions[i]);
                _stopButtons[i].onClick.AddListener(_stopActions[i]);
            }
        }

        private void VisitStop(int index)
        {
            if (!CanInteract() || index < 0 || index >= _displayedNodes.Length || _displayedNodes[index] == null) return;
            if (!CanVisitStop(_displayedNodes[index])) return;
            _owner.VisitNode(_displayedNodes[index].Id);
        }

        private void OpenWorlds() { if (CanInteract()) _owner.OpenWorldSelection(); }
        private void ResumeExploration()
        {
            if (!CanInteract()) return;
            if (_session != null && _current != null && _session.HasNodeEvent(_map, _current)) _owner.VisitNode(_current.Id);
            else _owner.ResumeExploration();
        }
        private void OpenCompanions() { if (CanInteract()) _owner.OpenCompanions(); }
        private void OpenCodex() {if(CanInteract())_owner.OpenCodex();}
        private void OpenJournal() { if (CanInteract()) _owner.ShowMapDetails(); }

        public void ShowNextStop()
        {
            if (!CanInteract()) return;
            MapNodeDefinition next = ExplorationGuidance.NextStep(_session, _map);
            if (next == null) { ShowFeedback("Every open story stop here is explored. Check the Journal or choose another world."); return; }
            FocusNode(next.Id);
            Button stop = GetStopButton(next.Id);
            if (stop != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(stop.gameObject);
            ShowFeedback(next == _current ? "You are here: " + next.Title + ". Choose " + ExplorationGuidance.ActionLabel(_session, _map, next).ToLowerInvariant() + "."
                : "Next stop: " + next.Title + ". Tap its landing to travel along the connected trail.");
        }

        private void RefreshGuidance()
        {
            if (_objectiveLabel != null)
            {
                string objective = CampaignJournal.Objective(_session?.Progress);
                int split = objective.IndexOf('—');
                _objectiveLabel.text = split > 0 ? objective.Substring(0, split).Trim() : _map != null ? _map.DisplayName : "Your journey";
            }
            if (_guideLabel != null) _guideLabel.text = "NEXT STOP";
            if (_exploreButton != null)
            {
                Text label = _exploreButton.GetComponentInChildren<Text>();
                if (label != null) label.text = ExplorationGuidance.ActionLabel(_session, _map, _current);
            }
        }

        private static void Bind(Button button, UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        private void SetEnvironment()
        {
            if (_environment == null || _content == null) return;
            Sprite art = _map != null ? _map.ExplorationArt : null;
            if (art == null && _map != null) art = GetEnvironmentSprite(_map.Element);
            if (art == null && _map != null) art = _map.MapArt;
            _environment.sprite = art;
            _environment.enabled = art != null;
            Vector2 authored = _map != null ? _map.FieldSize : Vector2.zero;
            float width = PositiveFinite(authored.x) ? authored.x : FieldWidth;
            float aspect = art != null && art.rect.height > 0f ? art.rect.width / art.rect.height
                : PositiveFinite(authored.y) ? width / authored.y : FieldWidth / _fieldHeight;
            float height = width / Mathf.Max(0.01f, aspect);
            _content.sizeDelta = new Vector2(width, height);
            SetRect(_environment.rectTransform, new Vector2(width * 0.5f, height * 0.5f), ContentSize);
            _environment.preserveAspect = false;
            if (_minimapTerrain == null) return;
            _minimapTerrain.sprite = art;
            _minimapTerrain.enabled = art != null;
            var mask = _minimapTerrain.transform.parent as RectTransform;
            float diameter = mask != null && mask.rect.width > 0f ? mask.rect.width : 140f;
            _minimapTerrain.rectTransform.sizeDelta = new Vector2(diameter, diameter / Mathf.Max(0.01f, aspect));
        }

        private void BuildStops()
        {
            _nextNode = ExplorationGuidance.NextStep(_session, _map);
            _displayedNodes = _map != null && _map.Nodes != null ? _map.Nodes : Array.Empty<MapNodeDefinition>();
            EnsureStopCapacity(_displayedNodes.Length);
            for (int i = 0; i < _stopRoots.Length; i++)
            {
                MapNodeDefinition node = i < _displayedNodes.Length ? _displayedNodes[i] : null;
                if (_stopRoots[i] == null) continue;
                bool visible = node != null && (_session == null || _session.IsNodeVisible(_map, node));
                _stopRoots[i].gameObject.SetActive(visible);
                if (node == null) continue;
                _stopRoots[i].name = "FieldLocation_" + node.Id;
                _stopRoots[i].anchoredPosition = GetNodePosition(node.Id);
                ConfigureStop(i, node);
            }
            BuildRoutes();
            // Landmark hit areas take priority where a traced trail passes close to another location.
            for (int i = 0; i < _displayedNodes.Length && i < _stopRoots.Length; i++)
                if (_stopRoots[i] != null && _displayedNodes[i] != null &&
                    !_displayedNodes[i].Id.StartsWith("trail-", StringComparison.Ordinal))
                    _stopRoots[i].SetAsLastSibling();
            ConfigureNavigation();
            RefreshCaptions();
            if (isActiveAndEnabled) BindButtons();
            PlaceHeroAtCurrent();
        }

        private void EnsureStopCapacity(int count)
        {
            int oldCount = _stopRoots.Length;
            if (count > oldCount && oldCount > 0 && _stopRoots[0] != null)
            {
                RectTransform source = _stopRoots[0];
                Button button = _stopButtons.Length > 0 ? _stopButtons[0] : null;
                Text label = _stopLabels.Length > 0 ? _stopLabels[0] : null;
                Image ring = _stopRings.Length > 0 ? _stopRings[0] : null;
                Image portrait = _stopPortraits.Length > 0 ? _stopPortraits[0] : null;
                MapElementGraphic symbol = _stopSymbols.Length > 0 ? _stopSymbols[0] : null;
                Array.Resize(ref _stopRoots, count);
                Array.Resize(ref _stopButtons, count);
                Array.Resize(ref _stopLabels, count);
                Array.Resize(ref _stopRings, count);
                Array.Resize(ref _stopPortraits, count);
                Array.Resize(ref _stopSymbols, count);
                for (int i = oldCount; i < count; i++)
                {
                    RectTransform clone = Instantiate(source, _content, false);
                    _stopRoots[i] = clone;
                    _stopButtons[i] = CloneReference(source, button, clone);
                    _stopLabels[i] = CloneReference(source, label, clone);
                    _stopRings[i] = CloneReference(source, ring, clone);
                    _stopPortraits[i] = CloneReference(source, portrait, clone);
                    _stopSymbols[i] = CloneReference(source, symbol, clone);
                }
            }
            Array.Resize(ref _stopTypes, _stopRoots.Length);
            Array.Resize(ref _stopHalos, _stopRoots.Length);
        }

        private void ConfigureStop(int index, MapNodeDefinition node)
        {
            RectTransform root = _stopRoots[index];
            bool unlocked = _owner != null && _owner.IsNodeUnlocked(node);
            bool current = _current != null && node.Id == _current.Id;
            bool next = _nextNode != null && node.Id == _nextNode.Id;
            bool completed = _session != null && _session.Progress.HasCompleted(_map.Id, node.Id);
            bool hasEvent = _session == null || _session.HasNodeEvent(_map, node);
            bool quiet = node.Id.StartsWith("trail-", StringComparison.Ordinal);
            if (index < _stopButtons.Length && _stopButtons[index] != null)
            {
                _stopButtons[index].name = "FieldStop_" + node.Id;
                if (_stopButtons[index].transform is RectTransform hit)
                    hit.sizeDelta = quiet ? new Vector2(88f, 80f) : new Vector2(140f, 110f);
                FieldNodeView nodeView = _stopButtons[index].GetComponent<FieldNodeView>();
                if (nodeView == null) nodeView = _stopButtons[index].gameObject.AddComponent<FieldNodeView>();
                nodeView.Configure(this, node.Id);
                AevarethUiSkin.ApplyMarkerStatus(_stopButtons[index].transform, _map.Element.ToString(),
                    !unlocked, completed, current || next);
            }
            // Optional encounters use the opposite bank from nearby story stops.
            float side = CaptionSide(root.anchoredPosition.x);
            if (!node.IsStory)
            {
                MapNodeDefinition origin = node.NeighborNodeIds != null && node.NeighborNodeIds.Length > 0
                    ? FindNode(node.NeighborNodeIds[0]) : null;
                side = -CaptionSide(origin != null ? GetNodePosition(origin.Id).x : root.anchoredPosition.x);
            }
            float captionX = ResolveCaptionX(node, root.anchoredPosition, side);
            Text label = index < _stopLabels.Length ? _stopLabels[index] : null;
            if (label != null)
            {
                label.text = node.Title;
                label.fontSize = 22;
                SetRect(label.rectTransform, new Vector2(captionX, -37f), new Vector2(250f, 31f));
                label.color = _gilded ? new Color(.063f,.173f,.188f) : current ? new Color(0.65f, 0.96f, 1f) : Color.white;
            }
            if (root.Find("Field Location Nameplate") is RectTransform plate)
                SetRect(plate, new Vector2(captionX, -49f), new Vector2(290f, 80f));
            if (index < _stopRings.Length && _stopRings[index] != null)
            {
                Image ring = _stopRings[index];
                ring.rectTransform.localScale = Vector3.one * (quiet ? 0.38f : 0.68f);
                ring.color = current ? new Color(0.3f, 0.92f, 1f) : next ? new Color(1f, 0.82f, 0.3f)
                    : completed ? new Color(0.46f, 0.85f, 0.64f) : CanVisitStop(node)
                    ? new Color(1f, 0.9f, 0.65f) : new Color(0.47f, 0.49f, 0.51f);
                if (ring.transform.Find("Amber Landing") is Transform fill && fill.TryGetComponent(out Image landing))
                    landing.color = current ? new Color(0.22f, 0.7f, 0.8f) : next ? new Color(1f, 0.72f, 0.16f)
                        : completed ? new Color(0.35f, 0.64f, 0.46f) : CanVisitStop(node)
                        ? new Color(0.92f, 0.65f, 0.25f) : new Color(0.37f, 0.4f, 0.43f);
                if (_stopHalos[index] == null)
                {
                    Transform existing = root.Find("Current Location Halo");
                    _stopHalos[index] = existing != null ? existing.GetComponent<Image>() :
                        CreateImage("Current Location Halo", root, ring.sprite);
                    SetRect(_stopHalos[index].rectTransform, Vector2.zero, new Vector2(113f, 48f));
                    _stopHalos[index].color = new Color(0.25f, 0.91f, 1f, 0.48f);
                    _stopHalos[index].transform.SetSiblingIndex(0);
                }
                _stopHalos[index].color = next ? new Color(1f, 0.77f, 0.22f, 0.6f) : new Color(0.25f, 0.91f, 1f, 0.48f);
                _stopHalos[index].rectTransform.localScale = Vector3.one;
                _stopHalos[index].enabled = current || next;
            }
            Transform shadow = root.Find("Landing Edge");
            if (shadow != null) shadow.localScale = Vector3.one * (quiet ? 0.38f : 0.68f);
            if (index < _stopSymbols.Length && _stopSymbols[index] != null)
            {
                MapElementGraphic symbol = _stopSymbols[index];
                symbol.Element = _map != null ? _map.Element : MapElement.Grass;
                symbol.Symbol = !unlocked ? MapNodeSymbol.Lock : node.Trigger == NodeTrigger.Boss ? MapNodeSymbol.Crown
                    : node.Trigger == NodeTrigger.Npc || node.Trigger == NodeTrigger.Trainer ? MapNodeSymbol.Star : MapNodeSymbol.Element;
                if (symbol.transform.parent is RectTransform badge)
                {
                    badge.gameObject.SetActive(!unlocked || (hasEvent && node.Trigger != NodeTrigger.None));
                    badge.anchoredPosition = new Vector2(-49f, 17f);
                    badge.localScale = new Vector3(0.8f, 0.8f, 1f);
                }
            }
            if (index < _stopPortraits.Length && _stopPortraits[index] != null)
            {
                Image portrait = _stopPortraits[index];
                Vector2 size = node.Trigger == NodeTrigger.Boss ? new Vector2(150f, 150f)
                    : node.Trigger == NodeTrigger.Wild ? new Vector2(112f, 112f) : new Vector2(96f, 128f);
                SetGroundedPortrait(portrait, NodePortrait(node), Vector2.zero, size);
                portrait.enabled = portrait.sprite != null && !current && hasEvent;
                MonsterDefinition creature=node.Trigger==NodeTrigger.Wild?WildModel(node):node.Trigger==NodeTrigger.Boss?node.TrainerMonster:null;
                portrait.color = creature!=null&&_session!=null&&!_session.Progress.HasSeenMonster(creature.Id)?Color.black:
                    unlocked ? Color.white : new Color(0.65f, 0.69f, 0.71f, 0.9f);
            }
            if (_stopTypes[index] == null && label != null)
            {
                Transform existing = root.Find("Field Location Type");
                _stopTypes[index] = existing != null ? existing.GetComponent<Text>() : CreateTypeLabel(root, label);
            }
            if (_stopTypes[index] != null)
            {
                _stopTypes[index].text = next ? "NEXT · " + (current ? ExplorationGuidance.ActionLabel(_session, _map, node) : "WALK")
                    : current ? "YOU ARE HERE" : !unlocked && !completed ? "LOCKED"
                    : completed ? "COMPLETED" : !CanVisitStop(node) ? "UNREACHED" : NodeType(node);
                SetRect(_stopTypes[index].rectTransform, new Vector2(captionX, -63f), new Vector2(250f, 25f));
                _stopTypes[index].color = _gilded ? new Color(.20f,.36f,.34f) : current ? new Color(0.6f, 0.95f, 1f) : new Color(0.92f, 0.83f, 0.61f);
            }
        }

        private void BuildRoutes()
        {
            _links.Clear();
            var included = new HashSet<string>(StringComparer.Ordinal);
            foreach (MapNodeDefinition from in _displayedNodes)
            {
                if (from == null || from.NeighborNodeIds == null) continue;
                if (_session != null && !_session.IsNodeVisible(_map, from)) continue;
                foreach (string id in from.NeighborNodeIds)
                {
                    MapNodeDefinition to = FindNode(id);
                    if (to == null || to == from || !HasNeighbor(to, from.Id)) continue;
                    if (_session != null && !_session.IsNodeVisible(_map, to)) continue;
                    string key = string.CompareOrdinal(from.Id, to.Id) < 0 ? from.Id + "/" + to.Id : to.Id + "/" + from.Id;
                    if (included.Add(key)) _links.Add(new MapRouteDefinition { FromNodeId = from.Id, ToNodeId = to.Id });
                }
            }
            int oldCount = _routes.Length;
            if (_links.Count > oldCount)
            {
                Array.Resize(ref _routes, _links.Count);
                for (int i = oldCount; i < _routes.Length; i++)
                {
                    var child = new GameObject("Field Connected Trail " + (i + 1), typeof(RectTransform), typeof(CanvasRenderer));
                    child.layer = gameObject.layer;
                    child.transform.SetParent(_content, false);
                    _routes[i] = child.AddComponent<MapRouteGraphic>();
                }
            }
            for (int i = 0; i < _routes.Length; i++)
            {
                MapRouteGraphic route = _routes[i];
                if (route == null) continue;
                route.gameObject.SetActive(i < _links.Count);
                if (i >= _links.Count) continue;
                MapRouteDefinition link = _links[i];
                route.rectTransform.sizeDelta = ContentSize;
                route.Configure(MapRoutePath.BuildField(_map, FindNode(link.FromNodeId), FindNode(link.ToNodeId), ContentSize),
                    new Color(1f, 0.97f, 0.82f, 0.55f));
                route.transform.SetSiblingIndex(Mathf.Min(1 + i, _content.childCount - 1));
            }
        }

        private void PlaceHeroAtCurrent()
        {
            if (_heroRoot == null) return;
            _heroRoot.gameObject.SetActive(_current != null);
            if (_current != null) _heroRoot.anchoredPosition = MapRoutePath.FieldNodePosition(_map, _current, ContentSize);
            UpdateMinimap(_heroRoot.anchoredPosition, Vector2.up);
            _heroRoot.SetAsLastSibling();
        }

        private void UpdateMinimap(Vector2 position, Vector2 heading)
        {
            if (_minimapTerrain == null || _minimapHeading == null) return;
            RectTransform terrain = _minimapTerrain.rectTransform;
            var mask = terrain.parent as RectTransform;
            Vector2 viewport = mask != null ? mask.rect.size : new Vector2(140f, 140f);
            Vector2 terrainSize = terrain.sizeDelta;
            Vector2 size = ContentSize;
            Vector2 normalized = new Vector2(Mathf.Clamp01(position.x / Mathf.Max(1f, size.x)),
                Mathf.Clamp01(position.y / Mathf.Max(1f, size.y)));
            Vector2 point = Vector2.Scale(normalized - new Vector2(0.5f, 0.5f), terrainSize);
            Vector2 maxOffset = Vector2.Max(Vector2.zero, (terrainSize - viewport) * 0.5f);
            Vector2 offset = new Vector2(Mathf.Clamp(-point.x, -maxOffset.x, maxOffset.x),
                Mathf.Clamp(-point.y, -maxOffset.y, maxOffset.y));
            terrain.anchoredPosition = offset;
            _minimapHeading.anchoredPosition = point + offset;
            if (heading.sqrMagnitude > 0.001f)
                _minimapHeading.localRotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f);
        }

        private void ConfigureNavigation()
        {
            var ordered = new List<int>();
            for (int i = 0; i < _displayedNodes.Length && i < _stopButtons.Length; i++)
                if (_displayedNodes[i] != null && _stopButtons[i] != null && i < _stopRoots.Length &&
                    _stopRoots[i] != null && _stopRoots[i].gameObject.activeSelf && CanVisitStop(_displayedNodes[i])) ordered.Add(i);
            ordered.Sort((a, b) => GetNodePosition(_displayedNodes[a].Id).y.CompareTo(GetNodePosition(_displayedNodes[b].Id).y));
            for (int i = 0; i < ordered.Count; i++)
            {
                Button button = _stopButtons[ordered[i]];
                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = i + 1 < ordered.Count ? _stopButtons[ordered[i + 1]] : _returnButton;
                navigation.selectOnDown = i > 0 ? _stopButtons[ordered[i - 1]] : _worldButton != null ? _worldButton : _returnButton;
                navigation.selectOnLeft = _returnButton;
                navigation.selectOnRight = _guideButton != null ? _guideButton : _returnButton;
                button.navigation = navigation;
            }
            if (_returnButton == null) return;
            Navigation back = _returnButton.navigation;
            back.mode = Navigation.Mode.Explicit;
            back.selectOnDown = back.selectOnUp = _current != null ? GetStopButton(_current.Id)
                : ordered.Count > 0 ? _stopButtons[ordered[0]] : null;
            back.selectOnRight = _objectiveButton != null ? _objectiveButton : _guideButton;
            _returnButton.navigation = back;
            Button current = _current != null ? GetStopButton(_current.Id) : _returnButton;
            if (_objectiveButton != null) _objectiveButton.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnLeft = _returnButton, selectOnRight = _guideButton, selectOnDown = current, selectOnUp = _guideButton };
            if (_guideButton != null) _guideButton.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnLeft = _objectiveButton, selectOnRight = _returnButton, selectOnDown = current, selectOnUp = _objectiveButton };
            Button[] footer = { _worldButton, _exploreButton, _codexButton!=null?_codexButton:_companionsButton };
            for (int i = 0; i < footer.Length; i++)
                if (footer[i] != null) footer[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = footer[(i + 2) % 3], selectOnRight = footer[(i + 1) % 3],
                    selectOnUp = current, selectOnDown = _objectiveButton != null ? _objectiveButton : _returnButton };
            ConfigureGildedFieldNavigation(current);
        }

        private void EnsureFieldFocus()
        {
            if (EventSystem.current == null) return;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(transform)) return;
            SelectCurrent();
        }

        private void SelectCurrent()
        {
            if (!CanInteract() || EventSystem.current == null) return;
            Button current = _current != null ? GetStopButton(_current.Id) : null;
            if (current != null && current.IsInteractable()) EventSystem.current.SetSelectedGameObject(current.gameObject);
            else if (_returnButton != null && _returnButton.IsInteractable()) EventSystem.current.SetSelectedGameObject(_returnButton.gameObject);
        }

        private void FocusSelection()
        {
            if (EventSystem.current == null) return;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            for (int i = 0; i < _stopButtons.Length && i < _displayedNodes.Length; i++)
                if (_stopButtons[i] != null && _stopButtons[i].gameObject == selected && _displayedNodes[i] != null)
                {
                    FocusPositions(HeroMapPosition, GetNodePosition(_displayedNodes[i].Id));
                    return;
                }
        }

        private bool CanVisitStop(MapNodeDefinition node)
        {
            if (node == null || _current == null || _map == null) return false;
            if (_session != null) return _session.IsNodeVisible(_map, node) && _session.CanTravelTo(_map, node, out _);
            return (_owner == null || _owner.IsNodeUnlocked(node)) &&
                (node.Id == _current.Id || HasNeighbor(_current, node.Id) && HasNeighbor(node, _current.Id));
        }

        private void FocusCurrentAndNext(bool immediate = false)
        {
            if (_current == null) return;
            MapNodeDefinition next = ExplorationGuidance.NextStep(_session, _map);
            FocusPositions(HeroMapPosition, next != null ? GetNodePosition(next.Id) : HeroMapPosition, immediate);
        }

        private void FocusPositions(Vector2 first, Vector2 second, bool immediate = false)
        {
            if (_camera == null) return;
            Vector2 lower = Vector2.Min(first, second);
            Vector2 upper = Vector2.Max(first, second);
            if (_nextNode != null)
            {
                Vector2 next = GetNodePosition(_nextNode.Id);
                lower = Vector2.Min(lower, next);
                upper = Vector2.Max(upper, next);
            }
            // Touch has no manual browsing: every legal branch and the return path must stay tappable.
            foreach (MapNodeDefinition node in _displayedNodes)
                if (CanVisitStop(node))
                {
                    Vector2 point = GetNodePosition(node.Id);
                    lower = Vector2.Min(lower, point);
                    upper = Vector2.Max(upper, point);
                }
            if(immediate||!Application.isPlaying)_camera.RecenterPair(lower,upper,true);
            else _camera.FocusPair(lower,upper);
        }

        private void PulseNextStop()
        {
            if (_nextNode == null || !_controlsAvailable) return;
            bool reduced = PlayerPrefs.GetInt("Aevareth.Presentation.ReducedMotion", 0) != 0;
            float wave = reduced ? 0f : (Mathf.Sin(_idleTime * 3f) + 1f) * 0.5f;
            for (int i = 0; i < _displayedNodes.Length && i < _stopHalos.Length; i++)
                if (_displayedNodes[i] == _nextNode && _stopHalos[i] != null)
                {
                    _stopHalos[i].rectTransform.localScale = Vector3.one * (1f + wave * 0.12f);
                    _stopHalos[i].color = new Color(1f, 0.77f, 0.22f, 0.48f + wave * 0.18f);
                    break;
                }
        }

        private Sprite NodePortrait(MapNodeDefinition node)
        {
            if (node.Trigger == NodeTrigger.None) return null;
            if (node.Trigger == NodeTrigger.Wild)
            {
                MonsterDefinition wild = WildModel(node);
                return wild != null ? wild.GetFrontForLevel(node.Level) : null;
            }
            if (node.Portrait != null) return node.Portrait;
            if (node.Trigger == NodeTrigger.Trainer)
            {
                MapNodeDefinition traveler = FindNode("traveler");
                if (traveler != null && traveler.Portrait != null) return traveler.Portrait;
                foreach (MapNodeDefinition local in _displayedNodes)
                    if (local != null && local.Trigger == NodeTrigger.Npc && local.Portrait != null) return local.Portrait;
            }
            return node.Trigger == NodeTrigger.Boss && node.TrainerMonster != null ? node.TrainerMonster.GetFrontForLevel(node.Level) : null;
        }

        private float ResolveCaptionX(MapNodeDefinition node, Vector2 position, float side)
        {
            float best = position.x;
            int bestScore = int.MaxValue;
            foreach (float offset in CaptionOffsets)
            {
                float x = Mathf.Clamp(position.x + side * offset, 145f, ContentSize.x - 145f);
                float y = position.y - 49f;
                int score = 0;
                foreach (MapNodeDefinition other in _displayedNodes)
                {
                    if (other == null || other == node) continue;
                    Vector2 landing = GetNodePosition(other.Id);
                    if (Mathf.Abs(x - landing.x) < 179f && Mathf.Abs(y - landing.y) < 45f) score += 4;
                    // Standing NPCs retain their own landing; nearby labels leave their visible body clear.
                    if (NodePortrait(other) != null && Mathf.Abs(x - landing.x) < 189f &&
                        y + 28f > landing.y && y - 28f < landing.y + 134f) score += 3;
                }
                if (score >= bestScore) continue;
                best = x;
                bestScore = score;
                if (score == 0) break;
            }
            return best - position.x;
        }

        private MonsterDefinition WildModel(MapNodeDefinition node)
        {
            if (_session == null)
            {
                if (_map != null && _map.EncounterPool != null)
                    foreach (MonsterDefinition monster in _map.EncounterPool) if (monster != null) return monster;
                return null;
            }
            if (!_session.HasNodeEvent(_map, node) || _owner == null) return null;
            int seed = _owner.GetEncounterSeed(node.Id);
            if (!_wildSeeds.TryGetValue(node.Id, out int cached) || cached != seed)
            {
                _wildModels[node.Id] = _session.GetWildPreview(_map, node, seed);
                _wildSeeds[node.Id] = seed;
                _reportedWild.Remove(node.Id);
            }
            return _wildModels.TryGetValue(node.Id, out MonsterDefinition model) ? model : null;
        }

        private void ReportVisibleWilds()
        {
            if (_session == null || _owner == null || _scroll == null || _scroll.viewport == null) return;
            for (int i = 0; i < _displayedNodes.Length && i < _stopPortraits.Length; i++)
            {
                MapNodeDefinition node = _displayedNodes[i];
                Image portrait = _stopPortraits[i];
                if (node == null || node.Trigger != NodeTrigger.Wild || portrait == null || !portrait.enabled ||
                    !portrait.gameObject.activeInHierarchy) continue;
                MonsterDefinition monster = WildModel(node);
                if (monster == null) continue;
                if (_session.Progress.HasSeenMonster(monster.Id)) { portrait.color=Color.white;_reportedWild.Add(node.Id);continue; }
                portrait.color=Color.black;
                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_scroll.viewport, portrait.rectTransform);
                if (!_scroll.viewport.rect.Overlaps(Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y))) continue;
                _owner.RecordVisibleWildMonster(node);
                if (_session.Progress.HasSeenMonster(monster.Id)) {portrait.color=Color.white;_reportedWild.Add(node.Id);}
            }
        }

        private string NodeType(MapNodeDefinition node)
        {
            if (_session != null && !_session.HasNodeEvent(_map, node)) return "EXPLORED";
            switch (node.Trigger)
            {
                case NodeTrigger.Wild:
                    return "WILD · " + ExplorationGuidance.HabitatSpeciesCount(_map, node) + " SPECIES";
                case NodeTrigger.Npc: return node.IsStory ? "STORY · TALK" : "LOCAL · TALK";
                case NodeTrigger.Trainer: return node.IsStory ? "STORY · TRAINER" : "OPTIONAL · TRAINER";
                case NodeTrigger.Boss: return "GUARDIAN";
                case NodeTrigger.Treasure: return "TREASURE";
                case NodeTrigger.Portal: return "PASSAGE";
                default: return "EXPLORATION";
            }
        }

        private MapNodeDefinition FindNode(string id)
        {
            if (_map != null && _map.Nodes != null)
                foreach (MapNodeDefinition node in _map.Nodes)
                    if (node != null && node.Id == id) return node;
            return null;
        }

        private static bool HasNeighbor(MapNodeDefinition node, string id)
        {
            if (node.NeighborNodeIds != null)
                foreach (string neighborId in node.NeighborNodeIds)
                    if (neighborId == id) return true;
            return false;
        }

        private void SetGroundedPortrait(Image portrait, Sprite sprite, Vector2 offset, Vector2 maximum)
        {
            if (portrait == null) return;
            portrait.sprite = sprite;
            portrait.enabled = sprite != null;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            Rect visible = VisibleRect(sprite);
            Vector2 pixels = sprite != null ? sprite.rect.size : maximum;
            Vector2 silhouette = Vector2.Scale(pixels, visible.size);
            float scale = Mathf.Min(maximum.x / Mathf.Max(1f, silhouette.x), maximum.y / Mathf.Max(1f, silhouette.y));
            SetRect(portrait.rectTransform, offset, pixels * scale);
            portrait.rectTransform.pivot = new Vector2(visible.center.x, visible.yMin);
            portrait.rectTransform.localScale = Vector3.one;
            portrait.rectTransform.localRotation = Quaternion.identity;
        }

        private Rect VisibleRect(Sprite sprite)
        {
            for (int i = 0; i < _groundSprites.Length && i < _visibleRects.Length; i++)
                if (_groundSprites[i] == sprite && _visibleRects[i].width > 0f && _visibleRects[i].height > 0f)
                    return _visibleRects[i];
            return new Rect(0f, 0f, 1f, 1f);
        }

        private static void Breathe(Image portrait, float phase, float amount)
        {
            if (portrait == null) return;
            float wave = Mathf.Sin(phase) * amount;
            portrait.rectTransform.localScale = new Vector3(1f + wave, 1f - wave, 1f);
        }

        private static T CloneReference<T>(RectTransform sourceRoot, T source, RectTransform cloneRoot) where T : Component
        {
            if (source == null) return null;
            if (source.transform == sourceRoot) return cloneRoot.GetComponent<T>();
            var path = new List<int>();
            Transform cursor = source.transform;
            while (cursor != null && cursor != sourceRoot)
            {
                path.Add(cursor.GetSiblingIndex());
                cursor = cursor.parent;
            }
            if (cursor == null) return null;
            cursor = cloneRoot;
            for (int i = path.Count - 1; i >= 0; i--) cursor = cursor.GetChild(path[i]);
            return cursor.GetComponent<T>();
        }

        private static Text CreateTypeLabel(RectTransform root, Text title)
        {
            var child = new GameObject("Field Location Type", typeof(RectTransform), typeof(CanvasRenderer));
            child.layer = root.gameObject.layer;
            child.transform.SetParent(root, false);
            Text text = child.AddComponent<Text>();
            text.font = title.font;
            text.fontSize = 17;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            Image image = child.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static bool PositiveFinite(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private float CaptionSide(float x) => x < ContentSize.x * 0.56f || x > ContentSize.x * 0.67f ? -1f : 1f;

        private void RefreshCaptions()
        {
            for (int i = 0; i < _displayedNodes.Length && i < _stopRoots.Length; i++)
            {
                MapNodeDefinition node = _displayedNodes[i];
                if (node == null || _stopRoots[i] == null) continue;
                bool visible = node == _nextNode || node.Id == _hoveredNode || node.Id == _focusedNode || (_current != null && (node.Id == _current.Id ||
                    (!node.Id.StartsWith("trail-", StringComparison.Ordinal) && HasNeighbor(_current, node.Id) &&
                        (_owner == null || _owner.IsNodeUnlocked(node)))));
                if (i < _stopLabels.Length && _stopLabels[i] != null) _stopLabels[i].gameObject.SetActive(visible);
                if (i < _stopTypes.Length && _stopTypes[i] != null) _stopTypes[i].gameObject.SetActive(visible);
                Transform plate = _stopRoots[i].Find("Field Location Nameplate");
                if (plate != null) plate.gameObject.SetActive(visible);
            }
        }

        private void LateUpdate()
        {
            if (_scroll == null || _scroll.viewport == null || _content == null) return;
            float scale = Mathf.Max(.01f, _content.localScale.x);
            float left = (18f - _content.anchoredPosition.x) / scale + 145f;
            float right = (_scroll.viewport.rect.width - 18f - _content.anchoredPosition.x) / scale - 145f;
            for (int i = 0; i < _stopRoots.Length && i < _stopLabels.Length; i++)
            {
                Text label = _stopLabels[i];
                if (label == null || !label.gameObject.activeInHierarchy || _stopRoots[i] == null) continue;
                RectTransform plate = _stopRoots[i].Find("Field Location Nameplate") as RectTransform;
                Vector2 size = plate != null ? plate.rect.size : new Vector2(290f, 80f);
                Vector2 node = _stopRoots[i].anchoredPosition;
                float center = Mathf.Clamp(node.x + label.rectTransform.anchoredPosition.x,
                    Mathf.Min(left, right), Mathf.Max(left, right));
                if (CaptionTouchesAvatar(center, node.y - 49f, size))
                {
                    float first = Mathf.Clamp(node.x + 245f, Mathf.Min(left, right), Mathf.Max(left, right));
                    float second = Mathf.Clamp(node.x - 245f, Mathf.Min(left, right), Mathf.Max(left, right));
                    if (!CaptionTouchesAvatar(first, node.y - 49f, size)) center = first;
                    else if (!CaptionTouchesAvatar(second, node.y - 49f, size)) center = second;
                }
                float x = center - node.x;
                Vector2 position = label.rectTransform.anchoredPosition;
                label.rectTransform.anchoredPosition = new Vector2(x, position.y);
                if (i < _stopTypes.Length && _stopTypes[i] != null)
                    _stopTypes[i].rectTransform.anchoredPosition = new Vector2(x, -63f);
                if (plate != null) plate.anchoredPosition = new Vector2(x, -49f);
            }
        }

        private bool CaptionTouchesAvatar(float x, float y, Vector2 size) =>
            new Rect(new Vector2(x, y) - size * .5f, size).Overlaps(
                new Rect(HeroMapPosition + new Vector2(-76f, -8f), new Vector2(152f, 152f)));

        private static NodeFacing Facing(Vector2 direction) => Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
            ? direction.x < 0f ? NodeFacing.Left : NodeFacing.Right
            : direction.y < 0f ? NodeFacing.Backward : NodeFacing.Forward;

        private void ApplyOverlayLayout()
        {
            RectTransform root = transform as RectTransform;
            if(_gilded&&root!=null){ApplyGildedOverlayLayout(root.rect.size);return;}
            if (root == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            bool portraitParent = transform.parent != null && transform.parent.parent != null &&
                transform.parent.parent.name == "Portrait Content";
            if (portraitParent) safe = new Rect(0f, 0f, Screen.width, Screen.height);
            Vector2 size = root.rect.size;
            if (_lastSafeArea == safe && _lastViewport == size) return;
            _lastSafeArea = safe;
            _lastViewport = size;
            float left = safe.xMin / Screen.width * size.x;
            float right = (Screen.width - safe.xMax) / Screen.width * size.x;
            float top = (Screen.height - safe.yMax) / Screen.height * size.y;
            float bottom = safe.yMin / Screen.height * size.y;
            if (_returnButton != null) Overlay(_returnButton.transform as RectTransform, new Vector2(0f, 1f), new Vector2(80f + left, -80f - top));
            Overlay(_minimapFrame, Vector2.one, new Vector2(-100f - right, -100f - top));
            Overlay(_objectiveButton != null ? _objectiveButton.transform as RectTransform : null, new Vector2(0.5f, 1f), new Vector2(-28f, -80f - top));
            Overlay(_guideButton != null ? _guideButton.transform as RectTransform : null, new Vector2(0.5f, 1f), new Vector2(-28f, -178f - top));
            Overlay(_navigation, new Vector2(0.5f, 0f), new Vector2(0f, 68f + bottom));
            Overlay(_feedbackRoot, new Vector2(0.5f, 0f), new Vector2(0f, 175f + bottom));
            SetEnvironment();
            if (_camera != null)
            {
                _camera.SetSafeArea(new Rect(45f + left, 300f + bottom,
                    Mathf.Max(1f, size.x - left - right - 90f), Mathf.Max(1f, size.y - top - bottom - 590f)));
                if (_current != null) FocusCurrentAndNext(!Application.isPlaying);
            }
        }

        private static void Overlay(RectTransform rect, Vector2 anchor, Vector2 position)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
        }
    }
}
