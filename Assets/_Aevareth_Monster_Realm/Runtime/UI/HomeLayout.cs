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

        private void OnEnable()
        {
            _hasApplied = false;
            ApplyLayout();
        }

        private void LateUpdate()
        {
            // SanctuaryScreen owns resize-aware farm layout. Avoid forcing its canvas every frame.
            if (TryGetComponent<SanctuaryScreen>(out _)) return;
            CacheCanvas();
            GetDisplayBounds(out Vector2 display, out Rect safeArea);
            if (_canvasRect != null && (!_hasApplied || _canvasRect.rect.size != _lastSize ||
                display != _lastDisplay || safeArea != _lastSafeArea))
                ApplyLayout();
        }

        public void ApplyLayout()
        {
            if (TryGetComponent<SanctuaryScreen>(out var farm)) { farm.ApplyLayout(); return; }
            CacheCanvas();
            if (_canvasRect == null || _background == null || _safeArea == null)
                return;

            Vector2 canvasSize = _canvasRect.rect.size;
            GetDisplayBounds(out Vector2 display, out Rect safeArea);
            if (canvasSize.x <= 0 || canvasSize.y <= 0 || display.x <= 0 || display.y <= 0)
                return;

            _safeArea.anchorMin = new Vector2(Mathf.Clamp01(safeArea.xMin / display.x),
                Mathf.Clamp01(safeArea.yMin / display.y));
            _safeArea.anchorMax = new Vector2(Mathf.Clamp01(safeArea.xMax / display.x),
                Mathf.Clamp01(safeArea.yMax / display.y));
            _safeArea.offsetMin = _safeArea.offsetMax = Vector2.zero;
            Vector2 safeSize = Vector2.Scale(canvasSize, _safeArea.anchorMax - _safeArea.anchorMin);
            if (safeSize.x <= 0 || safeSize.y <= 0)
                return;

            Image cover = _background.GetComponent<Image>();
            float aspect = cover != null && cover.sprite != null
                ? cover.sprite.rect.width / cover.sprite.rect.height : 9f / 16f;
            float coverWidth = Mathf.Max(canvasSize.x, canvasSize.y * aspect);
            _background.anchorMin = _background.anchorMax = new Vector2(0.5f, 0.5f);
            _background.pivot = new Vector2(0.5f, 0.5f);
            _background.anchoredPosition = Vector2.zero;
            _background.sizeDelta = new Vector2(coverWidth, coverWidth / aspect);

            // Keep one portrait composition, including inside wide Editor test viewports.
            float maxAspect = safeSize.x > safeSize.y ? 9f / 16f : 0.75f;
            float width = Mathf.Min(safeSize.x, safeSize.y * maxAspect);
            float height = Mathf.Min(safeSize.y, width * 2f);
            float originX = (safeSize.x - width) * 0.5f;
            float originY = (safeSize.y - height) * 0.5f;
            float unit = Mathf.Min(width / 1080f, height / 1920f);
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

            Vector2 safeOrigin = Vector2.Scale(canvasSize, _safeArea.anchorMin);
            Place(_collectionPanel, originX + safeOrigin.x, originY + safeOrigin.y,
                width * 0.5f, height * 0.5f, contentWidth, height - inset * 2f);

            _lastSize = canvasSize;
            _lastDisplay = display;
            _lastSafeArea = safeArea;
            _hasApplied = true;
        }

        private void CacheCanvas()
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            if (_canvasRect == null) _canvasRect = transform as RectTransform;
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
