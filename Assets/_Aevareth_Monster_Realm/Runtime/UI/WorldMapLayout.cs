using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Places map panels in the shared safe-area portrait frame's design coordinates.</summary>
    [ExecuteAlways]
    public sealed class WorldMapLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform _header;
        [SerializeField] private RectTransform _profileHud;
        [SerializeField] private RectTransform _brand;
        [SerializeField] private RectTransform _navigation;
        [SerializeField] private RectTransform _journeyCaption;
        [SerializeField] private RectTransform _routeViewport;
        [SerializeField] private RectTransform _poolPanel;
        [SerializeField] private RectTransform _homeButton;
        [SerializeField] private RectTransform _feedbackLabel;
        [SerializeField] private RectTransform _modalRoot;
        [SerializeField] private RectTransform _modalPanel;

        private void OnEnable() => ApplyLayout();

        public void ApplyLayout()
        {
            Place(_profileHud, 540f, 1860f, 1040f, 108f);
            Place(_brand, 540f, 1686f, 920f, 236f);
            Place(_header, 540f, 1520f, 1020f, 88f);
            Place(_routeViewport, 540f, 875.5f, 1080f, 1181f);
            Place(_navigation, 540f, 95f, 1040f, 150f);
            Place(_journeyCaption, 540f, 230f, 940f, 90f);
            if (_navigation == null) Place(_homeButton, 170f, 65f, 280f, 84f);
            if (_journeyCaption == null) Place(_feedbackLabel, 700f, 65f, 680f, 84f);
            if (_modalRoot != null)
            {
                _modalRoot.anchorMin = Vector2.zero;
                _modalRoot.anchorMax = Vector2.one;
                _modalRoot.offsetMin = _modalRoot.offsetMax = Vector2.zero;
            }
            Place(_modalPanel, 540f, 500f, 980f, 600f);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
