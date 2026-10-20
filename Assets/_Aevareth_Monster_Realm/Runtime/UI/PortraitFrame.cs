using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fits one consistent portrait composition inside the display's safe area.</summary>
    [ExecuteAlways, RequireComponent(typeof(Canvas))]
    public sealed class PortraitFrame : MonoBehaviour
    {
        [SerializeField] private RectTransform _background;
        [SerializeField] private RectTransform _content;
        private Vector2 _lastCanvas;
        private Rect _lastSafe;
        private Sprite _lastSprite;

        private void OnEnable() => ApplyLayout();

        private void LateUpdate()
        {
            var canvas = GetComponent<Canvas>();
            var rect = (RectTransform)transform;
            Rect safe = DisplayBounds(canvas, out _);
            var image = _background != null ? _background.GetComponent<Image>() : null;
            if (rect.rect.size != _lastCanvas || safe != _lastSafe ||
                (image != null && image.sprite != _lastSprite)) ApplyLayout();
        }

        public void ApplyLayout()
        {
            var canvas = GetComponent<Canvas>();
            var rect = (RectTransform)transform;
            Vector2 size = rect.rect.size;
            Rect safe = DisplayBounds(canvas, out Vector2 display);
            if (size.x <= 0 || size.y <= 0 || display.x <= 0 || display.y <= 0) return;
            if (_content != null)
            {
                Vector2 safeMin = Vector2.Scale(size, safe.min / display);
                Vector2 safeSize = Vector2.Scale(size, safe.size / display);
                float scale = Mathf.Min(safeSize.x / 1080f, safeSize.y / 1920f);
                _content.anchorMin = _content.anchorMax = Vector2.zero;
                _content.pivot = new Vector2(0.5f, 0.5f);
                _content.sizeDelta = new Vector2(1080, 1920);
                _content.anchoredPosition = safeMin + safeSize * 0.5f;
                _content.localScale = Vector3.one * scale;
            }
            var image = _background != null ? _background.GetComponent<Image>() : null;
            if (_background != null)
            {
                float aspect = image != null && image.sprite != null
                    ? image.sprite.rect.width / image.sprite.rect.height : 9f / 16f;
                float width = Mathf.Max(size.x, size.y * aspect);
                _background.anchorMin = _background.anchorMax = new Vector2(0.5f, 0.5f);
                _background.pivot = new Vector2(0.5f, 0.5f);
                _background.anchoredPosition = Vector2.zero;
                _background.sizeDelta = new Vector2(width, width / aspect);
            }
            _lastCanvas = size;
            _lastSafe = safe;
            _lastSprite = image != null ? image.sprite : null;
        }

        private static Rect DisplayBounds(Canvas canvas, out Vector2 display)
        {
            RenderTexture target = canvas.worldCamera != null ? canvas.worldCamera.targetTexture : null;
            display = target != null ? new Vector2(target.width, target.height) : new Vector2(Screen.width, Screen.height);
            Rect safe = target != null ? new Rect(Vector2.zero, display) : Screen.safeArea;
            return safe.width > 0 && safe.height > 0 ? safe : new Rect(Vector2.zero, display);
        }
    }
}
