using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fits the artwork and safe content without stretching either supplied sprite.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Canvas))]
    public sealed class OnboardingLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform _background;
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private RectTransform _emblem;
        [SerializeField] private RectTransform _tagline;
        [SerializeField] private RectTransform _beginButton;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private Vector2 _lastCanvasSize;
        private Rect _lastSafeArea;
        private Vector2 _lastDisplaySize;
        private bool _hasApplied;

        private void OnEnable()
        {
            _hasApplied = false;
            ApplyLayout();
        }

        private void LateUpdate()
        {
            CacheCanvas();
            if (_canvasRect == null)
                return;
            GetDisplayBounds(out Vector2 displaySize, out Rect safeArea);
            Vector2 size = _canvasRect.rect.size;
            if (!_hasApplied || size != _lastCanvasSize ||
                safeArea != _lastSafeArea || displaySize != _lastDisplaySize)
                ApplyLayout();
        }

        public void ApplyLayout()
        {
            CacheCanvas();
            if (_canvasRect == null || _background == null || _safeArea == null ||
                _emblem == null || _tagline == null || _beginButton == null)
                return;

            Vector2 canvasSize = _canvasRect.rect.size;
            if (canvasSize.x <= 0f || canvasSize.y <= 0f)
                return;

            GetDisplayBounds(out Vector2 displaySize, out Rect safeArea);
            if (displaySize.x <= 0f || displaySize.y <= 0f)
                return;

            Vector2 safeMin = new Vector2(
                Mathf.Clamp01(safeArea.xMin / displaySize.x),
                Mathf.Clamp01(safeArea.yMin / displaySize.y));
            Vector2 safeMax = new Vector2(
                Mathf.Clamp01(safeArea.xMax / displaySize.x),
                Mathf.Clamp01(safeArea.yMax / displaySize.y));
            _safeArea.anchorMin = safeMin;
            _safeArea.anchorMax = safeMax;
            _safeArea.offsetMin = Vector2.zero;
            _safeArea.offsetMax = Vector2.zero;

            float width = canvasSize.x * (safeMax.x - safeMin.x);
            float height = canvasSize.y * (safeMax.y - safeMin.y);
            bool landscape = width > height;

            Image cover = _background.GetComponent<Image>();
            float coverAspect = cover != null && cover.sprite != null
                ? cover.sprite.rect.width / cover.sprite.rect.height
                : 941f / 1672f;
            float coverWidth = Mathf.Max(canvasSize.x, canvasSize.y * coverAspect);
            Vector2 coverSize = new Vector2(coverWidth, coverWidth / coverAspect);
            _background.anchorMin = _background.anchorMax = new Vector2(0.5f, 0.5f);
            _background.pivot = new Vector2(0.5f, 0.5f);
            _background.sizeDelta = coverSize;
            // Bias a vertical crop toward the sky, preserving the title's space on tablets and wide screens.
            float verticalCropFraction = Mathf.Max(0f, 1f - canvasSize.y / coverSize.y);
            float upperFocalOffset = Mathf.Min(0.10f, verticalCropFraction * 0.146f);
            _background.anchoredPosition = new Vector2(0f, -coverSize.y * upperFocalOffset);

            const float emblemAspect = 1448f / 1086f;
            // Native ivory controls use a slim profile; artwork buttons retain their original proportions.
            Image beginImage = _beginButton.GetComponent<Image>();
            float buttonAspect = beginImage != null && beginImage.sprite != null
                ? beginImage.sprite.rect.width / beginImage.sprite.rect.height : 8f;
            if (landscape)
            {
                float emblemWidth = Mathf.Min(width * 0.42f, height * 0.68f * emblemAspect);
                Place(_emblem, new Vector2(width * 0.265f, height * 0.63f),
                    new Vector2(emblemWidth, emblemWidth / emblemAspect));
                Place(_tagline, new Vector2(width * 0.265f, height * 0.305f),
                    new Vector2(width * 0.43f, height * 0.09f));
                float buttonWidth = Mathf.Min(width * 0.39f, height * 0.82f);
                float buttonHeight = buttonWidth / buttonAspect;
                Place(_beginButton, new Vector2(width * 0.765f, height * 0.14f + buttonHeight * 0.5f),
                    new Vector2(buttonWidth, buttonHeight));
            }
            else
            {
                float emblemWidth = Mathf.Min(width * 0.82f, height * 0.325f * emblemAspect);
                float emblemHeight = emblemWidth / emblemAspect;
                Place(_emblem, new Vector2(width * 0.5f, height * 0.97f - emblemHeight * 0.5f),
                    new Vector2(emblemWidth, emblemHeight));
                Place(_tagline, new Vector2(width * 0.5f, height * 0.615f),
                    new Vector2(width * 0.88f, height * 0.045f));
                float buttonWidth = Mathf.Min(width * 0.88f, height * 0.50f);
                float buttonHeight = buttonWidth / buttonAspect;
                Place(_beginButton, new Vector2(width * 0.5f, height * 0.045f + buttonHeight * 0.5f),
                    new Vector2(buttonWidth, buttonHeight));
            }

            _lastCanvasSize = canvasSize;
            _lastDisplaySize = displaySize;
            _lastSafeArea = safeArea;
            _hasApplied = true;
        }

        private void CacheCanvas()
        {
            if (_canvas == null)
                _canvas = GetComponent<Canvas>();
            if (_canvasRect == null)
                _canvasRect = transform as RectTransform;
        }

        private void GetDisplayBounds(out Vector2 size, out Rect safeArea)
        {
            Camera camera = _canvas != null ? _canvas.worldCamera : null;
            if (camera != null && camera.targetTexture != null)
            {
                size = new Vector2(camera.targetTexture.width, camera.targetTexture.height);
                safeArea = new Rect(Vector2.zero, size);
                return;
            }
            size = new Vector2(Screen.width, Screen.height);
            safeArea = Screen.safeArea;
            if (safeArea.width <= 0f || safeArea.height <= 0f)
                safeArea = new Rect(Vector2.zero, size);
        }

        private static void Place(RectTransform rect, Vector2 center, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
        }
    }
}
