using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Displays a monster's identity and health using the authored shared panel.</summary>
    [DisallowMultipleComponent]
    public sealed class MonsterHealthPanel : MonoBehaviour
    {
        [SerializeField] private Text _name, _level, _health;
        [SerializeField] private Image _fill, _elementIcon, _typeIcon;
        [SerializeField] private Sprite[] _elements = System.Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _typeIcons = System.Array.Empty<Sprite>();
        [SerializeField, Min(0f)] private float _iconGap = 6f;
        [SerializeField, Range(.1f, 1f)] private float _iconHeightFraction = .9f;
        private string _lastName;
        private Vector2 _lastNameSize;
        private float _lastPixelsPerUnit;

        public Text NameLabel => _name;
        public Text LevelLabel => _level;
        public Text HealthLabel => _health;
        public Image HealthFill => _fill;
        public Image ElementIcon => _elementIcon;
        public Image TypeIcon => _typeIcon;

        public void Bind(MonsterDefinition monster, int level, int current, int maximum)
        {
            SetIdentity(monster, level);
            SetHealth(current, maximum);
        }

        public void SetIdentity(MonsterDefinition monster, int level)
        {
            if (_name != null) _name.text = monster == null ? string.Empty :
                string.IsNullOrWhiteSpace(monster.DisplayName) ? monster.Id : monster.DisplayName;
            if (_level != null) _level.text = monster != null ? "Lv. " + level : string.Empty;
            if (_elementIcon != null)
            {
                int element = monster != null ? (int)monster.Element : -1;
                _elementIcon.sprite = element >= 0 && _elements != null && element < _elements.Length ? _elements[element] : null;
                _elementIcon.enabled = _elementIcon.sprite != null;
                if (monster != null) _elementIcon.color = MapElementGraphic.ElementColor(monster.Element);
            }
            if (_typeIcon != null)
            {
                int type = monster != null ? (int)monster.Type : -1;
                _typeIcon.sprite = type >= 0 && type < _typeIcons.Length ? _typeIcons[type] : null;
                _typeIcon.enabled = _typeIcon.sprite != null;
            }
            LayoutIcon();
        }

        public void SetHealth(int current, int maximum)
        {
            if (_health != null) _health.text = current + "/" + maximum + " HP";
            if (_fill != null) _fill.fillAmount = maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0f;
        }

        /// <summary>Repositions the element icon after its owner changes the panel's layout.</summary>
        public void ApplyLayout() => LayoutIcon();

        private void LateUpdate()
        {
            if (_name != null && (_lastName != _name.text || _lastNameSize != _name.rectTransform.rect.size ||
                                  !Mathf.Approximately(_lastPixelsPerUnit, _name.pixelsPerUnit))) LayoutIcon();
        }

        private void OnRectTransformDimensionsChange() => LayoutIcon();

        private void LayoutIcon()
        {
            if (_name == null || _elementIcon == null || _name.font == null) return;
            RectTransform textRect = _name.rectTransform;
            Rect rect = textRect.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            _lastName = _name.text;
            _lastNameSize = rect.size;
            var settings = _name.GetGenerationSettings(rect.size);
            _name.cachedTextGenerator.Populate(_name.text, settings);
            float pixelsPerUnit = Mathf.Max(.001f, _name.pixelsPerUnit);
            int usedSize = _name.resizeTextForBestFit ? _name.cachedTextGenerator.fontSizeUsedForBestFit : _name.fontSize;
            if (usedSize <= 0) usedSize = Mathf.Max(1, Mathf.RoundToInt(_name.fontSize * pixelsPerUnit));
            _lastPixelsPerUnit = pixelsPerUnit;
            settings.resizeTextForBestFit = false;
            // Best-fit returns a generated pixel size. Generation applies pixelsPerUnit
            // again, so convert it back to the label's font-size units before measuring.
            settings.fontSize = _name.resizeTextForBestFit
                ? Mathf.Max(1, Mathf.RoundToInt(usedSize / pixelsPerUnit))
                : _name.fontSize;
            float width = Mathf.Min(rect.width, _name.cachedTextGeneratorForLayout.GetPreferredWidth(_name.text, settings) / pixelsPerUnit);
            float labelSize = _name.resizeTextForBestFit ? usedSize / pixelsPerUnit : _name.fontSize;
            float size = Mathf.Min(rect.height, labelSize) * _iconHeightFraction;
            RectTransform icon = _elementIcon.rectTransform;
            icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(.5f, .5f);
            icon.anchoredPosition = new Vector2(-width * .5f - _iconGap - size * .5f, 0f);
            icon.sizeDelta = new Vector2(size, size);
            if (_typeIcon != null)
            {
                RectTransform typeIcon = _typeIcon.rectTransform;
                typeIcon.anchorMin = typeIcon.anchorMax = typeIcon.pivot = new Vector2(.5f, .5f);
                typeIcon.anchoredPosition = icon.anchoredPosition + Vector2.left * (size + _iconGap);
                typeIcon.sizeDelta = new Vector2(size, size);
            }
        }
    }
}
