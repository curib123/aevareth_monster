using UnityEngine;
using UnityEngine.UI;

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
        private Vector2 _lastSize;
        private PortraitFrame _frame;

        private void OnEnable() => ApplyLayout();
        private void LateUpdate()
        {
            if (_frame == null) _frame = GetComponent<PortraitFrame>();
            var frame = _frame;
            if (frame != null && frame.Content != null && frame.Content.rect.size != _lastSize) ApplyLayout();
        }

        public void ApplyLayout()
        {
            if (_frame == null) _frame = GetComponent<PortraitFrame>();
            var frame = _frame;
            Vector2 size = frame != null && frame.Content != null ? frame.Content.rect.size : new Vector2(1080f, 1920f);
            if (size.x <= 0f || size.y <= 0f) return;
            float center = size.x * .5f;
            Place(_profileHud, center, size.y - 60f, size.x - 40f, 108f);
            Place(_brand, center, size.y - 234f, Mathf.Min(size.x - 160f, 1100f), 236f);
            Place(_header, center, size.y - 400f, size.x - 60f, 88f);
            float routeTop = size.y - 454f;
            Place(_routeViewport, center, (285f + routeTop) * .5f, size.x, routeTop - 285f);
            Place(_navigation, center, 95f, size.x - 40f, 150f);
            Place(_journeyCaption, center, 230f, size.x - 140f, 90f);
            if (_navigation == null) Place(_homeButton, 170f, 65f, 280f, 84f);
            if (_journeyCaption == null) Place(_feedbackLabel, 700f, 65f, 680f, 84f);
            if (_modalRoot != null)
            {
                _modalRoot.anchorMin = Vector2.zero;
                _modalRoot.anchorMax = Vector2.one;
                _modalRoot.offsetMin = _modalRoot.offsetMax = Vector2.zero;
            }
            Place(_modalPanel, center, Mathf.Clamp(size.y * .32f, 400f, size.y - 420f), 980f, 740f);
            if (_modalPanel != null)
            {
                Place(_modalPanel.Find("Dialogue Speaker Plaque") as RectTransform, 285f, 710f, 490f, 70f);
                Place(_modalPanel.Find("MapModalBody") as RectTransform, 490f, 510f, 860f, 250f);
                PlaceDialogButton("MapDialogueContinueButton", 255f);
                PlaceDialogButton("MapBattleButton", 255f);
                PlaceDialogButton("MapMaybeLaterButton", 100f);
            }
            if (_modalRoot != null)
            {
                Place(_modalRoot.Find("DialogueBackButton") as RectTransform, 92f, size.y - 92f, 152f, 152f);
                Place(_modalRoot.Find("Map Modal Portrait") as RectTransform, center, size.y * .60f,
                    Mathf.Min(size.x - 80f, 1200f), Mathf.Min(size.y * .72f, 1320f));
                Image backdrop = _modalRoot.Find("Adventure Dialogue Environment")?.GetComponent<Image>();
                if (backdrop != null && backdrop.sprite != null)
                {
                    float aspect = backdrop.sprite.rect.width / backdrop.sprite.rect.height;
                    float coverWidth = Mathf.Max(size.x, size.y * aspect);
                    Place(backdrop.rectTransform, center, size.y * .5f, coverWidth, coverWidth / aspect);
                    backdrop.preserveAspect = true;
                }
            }
            if (frame != null && frame.Content != null)
            {
                RectTransform collection = frame.Content.Find("CompanionCollectionModal/CompanionCollectionPanel") as RectTransform;
                PortraitResponsiveLayout.FitPanel(collection, new Rect(Vector2.zero, size), 1f, size - Vector2.one * 64f);
                PortraitResponsiveLayout.LayoutCollectionPanel(collection);
            }
            _lastSize = size;
        }

        private void PlaceDialogButton(string name, float y)
        {
            RectTransform button = _modalPanel.Find(name) as RectTransform;
            Place(button, 490f, y, 800f, 132f);
            if (button == null) return;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null) Place(label.rectTransform, 400f, 66f, 760f, 104f);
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
