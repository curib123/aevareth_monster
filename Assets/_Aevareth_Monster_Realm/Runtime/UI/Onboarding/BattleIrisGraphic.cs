using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Draws the changing aperture of the authored battle transition overlay.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleIrisGraphic : MaskableGraphic
    {
        private const int Segments = 96;
        private Color _elementColor = Color.white;

        /// <summary>Zero covers the screen; one reveals it completely.</summary>
        public float Aperture { get; private set; } = 1f;

        public void SetFrame(float aperture, Color elementColor)
        {
            float next = float.IsNaN(aperture) ? 0f : Mathf.Clamp01(aperture);
            if (Mathf.Approximately(Aperture, next) && _elementColor == elementColor) return;
            Aperture = next;
            _elementColor = elementColor;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f || Aperture >= 1f) return;

            Color element = new Color(Mathf.Clamp01(_elementColor.r), Mathf.Clamp01(_elementColor.g),
                Mathf.Clamp01(_elementColor.b), 1f);
            Color dark = Color.Lerp(new Color(.012f, .024f, .035f, 1f), element, .12f);
            dark.r *= color.r; dark.g *= color.g; dark.b *= color.b;
            dark.a = 1f;
            if (Aperture <= 0f)
            {
                AddQuad(mesh, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin, rect.yMax),
                    new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMax, rect.yMin), dark);
                return;
            }

            Vector2 center = rect.center;
            float halfWidth = rect.width * .5f, halfHeight = rect.height * .5f;
            // The outside polygon encloses the corners even between radial vertices.
            float outside = Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight) /
                Mathf.Cos(Mathf.PI / Segments) + 2f;
            float maxFeather = Mathf.Max(8f, Mathf.Min(rect.width, rect.height) * .055f);
            float opening = Aperture * (outside + maxFeather);
            float feather = Mathf.Min(maxFeather, opening * .35f);
            float outer = Mathf.Max(outside, opening + feather);
            Color transparent = dark; transparent.a = 0f;
            Color edge = Color.Lerp(dark, element, .28f); edge.a = .58f;

            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + direction * opening, transparent, Vector2.zero);
                mesh.AddVert(center + direction * (opening + feather * .5f), edge, Vector2.zero);
                mesh.AddVert(center + direction * (opening + feather), dark, Vector2.zero);
                mesh.AddVert(center + direction * outer, dark, Vector2.zero);
                if (i == Segments) continue;
                int start = i * 4;
                for (int band = 0; band < 3; band++)
                {
                    int a = start + band, b = a + 4;
                    mesh.AddTriangle(a, a + 1, b + 1);
                    mesh.AddTriangle(a, b + 1, b);
                }
            }
        }

        private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero); mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero); mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
