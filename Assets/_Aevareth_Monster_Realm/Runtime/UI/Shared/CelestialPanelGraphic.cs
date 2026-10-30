using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public enum CelestialPanelShape { Shell, Sigil, Diamond, Focus, Crystal }

    /// <summary>Editable native geometry for the Celestial shell, constellation and rune socket.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CelestialPanelGraphic : MaskableGraphic
    {
        [SerializeField] private CelestialPanelShape _shape;
        [SerializeField] private MapElement _element;
        [SerializeField] private bool _gilded;
        private bool _neutral;
        public bool Neutral {get=>_neutral;set{if(_neutral==value)return;_neutral=value;SetVerticesDirty();}}
        public bool Gilded { get => _gilded; set { _gilded = value; SetVerticesDirty(); } }
        private static readonly Color Gold = new Color(.88f, .74f, .45f);
        public CelestialPanelShape Shape { get => _shape; set { _shape = value; SetVerticesDirty(); } }
        public MapElement Element { get => _element; set { if (_element == value) return; _element = value; SetVerticesDirty(); } }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0 || rect.height <= 0) return;
            Color accent = _neutral?new Color(.32f,.35f,.34f):MapElementGraphic.ElementColor(_element);
            switch (_shape)
            {
                case CelestialPanelShape.Sigil: Sigil(mesh, rect, accent); break;
                case CelestialPanelShape.Diamond: Socket(mesh, rect, accent); break;
                case CelestialPanelShape.Crystal: Crystal(mesh, rect); break;
                default: Shell(mesh, rect, accent, _shape == CelestialPanelShape.Focus); break;
            }
        }

        private void Shell(VertexHelper mesh, Rect rect, Color accent, bool focus)
        {
            float cut = Mathf.Min(15f, rect.height * .08f);
            Vector2[] edge = Corners(rect, cut);
            if (focus)
            {
                for (int i = 0; i < edge.Length; i++) Line(mesh, edge[i], edge[(i + 1) % edge.Length], 2.5f, new Color(.54f, .94f, 1f));
                return;
            }
            int start = mesh.currentVertCount;
            mesh.AddVert(rect.center, (_gilded ? new Color(.969f, .94f, .86f) : new Color(.025f, .065f, .13f)) * color, Vector2.zero);
            foreach (Vector2 point in edge)
            {
                float t = Mathf.InverseLerp(rect.yMin, rect.yMax, point.y);
                Color face = Color.Lerp(new Color(.014f, .028f, .065f), new Color(.055f, .10f, .18f), t);
                if (_gilded) face = new Color(.969f, .94f, .86f);
                mesh.AddVert(point, face * color, Vector2.zero);
            }
            for (int i = 0; i < edge.Length; i++) mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % edge.Length);
            for (int i = 0; i < edge.Length; i++) Line(mesh, edge[i], edge[(i + 1) % edge.Length], 1.6f, Color.Lerp(Gold, accent, .28f));
            Rect inner = new Rect(rect.x + 5, rect.y + 5, rect.width - 10, rect.height - 10);
            Vector2[] inset = Corners(inner, Mathf.Max(2, cut - 2));
            for (int i = 0; i < inset.Length; i++) Line(mesh, inset[i], inset[(i + 1) % inset.Length], .45f, new Color(.65f, .76f, .87f, .34f));
            // Short inlaid corner strokes keep the fine edge readable at portrait scale.
            for (int i = 0; i < edge.Length; i += 2)
            {
                Vector2 a = edge[i], b = edge[(i + 1) % edge.Length];
                Line(mesh, a, b, 2.4f, Gold);
            }
        }

        private void Sigil(VertexHelper mesh, Rect rect, Color accent)
        {
            Vector2 center = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * .39f;
            Color glow = accent; glow.a = .08f;
            if (_gilded)
            {
                Color solid = Color.Lerp(new Color(.025f,.15f,.17f), accent, .32f);
                int start = mesh.currentVertCount; mesh.AddVert(center, solid * color, Vector2.zero);
                for (int i=0;i<64;i++) mesh.AddVert(center + Direction(i*Mathf.PI/32)*radius*.94f, solid * color, Vector2.zero);
                for (int i=0;i<64;i++) mesh.AddTriangle(start,start+1+i,start+1+(i+1)%64);
            }
            else Disc(mesh, center, radius * 1.23f, glow);
            Color fine = accent; fine.a = .65f;
            Ring(mesh, center, radius, 1.1f, fine);
            Color gold = Gold; gold.a = .75f;
            Ring(mesh, center, radius * 1.08f, .65f, gold);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6;
                Vector2 p = center + Direction(angle) * radius * 1.1f;
                Diamond(mesh, p, i % 3 == 0 ? 4 : 2, gold);
                if (i % 3 == 0) Line(mesh, p, center + Direction(angle) * radius * 1.21f, .6f, fine);
            }
            for (int side = -1; !_gilded && side <= 1; side += 2)
            {
                Vector2 a = center + new Vector2(side * radius * 1.12f, radius * .16f);
                Vector2 b = center + new Vector2(side * radius * 1.62f, -radius * .12f);
                Vector2 c = center + new Vector2(side * radius * 1.92f, radius * .34f);
                Line(mesh, a, b, .55f, fine); Line(mesh, b, c, .55f, fine);
                Diamond(mesh, b, 2.3f, gold); Diamond(mesh, c, 2.8f, fine);
            }
            Vector2 tip = center + Vector2.up * radius * 1.34f;
            Line(mesh, tip, center + new Vector2(radius * .1f, radius * 1.12f), .8f, gold);
            Line(mesh, tip, center + new Vector2(-radius * .1f, radius * 1.12f), .8f, gold);
        }

        private void Socket(VertexHelper mesh, Rect rect, Color accent)
        {
            Vector2 center = rect.center;
            float size = Mathf.Min(rect.width, rect.height) * .47f;
            Diamond(mesh, center, size, new Color(.014f, .033f, .07f));
            Vector2[] points = { center + Vector2.up * size, center + Vector2.right * size,
                center - Vector2.up * size, center - Vector2.right * size };
            for (int i = 0; i < 4; i++) Line(mesh, points[i], points[(i + 1) % 4], 1.25f, Gold);
            Ring(mesh, center, size * .68f, .9f, accent);
            Diamond(mesh, center + Vector2.up * size * .86f, 2, accent);
            Diamond(mesh, center - Vector2.up * size * .86f, 2, accent);
        }

        private void Crystal(VertexHelper mesh, Rect rect)
        {
            Vector2 center = rect.center;
            float size = Mathf.Min(rect.width, rect.height) * .90f;
            Vector2 top = center + new Vector2(0, size * .49f);
            Vector2 left = center + new Vector2(-size * .29f, size * .13f);
            Vector2 right = center + new Vector2(size * .29f, size * .13f);
            Vector2 lowerLeft = center + new Vector2(-size * .20f, -size * .27f);
            Vector2 lowerRight = center + new Vector2(size * .20f, -size * .27f);
            Vector2 bottom = center - Vector2.up * size * .49f;
            Vector2 facet = center + Vector2.up * size * .10f;
            Triangle(mesh, top, left, facet, new Color(.40f, .83f, 1));
            Triangle(mesh, top, facet, right, new Color(.75f, .95f, 1));
            Quad(mesh, left, lowerLeft, bottom, facet, new Color(.05f, .40f, .84f));
            Quad(mesh, facet, bottom, lowerRight, right, new Color(.12f, .63f, 1));
            Triangle(mesh, top, bottom, facet + Vector2.left * size * .08f, new Color(.33f, .77f, 1));
            Color edge = new Color(.66f, .91f, 1);
            Line(mesh, top, left, 1.1f, edge); Line(mesh, left, lowerLeft, 1.1f, edge);
            Line(mesh, lowerLeft, bottom, 1.1f, edge); Line(mesh, bottom, lowerRight, 1.1f, edge);
            Line(mesh, lowerRight, right, 1.1f, edge); Line(mesh, right, top, 1.1f, edge);
            Line(mesh, top, facet, .8f, new Color(.91f, 1, 1));
            Line(mesh, facet, bottom, .7f, new Color(.46f, .87f, 1));
        }

        private static Vector2[] Corners(Rect rect, float cut) => new[]
        {
            new Vector2(rect.xMin + cut, rect.yMin), new Vector2(rect.xMax - cut, rect.yMin),
            new Vector2(rect.xMax, rect.yMin + cut), new Vector2(rect.xMax, rect.yMax - cut),
            new Vector2(rect.xMax - cut, rect.yMax), new Vector2(rect.xMin + cut, rect.yMax),
            new Vector2(rect.xMin, rect.yMax - cut), new Vector2(rect.xMin, rect.yMin + cut)
        };
        private static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        private void Ring(VertexHelper mesh, Vector2 center, float radius, float width, Color tint)
        {
            for (int i = 0; i < 64; i++)
            {
                Vector2 a = Direction(i * Mathf.PI / 32), b = Direction((i + 1) * Mathf.PI / 32);
                Quad(mesh, center + a * (radius - width), center + a * (radius + width), center + b * (radius + width), center + b * (radius - width), tint);
            }
        }
        private void Disc(VertexHelper mesh, Vector2 center, float radius, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, tint * color, Vector2.zero);
            for (int i = 0; i < 48; i++)
            {
                Color edge = tint; edge.a = 0;
                mesh.AddVert(center + Direction(i * Mathf.PI / 24) * radius, edge * color, Vector2.zero);
            }
            for (int i = 0; i < 48; i++) mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 48);
        }
        private void Diamond(VertexHelper mesh, Vector2 center, float size, Color tint) =>
            Quad(mesh, center + Vector2.up * size, center + Vector2.right * size, center - Vector2.up * size, center - Vector2.right * size, tint);
        private void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint)
        {
            Vector2 normal = new Vector2(-(b - a).y, (b - a).x).normalized * width * .5f;
            Quad(mesh, a - normal, a + normal, b + normal, b - normal, tint);
        }
        private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int start = mesh.currentVertCount; tint *= color;
            mesh.AddVert(a, tint, Vector2.zero); mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero); mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2); mesh.AddTriangle(start, start + 2, start + 3);
        }
        private void Triangle(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Color tint)
        {
            int start = mesh.currentVertCount; tint *= color;
            mesh.AddVert(a, tint, Vector2.zero); mesh.AddVert(b, tint, Vector2.zero); mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
        }
    }
}
