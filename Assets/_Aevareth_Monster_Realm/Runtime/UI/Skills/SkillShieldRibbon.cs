using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>One visible half of an authored water current. Both halves sample the same projected orbit.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillShieldRibbon : MaskableGraphic
    {
        [Tooltip("Draw the far half on the authored canvas behind the monster.")]
        public bool Rear;
        [Tooltip("Painted current unwrapped along the orbit, with foam along the upper edge.")]
        public Texture2D Current;
        [SerializeField, Range(.15f, .9f)] private float _turnsPerSecond = .42f;
        [SerializeField, Range(.045f, .16f)] private float _ribbonWidth = .128f;
        [SerializeField] private Color _deepWater = new Color(.69f, .84f, .96f);
        [SerializeField] private Color _surface = new Color(.92f, 1f, 1f);
        [SerializeField] private Color _foam = new Color(.97f, 1f, .93f);

        public override Texture mainTexture => Current != null ? Current : base.mainTexture;

        private const int Segments = 40, Rows = 8;
        private const float Turn = 2f * Mathf.PI;
        private Vector2 _center, _radius;
        private float _flow, _envelope, _recoil, _exit;
        private bool _softFlash;

        public void SetSample(Vector2 center, Vector2 radius, float flow, float envelope, float recoil, float exit, bool reducedFlash)
        {
            if (envelope <= .001f || radius.x < 1f || radius.y < 1f) { Hide(); return; }
            if (enabled && _center == center && _radius == radius && _flow == flow && _envelope == envelope &&
                _recoil == recoil && _exit == exit && _softFlash == reducedFlash) return;
            _center = center; _radius = radius;
            _flow = flow; _envelope = envelope; _recoil = recoil; _exit = exit; _softFlash = reducedFlash;
            enabled = true;
            SetVerticesDirty();
        }

        public void Hide()
        {
            _envelope = 0f;
            if (enabled) enabled = false;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_envelope <= .001f) return;

            float phase = Mathf.Repeat(_flow * _turnsPerSecond, 1f) * Turn;
            float firstAngle = Rear ? Mathf.PI : 0f;
            float opacity = _envelope * (_softFlash ? .64f : 1f);
            float width = Mathf.Clamp(_radius.x * _ribbonWidth, 8f, 29f) * (1f - .42f * _exit);
            for (int i = 0; i <= Segments; i++)
            {
                float angle = firstAngle + Mathf.PI * i / Segments;
                Vector2 point = OrbitPoint(angle, phase, out Vector2 tangent);
                var across = new Vector2(-tangent.y, tangent.x);
                float depth = Mathf.Sin(angle);
                float crest = Mathf.Max(Crest(angle - phase), .72f * Crest(angle - phase + 2.55f));
                float ripple = .5f + .5f * Mathf.Sin(angle * 11f - phase * 3f);
                float halfWidth = width * (.69f + .31f * crest + .12f * ripple + .15f * depth + .22f * _recoil);
                float crestWidth = halfWidth * (1f + .32f * crest);
                float localAlpha = opacity * (.79f + .17f * depth) * (.78f + .22f * crest);
                float foam = localAlpha * (.80f + .18f * crest + .05f * _recoil);
                float u = (angle - phase) / Mathf.PI;

                AddVertex(mesh, point - across * crestWidth, _foam, 0f, u, .98f);
                AddVertex(mesh, point - across * crestWidth * .83f, _foam, foam * .78f, u, .92f);
                AddVertex(mesh, point - across * crestWidth * .60f, _foam, foam, u, .81f);
                AddVertex(mesh, point - across * crestWidth * .28f, _surface, localAlpha, u, .67f);
                AddVertex(mesh, point + across * halfWidth * .12f, _surface, localAlpha * .86f, u, .49f);
                AddVertex(mesh, point + across * halfWidth * .48f, _surface, localAlpha, u, .30f);
                AddVertex(mesh, point + across * halfWidth * .77f, _deepWater, localAlpha * .90f, u, .11f);
                AddVertex(mesh, point + across * halfWidth, _deepWater, 0f, u, .02f);

                if (i == 0) continue;
                int previous = (i - 1) * Rows;
                int current = i * Rows;
                for (int row = 0; row < Rows - 1; row++)
                {
                    mesh.AddTriangle(previous + row, current + row, current + row + 1);
                    mesh.AddTriangle(previous + row, current + row + 1, previous + row + 1);
                }
            }

            // Two uneven foam wakes travel with the current into and out of the actual rear render layer.
            AddWake(mesh, phase, .1f, 1f, opacity);
            AddWake(mesh, phase, -2.55f, .74f, opacity);
        }

        private Vector2 OrbitPoint(float angle, float phase, out Vector2 tangent)
        {
            float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
            float ripplePhase = angle * 3f - phase * 2f;
            float ripple = _radius.y * (.072f + _recoil * .054f);
            tangent = new Vector2(-_radius.x * sine,
                _radius.y * (-cosine - .19f * sine) + 3f * ripple * Mathf.Cos(ripplePhase)).normalized;
            return _center + new Vector2(_radius.x * cosine,
                _radius.y * (-sine + .19f * cosine) + ripple * Mathf.Sin(ripplePhase));
        }

        private void AddWake(VertexHelper mesh, float phase, float offset, float strength, float opacity)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = phase + offset - i * .23f;
                float depth = Mathf.Sin(angle);
                if (Rear != (depth < 0f)) continue;
                Vector2 point = OrbitPoint(angle, phase, out Vector2 tangent);
                var across = new Vector2(-tangent.y, tangent.x);
                float taper = 1f - i * .18f;
                float drop = Mathf.Clamp(_radius.x * .037f, 2.5f, 7f) * taper;
                point -= across * (drop * (3.2f + i * .36f) + 12f * _exit);
                float alpha = opacity * strength * taper * Mathf.SmoothStep(.15f, .93f, Mathf.Abs(depth));
                int start = mesh.currentVertCount;
                AddVertex(mesh, point, _foam, alpha, .31f, .90f);
                AddVertex(mesh, point + tangent * (drop * 1.45f), _surface, 0f, .30f, .88f);
                AddVertex(mesh, point + across * drop, _surface, 0f, .31f, .86f);
                AddVertex(mesh, point - tangent * drop, _surface, 0f, .32f, .88f);
                AddVertex(mesh, point - across * drop, _foam, 0f, .31f, .94f);
                for (int side = 0; side < 4; side++)
                    mesh.AddTriangle(start, start + side + 1, start + (side + 1) % 4 + 1);
            }
        }

        private static float Crest(float angle)
        {
            float arc = .5f + .5f * Mathf.Cos(angle);
            return arc * arc * arc * arc;
        }

        private static void AddVertex(VertexHelper mesh, Vector2 point, Color tint, float alpha, float u, float v)
        {
            tint.a *= alpha;
            mesh.AddVert(new Vector3(point.x, point.y, 0f), tint, new Vector2(u, v));
        }
    }
}
