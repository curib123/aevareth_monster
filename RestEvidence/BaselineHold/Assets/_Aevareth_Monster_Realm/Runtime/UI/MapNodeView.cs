using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Presents one authored map location while the map screen owns route position and progress.</summary>
    public sealed class MapNodeView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _badge;
        [SerializeField] private Image _halo;
        [SerializeField] private Image _labelPlate;
        [SerializeField] private Image _rim;
        [SerializeField] private Image _gloss;
        [SerializeField] private Image _statusBadge;
        [SerializeField] private MapElementGraphic _elementEmblem;
        [SerializeField] private Text _title;
        [SerializeField] private Text _kind;
        [SerializeField] private Text _state;
        [SerializeField] private Text _glyph;

        private static readonly Color Gold = new Color(1f, 0.85f, 0.49f);
        private static readonly Color CurrentColor = new Color(0.28f, 0.94f, 1f);
        private static readonly Color Ink = new Color(0.025f, 0.07f, 0.12f, 0.96f);

        private WorldMapScreen _owner;
        private MapNodeDefinition _node;
        private Button _listeningButton;
        private RectTransform _haloRect;
        private Vector3 _haloBaseScale = Vector3.one;
        private Color _haloColor;
        private bool _isCurrent;
        private bool _pulsing;
        private float _pulseTime;

        private void OnEnable()
        {
            CacheHalo();
            _pulseTime = 0f;
            BindButton();
        }

        private void OnDisable()
        {
            UnbindButton();
            RestoreHalo();
        }

        public void Configure(WorldMapScreen owner, MapDefinition map, MapNodeDefinition node,
            bool unlocked, bool completed, bool current)
        {
            _owner = owner;
            _node = node;
            _isCurrent = node != null && unlocked && current;
            _pulsing = _isCurrent;
            CacheHalo();
            RestoreHalo();
            _pulseTime = 0f;

            bool boss = node != null && node.Trigger == NodeTrigger.Boss;
            Vector2 markerSize = boss ? new Vector2(98f, 36f) : new Vector2(90f, 32f);
            bool story = node == null || node.IsStory;
            Vector2 labelPosition = new Vector2(0f, story ? -52f : 104f);
            Vector2 labelSize = story ? new Vector2(400f, 58f) : new Vector2(340f, 48f);

            if (_labelPlate != null)
            {
                Place(_labelPlate.rectTransform, labelPosition, labelSize);
                _labelPlate.color = Ink;
                _labelPlate.raycastTarget = false;
            }

            if (_button != null)
            {
                _button.gameObject.name = "MapNode_" + (node != null ? node.Id : "Unavailable");
                // The authored template can separate this generous touch target from the small landing ring.
                Place((RectTransform)_button.transform, Vector2.zero, new Vector2(140f, 110f));
                _button.interactable = CanInteract();
                if (_badge != null) _button.targetGraphic = _badge;
            }
            if (_badge != null)
            {
                _badge.color = !unlocked ? new Color(0.67f, 0.50f, 0.28f)
                    : boss ? new Color(0.91f, 0.57f, 0.23f) : new Color(0.96f, 0.73f, 0.35f);
                _badge.preserveAspect = false;
                _badge.raycastTarget = true;
                Place(_badge.rectTransform, Vector2.zero, markerSize - new Vector2(10f, 9f));
            }
            if (_rim != null)
            {
                Place(_rim.rectTransform, Vector2.zero, markerSize);
                _rim.preserveAspect = false;
                _rim.color = _isCurrent ? new Color(0.80f, 1f, 1f) : new Color(1f, 0.95f, 0.76f);
            }
            if (_gloss != null)
            {
                _gloss.raycastTarget = false;
                _gloss.preserveAspect = false;
                _gloss.color = new Color(1f, 0.98f, 0.84f, unlocked ? 0.40f : 0.21f);
                Place(_gloss.rectTransform, new Vector2(-5f, 4f), new Vector2(52f, 6f));
            }

            SetLabel(_title, GetNumberedTitle(map, node), labelPosition,
                labelSize - new Vector2(20f, 8f), TextAnchor.MiddleCenter,
                unlocked ? new Color(1f, 0.98f, 0.91f) : new Color(0.86f, 0.89f, 0.91f));
            if (_title != null)
            {
                _title.fontSize = story ? 32 : 28;
                _title.resizeTextForBestFit = true;
                _title.resizeTextMinSize = story ? 28 : 24;
                _title.resizeTextMaxSize = story ? 32 : 28;
                _title.horizontalOverflow = HorizontalWrapMode.Wrap;
                _title.verticalOverflow = VerticalWrapMode.Truncate;
            }
            SetLabel(_kind, string.Empty, new Vector2(0f, -65f),
                new Vector2(280f, 24f), TextAnchor.MiddleCenter, Gold);
            if (_kind != null)
            {
                _kind.enabled = false;
                _kind.fontSize = 17;
            }
            if (_state != null) _state.enabled = false;
            if (_glyph != null) _glyph.enabled = false;

            bool showStatus = node != null && (!unlocked || boss || (completed && !current));
            Vector2 statusPosition = !unlocked || boss ? new Vector2(0f, 45f) : new Vector2(43f, 4f);
            float statusSize = !unlocked ? 44f : boss ? 36f : 26f;
            if (_statusBadge != null)
            {
                _statusBadge.enabled = showStatus;
                _statusBadge.raycastTarget = false;
                _statusBadge.color = Ink;
                Place(_statusBadge.rectTransform, statusPosition, Vector2.one * statusSize);
            }
            if (_elementEmblem != null)
            {
                _elementEmblem.Element = map != null ? map.Element : MapElement.Grass;
                _elementEmblem.Symbol = !unlocked ? MapNodeSymbol.Lock
                    : completed && !current ? MapNodeSymbol.Star : boss ? MapNodeSymbol.Crown : MapNodeSymbol.Star;
                _elementEmblem.enabled = showStatus;
                _elementEmblem.color = !unlocked ? new Color(0.94f, 0.97f, 1f) : Gold;
                _elementEmblem.raycastTarget = false;
                bool insideStatus = _statusBadge != null && _elementEmblem.transform.parent == _statusBadge.transform;
                Place(_elementEmblem.rectTransform, insideStatus ? Vector2.zero : statusPosition,
                    Vector2.one * (!unlocked ? 24f : boss ? 24f : 17f));
            }

            if (_halo != null)
            {
                _halo.raycastTarget = false;
                _halo.preserveAspect = false;
                _haloColor = CurrentColor;
                _haloColor.a = 0.42f;
                _halo.color = _haloColor;
                Place(_halo.rectTransform, Vector2.zero, new Vector2(136f, 48f));
                _halo.enabled = _isCurrent;
            }
            if (isActiveAndEnabled) BindButton();
        }

        private void Update()
        {
            if (_button != null && _button.interactable != CanInteract()) _button.interactable = CanInteract();
            if (!_pulsing || _halo == null || _haloRect == null) return;
            _pulseTime += Time.unscaledDeltaTime;
            float pulse = Mathf.Sin(_pulseTime * 2.4f);
            Color color = _haloColor;
            color.a *= 0.85f + pulse * 0.15f;
            _halo.color = color;
            _haloRect.localScale = _haloBaseScale * (1f + pulse * 0.035f);
        }

        private void CacheHalo()
        {
            RectTransform halo = _halo != null ? _halo.rectTransform : null;
            if (_haloRect == halo) return;
            RestoreHalo();
            _haloRect = halo;
            if (_haloRect != null) _haloBaseScale = _haloRect.localScale;
        }

        private void RestoreHalo()
        {
            if (_haloRect != null) _haloRect.localScale = _haloBaseScale;
            if (_halo != null) _halo.color = _haloColor;
        }

        private void BindButton()
        {
            if (_listeningButton == _button) return;
            UnbindButton();
            _listeningButton = _button;
            if (_listeningButton != null) _listeningButton.onClick.AddListener(VisitNode);
        }

        private void UnbindButton()
        {
            if (_listeningButton != null) _listeningButton.onClick.RemoveListener(VisitNode);
            _listeningButton = null;
        }

        private void VisitNode()
        {
            if (CanInteract()) _owner.VisitNode(_node.Id);
        }

        private bool CanInteract() => _owner != null && _owner.isActiveAndEnabled && _node != null && !_owner.IsTravelling &&
            !_owner.IsLoading && !_owner.IsModalOpen;

        private static void SetLabel(Text label, string text, Vector2 position, Vector2 size,
            TextAnchor alignment, Color color)
        {
            if (label == null) return;
            label.text = text;
            label.alignment = alignment;
            label.color = color;
            label.raycastTarget = false;
            Place(label.rectTransform, position, size);
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static string GetNumberedTitle(MapDefinition map, MapNodeDefinition node)
        {
            if (node == null) return string.Empty;
            if (!node.IsStory || map == null || map.Nodes == null) return node.Title;
            int number = 0;
            foreach (MapNodeDefinition candidate in map.Nodes)
            {
                if (candidate == null || !candidate.IsStory) continue;
                number++;
                if (candidate == node) return number + ". " + node.Title;
            }
            return node.Title;
        }
    }
}
