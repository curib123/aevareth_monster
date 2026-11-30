using Aevareth.Core.Advertising;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed class AdBannerSlot : MonoBehaviour
    {
        [SerializeField] private CommerceHost _host;
        [SerializeField] private RectTransform _container;
        [SerializeField] private Text _mockLabel;
        [SerializeField, Min(90)] private float _maximumBannerDp = 90;
        public float ReservedPixels { get; private set; }
        public RectTransform Container => _container;
        public static bool FitsSafeScreen(Rect safe, Vector2 screen, float density)
        { return safe.yMin <= 1 && safe.xMin <= (screen.x - 320 * density) / 2 && safe.xMax >= (screen.x + 320 * density) / 2 &&
            screen.x >= 320 * density && safe.yMax >= 90 * density + 16 && screen.y >= (90 * density + 16) * 3; }
        private void LateUpdate()
        {
            var ads = AdvertisingService.Instance;
            float density = Screen.dpi > 0 ? Mathf.Max(1, Screen.dpi / 160f) : 3;
            bool menu = _host != null && (_host.PageName == "Shop" || _host.PageName == "Inventory") && !_host.AdDetailOpen;
            bool safe = FitsSafeScreen(Screen.safeArea, new Vector2(Screen.width, Screen.height), density);
            bool reserve = ads != null && ads.PresentBanner(this, menu && safe);
            float pixels = reserve ? _maximumBannerDp * density + 16 : 0;
            if (_container != null)
            {
                float scale = GetComponentInParent<Canvas>()?.scaleFactor ?? 1;
                _container.sizeDelta = new Vector2(0, pixels / Mathf.Max(.01f, scale));
                _container.gameObject.SetActive(reserve);
                if (_mockLabel != null) _mockLabel.gameObject.SetActive(reserve && ads.Controller.IsMock && ads.Banner.Visible);
            }
            if (Mathf.Abs(ReservedPixels - pixels) > .1f) { ReservedPixels = pixels; _host?.ApplyLayout(); }
        }
        private void OnDisable()
        { AdvertisingService.Instance?.HideBanner(this); ReservedPixels = 0; if (_container != null) _container.gameObject.SetActive(false); }
    }
}
