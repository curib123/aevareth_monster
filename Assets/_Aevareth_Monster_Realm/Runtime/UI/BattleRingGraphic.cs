using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A lightweight native UI ring for ground markers and capture effects.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleRingGraphic : MaskableGraphic
    {
        [SerializeField, Range(0.01f, 1f)] private float _thickness = 0.06f;

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            const int segments = 64;
            Rect bounds = rectTransform.rect;
            Vector2 center = bounds.center;
            Vector2 radius = bounds.size * 0.5f;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 direction = new Vector2(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y);
                vertices.AddVert(center + direction, color, Vector2.zero);
                vertices.AddVert(center + direction * (1f - _thickness), color, Vector2.zero);
                if (i == 0) continue;
                int index = i * 2;
                vertices.AddTriangle(index - 2, index, index - 1);
                vertices.AddTriangle(index, index + 1, index - 1);
            }
        }
    }
}
