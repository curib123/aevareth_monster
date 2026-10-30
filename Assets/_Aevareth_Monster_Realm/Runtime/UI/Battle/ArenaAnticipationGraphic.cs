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
        private float _time, _intensity;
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
            Opacity = build * fade * (_reduced ? Mathf.Min(.035f, _intensity) : _intensity);
            raycastTarget = false;
            SetVerticesDirty();
        }

        public void ResetEffect() { _time = 0f; Opacity = 0f; SetVerticesDirty(); }
        protected override void OnDisable() { ResetEffect(); base.OnDisable(); }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (Opacity <= 0f) return;
            Color tint = BattleSkillGraphic.ElementColor(_element); tint.a = Opacity;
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
