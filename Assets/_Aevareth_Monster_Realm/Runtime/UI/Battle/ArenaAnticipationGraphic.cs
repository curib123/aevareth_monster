using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Slow elemental edge curtains confined to the arena, clear of combat HUD and controls.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArenaAnticipationGraphic : MaskableGraphic
    {
        private MapElement _element;
        private float _time, _intensity, _impact;
        private bool _reduced;
        public float Opacity { get; private set; }

        public void Sample(MapElement element, float canonicalTime, float intensity, bool reducedMotion)
        {
            _element = element;
            _time = float.IsNaN(canonicalTime) || float.IsInfinity(canonicalTime) ? 0f : Mathf.Clamp01(canonicalTime);
            _intensity = float.IsNaN(intensity) ? 0f : Mathf.Clamp(intensity, 0f, .18f);
            _reduced = reducedMotion;
            float build = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .27f, _time));
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.27f, .53f, _time));
            // Let the arena react after contact without flashing over the impact frame.
            // The same authored intensity and accessibility cap govern both phases.
            _impact = _reduced ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.53f, .58f, _time)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, .86f, _time)));
            Opacity = Mathf.Max(build * fade, _impact * .7f) * (_reduced ? Mathf.Min(.035f, _intensity) : _intensity);
            raycastTarget = false;
            SetVerticesDirty();
        }

        public void ResetEffect() { _time = 0f; _impact = 0f; Opacity = 0f; SetVerticesDirty(); }
        protected override void OnDisable() { ResetEffect(); base.OnDisable(); }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (Opacity <= 0f) return;
            Color tint = BattleSkillGraphic.ElementColor(_element); tint.a = Opacity;
            if (_time >= .53f)
            {
                ImpactReactions(vertices, tint);
                return;
            }
            float build = _reduced ? .7f : Mathf.SmoothStep(0f, 1f, _time / .27f);
            float edge = 30f + build * 90f;
            Quad(vertices, new Vector2(0, 800), new Vector2(edge, 875), new Vector2(edge, 1470), new Vector2(0, 1550), tint);
            Quad(vertices, new Vector2(1080, 800), new Vector2(1080 - edge, 875), new Vector2(1080 - edge, 1470), new Vector2(1080, 1550), tint);
            // Thin runic rails have a single smooth rise/fall; no flash, distortion or HUD-covering fill.
            tint.a = Mathf.Min(.24f, Opacity * 1.3f);
            for (int i = 0; i < 7; i++)
            {
                float x = 180 + i * 110;
                float length = 20f + build * 30f;
                Quad(vertices, new Vector2(x, 1540), new Vector2(x + length, 1540), new Vector2(x + length, 1543), new Vector2(x, 1543), tint);
                Quad(vertices, new Vector2(x, 810), new Vector2(x + length, 810), new Vector2(x + length, 813), new Vector2(x, 813), tint);
            }
        }

        private void ImpactReactions(VertexHelper vertices, Color tint)
        {
            float age = Mathf.InverseLerp(.53f, .86f, _time);
            float radius = Mathf.Lerp(100f, 470f, Mathf.SmoothStep(0f, 1f, age));
            float aspect = _element == MapElement.Water ? .30f : _element == MapElement.Air ? .40f : .52f;
            float spin = _element == MapElement.Dark ? -age * .65f : age * .35f;
            int segments = _element == MapElement.Electric ? 8 : _element == MapElement.Ice ? 6 : 24;
            tint.a *= .8f;
            // Broken, spreading rings read as an environmental response while staying
            // inside the authored battle stage and leaving controls and health bars clear.
            for (int ring = 0; ring < 2; ring++)
            {
                float r = radius * (ring == 0 ? 1f : .72f);
                for (int i = 0; i < segments; i++)
                {
                    if ((_element == MapElement.Electric || _element == MapElement.Ice) && (i & 1) != ring) continue;
                    float a = (i / (float)segments) * Mathf.PI * 2f + spin;
                    float b = ((i + .72f) / segments) * Mathf.PI * 2f + spin;
                    Vector2 center = new Vector2(540f, 1190f);
                    Vector2 p = center + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * aspect);
                    Vector2 q = center + new Vector2(Mathf.Cos(b) * r, Mathf.Sin(b) * r * aspect);
                    Vector2 normal = new Vector2(-(q - p).y, (q - p).x).normalized * (ring == 0 ? 2.5f : 1.5f);
                    Quad(vertices, p - normal, q - normal, q + normal, p + normal, tint);
                }
            }
        }

        private void Quad(VertexHelper vertices, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int first = vertices.currentVertCount;
            Rect bounds = rectTransform.rect;
            Add(vertices, a, bounds, tint); Add(vertices, b, bounds, tint);
            Add(vertices, c, bounds, tint); Add(vertices, d, bounds, tint);
            vertices.AddTriangle(first, first + 1, first + 2); vertices.AddTriangle(first, first + 2, first + 3);
        }
        private static void Add(VertexHelper vertices, Vector2 point, Rect bounds, Color tint) =>
            vertices.AddVert(bounds.min + Vector2.Scale(point / new Vector2(1080, 1920), bounds.size), tint, Vector2.zero);
    }
}
