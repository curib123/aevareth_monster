using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A world can always receive focus, including while its entrance is locked.</summary>
    public sealed class WorldSelectionNodeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Button _button;
        [SerializeField] private RectTransform _visual;
        [SerializeField] private Image _ring;
        [SerializeField] private RawImage _terrain;
        [SerializeField] private Text _title;
        [SerializeField] private Text _status;
        [SerializeField] private Text _lock;
        [SerializeField] private bool _gilded;
        [SerializeField] private GameObject _gildedLock;
        [SerializeField] private Image _gildedElement, _gildedFace;
        private WorldSelectionView _owner;
        [SerializeField] private MapDefinition _map;
        private bool _hovered, _focused, _inspected;
        private Color _accent;
        private Color _elementAccent;
        private bool _locked;

        public Button Button => _button;
        public MapDefinition Map => _map;
        public Vector2 Position => ((RectTransform)transform).anchoredPosition;

        private void OnEnable() { if (_button != null) _button.onClick.AddListener(Choose); }
        private void OnDisable()
        {
            if (_button != null) _button.onClick.RemoveListener(Choose);
            _hovered = _focused = false;
            if (_visual != null) _visual.localScale = Vector3.one;
        }

        public void Configure(WorldSelectionView owner, MapDefinition map, string status, bool locked)
        {
            _owner = owner;
            _map = map;
            _locked = locked;
            if (_gilded) ApplyCompactMarker();
            _elementAccent = MapElementGraphic.ElementColor(map.Element);
            _accent = locked ? new Color(0.47f, 0.52f, 0.60f) : MapElementGraphic.ElementColor(map.Element);
            if (_button != null) _button.name = "WorldNode_" + map.Id;
            if (_title != null) _title.text = map.DisplayName;
            if (_status != null) { _status.text = status; _status.color = locked ? new Color(0.69f, 0.75f, 0.83f) : new Color(1f, 0.89f, 0.62f); }
            if (_lock != null) _lock.gameObject.SetActive(locked);
            if (_gildedLock != null) _gildedLock.SetActive(locked);
            if (_terrain != null)
            {
                Sprite art = map.MapArt;
                _terrain.texture = art != null ? art.texture : null;
                _terrain.color = locked ? Color.black : Color.white;
                // A square crop preserves the world artwork's proportions inside the island medallion.
                float fraction = art != null ? Mathf.Min(1f, art.rect.width / art.rect.height) : 1f;
                _terrain.uvRect = new Rect(0f, 0.46f - fraction * 0.5f, 1f, fraction);
            }
            RestoreAppearance();
            ApplyHighlight(true);
        }

        public void SetInspected(bool value) { _inspected = value; ApplyHighlight(!Application.isPlaying); }
        public void SetInteraction(bool available) { if (_button != null) _button.interactable = available; }
        public void OnPointerEnter(PointerEventData eventData)
        { _hovered=true; if(!eventData.dragging && eventData.delta.sqrMagnitude>.01f) Preview(); }
        public void OnPointerMove(PointerEventData eventData)
        { if(!eventData.dragging && eventData.delta.sqrMagnitude>.01f) Preview(); }
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; }
        public void OnSelect(BaseEventData eventData)
        { _focused=true; Preview(); if(!(eventData is PointerEventData) && _owner!=null) _owner.RevealFocusedRealm(_map); }
        public void SetUnlockProgress(float amount)
        {
            float light=Mathf.Clamp01(amount);
            if(_terrain!=null)_terrain.color=Color.Lerp(Color.black,Color.white,light);
            if(_gildedElement!=null)_gildedElement.color=Color.Lerp(Color.black,_elementAccent,light);
            if(_gildedFace!=null)_gildedFace.color=Color.Lerp(Color.black,new Color(.063f,.173f,.188f),light);
        }
        public void RestoreAppearance()
        { SetUnlockProgress(_locked?0:1); }

        private void ApplyCompactMarker()
        {
            ((RectTransform)transform).sizeDelta = new Vector2(400f, 456f);
            if (_visual != null)
            {
                _visual.anchorMin = _visual.anchorMax = new Vector2(.5f, .5f);
                _visual.anchoredPosition = Vector2.zero;
            }
            if (_ring != null) _ring.rectTransform.sizeDelta = new Vector2(128f, 128f);
            if (_gildedFace != null) _gildedFace.rectTransform.sizeDelta = new Vector2(118f, 118f);
            if (_gildedElement != null)
            {
                _gildedElement.rectTransform.offsetMin = Vector2.one * 27f;
                _gildedElement.rectTransform.offsetMax = Vector2.one * -27f;
            }
            if (_gildedLock != null) ((RectTransform)_gildedLock.transform).sizeDelta = new Vector2(46f, 46f);
            var plate = _title != null ? _title.transform.parent as RectTransform : null;
            if (plate != null) PortraitResponsiveLayout.Place(plate, 0f, -142f, 400f, 164f);
            if (_title != null)
            {
                _title.rectTransform.anchorMin = new Vector2(.035f, .035f);
                _title.rectTransform.anchorMax = new Vector2(.965f, .965f);
                _title.rectTransform.offsetMin = _title.rectTransform.offsetMax = Vector2.zero;
                _title.fontSize = _title.resizeTextMaxSize = 44;
                _title.resizeTextMinSize = 44;
                _title.resizeTextForBestFit = false;
                _title.horizontalOverflow = HorizontalWrapMode.Wrap;
                _title.verticalOverflow = VerticalWrapMode.Truncate;
                _title.alignment = TextAnchor.MiddleCenter;
            }
        }
        public void OnDeselect(BaseEventData eventData) { _focused = false; }

        private void Preview()
        {
            if (_owner != null) _owner.Inspect(_map);
            ApplyHighlight(!Application.isPlaying);
        }
        private void Choose() { if (_owner != null) _owner.Choose(_map); }
        private void Update() => ApplyHighlight(false);
        private void ApplyHighlight(bool immediate)
        {
            bool emphasized = _hovered || _focused || _inspected;
            if (_visual != null)
            {
                Vector3 scale = Vector3.one * (emphasized ? 1.055f : 1f);
                _visual.localScale = immediate ? scale : Vector3.Lerp(_visual.localScale, scale, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            }
            if (_ring != null) _ring.color = emphasized ? new Color(.86f, .69f, .36f) : _accent;
        }
    }
}
