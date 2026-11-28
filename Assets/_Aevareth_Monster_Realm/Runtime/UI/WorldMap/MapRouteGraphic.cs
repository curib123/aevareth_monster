using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Retains route metadata and renders explicitly authored Atlas strokes.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapRouteGraphic : MaskableGraphic
    {
        [SerializeField] private Vector2 _from;
        [SerializeField] private Vector2 _to;
        [SerializeField] private Vector2[] _path;
        [SerializeField, Min(0f)] private float _atlasStrokeWidth;

        public void Configure(Vector2 from, Vector2 to, Color routeColor)
        {
            _from = from;
            _to = to;
            Configure(MapRoutePath.SampleLegacyCurve(_from, _to), routeColor);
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

        public void ConfigureAtlasStroke(float width)
        {
            _atlasStrokeWidth = Mathf.Max(0f, width);
            SetVerticesDirty();
        }

        internal Vector2 AtlasPosition(float progress) => MapRoutePath.Evaluate(_path, progress);

        internal void SetAtlasOpacity(float opacity) => canvasRenderer.SetAlpha(opacity);

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (_atlasStrokeWidth <= 0f || _path == null || _path.Length < 2 || MapRoutePath.EstimateLength(_path) <= 0f) return;
            float half = _atlasStrokeWidth * .5f;
            float outer = half + Mathf.Max(1f, half * .5f);
            Color32 core = color, edge = core;
            edge.a = 0;
            for (int i = 0; i < _path.Length; i++)
            {
                Vector2 point = _path[i];
                Vector2 incoming = (point - _path[Mathf.Max(0, i - 1)]).normalized;
                Vector2 outgoing = (_path[Mathf.Min(i + 1, _path.Length - 1)] - point).normalized;
                Vector2 tangent = incoming + outgoing;
                Vector2 normal = Vector2.Perpendicular(tangent.sqrMagnitude > .0001f ? tangent.normalized : outgoing);
                vertices.AddVert(point - normal * outer, edge, Vector2.zero);
                vertices.AddVert(point - normal * half, core, Vector2.zero);
                vertices.AddVert(point + normal * half, core, Vector2.zero);
                vertices.AddVert(point + normal * outer, edge, Vector2.zero);
                if (i == 0) continue;
                for (int lane = 0; lane < 3; lane++)
                {
                    int a = (i - 1) * 4 + lane;
                    vertices.AddTriangle(a, a + 4, a + 1);
                    vertices.AddTriangle(a + 1, a + 4, a + 5);
                }
            }
        }
    }
}
