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

        [SerializeField] private GildedLayout _gildedLayout;
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private Vector2 _lastCanvasSize;
        private Rect _lastSafeArea;
        private Vector2 _lastDisplaySize;
        private bool _hasApplied;
        private Sprite _lastCoverSprite, _lastEmblemSprite;
        private Image _coverImage, _emblemImage;

        private void OnEnable()
        {
            _hasApplied = false;
            ApplyLayout();
        }

        private void LateUpdate()
        {
            if(_gildedLayout!=null)return;
            CacheCanvas();
            if (_canvasRect == null)
                return;
            GetDisplayBounds(out Vector2 displaySize, out Rect safeArea);
            Vector2 size = _canvasRect.rect.size;
            if (!_hasApplied || size != _lastCanvasSize ||
                safeArea != _lastSafeArea || displaySize != _lastDisplaySize ||
                (_coverImage != null && _coverImage.sprite != _lastCoverSprite) ||
                (_emblemImage != null && _emblemImage.sprite != _lastEmblemSprite))
                ApplyLayout();
        }

        public void ApplyLayout()
        {
            if (_gildedLayout != null) { _gildedLayout.ApplyLayout(); return; }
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

            PortraitResponsiveMetrics metrics = PortraitResponsiveLayout.Calculate(canvasSize, displaySize, safeArea);
            PortraitResponsiveLayout.ApplyRoot(_safeArea, metrics);
            float width = metrics.LogicalSize.x;
            float height = metrics.LogicalSize.y;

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

            Image emblemImage = _emblem.GetComponent<Image>();
            float emblemAspect = emblemImage != null && emblemImage.sprite != null
                ? emblemImage.sprite.rect.width / emblemImage.sprite.rect.height : 1f;
            float emblemHeight = Mathf.Min(height * .285f, width * .76f / emblemAspect);
            float emblemWidth = emblemHeight * emblemAspect;
            Place(_emblem, new Vector2(width * .5f, height - 54f - emblemHeight * .5f),
                new Vector2(emblemWidth, emblemHeight));
            // The generated wordmark extends another 24% of the emblem's height below it.
            float emblemBottom = height - 54f - emblemHeight * 1.24f;
            float taglineY = Mathf.Min(height * .56f, emblemBottom - 60f);
            Place(_tagline, new Vector2(width * .5f, taglineY), new Vector2(width * .88f, 84f));
            float buttonWidth = Mathf.Min(width - 128f, 980f);
            Place(_beginButton, new Vector2(width * .5f, 138f), new Vector2(buttonWidth, 156f));

            _lastCanvasSize = canvasSize;
            _lastDisplaySize = displaySize;
            _lastSafeArea = safeArea;
            _lastCoverSprite = cover != null ? cover.sprite : null;
            _lastEmblemSprite = emblemImage != null ? emblemImage.sprite : null;
            _hasApplied = true;
        }

        private void CacheCanvas()
        {
            if (_canvas == null)
                _canvas = GetComponent<Canvas>();
            if (_canvasRect == null)
                _canvasRect = transform as RectTransform;
            if (_coverImage == null && _background != null) _coverImage = _background.GetComponent<Image>();
            if (_emblemImage == null && _emblem != null) _emblemImage = _emblem.GetComponent<Image>();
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
