using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shared, presentation-only creature card. Its parent owns placement and actions.</summary>
    [ExecuteAlways]
    public sealed partial class MonsterCardPanel : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _portrait, _elementGlyph, _sigilGlyph;
        [SerializeField] private Image _typeGlyph, _typeSigilGlyph;
        [SerializeField] private Sprite[] _typeIcons = Array.Empty<Sprite>();
        [SerializeField] private Text _name, _elementLabel, _condition, _healthLabel;
        [SerializeField] private CelestialPanelGraphic _shell, _sigil;
        [SerializeField] private GameObject _selected, _focus, _healthRoot;
        [SerializeField] private RectTransform _healthFill;
        [SerializeField] private Sprite[] _elementSprites = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _sprites = Array.Empty<Sprite>();
        [SerializeField] private Rect[] _visibleRects = Array.Empty<Rect>();
        private MapElement _element;
        private RectTransform _rect;
        private bool _codexLibraryCard;
        private bool _homeCollectionCard;

        /// <summary>Opt-in for the classic Codex list, without enlarging unrelated shop or Home cards.</summary>
        public void SetCodexLibraryCard(bool enabled)
        {
            _codexLibraryCard = enabled;
            FitPortrait();
        }

        /// <summary>Opt-in for Home's companion collection strip only; other Card-context callers keep the standard fit.</summary>
        public void SetHomeCollectionCard(bool enabled)
        {
            _homeCollectionCard = enabled;
            FitPortrait();
        }
        public Image Portrait => _portrait;
        public Button Button => _button;
        public MapElement Element => _element;

        public void Show(MonsterDefinition monster, int level, bool discovered, bool selected, string condition = null, int stage = 0)
        {
            bool visible = discovered && monster != null;
            _gildedDiscovered=visible;
            _element = monster != null ? monster.Element : MapElement.Grass;
            _name.text = visible ? monster.DisplayName : _gilded ? "???" : "Unknown creature";
            _elementLabel.text = _gilded && !visible ? "???" : monster != null ? Elements.DisplayName(_element) : "Undiscovered";
            _condition.text = visible ? condition ?? string.Empty : "UNDISCOVERED";
            _condition.gameObject.SetActive(!string.IsNullOrEmpty(_condition.text));
            _shell.Element = _sigil.Element = _element;
            int index = (int)_element;
            Sprite glyph = index >= 0 && index < _elementSprites.Length ? _elementSprites[index] : null;
            _elementGlyph.sprite = _sigilGlyph.sprite = glyph;
            _elementGlyph.enabled = _sigilGlyph.enabled = glyph != null;
            int type = visible ? (int)monster.Type : -1;
            Sprite typeIcon = type >= 0 && type < _typeIcons.Length ? _typeIcons[type] : null;
            if (_typeGlyph != null) { _typeGlyph.sprite = typeIcon; _typeGlyph.enabled = typeIcon != null; }
            if (_typeSigilGlyph != null) { _typeSigilGlyph.sprite = typeIcon; _typeSigilGlyph.enabled = typeIcon != null; }
            Color accent = MapElementGraphic.ElementColor(_element);
            _elementGlyph.color = accent;
            accent.a = visible ? .48f : .16f; _sigilGlyph.color = accent;
            _portrait.sprite = monster != null ? (visible ? monster.GetFrontForStage(monster.ResolveCompanionEvolutionStage(Mathf.Max(1, level), stage)) : monster.Front) : null;
            _portrait.color = visible ? Color.white : Color.black;
            _portrait.enabled = _portrait.sprite != null;
            if (_gilded) RefreshGildedVisibility();
            SetSelected(selected && visible);
            HideHealth();
            FitPortrait();
        }

        public void SetHealth(int current, int maximum, string eta = null)
        {
            maximum = Mathf.Max(1, maximum);
            current = Mathf.Clamp(current, 0, maximum);
            _healthLabel.text = current + " / " + maximum + " HP" + (_gilded || string.IsNullOrEmpty(eta) ? string.Empty : "  ·  " + eta);
            _healthFill.anchorMax = new Vector2(current / (float)maximum, 1);
            _healthRoot.SetActive(true);
            FitPortrait();
        }
        public void HideHealth()
        {
            if (_healthRoot == null || !_healthRoot.activeSelf) return;
            _healthRoot.SetActive(false); FitPortrait();
        }
        public void SetSelected(bool selected) { if (_selected != null) _selected.SetActive(selected); }

        public void FitPortrait()
        {
            if (_rect == null) _rect = (RectTransform)transform;
            Vector2 size = _rect.rect.size;
            if (_gilded) { FitGilded(size); return; }
            FitTypography(size);
            if (_portrait == null || _portrait.sprite == null) return;
            Rect visible = new Rect(0, 0, 1, 1);
            for (int i = 0; i < _sprites.Length && i < _visibleRects.Length; i++)
                if (_sprites[i] == _portrait.sprite) { visible = _visibleRects[i]; break; }
            float ground = _healthRoot != null && _healthRoot.activeSelf ? .39f : .23f;
            if (_codexLibraryCard && (_healthRoot == null || !_healthRoot.activeSelf))
                MonsterSilhouetteLayout.FitHeroTinted(_portrait, _portrait.sprite, visible,
                    new Vector2(size.x * .56f, size.y * ground),
                    new Vector2(size.x * .90f, size.y * (.97f - ground)),
                    _gildedDiscovered ? Color.white : Color.black, MonsterSizeContext.Card);
            else
                MonsterSilhouetteLayout.FitTinted(_portrait, _portrait.sprite, visible,
                    new Vector2(size.x * .60f, size.y * ground),
                    new Vector2(size.x * (_homeCollectionCard ? .80f : .73f), size.y * (.97f - ground)),
                    _gildedDiscovered ? Color.white : Color.black, MonsterSizeContext.Card);
        }

        private void FitTypography(Vector2 size)
        {
            if (_name == null || _elementLabel == null || _elementGlyph == null || size.x <= 0 || size.y <= 0) return;
            int titleSize = Mathf.Clamp(Mathf.RoundToInt(30 + (size.x - 620) * (8f / 340f)), 24, 40);
            int elementSize = Mathf.Clamp(titleSize - 8, 20, 28);
            float inset = Mathf.Clamp(size.x * .035f, 16, 32);
            float elementWidth = Mathf.Clamp(size.x * .22f, 126, 180);
            float glyphSize = Mathf.Clamp(size.x * .05f, 26, 42);
            float elementRight = size.x - inset;
            float elementLeft = elementRight - elementWidth;
            float glyphRight = elementLeft - 8;
            float glyphLeft = glyphRight - glyphSize;
            float baseline = size.y * .12f;
            float nameWidth = Mathf.Max(1, glyphLeft - inset - 14);
            PlaceText(_name.rectTransform, inset + nameWidth * .5f, baseline, nameWidth, titleSize * 1.2f);
            PlaceText(_elementLabel.rectTransform, (elementLeft + elementRight) * .5f, baseline, elementWidth, elementSize * 1.25f);
            PlaceText(_elementGlyph.rectTransform, (glyphLeft + glyphRight) * .5f, baseline, glyphSize, glyphSize);
            _name.fontSize = _name.resizeTextMaxSize = titleSize;
            _name.resizeTextMinSize = Mathf.Max(17, Mathf.CeilToInt(titleSize * .67f));
            _elementLabel.fontSize = _elementLabel.resizeTextMaxSize = elementSize;
            _elementLabel.resizeTextMinSize = Mathf.Min(18, elementSize);
            _name.horizontalOverflow = _elementLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            _name.verticalOverflow = _elementLabel.verticalOverflow = VerticalWrapMode.Truncate;
        }
        private static void PlaceText(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero; rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
        }
        public void OnSelect(BaseEventData eventData) { if (_focus != null) _focus.SetActive(true); }
        public void OnDeselect(BaseEventData eventData) { if (_focus != null) _focus.SetActive(false); }
        private void OnEnable() { if (_gilded) RefreshGildedVisibility(); FitPortrait(); }
        private void OnDisable() { if (_focus != null) _focus.SetActive(false); }
        private void OnRectTransformDimensionsChange() => FitPortrait();
    }
}
