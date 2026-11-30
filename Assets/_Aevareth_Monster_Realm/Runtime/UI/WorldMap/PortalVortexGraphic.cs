using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Draws the passage transition: a luminous vortex that blooms from the portal until it covers the screen, then unwinds from the
    /// arrival point to reveal the destination. One mesh with vertex colours only, so it is a single draw call and needs no texture.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PortalVortexGraphic : MaskableGraphic
    {
        /// <summary>One animation frame. <see cref="Extent"/> is the radius of the veil's edge as a share of the full cover.</summary>
        public struct Frame
        {
            /// <summary>True while closing: the veil fills the circle. False while opening: the veil is everything outside the circle.</summary>
            public bool VeilInside;
            public float Extent, Spin, Glow, Sparkle, Time;
            /// <summary>Centre of the vortex in this graphic's local space.</summary>
            public Vector2 Center;
            public Color Element;
            /// <summary>No twinkle or pulse (reduced flash).</summary>
            public bool Steady;
        }

        private const int Segments = 120, Arms = 5, ArmSteps = 26, Sparkles = 36;
        private static readonly Color Gold = new Color(1f, .93f, .72f, 1f);
        private Frame _frame = new Frame { VeilInside = true, Element = Color.white };
        private static readonly float[] InsideSamples = { 0f, .12f, .30f, .55f, 1f }, OutsideSamples = { 0f, .2f, .45f, .7f, 1f };
        private Color _deep, _middle, _bright;
        private float _full;

        public Frame Current => _frame;

        public void SetFrame(Frame frame)
        {
            frame.Extent = Clean(frame.Extent, 0f, 1f);
            frame.Glow = Clean(frame.Glow, 0f, 1f);
            frame.Sparkle = Clean(frame.Sparkle, 0f, 1f);
            if (float.IsNaN(frame.Spin) || float.IsInfinity(frame.Spin)) frame.Spin = 0f;
            if (float.IsNaN(frame.Center.x) || float.IsNaN(frame.Center.y)) frame.Center = Vector2.zero;
            _frame = frame;
            SetVerticesDirty();
        }

        private static float Square(float value) => value * value;
        private static float Clean(float value, float min, float max) => float.IsNaN(value) ? min : Mathf.Clamp(value, min, max);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            bool inside = _frame.VeilInside;
            if (inside && _frame.Extent <= 0f) return;

            float unit = Mathf.Min(rect.width, rect.height);
            Vector2 center = _frame.Center;
            float farthest = Mathf.Sqrt(Mathf.Max(Square(rect.xMin - center.x), Square(rect.xMax - center.x)) +
                Mathf.Max(Square(rect.yMin - center.y), Square(rect.yMax - center.y)));
            float rimWidth = unit * .036f;
            // The veil edge passes every corner, glow included, at full extent. The outer polygon encloses the corners between vertices.
            float full = farthest + rimWidth * 2.2f;
            float outer = farthest / Mathf.Cos(Mathf.PI / Segments) + 2f;
            float extent = Mathf.SmoothStep(0f, 1f, _frame.Extent);
            float radius = extent * full;
            if (!inside && radius >= full) return;

            // A palette from the world's element: a saturated deep tone, a vivid mid-tone and a pale glowing tint, all of one hue.
            Color.RGBToHSV(new Color(Mathf.Clamp01(_frame.Element.r), Mathf.Clamp01(_frame.Element.g), Mathf.Clamp01(_frame.Element.b)),
                out float hue, out float saturation, out _);
            saturation = Mathf.Clamp(saturation, .45f, .95f);
            _deep = Color.HSVToRGB(hue, Mathf.Min(1f, saturation * .9f + .15f), .26f);
            _middle = Color.HSVToRGB(hue, Mathf.Min(1f, saturation * .9f + .10f), .92f);
            _bright = Color.HSVToRGB(hue, saturation * .35f, 1f);
            _full = full;
            Color bright = _bright;
            float glow = _frame.Glow;
            float bell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(_frame.Extent));
            float rim = Mathf.Min(rimWidth, Mathf.Max(2f, radius * .5f));
            Color hot = Color.Lerp(Gold, Color.white, .55f);

            // A hole that has only just started to open is still filled, so no pinprick of the world shows at the instant of the reveal.
            float filled = 1f - Mathf.SmoothStep(0f, rim * 2f, radius);
            if (!inside && filled > 0f) AddDisc(mesh, center, Mathf.Max(radius, rim * 1.2f) + rim * .4f, WithAlpha(Veil(0f), filled));

            // Base veil and its glowing rim: one column of coloured vertices per angle, joined into bands. Both phases colour the veil
            // from the same field, so the end of the bloom and the start of the unwinding are the same picture.
            const int columns = 10;
            int first = mesh.currentVertCount;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                float edge = Edge(radius, angle, bell);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                if (inside)
                {
                    float last = Mathf.Max(0f, edge - rim * 1.6f);
                    foreach (float t in InsideSamples) Vertex(mesh, center + dir * (last * t), Veil(last * t));
                    Vertex(mesh, center + dir * Mathf.Max(0f, edge - rim * .8f), bright);
                    Vertex(mesh, center + dir * Mathf.Max(0f, edge - rim * .15f), hot);
                    Vertex(mesh, center + dir * (edge + rim * .25f), WithAlpha(Gold, .8f * glow));
                    Vertex(mesh, center + dir * (edge + rim * 1.0f), WithAlpha(bright, .45f * glow));
                    Vertex(mesh, center + dir * (edge + rim * 2.0f), WithAlpha(bright, 0f));
                }
                else
                {
                    Vertex(mesh, center + dir * Mathf.Max(0f, edge - rim * 2.0f), WithAlpha(bright, 0f));
                    Vertex(mesh, center + dir * Mathf.Max(0f, edge - rim * 1.0f), WithAlpha(bright, .45f * glow));
                    Vertex(mesh, center + dir * Mathf.Max(0f, edge - rim * .25f), WithAlpha(Gold, .8f * glow));
                    Vertex(mesh, center + dir * (edge + rim * .15f), hot);
                    Vertex(mesh, center + dir * (edge + rim * .8f), bright);
                    float near = edge + rim * 1.6f, far = Mathf.Max(outer, near);
                    foreach (float t in OutsideSamples)
                    {
                        float r = Mathf.Lerp(near, far, t);
                        Vertex(mesh, center + dir * r, Veil(r));
                    }
                }
                if (i == Segments) continue;
                int start = first + i * columns;
                for (int band = 0; band < columns - 1; band++)
                {
                    int a = start + band, b = a + columns;
                    mesh.AddTriangle(a, a + 1, b + 1);
                    mesh.AddTriangle(a, b + 1, b);
                }
            }

            AddEchoRing(mesh, center, inside ? radius * .80f : radius + rim * 3.6f, rim * .45f, bell, bright, glow * (inside ? .22f : .28f));
            AddArms(mesh, center, inside ? radius * .05f : radius + rim * 1.8f, inside ? radius - rim * 1.6f : outer * .97f,
                unit, full, bright, .42f);
            AddSparkles(mesh, center, radius, rim, unit, full, inside, extent);
        }

        // The vortex's colour at a distance from its centre: a glowing core, a vivid body and a deep vignette towards the screen corners.
        private Color Veil(float distance)
        {
            float n = _full > 0f ? Mathf.Max(0f, distance) / _full : 0f;
            Color core = Color.Lerp(_middle, Color.white, .9f * _frame.Glow);
            if (n < .22f) return Color.Lerp(core, Color.Lerp(_middle, _bright, .45f), Mathf.SmoothStep(0f, 1f, n / .22f));
            if (n < .55f) return Color.Lerp(Color.Lerp(_middle, _bright, .45f), _middle, Mathf.SmoothStep(0f, 1f, (n - .22f) / .33f));
            return Color.Lerp(_middle, _deep, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - .40f) / .62f)));
        }

        private void AddDisc(VertexHelper mesh, Vector2 center, float radius, Color tint)
        {
            int first = mesh.currentVertCount;
            Vertex(mesh, center, tint);
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                Vertex(mesh, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, tint);
            }
            for (int i = 0; i < Segments; i++) mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % Segments);
        }

        // A clean circle with only a faint ripple travelling round it, so the rim reads as moving light rather than a lumpy blob.
        private float Edge(float radius, float angle, float bell)
        {
            float phase = _frame.Spin;
            return radius * (1f + .016f * bell * Mathf.Sin(7f * angle + phase * 1.4f) + .009f * bell * Mathf.Sin(4f * angle - phase * 1.9f));
        }

        private void Vertex(VertexHelper mesh, Vector2 position, Color tint) => mesh.AddVert(position, tint * color, Vector2.zero);

        private static Color WithAlpha(Color tint, float alpha) { tint.a = Mathf.Clamp01(alpha); return tint; }

        // A faint ripple trailing the rim, so the edge has depth.
        private void AddEchoRing(VertexHelper mesh, Vector2 center, float radius, float half, float bell, Color tint, float alpha)
        {
            if (radius <= half || alpha <= .005f) return;
            int first = mesh.currentVertCount;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                float edge = Edge(radius, angle, bell);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vertex(mesh, center + dir * (edge - half), WithAlpha(tint, 0f));
                Vertex(mesh, center + dir * edge, WithAlpha(tint, alpha));
                Vertex(mesh, center + dir * (edge + half), WithAlpha(tint, 0f));
                if (i == Segments) continue;
                int a = first + i * 3;
                for (int band = 0; band < 2; band++)
                {
                    mesh.AddTriangle(a + band, a + band + 1, a + band + 4);
                    mesh.AddTriangle(a + band, a + band + 4, a + band + 3);
                }
            }
        }

        // Soft-edged ribbons curling around the centre: they carry the spin inside the veil.
        private void AddArms(VertexHelper mesh, Vector2 center, float from, float to, float unit, float full, Color tint, float alpha)
        {
            if (to - from < unit * .05f) return;
            float reference = unit * .5f;
            for (int arm = 0; arm < Arms; arm++)
            {
                float baseAngle = _frame.Spin * 1.15f + arm * Mathf.PI * 2f / Arms;
                int first = mesh.currentVertCount;
                for (int step = 0; step <= ArmSteps; step++)
                {
                    float t = step / (float)ArmSteps;
                    float r = Mathf.Lerp(from, to, t);
                    float twist = 2.3f / reference;
                    float angle = baseAngle + twist * r;
                    float slope = twist * r;
                    Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 tangent = (radial + new Vector2(-radial.y, radial.x) * slope).normalized;
                    Vector2 normal = new Vector2(-tangent.y, tangent.x);
                    float half = unit * (.008f + .032f * Mathf.Clamp01(r / full));
                    float fade = Mathf.SmoothStep(0f, 1f, t / .22f) * (1f - Mathf.SmoothStep(0f, 1f, (t - .72f) / .28f));
                    float a = alpha * fade * Mathf.Lerp(.6f, 1f, _frame.Glow);
                    Vector2 point = center + radial * r;
                    Vertex(mesh, point - normal * half, WithAlpha(tint, 0f));
                    Vertex(mesh, point, WithAlpha(tint, a));
                    Vertex(mesh, point + normal * half, WithAlpha(tint, 0f));
                    if (step == ArmSteps) continue;
                    int v = first + step * 3;
                    for (int band = 0; band < 2; band++)
                    {
                        mesh.AddTriangle(v + band, v + band + 1, v + band + 4);
                        mesh.AddTriangle(v + band, v + band + 4, v + band + 3);
                    }
                }
            }
        }

        // Motes of light shed by the rim; once the screen is covered they drift through it.
        private void AddSparkles(VertexHelper mesh, Vector2 center, float radius, float rim, float unit, float full, bool inside, float extent)
        {
            if (_frame.Sparkle <= .01f) return;
            float spread = Mathf.Lerp(rim * 3.2f, full * .8f, inside ? Mathf.SmoothStep(.55f, 1f, extent) : 1f - Mathf.SmoothStep(0f, .5f, extent));
            for (int k = 0; k < Sparkles; k++)
            {
                float angle = Hash(k, 1) * Mathf.PI * 2f + _frame.Spin * (.5f + Hash(k, 2));
                float r = radius + (Hash(k, 3) - .5f) * spread * 2f;
                if (r < 0f || (!inside && r < radius + rim * .3f)) continue;
                float twinkle = _frame.Steady ? .8f : .55f + .45f * Mathf.Sin(_frame.Time * (2f + 3f * Hash(k, 5)) + 6.28f * Hash(k, 6));
                float alpha = _frame.Sparkle * twinkle;
                float size = unit * (.010f + .016f * Hash(k, 4)) * (.65f + .35f * twinkle);
                Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
                Color tint = Color.Lerp(Gold, Color.white, Hash(k, 7));
                int v = mesh.currentVertCount;
                Vertex(mesh, point, WithAlpha(tint, alpha));
                Vertex(mesh, point + Vector2.up * size * 2.4f, WithAlpha(tint, 0f));
                Vertex(mesh, point + Vector2.right * size * 1.4f, WithAlpha(tint, 0f));
                Vertex(mesh, point + Vector2.down * size * 2.4f, WithAlpha(tint, 0f));
                Vertex(mesh, point + Vector2.left * size * 1.4f, WithAlpha(tint, 0f));
                mesh.AddTriangle(v, v + 1, v + 2); mesh.AddTriangle(v, v + 2, v + 3);
                mesh.AddTriangle(v, v + 3, v + 4); mesh.AddTriangle(v, v + 4, v + 1);
            }
        }

        private static float Hash(int index, int salt)
        {
            float value = Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.5453f;
            return value - Mathf.Floor(value);
        }
    }
}
