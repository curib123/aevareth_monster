using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Fits a new UI container to the device safe area in its root canvas coordinates.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class AevarethSafeArea : MonoBehaviour
    {
        private RectTransform _rect;
        private RectTransform _parent;
        private Canvas _rootCanvas;
        private RectTransform _canvasRect;
        private Rect _lastSafeArea;
        private Rect _lastParentRect;
        private Rect _lastCanvasRect;
        private Vector2 _lastRootSize;
        private int _lastWidth = -1;
        private int _lastHeight = -1;
        private bool _applying;

        public static Rect Normalize(Rect safeArea, int screenWidth, int screenHeight)
        {
            var full = new Rect(0f, 0f, 1f, 1f);
            if (screenWidth <= 0 || screenHeight <= 0 || !Finite(safeArea.x) ||
                !Finite(safeArea.y) || !Finite(safeArea.width) || !Finite(safeArea.height) ||
                safeArea.width <= 0f || safeArea.height <= 0f) return full;
            float xMin = Mathf.Clamp01(safeArea.xMin / screenWidth);
            float yMin = Mathf.Clamp01(safeArea.yMin / screenHeight);
            float xMax = Mathf.Clamp01(safeArea.xMax / screenWidth);
            float yMax = Mathf.Clamp01(safeArea.yMax / screenHeight);
            return xMax > xMin && yMax > yMin ? Rect.MinMaxRect(xMin, yMin, xMax, yMax) : full;
        }

        private void OnEnable()
        {
            CacheCanvas();
            Apply();
        }

        private void OnTransformParentChanged()
        {
            CacheCanvas();
            if (isActiveAndEnabled) Apply();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && !_applying) Apply();
        }

        private void LateUpdate()
        {
            if (_parent == null || _rootCanvas == null || _canvasRect == null) return;
            DisplayBounds(out int width, out int height, out Rect safeArea, out Rect viewport);
            if (_lastWidth != width || _lastHeight != height ||
                _lastSafeArea != safeArea || _lastParentRect != _parent.rect ||
                _lastCanvasRect != viewport || _lastRootSize != _canvasRect.rect.size) Apply();
        }

        private void CacheCanvas()
        {
            _rect = GetComponent<RectTransform>();
            _parent = transform.parent as RectTransform;
            Canvas canvas = GetComponentInParent<Canvas>();
            _rootCanvas = canvas != null ? canvas.rootCanvas : null;
            _canvasRect = _rootCanvas != null ? _rootCanvas.transform as RectTransform : null;
        }

        private void Apply()
        {
            if (_applying) return;
            if (_rect == null || _parent == null || _rootCanvas == null) CacheCanvas();
            if (_rect == null || _parent == null || _rootCanvas == null || _canvasRect == null ||
                _rootCanvas.renderMode == RenderMode.WorldSpace)
                return;
            DisplayBounds(out int width, out int height, out Rect safeArea, out Rect viewport);
            if (width <= 0 || height <= 0 || viewport.width <= 0f || viewport.height <= 0f) return;
            Rect parentRect = _parent.rect;
            if (parentRect.width <= 0f || parentRect.height <= 0f) return;
            Rect normalized = Normalize(safeArea, width, height);
            Vector2 screenMin = new Vector2(Mathf.Max(normalized.xMin * width, viewport.xMin),
                Mathf.Max(normalized.yMin * height, viewport.yMin));
            Vector2 screenMax = new Vector2(Mathf.Min(normalized.xMax * width, viewport.xMax),
                Mathf.Min(normalized.yMax * height, viewport.yMax));
            if (screenMax.x <= screenMin.x || screenMax.y <= screenMin.y) return;
            // Normalize in the root canvas's display, then map into the actual parent.
            // RenderTexture previews have their own full display, independent of Screen.safeArea.
            Vector2 localMin = ParentPoint(screenMin, viewport);
            Vector2 localMax = ParentPoint(screenMax, viewport);
            Vector2 anchorMin = new Vector2(Mathf.Clamp01((localMin.x - parentRect.xMin) / parentRect.width),
                Mathf.Clamp01((localMin.y - parentRect.yMin) / parentRect.height));
            Vector2 anchorMax = new Vector2(Mathf.Clamp01((localMax.x - parentRect.xMin) / parentRect.width),
                Mathf.Clamp01((localMax.y - parentRect.yMin) / parentRect.height));
            if (anchorMax.x <= anchorMin.x || anchorMax.y <= anchorMin.y) return;

            _lastWidth = width;
            _lastHeight = height;
            _lastSafeArea = safeArea;
            _lastParentRect = parentRect;
            _lastCanvasRect = viewport;
            _lastRootSize = _canvasRect.rect.size;
            _applying = true;
            try
            {
                _rect.anchorMin = anchorMin;
                _rect.anchorMax = anchorMax;
                _rect.offsetMin = _rect.offsetMax = Vector2.zero;
            }
            finally { _applying = false; }
        }

        private Vector2 ParentPoint(Vector2 displayPoint, Rect viewport)
        {
            Vector2 normalized = new Vector2((displayPoint.x - viewport.xMin) / viewport.width,
                (displayPoint.y - viewport.yMin) / viewport.height);
            Vector2 canvasPoint = _canvasRect.rect.min + Vector2.Scale(_canvasRect.rect.size, normalized);
            return _parent.InverseTransformPoint(_canvasRect.TransformPoint(canvasPoint));
        }

        private void DisplayBounds(out int width, out int height, out Rect safeArea, out Rect viewport)
        {
            Camera camera = _rootCanvas.renderMode == RenderMode.ScreenSpaceCamera ? _rootCanvas.worldCamera : null;
            RenderTexture target = camera != null ? camera.targetTexture : null;
            width = target != null ? target.width : Screen.width;
            height = target != null ? target.height : Screen.height;
            safeArea = target != null ? new Rect(0, 0, width, height) : Screen.safeArea;
            viewport = target != null ? new Rect(0, 0, width, height) : _rootCanvas.pixelRect;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
