using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Retains serialized route metadata while synthetic dotted overlays are retired.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapRouteGraphic : MaskableGraphic
    {
        [SerializeField] private Vector2 _from;
        [SerializeField] private Vector2 _to;
        [SerializeField] private Vector2[] _path;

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

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            // Old scenes keep their original component/GUID, but no connector mesh is emitted.
            // Avatar travel and legal connections remain owned by the unchanged path/domain data.
        }
    }
}
