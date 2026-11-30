using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Display-only currency and a head crop of the retained adventurer artwork.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CelestialHeader : MonoBehaviour
    {
        /// <summary>The Home header is the single design: every screen places its header here (941 x 1672 reference space), flush with the top edge.</summary>
        public static readonly Rect ReferencePlacement = new Rect(0f, 0f, 941f, 152f);
        /// <summary>Share of the header height the Coin and Crystal wallets fill on every screen, as on Home.</summary>
        public static readonly Vector2 SharedWalletBand = new Vector2(.22f, .83f);

        [SerializeField] private Image _avatarSource;
        [SerializeField] private Sprite _fallbackAvatar;
        [SerializeField] private Sprite _wayfarerAvatar;
        [SerializeField] private RawImage _avatar;
        [SerializeField] private Text _coinBalance, _crystalBalance;
        [SerializeField] private Button _settingsButton, _avatarButton;
        [SerializeField] private HomeScreen _home;
        [SerializeField] private MonsterCodexView _codex;
        [SerializeField] private bool _ownsSettingsAction;
        [SerializeField] private CommerceHost _commerceHost;
        [SerializeField] private Button _bagButton, _shopButton, _journalButton;
        [Tooltip("Vertical band, as a share of the header height, that the Coin and Crystal wallets fill. Defaults to the Home header's compact band; every screen shares it.")]
        [SerializeField] private Vector2 _walletBand = new Vector2(.22f, .83f);
        private int _lastCoinBalance = int.MinValue, _lastCrystalBalance = int.MinValue;
        private AevarethRollingNumber _coinRoll, _crystalRoll;
        private Sprite _lastAvatar;
        private void OnEnable()
        {
            _coinRoll.Reset();
            _crystalRoll.Reset();
            Bind();
            RefreshAvatar();
            RefreshBalances();
        }
        private void OnDisable() => Unbind();
        private void Bind()
        {
            Unbind();
            if ((_ownsSettingsAction || (_commerceHost != null && _home == null)) && _settingsButton != null) _settingsButton.onClick.AddListener(OpenSettings);
            if ((_ownsSettingsAction || _commerceHost != null) && _avatarButton != null) _avatarButton.onClick.AddListener(EditAdventurer);
            if (_commerceHost != null && _bagButton != null) _bagButton.onClick.AddListener(OpenInventory);
            if (_commerceHost != null && _shopButton != null) _shopButton.onClick.AddListener(OpenShop);
        }
        private void Unbind()
        {
            if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OpenSettings);
            if (_avatarButton != null) _avatarButton.onClick.RemoveListener(EditAdventurer);
            if (_bagButton != null) _bagButton.onClick.RemoveListener(OpenInventory);
            if (_shopButton != null) _shopButton.onClick.RemoveListener(OpenShop);
        }
        private void OpenInventory() => _commerceHost?.OpenInventory();
        private void OpenShop() => _commerceHost?.OpenShop();
        private void EditAdventurer() { if (_commerceHost != null) { _commerceHost.OpenIdentity(); return; } if (_codex != null && _codex.IsOpen) _codex.Close(); _home?.EditParty(); }
        private void OpenSettings()
        {
            if (_commerceHost != null) { _commerceHost.OpenSettings(); return; }
            if (_home == null) return;
            // Home remains the authority for settings modal arbitration.
            if (_codex != null && _codex.IsOpen) _codex.Close();
            _home.GetComponent<AevarethSettingsPanel>()?.Open();
        }
        private void LateUpdate()
        {
            Sprite source = ResolveAvatar();
            if (source != _lastAvatar) RefreshAvatar();
            int balance = Aevareth.Core.AppRoot.Instance != null ? Aevareth.Core.AppRoot.Instance.World.Progress.Coins : 0;
            int crystalBalance = Aevareth.Core.AppRoot.Instance != null ? Aevareth.Core.AppRoot.Instance.World.Progress.Crystals : 0;
            if (balance != _lastCoinBalance || crystalBalance != _lastCrystalBalance) RefreshBalances();
            else { _coinRoll.Show(_coinBalance, _lastCoinBalance); _crystalRoll.Show(_crystalBalance, _lastCrystalBalance); }
        }
        private Sprite ResolveAvatar()
        {
            if (_avatarSource != null && _avatarSource.sprite != null) return _avatarSource.sprite;
            if (_wayfarerAvatar != null && Aevareth.Core.AppRoot.Instance != null && Aevareth.Core.AppRoot.Instance.Profile.CharacterId == "wayfarer") return _wayfarerAvatar;
            return _fallbackAvatar;
        }
        private bool BagInHeader => _bagButton != null && _bagButton.gameObject.activeSelf && _bagButton.transform.parent == transform;
        private float ShopCenter => BagInHeader ? .81f : .80f;
        private void OnRectTransformDimensionsChange() => FitAvatar();
        private void FitAvatar()
        {
            if (_avatarButton == null) return;
            var header = (RectTransform)transform;
            float size = Mathf.Min(header.rect.width * .145f, header.rect.height * .84f);
            var rect = (RectTransform)_avatarButton.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.09f, .525f);
            rect.pivot = Vector2.one * .5f; rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * size;
            float avatarHalfWidth = size / (2f * Mathf.Max(1f, header.rect.width));
            if (_shopButton != null || _journalButton != null) size = Mathf.Min(size, header.rect.width * .105f);
            // A bag the scene has moved out of the header (Home keeps it in its action stack) is positioned by that scene.
            if (BagInHeader) FitAction(_bagButton, _shopButton != null || _journalButton != null ? .70f : .76f, size);
            FitAction(_shopButton != null ? _shopButton : _journalButton, ShopCenter, size);
            // The retained settings slot is only a positioning parent; the action itself
            // gets the same generous target as the avatar and bag on every screen.
            if (_settingsButton != null && _settingsButton.transform.parent != transform)
            {
                var slot = _settingsButton.transform.parent as RectTransform;
                if (slot != null)
                {
                    slot.anchorMin = slot.anchorMax = new Vector2(.92f, .525f);
                    slot.pivot = Vector2.one * .5f; slot.anchoredPosition = Vector2.zero;
                    slot.sizeDelta = Vector2.one * size;
                    PortraitResponsiveLayout.Stretch((RectTransform)_settingsButton.transform);
                }
            }
            else FitAction(_settingsButton, .92f, size);
            FitWallets(avatarHalfWidth, size);
        }

        /// <summary>
        /// Gives the Coin and Crystal wallets all the free space between the avatar and the first action
        /// button, at the avatar's full height, split evenly with a small gap.
        /// </summary>
        private void FitWallets(float avatarHalfWidth, float actionSize)
        {
            var header = (RectTransform)transform;
            float width = Mathf.Max(1f, header.rect.width);
            const float gap = .012f;
            float yMin = _walletBand.x, yMax = _walletBand.y;
            // Without the bag in the header the wallets take its space and end at the shop button.
            float firstActionCenter = BagInHeader ? (_shopButton != null || _journalButton != null ? .70f : .76f) : ShopCenter;
            float left = .09f + avatarHalfWidth + gap;
            float right = firstActionCenter - actionSize / (2f * width) - gap;
            if (right <= left) return;
            var coin = _coinBalance != null ? _coinBalance.transform.parent as RectTransform : null;
            var crystal = _crystalBalance != null ? _crystalBalance.transform.parent as RectTransform : null;
            float mid = coin != null && crystal != null ? (left + right) * .5f : right;
            if (coin != null) FitWallet(coin, left, crystal != null ? mid - gap * .5f : right, yMin, yMax);
            if (crystal != null) FitWallet(crystal, coin != null ? mid + gap * .5f : left, right, yMin, yMax);
        }

        private static void FitWallet(RectTransform wallet, float xMin, float xMax, float yMin, float yMax)
        {
            wallet.anchorMin = new Vector2(xMin, yMin);
            wallet.anchorMax = new Vector2(xMax, yMax);
            wallet.offsetMin = wallet.offsetMax = Vector2.zero;
        }
        private static void FitAction(Button button, float center, float size)
        {
            if (button == null) return;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(center, .525f);
            rect.pivot = Vector2.one * .5f; rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * size;
        }
        public void RefreshBalances()
        {
            _lastCoinBalance = Aevareth.Core.AppRoot.Instance != null ? Aevareth.Core.AppRoot.Instance.World.Progress.Coins : 0;
            _coinRoll.Show(_coinBalance, _lastCoinBalance);
            _lastCrystalBalance = Aevareth.Core.AppRoot.Instance != null ? Aevareth.Core.AppRoot.Instance.World.Progress.Crystals : 0;
            _crystalRoll.Show(_crystalBalance, _lastCrystalBalance);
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
