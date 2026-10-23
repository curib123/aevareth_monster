using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Canvas-space safe bounds and an undistorted, reflowable portrait coordinate space.</summary>
    public readonly struct PortraitResponsiveMetrics
    {
        public Rect SafeRect { get; }
        public Rect ContentRect { get; }
        public Vector2 LogicalSize { get; }
        public float Scale { get; }

        internal PortraitResponsiveMetrics(Rect safe, Rect content, Vector2 logical, float scale)
        { SafeRect = safe; ContentRect = content; LogicalSize = logical; Scale = scale; }
    }

    public static class PortraitResponsiveLayout
    {
        public const float ReferenceWidth = 1080f;
        public const float ReferenceHeight = 1920f;
        public const float MinimumPortraitHeight = 1760f;

        public static PortraitResponsiveMetrics Calculate(Vector2 canvasSize, Vector2 displaySize, Rect safeArea)
        {
            if (!Positive(canvasSize.x) || !Positive(canvasSize.y) ||
                !Positive(displaySize.x) || !Positive(displaySize.y))
                return new PortraitResponsiveMetrics(Rect.zero, Rect.zero, Vector2.zero, 1f);
            Rect normalized = Normalize(safeArea, displaySize);
            Rect safe = new Rect(Vector2.Scale(canvasSize, normalized.min), Vector2.Scale(canvasSize, normalized.size));
            Rect content = safe;
            float scale;
            if (safe.width > safe.height)
            {
                // A wide desktop host keeps a usable portrait view; mobile rotations remain locked.
                scale = Mathf.Min(safe.width / ReferenceWidth, safe.height / ReferenceHeight);
                Vector2 size = new Vector2(ReferenceWidth, ReferenceHeight) * scale;
                content = new Rect(safe.center - size * .5f, size);
            }
            else scale = Mathf.Min(safe.width / ReferenceWidth, safe.height / MinimumPortraitHeight);
            return new PortraitResponsiveMetrics(safe, content, content.size / scale, scale);
        }

        public static void GetDisplayBounds(Canvas canvas, out Vector2 display, out Rect safeArea)
        {
            Camera camera = canvas != null ? canvas.worldCamera : null;
            RenderTexture target = camera != null ? camera.targetTexture : null;
            display = target != null ? new Vector2(target.width, target.height) : new Vector2(Screen.width, Screen.height);
            safeArea = target != null ? new Rect(Vector2.zero, display) : Screen.safeArea;
        }

        public static void ApplyRoot(RectTransform root, PortraitResponsiveMetrics metrics)
        {
            if (root == null || metrics.LogicalSize.x <= 0f || metrics.LogicalSize.y <= 0f) return;
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = Vector2.one * .5f;
            root.anchoredPosition = metrics.ContentRect.center;
            root.sizeDelta = metrics.LogicalSize;
            root.localScale = Vector3.one * metrics.Scale;
        }

        public static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void Stretch(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        /// <summary>Modal children retain readable design units; the panel itself stays inside safe bounds.</summary>
        public static void FitPanel(RectTransform panel, Rect canvasSafeRect, float scale, Vector2 designSize, float margin = 28f)
        {
            if (panel == null || canvasSafeRect.width <= 0f || canvasSafeRect.height <= 0f) return;
            Vector2 available = Vector2.Max(Vector2.one, canvasSafeRect.size - Vector2.one * margin * 2f * scale);
            float fit = Mathf.Min(scale, Mathf.Min(available.x / designSize.x, available.y / designSize.y));
            panel.anchorMin = panel.anchorMax = Vector2.zero;
            panel.pivot = Vector2.one * .5f;
            panel.anchoredPosition = canvasSafeRect.center;
            panel.sizeDelta = designSize;
            panel.localScale = Vector3.one * fit;
        }

        public static void LayoutCollectionPanel(RectTransform panel)
        {
            if (panel == null) return;
            float width = panel.rect.width, height = panel.rect.height;
            PlaceNamed(panel, "CompanionCollectionTitle", width * .5f, height - 170f, width - 120f, 100f);
            PlaceNamed(panel, "CompanionCollectionSummary", width * .5f, height - 270f, width - 120f, 60f);
            PlaceNamed(panel, "Collection Introduction", width * .5f, height - 345f, width - 120f, 70f);
            float scrollTop = height - 410f;
            PlaceNamed(panel, "CompanionCollectionScroll", width * .5f, (330f + scrollTop) * .5f, width - 100f, scrollTop - 330f);
            PlaceNamed(panel, "CompanionCollectionStatus", width * .5f, 246f, width - 120f, 96f);
            PlaceNamed(panel, "CloseCompanionsButton", width * .5f, 114f, width - 120f, 132f);
            PlaceNamed(panel, "CollectionGameBackButton", 90f, height - 84f, 140f, 140f);
        }

        private static void PlaceNamed(RectTransform parent, string name, float x, float y, float width, float height) =>
            Place(parent.Find(name) as RectTransform, x, y, width, height);

        private static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private static Rect Normalize(Rect safe, Vector2 display)
        {
            if (!Positive(safe.width) || !Positive(safe.height) || !Finite(safe.x) || !Finite(safe.y))
                return new Rect(0f, 0f, 1f, 1f);
            float xMin = Mathf.Clamp01(safe.xMin / display.x), xMax = Mathf.Clamp01(safe.xMax / display.x);
            float yMin = Mathf.Clamp01(safe.yMin / display.y), yMax = Mathf.Clamp01(safe.yMax / display.y);
            return xMax > xMin && yMax > yMin ? Rect.MinMaxRect(xMin, yMin, xMax, yMax) : new Rect(0f, 0f, 1f, 1f);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
