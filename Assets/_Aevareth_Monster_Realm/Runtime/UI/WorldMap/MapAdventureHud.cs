using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shows saved journey facts and connects the map's compact navigation.</summary>
    public sealed class MapAdventureHud : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Button _mapButton;
        [SerializeField] private Button _exploreButton;
        [SerializeField] private Button _monstersButton;
        [SerializeField] private Button _moreButton;
        [SerializeField] private Text _characterName;
        [SerializeField] private Text _coinCount;
        [SerializeField] private Text _completion;
        [SerializeField] private Image _profilePortrait;
        [SerializeField] private RawImage _headerEnvironment;
        [SerializeField] private Image _mapSelection;
        [SerializeField] private Image _exploreSelection;
        [SerializeField] private Text _mapLabel;
        [SerializeField] private Text _exploreLabel;
        [SerializeField] private Image[] _mapIconImages;
        [SerializeField] private Image[] _exploreIconImages;

        private static readonly Color Selected = new Color(0.30f, 0.83f, 1f);
        private static readonly Color Ivory = new Color(0.94f, 0.96f, 0.93f);
        private bool _bound;

        private void OnEnable() => Bind();

        private void OnDisable()
        {
            if (!_bound) return;
            if (_mapButton != null) _mapButton.onClick.RemoveListener(OpenMap);
            if (_exploreButton != null) _exploreButton.onClick.RemoveListener(OpenField);
            if (_monstersButton != null) _monstersButton.onClick.RemoveListener(OpenMonsters);
            if (_moreButton != null) _moreButton.onClick.RemoveListener(OpenDetails);
            _bound = false;
        }

        private void Update()
        {
            bool interactable = CanNavigate();
            SetInteractable(_mapButton, interactable);
            SetInteractable(_exploreButton, interactable);
            SetInteractable(_monstersButton, interactable);
            SetInteractable(_moreButton, interactable);
        }

        public void Refresh(MapDefinition map, string characterName, int coins, int completed, int total, Sprite avatarSprite)
        {
            if (_headerEnvironment != null)
            {
                Texture texture = map != null && map.MapArt != null ? map.MapArt.texture : null;
                _headerEnvironment.texture = texture;
                _headerEnvironment.enabled = texture != null;
                if (texture != null)
                {
                    Rect bounds = _headerEnvironment.rectTransform.rect;
                    float fullHeight = bounds.width * texture.height / Mathf.Max(1f, texture.width);
                    float visibleHeight = Mathf.Clamp01(bounds.height / Mathf.Max(1f, fullHeight));
                    _headerEnvironment.uvRect = new Rect(0f, 1f - visibleHeight, 1f, visibleHeight);
                }
            }
            if (_characterName != null)
                _characterName.text = string.IsNullOrWhiteSpace(characterName) ? "Adventurer" : characterName;
            if (_coinCount != null) _coinCount.text = Mathf.Max(0, coins).ToString("N0");
            if (_completion != null) _completion.text = Mathf.Max(0, completed) + "/" + Mathf.Max(0, total);
            if (_profilePortrait != null)
            {
                _profilePortrait.sprite = avatarSprite;
                _profilePortrait.enabled = avatarSprite != null;
            }
            if (Application.isPlaying) Bind();
        }

        public void SetExplorationActive(bool active)
        {
            if (_mapSelection != null) _mapSelection.enabled = !active;
            if (_exploreSelection != null) _exploreSelection.enabled = active;
            if (_mapLabel != null) _mapLabel.color = active ? Ivory : Selected;
            if (_exploreLabel != null) _exploreLabel.color = active ? Selected : Ivory;
            Tint(_mapIconImages, active ? Ivory : Selected);
            Tint(_exploreIconImages, active ? Selected : Ivory);
        }

        private void Bind()
        {
            if (_bound || _owner == null) return;
            if (_mapButton != null) _mapButton.onClick.AddListener(OpenMap);
            if (_exploreButton != null) _exploreButton.onClick.AddListener(OpenField);
            if (_monstersButton != null) _monstersButton.onClick.AddListener(OpenMonsters);
            if (_moreButton != null) _moreButton.onClick.AddListener(OpenDetails);
            _bound = true;
        }

        private bool CanNavigate() => _owner != null && _owner.isActiveAndEnabled &&
            !_owner.IsTravelling && !_owner.IsLoading && !_owner.IsModalOpen;
        private void OpenMap() { if (CanNavigate()) _owner.ShowWorldMap(); }
        private void OpenField() { if (CanNavigate()) _owner.OpenField(); }
        private void OpenMonsters() { if (CanNavigate()) _owner.OpenCompanions(); }
        private void OpenDetails() { if (CanNavigate()) _owner.ShowMapDetails(); }

        private static void SetInteractable(Button button, bool value)
        {
            if (button != null && button.interactable != value) button.interactable = value;
        }

        private static void Tint(Image[] images, Color color)
        {
            if (images == null) return;
            foreach (Image image in images) if (image != null) image.color = color;
        }
    }
}
