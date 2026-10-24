using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Display-only currency and a head crop of the retained adventurer artwork.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CelestialHeader : MonoBehaviour
    {
        [SerializeField] private Image _avatarSource;
        [SerializeField] private Sprite _fallbackAvatar;
        [SerializeField] private Sprite _wayfarerAvatar;
        [SerializeField] private RawImage _avatar;
        [SerializeField] private Text _coinBalance, _crystalBalance;
        [SerializeField] private Button _settingsButton, _avatarButton;
        [SerializeField] private HomeScreen _home;
        [SerializeField] private MonsterCodexView _codex;
        [SerializeField] private bool _ownsSettingsAction;
        private Sprite _lastAvatar;
        private void OnEnable() { Bind(); RefreshAvatar(); RefreshBalances(); }
        private void OnDisable() => Unbind();
        private void Bind()
        {
            Unbind();
            if (_ownsSettingsAction && _settingsButton != null) _settingsButton.onClick.AddListener(OpenSettings);
            if (_ownsSettingsAction && _avatarButton != null) _avatarButton.onClick.AddListener(EditAdventurer);
        }
        private void Unbind()
        {
            if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OpenSettings);
            if (_avatarButton != null) _avatarButton.onClick.RemoveListener(EditAdventurer);
        }
        private void EditAdventurer() { if (_codex != null && _codex.IsOpen) _codex.Close(); _home?.EditParty(); }
        private void OpenSettings()
        {
            if (_home == null) return;
            // Home remains the authority for settings modal arbitration.
            if (_codex != null && _codex.IsOpen) _codex.Close();
            _home.GetComponent<AevarethSettingsPanel>()?.Open();
        }
        private void LateUpdate()
        {
            Sprite source = ResolveAvatar();
            if (source != _lastAvatar) RefreshAvatar();
        }
        private Sprite ResolveAvatar()
        {
            if (_avatarSource != null && _avatarSource.sprite != null) return _avatarSource.sprite;
            if (_wayfarerAvatar != null && Aevareth.Core.AppRoot.Instance != null && Aevareth.Core.AppRoot.Instance.Profile.CharacterId == "wayfarer") return _wayfarerAvatar;
            return _fallbackAvatar;
        }
        private void OnRectTransformDimensionsChange() => FitAvatar();
        private void FitAvatar()
        {
            if (_avatarButton == null) return;
            float size = ((RectTransform)transform).rect.height * .75f;
            var rect = (RectTransform)_avatarButton.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.085f, .525f);
            rect.pivot = Vector2.one * .5f; rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * size;
        }
        public void RefreshBalances()
        {
            if (_coinBalance != null) _coinBalance.text = "0";
            if (_crystalBalance != null) _crystalBalance.text = "0";
        }
        public void RefreshAvatar()
        {
            if (_avatar == null) return;
            FitAvatar();
            Sprite sprite = ResolveAvatar();
            _lastAvatar = sprite; _avatar.enabled = sprite != null;
            if (sprite == null) return;
            _avatar.texture = sprite.texture;
            // These are the two existing full-body identity paintings. Crop their heads,
            // rather than scaling a whole adventurer into a tiny circular thumbnail.
            bool wayfarer = sprite.name.ToLowerInvariant().Contains("wayfarer");
            Rect crop = wayfarer ? new Rect(.465f, .793f, .305f, .2033f) : new Rect(.350f, .793f, .305f, .2033f);
            Rect rect = sprite.rect;
            _avatar.uvRect = new Rect((rect.x + crop.x * rect.width) / sprite.texture.width,
                (rect.y + crop.y * rect.height) / sprite.texture.height,
                crop.width * rect.width / sprite.texture.width, crop.height * rect.height / sprite.texture.height);
        }
    }
}
