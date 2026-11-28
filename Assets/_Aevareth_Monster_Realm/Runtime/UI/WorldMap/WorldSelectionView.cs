using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Read-only world discovery; its owner commits a destination after the avatar arrives.</summary>
    public sealed partial class WorldSelectionView : MonoBehaviour
    {
        [SerializeField] private WorldSelectionNodeView[] _nodes = Array.Empty<WorldSelectionNodeView>();
        [SerializeField] private CanvasGroup _controls;
        [SerializeField] private ScrollRect _worldScroll;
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
        [SerializeField] private Button _recenterButton;
        [SerializeField] private RectTransform _chromeHeader;
        [SerializeField] private UnityEngine.UI.Image _chromeGuide;
        [SerializeField] private bool _gilded;
        [SerializeField] private GildedLayout _gildedLayout;
        [SerializeField] private RectTransform _gildedDock;
        private WorldMapScreen _owner;
        private WorldSession _session;
        private MapDefinition _current, _inspected;
        private bool _revealMonsters, _available = true, _walking;
        private AtlasContinent[] _continents = Array.Empty<AtlasContinent>();
        private float _avatarTime;
        private Vector2 _lastLayoutSize;

        public bool IsOpen => gameObject.activeSelf;
        public MapDefinition InspectedMap => _inspected;
        public RectTransform Avatar => _avatar;
        public Vector2 AvatarPosition => _avatar != null ? _avatar.anchoredPosition : Vector2.zero;
        public ScrollRect Scroll => _worldScroll;

        private void OnEnable()
        {
            ApplyLayout();
            if (_recenterButton != null) _recenterButton.onClick.AddListener(Recenter);
            if (_enterButton != null) _enterButton.onClick.AddListener(EnterInspected);
            if (_homeButton != null) _homeButton.onClick.AddListener(Home);
            if (_companionsButton != null) _companionsButton.onClick.AddListener(Companions);
        }

        private void LateUpdate()
        {
            RectTransform parent = transform.parent as RectTransform;
            if (parent != null && parent.rect.size != _lastLayoutSize) ApplyLayout();
        }

        public void ApplyLayout()
        {
            RectTransform root = transform as RectTransform;
            RectTransform parent = transform.parent as RectTransform;
            if (root == null || parent == null || parent.rect.width <= 0f || parent.rect.height <= 0f) return;
            Vector2 size = parent.rect.size;
            Vector2 inspectedPoint = Vector2.zero;
            bool preserveCenter = _worldScroll != null && _worldScroll.viewport != null && _worldScroll.content != null &&
                _lastLayoutSize != Vector2.zero;
            if (preserveCenter) inspectedPoint = (_worldScroll.viewport.rect.size * .5f - _worldScroll.content.anchoredPosition) /
                Mathf.Max(.01f, _worldScroll.content.localScale.x);
            PortraitResponsiveLayout.Stretch(root);
            PortraitResponsiveLayout.Stretch(_chromeHeader);
            if (_controls != null) PortraitResponsiveLayout.Stretch((RectTransform)_controls.transform);
            float width = size.x, height = size.y;
            if (_chromeHeader != null)
            {
                PlaceNamed(_chromeHeader, "World Selection Eyebrow", width * .5f, height - 52f, width - 80f, 38f);
                PlaceNamed(_chromeHeader, "World Selection Heading", width * .5f, height - 122f, width - 64f, 70f);
                PlaceNamed(_chromeHeader, "World Selection Invitation", width * .5f, height - 185f, width - 80f, 54f);
            }
            if (_gilded) { ApplyGildedAtlasLayout(size, preserveCenter, inspectedPoint); return; }
            const float viewportBottom = 738f;
            float viewportHeight = height - viewportBottom - 230f;
            if (_worldScroll != null && _worldScroll.viewport != null)
            {
                PortraitResponsiveLayout.Place((RectTransform)_worldScroll.transform, width * .5f,
                    viewportBottom + viewportHeight * .5f, width, viewportHeight);
                if (_worldScroll.content != null)
                {
                    Vector2 terrain = _worldScroll.content.rect.size;
                    float scale = Mathf.Max(.75f, Mathf.Max(width / terrain.x, viewportHeight / terrain.y));
                    _worldScroll.content.localScale = Vector3.one * scale;
                }
            }
            if (_chromeGuide != null)
            {
                RectTransform guide = _chromeGuide.rectTransform;
                float guideWidth = width - 80f;
                PortraitResponsiveLayout.Place(guide, width * .5f, 410f, guideWidth, 500f);
                PlaceNamed(guide, "World Details Eyebrow", guideWidth * .5f, 465f, guideWidth - 100f, 28f);
                if (_title != null) PortraitResponsiveLayout.Place(_title.rectTransform, guideWidth * .5f, 423f, guideWidth - 80f, 52f);
                if (_description != null) PortraitResponsiveLayout.Place(_description.rectTransform, guideWidth * .5f, 356f, guideWidth - 100f, 100f);
                if (_status != null) PortraitResponsiveLayout.Place(_status.rectTransform, guideWidth * .5f, 285f, guideWidth - 90f, 52f);
                if (_discovery != null) PortraitResponsiveLayout.Place(_discovery.rectTransform, guideWidth * .5f, 238f, guideWidth - 100f, 30f);
                float column = (guideWidth - 76f) / 5f;
                for (int i = 0; i < _portraits.Length; i++)
                {
                    float x = 38f + column * (i + .5f);
                    if (_portraits[i] != null) PortraitResponsiveLayout.Place(_portraits[i].transform.parent as RectTransform, x, 142f, 150f, 128f);
                    if (i < _names.Length && _names[i] != null) PortraitResponsiveLayout.Place(_names[i].rectTransform, x, 48f, column - 10f, 52f);
                }
            }
            if (_feedback != null) PortraitResponsiveLayout.Place(_feedback.rectTransform, width * .5f, 700f, width - 80f, 52f);
            float buttonGap = 18f, side = 32f, available = width - side * 2f - buttonGap * 2f;
            float homeWidth = available * .28f, enterWidth = available * .4f, companionWidth = available * .32f;
            PlaceButton(_homeButton, side + homeWidth * .5f, 80f, homeWidth, 132f);
            PlaceButton(_enterButton, side + homeWidth + buttonGap + enterWidth * .5f, 80f, enterWidth, 132f);
            PlaceButton(_companionsButton, width - side - companionWidth * .5f, 80f, companionWidth, 132f);
            PlaceButton(_recenterButton, width - 172f, height - 310f, 280f, 132f);
            FitGildedGuidePortraits();
            _lastLayoutSize = size;
            if (_worldScroll != null && _worldScroll.content != null && _worldScroll.viewport != null)
            {
                _worldScroll.viewport.ForceUpdateRectTransforms();
                SetCameraOffset(preserveCenter ? _worldScroll.viewport.rect.size * .5f - inspectedPoint * _worldScroll.content.localScale.x : _worldScroll.content.anchoredPosition);
            }
        }

        private static void PlaceNamed(RectTransform parent, string name, float x, float y, float width, float height) =>
            PortraitResponsiveLayout.Place(parent.Find(name) as RectTransform, x, y, width, height);

        private static void PlaceButton(Button button, float x, float y, float width, float height)
        {
            if (button == null) return;
            PortraitResponsiveLayout.Place((RectTransform)button.transform, x, y, width, height);
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null) PortraitResponsiveLayout.Place(label.rectTransform, width * .5f, height * .5f, width - 28f, height - 20f);
        }
        private void OnDisable()
        {
            if (_owner != null) _owner.CancelWorldSelectionTravel();
            if (_recenterButton != null) _recenterButton.onClick.RemoveListener(Recenter);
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
            _continents = _worldScroll != null && _worldScroll.content != null
                ? _worldScroll.content.GetComponentsInChildren<AtlasContinent>(true)
                : Array.Empty<AtlasContinent>();
            foreach (var continent in _continents)
                if (continent != null) continent.SetUnlocked(continent.Map != null &&
                    !string.IsNullOrWhiteSpace(continent.Map.Id) && IsUnlocked(continent.Map));
            if (_avatarPortrait != null) { _avatarPortrait.sprite = avatar; _avatarPortrait.enabled = avatar != null; }
            foreach (WorldSelectionNodeView node in _nodes)
            {
                if (node == null) continue;
                MapDefinition map = node.Map;
                // Authored maps are assigned by the builder before the first open.
                if (map == null) continue;
                bool unlocked = IsUnlocked(map);
                bool ready = _owner != null && _owner.CanSelectWorldFromAtlas(map);
                string state = !unlocked ? "LOCKED" : !ready ? "COMING SOON" :
                    current != null && current.Id == map.Id ? "CURRENT" :
                    _session != null && _session.IsWorldCompleted(map) ? "COMPLETED" : "AVAILABLE";
                // A missing course is not a story lock. Keep its continent visible and
                // report course availability separately from the saved unlock state.
                node.Configure(this, map, state, !unlocked);
                node.SetGuided(unlocked && ready && current != null && current.Id == map.Id);
            }
            SetFade(0f);
            SetInteraction(true);
            SetWalking(false);
            SetAvatarPosition(ArrivalPosition(current));
            gameObject.SetActive(true);
            Inspect(inspected != null ? inspected : current);
            ConfigureNavigation();
            RevealMap(inspected != null ? inspected : current);
            FocusRealm(inspected != null ? inspected : current);
            ShowFeedback(_gilded?string.Empty:"Swipe to explore the atlas. Select an open realm to travel.");
        }

        public void Inspect(MapDefinition map)
        {
            if (map == null || !_available || (_owner != null && _owner.IsSelectingWorld)) return;
            _inspected = map;
            if (_gildedGuideGlyph != null && _gildedElements != null && (int)map.Element < _gildedElements.Length)
            { _gildedGuideGlyph.sprite = _gildedElements[(int)map.Element]; _gildedGuideGlyph.color = MapElementGraphic.ElementColor(map.Element); }
            if (_title != null) _title.text = map.DisplayName;
            bool showsConvergenceGuide = _gilded && (map.IsEndless || map.ConvergingElements?.Length > 1) &&
                (map.EncounterPool == null || map.EncounterPool.Length == 0);
            if (_description != null)
            {
                if (_gilded) _description.gameObject.SetActive(showsConvergenceGuide);
                _description.text = showsConvergenceGuide || string.IsNullOrWhiteSpace(map.Description) ? map.Subtitle : map.Description;
            }
            bool unlocked = IsUnlocked(map);
            bool ready = _owner != null && _owner.CanSelectWorldFromAtlas(map);
            bool postgameHub = IsPostgameHub(map);
            if (_status != null)
            {
                bool completed = unlocked && !map.IsEndless && _session != null && _session.IsWorldCompleted(map);
                bool current = _current != null && _current.Id == map.Id;
                if (_gilded)
                {
                    string element = map.IsEndless ? "Endless World" : map.ConvergingElements?.Length > 1
                        ? string.Join(" + ", Array.ConvertAll(map.ConvergingElements, Elements.DisplayName))
                        : Elements.DisplayName(map.Element);
                    string status = !unlocked ? "Locked" : !ready ? "Course unavailable" : completed ? "Completed" : current ? "Current realm" : "Available";
                    _status.text = element + " · " + status;
                }
                else
                    _status.text = !unlocked ? LockedReason(map) : !ready ? "COURSE UNAVAILABLE" : completed ? "WORLD COMPLETED  /  RETURN TO EXPLORE" :
                        current ? "YOUR CURRENT WORLD" : "AVAILABLE TO EXPLORE";
            }
            if (_enterButton != null)
            {
                if (_gilded) _enterButton.gameObject.SetActive(postgameHub);
                _enterButton.interactable = _available && CanUseAtlasAction(map);
                Text label = _enterButton.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = postgameHub ? (_session.IsPostgameAdventureActive ? "Return to Campaign" : "Enter Endless Adventure") :
                        !unlocked ? "WORLD LOCKED" : ready ? "EXPLORE WORLD" : "COMING SOON";
            }
            int discovered = 0;
            for (int i = 0; i < _portraits.Length; i++)
            {
                MonsterDefinition monster = map.EncounterPool != null && i < map.EncounterPool.Length ? map.EncounterPool[i] : null;
                bool seen = monster != null && (_revealMonsters || (_session != null && _session.Progress.HasSeenMonster(monster.Id)));
                if (seen) discovered++;
                if (_portraits[i] != null)
                {
                    if (_gilded) _portraits[i].transform.parent.gameObject.SetActive(!showsConvergenceGuide && !postgameHub);
                    _portraits[i].sprite = monster != null ? monster.Front : null;
                    _portraits[i].enabled = monster != null && monster.Front != null;
                    _portraits[i].color = seen ? Color.white : Color.black;
                }
                if (i < _names.Length && _names[i] != null) _names[i].text = seen ? monster.DisplayName : "???";
            }
            if (_discovery != null) _discovery.text = "WORLD COMPANIONS  /  " + discovered + " OF " +
                (map.EncounterPool != null ? map.EncounterPool.Length : 0) + " DISCOVERED";
            FitGildedGuidePortraits();
            ConfigureGildedNavigation();
            foreach (WorldSelectionNodeView node in _nodes) if (node != null) node.SetInspected(node.Map == map);

        }

        public void Choose(MapDefinition map)
        {
            if (!_available || map == null || _owner == null) return;
            Inspect(map);
            if (IsPostgameHub(map) && !_session.IsPostgameAdventureActive && _enterButton != null)
            {
                if (EventSystem.current != null && _enterButton.interactable)
                    EventSystem.current.SetSelectedGameObject(_enterButton.gameObject);
                return;
            }
            _owner.SelectWorld(map.Id);
        }

        private bool IsPostgameHub(MapDefinition map) => map?.IsEndless == true && _session != null &&
            (_session.IsPostgameAdventureActive || _session.IsPostgameAdventureAvailable);

        private bool CanUseAtlasAction(MapDefinition map) => _owner != null && map != null &&
            (IsPostgameHub(map) && _session.IsPostgameAdventureActive ? _owner.CanReturnToCampaignFromAtlas() :
                IsUnlocked(map) && _owner.CanSelectWorldFromAtlas(map));

        public void Close() => gameObject.SetActive(false);
        public void SetInteraction(bool available)
        {
            _available = available;
            if (_controls != null) { _controls.interactable = available; _controls.blocksRaycasts = available; }
            foreach (WorldSelectionNodeView node in _nodes) if (node != null) node.SetInteraction(available);
            if(_realmJournalButton!=null)_realmJournalButton.interactable=available;
            if(_gildedShopButton!=null)_gildedShopButton.interactable=available;
            if (_homeButton != null) _homeButton.interactable = available;
            if (_companionsButton != null) _companionsButton.interactable = available;
            if (_enterButton != null) _enterButton.interactable = available && CanUseAtlasAction(_inspected);
            if (_recenterButton != null) _recenterButton.interactable=available;
            if (_worldScroll != null) _worldScroll.enabled = available && !_walking;
            ConfigureGildedNavigation();
        }
        public void ShowFeedback(string message) { if (_feedback != null) _feedback.text = message ?? string.Empty; }
        public void SetAvatarPosition(Vector2 position)
        {
            if (_avatar != null) _avatar.anchoredPosition = position;
            if (_walking) CenterCamera(position);
        }
        public void SetWalking(bool value)
        {
            _walking = value;
            if (_worldScroll != null) _worldScroll.enabled = _available && !value;
        }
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
                { EventSystem.current.SetSelectedGameObject(node.Button.gameObject); RevealMap(target); return; }
            if (_homeButton != null) EventSystem.current.SetSelectedGameObject(_homeButton.gameObject);
        }

        private bool IsUnlocked(MapDefinition map) => _session != null ? _session.IsWorldUnlocked(map) : map != null && string.IsNullOrWhiteSpace(map.RequiredWorldId);
        internal void SetContinentUnlockProgress(MapDefinition map, float progress)
        {
            foreach (var continent in _continents)
                if (continent != null && continent.Map == map) continent.SetUnlockProgress(progress);
        }
        internal Sprite GetContinentArtwork(MapDefinition map)
        {
            if (_continents.Length == 0 && _worldScroll != null && _worldScroll.content != null)
                _continents = _worldScroll.content.GetComponentsInChildren<AtlasContinent>(true);
            foreach (var continent in _continents)
                if (continent != null && continent.Map == map) return continent.Artwork;
            return null;
        }
        private string LockedReason(MapDefinition map)
        {
            if (_session != null) return _session.GetWorldLockedReason(map);
            foreach (WorldSelectionNodeView node in _nodes)
                if (node != null && node.Map != null && node.Map.Id == map.RequiredWorldId)
                    return "LOCKED  /  Defeat the guardian of " + node.Map.DisplayName + " to enter.";
            return "LOCKED  /  Complete the previous world's guardian to enter.";
        }
        private void EnterInspected()
        {
            if (!_available || _owner == null || _inspected == null) return;
            if (IsPostgameHub(_inspected) && _session.IsPostgameAdventureActive) _owner.ReturnToCampaignFromAtlas();
            else _owner.SelectWorld(_inspected.Id);
        }
        private void Home() { if (_available && _owner != null) _owner.GoHome(); }
        private void Companions() { if (_available && _owner != null) _owner.OpenCompanions(); }

        public WorldSelectionNodeView GetNode(MapDefinition map)
        { foreach(var node in _nodes) if(node!=null && node.Map==map) return node; return null; }
        public void FocusRealm(MapDefinition map)
        { Inspect(map); var node=GetNode(map); if(node!=null) CenterCamera(node.Position+(_gilded?new Vector2(290,0):Vector2.zero)); }
        public void RevealFocusedRealm(MapDefinition map) { Inspect(map); RevealMap(map); }
        public void RestoreCamera(Vector2 offset) => SetCameraOffset(offset);
        public void SetCinematic(bool active)
        {
            if(_gildedHeader!=null)_gildedHeader.gameObject.SetActive(!active);
            if(_gildedDock!=null)_gildedDock.gameObject.SetActive(!active);
            if(_recenterButton!=null) _recenterButton.gameObject.SetActive(!active);
            if(_chromeHeader!=null) _chromeHeader.gameObject.SetActive(!active);
            if(_chromeGuide!=null) _chromeGuide.gameObject.SetActive(!active);
            if(_feedback!=null) _feedback.gameObject.SetActive(!active);
            foreach(var button in new[]{_homeButton,_companionsButton})
                if(button!=null) button.gameObject.SetActive(!active);
        }
        private void Recenter() { if(_available) FocusRealm(_current); }
        private void RevealMap(MapDefinition map)
        {
            var node=GetNode(map);
            if(node==null || _worldScroll==null || _worldScroll.viewport==null) return;
            Vector2 offset=_worldScroll.content.anchoredPosition;
            Vector2 point=Vector2.Scale(node.Position,_worldScroll.content.localScale);
            Vector2 half=Vector2.Scale(((RectTransform)node.transform).rect.size*.5f,_worldScroll.content.localScale)+Vector2.one*24;
            Vector2 size=_worldScroll.viewport.rect.size;
            for(int axis=0;axis<2;axis++)
            {
                float low=point[axis]-half[axis]+offset[axis], high=point[axis]+half[axis]+offset[axis];
                if(high>size[axis]) offset[axis]-=high-size[axis];
                else if(low<0) offset[axis]-=low;
            }
            SetCameraOffset(offset);
        }
        private void CenterCamera(Vector2 point)
        { if(_worldScroll!=null && _worldScroll.viewport!=null)
            SetCameraOffset(_worldScroll.viewport.rect.size*.5f-Vector2.Scale(point,_worldScroll.content.localScale)); }
        private void SetCameraOffset(Vector2 offset)
        {
            if(_worldScroll==null || _worldScroll.content==null || _worldScroll.viewport==null) return;
            _worldScroll.StopMovement();
            Vector2 range=Vector2.Max(Vector2.zero,Vector2.Scale(_worldScroll.content.rect.size,_worldScroll.content.localScale)-_worldScroll.viewport.rect.size);
            _worldScroll.content.anchoredPosition=new Vector2(Mathf.Clamp(offset.x,-range.x,0),Mathf.Clamp(offset.y,-range.y,0));
        }

        private void Update()
        {
            if (_avatarPortrait == null) return;
            _avatarTime += Time.unscaledDeltaTime;
            float wave = Mathf.Sin(_avatarTime * (_walking ? 11f : 2.3f));
            _avatarPortrait.rectTransform.anchoredPosition = new Vector2(0f, 65f + wave * (_walking ? 5f : 1.6f));
            _avatarPortrait.rectTransform.localRotation = Quaternion.Euler(0f, 0f, wave * (_walking ? 4f : 0.5f));
        }

        private Button Neighbor(int origin,Vector2 direction)
        {
            Button best=null; float score=float.PositiveInfinity;
            foreach(var node in _nodes)
            {
                if(node==null || node==_nodes[origin]) continue;
                Vector2 delta=node.Position-_nodes[origin].Position;
                float forward=Vector2.Dot(delta,direction);
                if(forward<=1) continue;
                float lateral=Mathf.Abs(Vector2.Dot(delta,new Vector2(-direction.y,direction.x)));
                float candidate=delta.magnitude+lateral*2.5f;
                if(candidate<score) { score=candidate; best=node.Button; }
            }
            return best;
        }
        private void ConfigureNavigation()
        {
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (_nodes[i] == null || _nodes[i].Button == null) continue;
                Navigation nav = _nodes[i].Button.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp=Neighbor(i,Vector2.up) ?? _recenterButton;
                nav.selectOnDown=Neighbor(i,Vector2.down) ?? _enterButton;
                nav.selectOnLeft=Neighbor(i,Vector2.left) ?? _homeButton;
                nav.selectOnRight=Neighbor(i,Vector2.right) ?? _companionsButton;
                _nodes[i].Button.navigation = nav;
            }
            Button first = _nodes.Length > 0 && _nodes[0] != null ? _nodes[0].Button : null;
            Button last = _nodes.Length > 0 && _nodes[_nodes.Length - 1] != null ? _nodes[_nodes.Length - 1].Button : first;
            if(_recenterButton!=null)
            {
                Navigation recenter=_recenterButton.navigation;
                recenter.mode=Navigation.Mode.Explicit;
                recenter.selectOnDown=first; recenter.selectOnUp=last;
                recenter.selectOnLeft=_homeButton; recenter.selectOnRight=_companionsButton;
                _recenterButton.navigation=recenter;
            }
            Button[] footer = { _homeButton, _enterButton, _companionsButton };
            for (int i = 0; i < footer.Length; i++)
            {
                if (footer[i] == null) continue;
                Navigation nav = footer[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = last;
                nav.selectOnDown = first;
                nav.selectOnLeft = footer[(i + footer.Length - 1) % footer.Length];
                nav.selectOnRight = footer[(i + 1) % footer.Length];
                footer[i].navigation = nav;
            }
            ConfigureGildedNavigation();
        }
    }
}
