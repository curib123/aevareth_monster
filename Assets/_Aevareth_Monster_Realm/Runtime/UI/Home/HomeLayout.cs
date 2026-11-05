using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fits the saved party and navigation controls into a portrait safe area.</summary>
    [ExecuteAlways, RequireComponent(typeof(Canvas))]
    public sealed class HomeLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform _background;
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private RectTransform _eyebrow;
        [SerializeField] private RectTransform _title;
        [SerializeField] private RectTransform _subtitle;
        [SerializeField] private RectTransform _partyPanel;
        [SerializeField] private RectTransform _characterPortrait;
        [SerializeField] private RectTransform _starterPortrait;
        [SerializeField] private RectTransform _characterName;
        [SerializeField] private RectTransform _starterName;
        [SerializeField] private RectTransform _bondLabel;
        [SerializeField] private RectTransform _editPartyButton;
        [SerializeField] private RectTransform _companionsButton;
        [SerializeField] private RectTransform _exploreButton;
        [SerializeField] private RectTransform _returnToTitleButton;
        [SerializeField] private RectTransform _errorLabel;
        [SerializeField] private RectTransform _collectionPanel;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private Vector2 _lastSize;
        private Vector2 _lastDisplay;
        private Rect _lastSafeArea;
        private bool _hasApplied;
        private Vector2 _lastBackgroundSize;
        private Image _coverImage;
        private Sprite _lastCoverSprite;

        private void OnEnable()
        {
            _hasApplied = false;
            ApplyLayout();
        }

        private void LateUpdate()
        {
            if (TryGetComponent<HomeHubScreen>(out _)) return;
            // SanctuaryScreen owns resize-aware farm layout. Avoid forcing its canvas every frame.
            if (TryGetComponent<SanctuaryScreen>(out _)) { ApplyBackgroundLayout(); return; }
            CacheCanvas();
            GetDisplayBounds(out Vector2 display, out Rect safeArea);
            if (_canvasRect != null && (!_hasApplied || _canvasRect.rect.size != _lastSize ||
                display != _lastDisplay || safeArea != _lastSafeArea ||
                (_coverImage != null && _coverImage.sprite != _lastCoverSprite)))
                ApplyLayout();
        }

        public void ApplyLayout()
        {
            if (TryGetComponent<HomeHubScreen>(out var hub)) { hub.ApplyLayout(); return; }
            if (TryGetComponent<SanctuaryScreen>(out var farm)) { farm.ApplyLayout(); return; }
            CacheCanvas();
            if (_canvasRect == null || _background == null || _safeArea == null)
                return;

            Vector2 canvasSize = _canvasRect.rect.size;
            GetDisplayBounds(out Vector2 display, out Rect safeArea);
            if (canvasSize.x <= 0 || canvasSize.y <= 0 || display.x <= 0 || display.y <= 0)
                return;

            PortraitResponsiveMetrics metrics = PortraitResponsiveLayout.Calculate(canvasSize, display, safeArea);
            PortraitResponsiveLayout.ApplyRoot(_safeArea, metrics);
            if (metrics.LogicalSize.x <= 0 || metrics.LogicalSize.y <= 0)
                return;

            ApplyBackgroundLayout();

            float width = metrics.LogicalSize.x;
            float height = metrics.LogicalSize.y;
            const float originX = 0f, originY = 0f, unit = 1f;
            float inset = 64f * unit;
            float contentWidth = width - inset * 2f;

            Place(_eyebrow, originX, originY, width * 0.5f,
                height - 110f * unit, contentWidth, 44f * unit);
            Place(_title, originX, originY, width * 0.5f,
                height - 225f * unit, contentWidth, 100f * unit);
            Place(_subtitle, originX, originY, width * 0.5f,
                height - 330f * unit, contentWidth - 48f * unit, 80f * unit);

            float panelBottom = 700f * unit;
            float panelTop = height - 430f * unit;
            float panelHeight = panelTop - panelBottom;
            float characterX = inset + contentWidth * 0.26f;
            float starterX = width - inset - contentWidth * 0.26f;
            float portraitY = panelBottom + panelHeight * 0.57f;
            float nameY = panelBottom + panelHeight * 0.10f;

            Place(_partyPanel, originX, originY, width * 0.5f,
                panelBottom + panelHeight * 0.5f, contentWidth, panelHeight);
            Place(_characterPortrait, originX, originY, characterX, portraitY,
                contentWidth * 0.44f, panelHeight * 0.79f);
            Place(_starterPortrait, originX, originY, starterX, portraitY,
                contentWidth * 0.45f, panelHeight * 0.64f);
            if (_starterPortrait != null && _starterPortrait.TryGetComponent<Image>(out var starterArt))
                MonsterSilhouetteLayout.FitInRect(starterArt, starterArt.sprite, new Rect(0, 0, 1, 1),
                    new Rect((Vector2)_starterPortrait.localPosition + _starterPortrait.rect.min, _starterPortrait.rect.size), MonsterSizeContext.Home);
            Place(_characterName, originX, originY, characterX, nameY,
                contentWidth * 0.42f, 70f * unit);
            Place(_starterName, originX, originY, starterX, nameY,
                contentWidth * 0.42f, 70f * unit);

            Place(_bondLabel, originX, originY, width * 0.5f,
                620f * unit, contentWidth, 54f * unit);

            Place(_exploreButton, originX, originY, width * 0.5f,
                505f * unit, contentWidth, 105f * unit);
            Place(_companionsButton, originX, originY, width * 0.5f,
                382f * unit, contentWidth, 96f * unit);
            Place(_editPartyButton, originX, originY, width * 0.5f,
                267f * unit, contentWidth, 92f * unit);
            Place(_returnToTitleButton, originX, originY, width * 0.5f,
                135f * unit, contentWidth, 92f * unit);
            Place(_errorLabel, originX, originY, width * 0.5f,
                60f * unit, contentWidth, 44f * unit);

            PortraitResponsiveLayout.FitPanel(_collectionPanel, metrics.ContentRect, metrics.Scale,
                metrics.LogicalSize - Vector2.one * 64f);
            PortraitResponsiveLayout.LayoutCollectionPanel(_collectionPanel);

            _lastSize = canvasSize;
            _lastDisplay = display;
            _lastSafeArea = safeArea;
            _hasApplied = true;
        }

        public void ApplyBackgroundLayout()
        {
            CacheCanvas();
            if (_background == null || _canvasRect == null) return;
            Vector2 size = _canvasRect.rect.size;
            Sprite sprite = _coverImage != null ? _coverImage.sprite : null;
            if (size.x <= 0f || size.y <= 0f || (size == _lastBackgroundSize && sprite == _lastCoverSprite)) return;
            float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 9f / 16f;
            float width = Mathf.Max(size.x, size.y * aspect);
            _background.anchorMin = _background.anchorMax = Vector2.one * .5f;
            _background.pivot = Vector2.one * .5f;
            _background.anchoredPosition = Vector2.zero;
            _background.sizeDelta = new Vector2(width, width / aspect);
            _lastBackgroundSize = size; _lastCoverSprite = sprite;
        }

        private void CacheCanvas()
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            if (_canvasRect == null) _canvasRect = transform as RectTransform;
            if (_coverImage == null && _background != null) _coverImage = _background.GetComponent<Image>();
        }

        private void GetDisplayBounds(out Vector2 display, out Rect safeArea)
        {
            Camera camera = _canvas != null ? _canvas.worldCamera : null;
            if (camera != null && camera.targetTexture != null)
            {
                display = new Vector2(camera.targetTexture.width, camera.targetTexture.height);
                safeArea = new Rect(Vector2.zero, display);
                return;
            }

            display = new Vector2(Screen.width, Screen.height);
            safeArea = Screen.safeArea;
            if (safeArea.width <= 0 || safeArea.height <= 0)
                safeArea = new Rect(Vector2.zero, display);
        }

        private static void Place(RectTransform rect, float originX, float originY,
            float x, float y, float width, float height)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(originX + x, originY + y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
