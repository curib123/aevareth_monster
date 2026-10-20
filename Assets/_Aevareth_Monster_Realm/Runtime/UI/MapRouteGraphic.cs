using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Landing-route dots following the same terrain path as avatar travel.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapRouteGraphic : MaskableGraphic
    {
        [SerializeField] private Vector2 _from;
        [SerializeField] private Vector2 _to;
        [SerializeField] private Vector2[] _path;
        private const int CircleSegments = 12;
        private const float DotSpacing = 22f;
        private const float EndPadding = 25f;

        public void Configure(Vector2 from, Vector2 to, Color routeColor)
        {
            _from = from;
            _to = to;
            Configure(MapRoutePath.SampleLegacyCurve(from, to), routeColor);
        }

        public void Configure(Vector2[] path, Color routeColor)
        {
            // The path must survive authored scene saving and remain stable if the caller reuses its array.
            _path = path == null ? new Vector2[0] : (Vector2[])path.Clone();
            if (_path.Length > 0)
            {
                _from = _path[0];
                _to = _path[_path.Length - 1];
            }
            else _from = _to = Vector2.zero;
            color = routeColor;
            raycastTarget = false;
            rectTransform.anchorMin = rectTransform.anchorMax = Vector2.zero;
            rectTransform.pivot = Vector2.zero;
            rectTransform.anchoredPosition = Vector2.zero;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            // Existing saved graphics only contain _from/_to and retain their original curve.
            Vector2[] path = _path != null && _path.Length > 0
                ? _path : MapRoutePath.SampleLegacyCurve(_from, _to);
            float length = MapRoutePath.EstimateLength(path);
            if (length <= EndPadding * 2f) return;
            float usableLength = length - EndPadding * 2f;
            int count = Mathf.Clamp(Mathf.FloorToInt(usableLength / DotSpacing) + 1, 1, 128);
            float spacing = count > 1 ? usableLength / (count - 1) : 0f;
            float firstDistance = count > 1 ? EndPadding : length * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float distance = firstDistance + i * spacing;
                AddDot(vertices, MapRoutePath.Evaluate(path, distance / length));
            }
        }

        private void AddDot(VertexHelper vertices, Vector2 position)
        {
            // Preserve the caller's completed-route distinction while warming every route to ivory/gold.
            Color outline = new Color(0.11f, 0.13f, 0.12f, color.a * 0.72f);
            Color gold = new Color(0.94f, 0.75f, 0.39f, color.a);
            Color ivory = Color.Lerp(new Color(1f, 0.97f, 0.82f, color.a), color, 0.12f);
            AddDisc(vertices, position + Vector2.down * 0.8f, 5.5f, outline);
            AddDisc(vertices, position, 4.7f, gold);
            AddDisc(vertices, position + new Vector2(-0.3f, 0.5f), 3.5f, ivory);
        }

        private static void AddDisc(VertexHelper vertices, Vector2 center, float radius, Color tint)
        {
            int first = vertices.currentVertCount;
            vertices.AddVert(center, tint, Vector2.zero);
            for (int side = 0; side < CircleSegments; side++)
            {
                float angle = side * Mathf.PI * 2f / CircleSegments;
                vertices.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius,
                    tint, Vector2.zero);
            }
            for (int side = 0; side < CircleSegments; side++)
            {
                vertices.AddTriangle(first, first + side + 1, first + (side + 1) % CircleSegments + 1);
            }
        }
    }
}
