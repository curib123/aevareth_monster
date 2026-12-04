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
        [SerializeField, Range(.15f, .9f)] private float _turnsPerSecond = .42f;
        [SerializeField, Range(.045f, .14f)] private float _ribbonWidth = .092f;
        [SerializeField] private Color _deepWater = new Color(.035f, .29f, .42f);
        [SerializeField] private Color _surface = new Color(.18f, .71f, .79f);
        [SerializeField] private Color _foam = new Color(.87f, .99f, .94f);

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
            float opacity = _envelope * (_softFlash ? .58f : 1f);
            float width = Mathf.Clamp(_radius.x * _ribbonWidth, 6f, 20f) * (1f - .42f * _exit);
            for (int i = 0; i <= Segments; i++)
            {
                float angle = firstAngle + Mathf.PI * i / Segments;
                Vector2 point = OrbitPoint(angle, phase, out Vector2 tangent);
                var across = new Vector2(-tangent.y, tangent.x);
                float depth = Mathf.Sin(angle);
                float crest = Mathf.Max(Crest(angle - phase), .72f * Crest(angle - phase + 2.55f));
                float ripple = .5f + .5f * Mathf.Sin(angle * 11f - phase * 3f);
                float halfWidth = width * (.55f + .45f * crest + .16f * ripple + .12f * depth + .28f * _recoil);
                float localAlpha = opacity * (.74f + .21f * depth) * (.57f + .43f * crest);
                float foam = localAlpha * (.18f + .76f * crest * (.45f + .55f * ripple) + .09f * _recoil);

                AddVertex(mesh, point - across * halfWidth, _surface, 0f);
                AddVertex(mesh, point - across * halfWidth * .76f, _deepWater, localAlpha * .93f);
                AddVertex(mesh, point - across * halfWidth * .47f, _surface, localAlpha * .87f);
                AddVertex(mesh, point - across * halfWidth * .23f, _foam, foam);
                AddVertex(mesh, point + across * halfWidth * .03f, _surface, localAlpha * .39f);
                AddVertex(mesh, point + across * halfWidth * .40f, _surface, localAlpha * .51f);
                AddVertex(mesh, point + across * halfWidth * .71f, _foam, foam * .53f);
                AddVertex(mesh, point + across * halfWidth, _foam, 0f);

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
                float drop = Mathf.Clamp(_radius.x * .031f, 2f, 6f) * taper;
                point += across * (drop * (2f + i * .58f) + 10f * _exit);
                float alpha = opacity * strength * taper * Mathf.SmoothStep(.14f, .75f, Mathf.Abs(depth));
                int start = mesh.currentVertCount;
                AddVertex(mesh, point, _foam, alpha);
                AddVertex(mesh, point + tangent * (drop * 2.2f), _surface, 0f);
                AddVertex(mesh, point + across * drop, _surface, 0f);
                AddVertex(mesh, point - tangent * drop, _surface, 0f);
                AddVertex(mesh, point - across * drop, _surface, 0f);
                for (int side = 0; side < 4; side++)
                    mesh.AddTriangle(start, start + side + 1, start + (side + 1) % 4 + 1);
            }
        }

        private static float Crest(float angle)
        {
            float arc = .5f + .5f * Mathf.Cos(angle);
            return arc * arc * arc * arc;
        }

        private static void AddVertex(VertexHelper mesh, Vector2 point, Color tint, float alpha)
        {
            tint.a *= alpha;
            mesh.AddVert(new Vector3(point.x, point.y, 0f), tint, Vector2.zero);
        }
    }
}
