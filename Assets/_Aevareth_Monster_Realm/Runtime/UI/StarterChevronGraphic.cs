using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>Native geometry keeps navigation hints independent of the decorative font's glyph coverage.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StarterChevronGraphic : MaskableGraphic
    {
        [SerializeField] private bool _pointsRight;
        public bool PointsRight { get=>_pointsRight;set{_pointsRight=value;SetVerticesDirty();} }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float direction = PointsRight ? 1f : -1f;
            var center = rectTransform.rect.center;
            Vector2 top = center + new Vector2(-18f * direction, 30f);
            Vector2 tip = center + new Vector2(18f * direction, 0);
            Vector2 bottom = center + new Vector2(-18f * direction, -30f);
            Arm(mesh, top, tip); Arm(mesh, tip, bottom);
        }
        private void Arm(VertexHelper mesh, Vector2 start, Vector2 end)
        {
            Vector2 delta = (end - start).normalized;
            Vector2 side = new Vector2(-delta.y, delta.x) * 4.5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(start - side, color, Vector2.zero); mesh.AddVert(start + side, color, Vector2.zero);
            mesh.AddVert(end + side, color, Vector2.zero); mesh.AddVert(end - side, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2); mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
