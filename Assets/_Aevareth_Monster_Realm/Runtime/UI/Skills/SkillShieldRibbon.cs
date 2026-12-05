using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Draws one depth half of the authored shield orbit.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkillShieldRibbon : MaskableGraphic
    {
        private const float Turn = 2f * Mathf.PI;
        private const int Sections = 7, Rows = 4;

        [Tooltip("Draw sectors on the far side of the monster.")]
        public bool Rear;
        public ElementalShieldStyle Style;
        public Texture2D Current => Style != null ? Style.Master : null;
        public override Texture mainTexture => Current != null ? Current : base.mainTexture;

        private Vector2 _center, _radius;
        private float _flow, _envelope, _recoil, _exit, _impactSide, _reflection;
        private bool _softFlash;

        public void SetSample(Vector2 center, Vector2 radius, float flow, float envelope, float recoil, float exit,
            bool reducedFlash, float impactSide = 1f, float reflection = 0f)
        {
            if (Current == null || envelope <= .001f || radius.x < 1f || radius.y < 1f) { Hide(); return; }
            if (enabled && _center == center && _radius == radius && _flow == flow && _envelope == envelope &&
                _recoil == recoil && _exit == exit && _softFlash == reducedFlash && _impactSide == impactSide &&
                _reflection == reflection) return;
            _center = center; _radius = radius;
            _flow = flow; _envelope = envelope; _recoil = recoil; _exit = exit; _softFlash = reducedFlash;
            _impactSide = impactSide; _reflection = reflection;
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
            if (_envelope <= .001f || Style == null) return;

            float phase = Mathf.Repeat(_flow / Mathf.Max(.1f, Style.Period), 1f) * Turn;
            float direction = Style.SpinDirection < 0 ? -1f : 1f;
            float opacity = _envelope * Style.Opacity * (_softFlash ? .59f : 1f);
            if (Style.Element == MapElement.Water)
            {
                DrawWaterShields(mesh, .38f + phase * direction, opacity);
                return;
            }
            DrawBand(mesh, .38f + phase * direction, 1f, opacity);
            DrawBand(mesh, 1.72f - phase * direction, -1f, opacity * .67f);
            DrawFragments(mesh, phase * direction, opacity);
        }

        private void DrawWaterShields(VertexHelper mesh, float phase, float opacity)
        {
            const int shieldCount = 3;
            float halfSize = Mathf.Min(_radius.x, _radius.y) * .54f;
            Color artwork = color;
            artwork.a *= opacity;
            for (int shield = 0; shield < shieldCount; shield++)
            {
                float angle = phase + shield * Turn / shieldCount;
                float depth = Mathf.Sin(angle);
                if (Rear != (depth < 0f)) continue;

                float side = Mathf.Cos(angle);
                var center = _center + new Vector2(side * _radius.x, -depth * _radius.y);
                float scale = .94f + .06f * depth + .06f * ImpactAt(side);
                float roll = side * .14f;
                var right = new Vector2(Mathf.Cos(roll), Mathf.Sin(roll)) * (halfSize * scale);
                var up = new Vector2(-right.y, right.x);
                int start = mesh.currentVertCount;
                mesh.AddVert(center - right - up, artwork, Vector2.zero);
                mesh.AddVert(center - right + up, artwork, Vector2.up);
                mesh.AddVert(center + right + up, artwork, Vector2.one);
                mesh.AddVert(center + right - up, artwork, Vector2.right);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }

        private void DrawBand(VertexHelper mesh, float phase, float bank, float opacity)
        {
            int panels = Mathf.Max(2, Style.PanelCount);
            float spacing = Turn / panels;
            for (int panel = 0; panel < panels; panel++)
            {
                float source = panel * spacing + bank * .24f;
                float halfArc = spacing * Style.ArcCoverage * .5f;
                float start = source + phase - halfArc;
                for (int section = 0; section < Sections; section++)
                {
                    float a = (float)section / Sections, b = (float)(section + 1) / Sections;
                    float from = start + a * halfArc * 2f, to = start + b * halfArc * 2f;
                    float nearA = Mathf.Sin(from), nearB = Mathf.Sin(to);
                    bool startHere = Rear == (nearA < 0f), endHere = Rear == (nearB < 0f);
                    if (!startHere && !endHere) continue;
                    if (startHere != endHere)
                    {
                        float seam = nearA / (nearA - nearB);
                        if (startHere) { to = Mathf.Lerp(from, to, seam); b = Mathf.Lerp(a, b, seam); }
                        else { from = Mathf.Lerp(from, to, seam); a = Mathf.Lerp(a, b, seam); }
                    }

                    int index = mesh.currentVertCount;
                    AddSlice(mesh, from, phase, a, bank, opacity);
                    AddSlice(mesh, to, phase, b, bank, opacity);
                    for (int row = 0; row < Rows - 1; row++)
                    {
                        int at = index + row;
                        mesh.AddTriangle(at, at + Rows, at + 1);
                        mesh.AddTriangle(at + 1, at + Rows, at + Rows + 1);
                    }
                }
            }
        }

        private void AddSlice(VertexHelper mesh, float angle, float phase, float progress, float bank, float opacity)
        {
            float depth = Mathf.Sin(angle), side = Mathf.Cos(angle);
            float wave = Style.Wave * Mathf.Sin(angle * 3f - phase * 2f);
            float impact = ImpactAt(side);
            float radius = _radius.x * (1f + .037f * wave + .09f * impact + .09f * _exit);
            float pitch = bank * Style.Tilt * radius;
            float lift = _radius.y * (bank > 0 ? .86f : .62f);
            var point = _center + new Vector2(side * radius, -depth * lift + side * pitch + bank * _radius.y * .12f);
            var tangent = new Vector2(-depth * radius, -side * lift - depth * pitch).normalized;
            var across = new Vector2(-tangent.y, tangent.x);
            float taper = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress, 1f - progress) * 5.2f);
            float width = radius * Style.BandWidth * (bank > 0 ? 1f : .73f);
            width *= (.67f + .33f * taper) * (1f + .15f * wave + .29f * impact) * (1f - .31f * _exit);
            float flash = _softFlash ? .35f : 1f;
            float localAlpha = opacity * taper * (.78f + .15f * depth + .22f * impact * flash);
            float artAngle = angle - phase + .10f * Style.Wave * depth;
            var uvDirection = new Vector2(Mathf.Cos(artAngle), Mathf.Sin(artAngle));
            float rebound = _reflection * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f + side * _impactSide) * .5f));
            var tint = Color.Lerp(color, Style.Highlight, (.27f * impact + .28f * rebound) * flash);

            AddVertex(mesh, point - across * width, uvDirection, 0f, tint, 0f);
            AddVertex(mesh, point - across * width * .54f, uvDirection, .26f, tint, localAlpha);
            AddVertex(mesh, point + across * width * .45f, uvDirection, .76f, tint, localAlpha);
            AddVertex(mesh, point + across * width, uvDirection, 1f, tint, 0f);
        }

        private void AddVertex(VertexHelper mesh, Vector2 point, Vector2 uvDirection, float radial, Color tint, float alpha)
        {
            tint.a *= Mathf.Clamp01(alpha);
            float sourceRadius = Mathf.Lerp(Style.UvRadii.x, Style.UvRadii.y, radial);
            mesh.AddVert(point, tint, Vector2.one * .5f + uvDirection * sourceRadius);
        }

        private float ImpactAt(float side)
        {
            float local = Mathf.Clamp01((1f + side * _impactSide) * .5f);
            return _recoil * Style.Recoil * local * local * local;
        }

        private void DrawFragments(VertexHelper mesh, float phase, float opacity)
        {
            int particles = Mathf.Clamp(Style.Particles, 0, 14);
            for (int i = 0; i < particles; i++)
            {
                float seed = i * .381966f;
                float angle = phase + seed * Turn;
                float depth = Mathf.Sin(angle), side = Mathf.Cos(angle);
                if (Rear != (depth < 0f)) continue;

                float bob = Mathf.Sin(phase * 2f + i * 1.74f);
                float impact = ImpactAt(side);
                float drift = _exit * (.64f + .36f * Mathf.Abs(side));
                float spread = 1f + .25f * impact + Style.ExitDrift.x * drift;
                float y = -depth * _radius.y * .88f + _radius.y *
                    (.39f * bob + (seed % 1f - .5f) * .32f + Style.ExitDrift.y * drift);
                var center = _center + new Vector2(side * _radius.x * spread, y);
                center.x += _impactSide * _reflection * _radius.x * .42f * impact;
                float size = Mathf.Clamp(_radius.x * (.027f + (i % 3) * .008f), 2f, 12f) * (1f + .68f * impact);
                Vector2 uv = Vector2.one * .5f + new Vector2(Mathf.Cos(seed * Turn), Mathf.Sin(seed * Turn)) *
                    Mathf.Lerp(Style.UvRadii.x, Style.UvRadii.y, .67f);
                var tint = color;
                tint.a *= opacity * (.30f + .31f * Mathf.Abs(depth) + .15f * impact);
                var edge = tint;
                edge.a = 0f;
                float length = size * Mathf.Lerp(1f, 1.85f, Style.Wave);
                int at = mesh.currentVertCount;
                mesh.AddVert(center, tint, uv);
                mesh.AddVert(center + Vector2.left * size, edge, uv + Vector2.left * .018f);
                mesh.AddVert(center + Vector2.up * length, edge, uv + Vector2.up * .018f);
                mesh.AddVert(center + Vector2.right * size, edge, uv + Vector2.right * .018f);
                mesh.AddVert(center + Vector2.down * length, edge, uv + Vector2.down * .018f);
                for (int k = 0; k < 4; k++) mesh.AddTriangle(at, at + 1 + k, at + 1 + (k + 1) % 4);
            }
        }
    }
}
