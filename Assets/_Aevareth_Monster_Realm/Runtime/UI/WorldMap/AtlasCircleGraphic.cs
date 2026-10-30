using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A native circular stencil mask, without enlarging a low-resolution sprite.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AtlasCircleGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            const int segments = 256;
            mesh.Clear();
            Rect bounds = rectTransform.rect;
            Vector2 center = bounds.center;
            Vector2 radius = bounds.size * .5f;
            mesh.AddVert(center, color, Vector2.one * .5f);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + Vector2.Scale(direction, radius), color, direction * .5f + Vector2.one * .5f);
                if (i > 0) mesh.AddTriangle(0, i, i + 1);
            }
        }
    }
}
