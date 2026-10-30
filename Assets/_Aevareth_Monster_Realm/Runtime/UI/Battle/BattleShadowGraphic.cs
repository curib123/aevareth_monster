using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A soft elliptical contact shadow, generated without extra textures or materials.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleShadowGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            const int segments = 48;
            const int bands = 5;
            Rect bounds = rectTransform.rect;
            Vector2 center = bounds.center;
            Vector2 radius = bounds.size * 0.5f;
            vertices.AddVert(center, color, Vector2.zero);
            for (int band = 1; band <= bands; band++)
            {
                float fraction = (float)band / bands;
                Color tint = color;
                tint.a *= Mathf.Pow(1f - fraction * fraction, 2f);
                for (int segment = 0; segment < segments; segment++)
                {
                    float angle = segment * Mathf.PI * 2f / segments;
                    Vector2 direction = new Vector2(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y);
                    vertices.AddVert(center + direction * fraction, tint, Vector2.zero);
                    int current = 1 + (band - 1) * segments + segment;
                    int next = 1 + (band - 1) * segments + (segment + 1) % segments;
                    if (band == 1) vertices.AddTriangle(0, next, current);
                    else
                    {
                        vertices.AddTriangle(current - segments, next, current);
                        vertices.AddTriangle(current - segments, next - segments, next);
                    }
                }
            }
        }
    }
}
