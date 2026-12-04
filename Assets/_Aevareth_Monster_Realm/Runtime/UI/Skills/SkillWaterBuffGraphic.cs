using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Draws one depth layer of the upward Restoring Current spiral.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkillWaterBuffGraphic : MaskableGraphic
    {
        public const float LoopSeconds = 3.2f;
        private const float Turn = 2f * Mathf.PI;
        private const float RibbonTurn = Turn * 1.13f;
        private const int Segments = 34, DropCount = 11, BubbleSides = 8;
        private static readonly Vector2 PearlUv = new Vector2(.51f, .90f);

        public bool Rear;
        public RawImage ActivationArtwork;
        public Texture2D RibbonArtwork;
        [SerializeField] private Color _deep = new Color(.025f, .32f, .68f);
        [SerializeField] private Color _current = new Color(.07f, .81f, .96f);
        [SerializeField] private Color _glint = new Color(.73f, .98f, 1f);

        public override Texture mainTexture => RibbonArtwork != null ? RibbonArtwork : base.mainTexture;

        private Rect _bounds;
        private Vector2 _limits;
        private float _age, _fade, _recoil, _exit;
        private bool _reducedMotion, _reducedFlash;
        private float _height, _baseY, _span, _radius, _cycle, _opacity, _settle;

        public void SetSample(Rect bounds, Vector2 horizontalLimits, float age, float fade, float recoil, float exit,
            bool reducedMotion, bool reducedFlash)
        {
            if (bounds.width < 1f || bounds.height < 1f || fade * (1f - exit) <= .001f) { Hide(); return; }
            if (reducedMotion && age > 1.1f) age = 1.1f;
            if (enabled && _bounds == bounds && _limits == horizontalLimits && _age == age && _fade == fade &&
                _recoil == recoil && _exit == exit && _reducedMotion == reducedMotion && _reducedFlash == reducedFlash) return;

            _bounds = bounds;
            _limits = horizontalLimits;
            _age = age;
            _fade = fade;
            _recoil = recoil;
            _exit = exit;
            _reducedMotion = reducedMotion;
            _reducedFlash = reducedFlash;
            enabled = true;
            UpdateArtwork();
            SetVerticesDirty();
        }

        public void Hide()
        {
            if (enabled) enabled = false;
            if (ActivationArtwork != null) ActivationArtwork.enabled = false;
        }

        private float AvailableRadius => Mathf.Max(0f, Mathf.Min(_bounds.center.x - _limits.x, _limits.y - _bounds.center.x) - 14f);
        private float ExitMotion => _reducedMotion ? 0f : _exit;

        private void UpdateArtwork()
        {
            if (ActivationArtwork == null || ActivationArtwork.texture == null) return;
            float rise = Ease(_age, .08f, .65f);
            float alpha = Ease(_age, 0f, .16f) * (1f - Ease(_age, .59f, 1.06f)) * _fade * (1f - _exit);
            alpha *= _reducedFlash ? .25f : .71f;
            ActivationArtwork.enabled = alpha > .002f;
            if (!ActivationArtwork.enabled) return;

            var texture = ActivationArtwork.texture;
            float width = Mathf.Min(2f * AvailableRadius, _bounds.width * 1.20f);
            width *= _reducedMotion ? .91f : Mathf.Lerp(.57f, 1f, rise);
            float height = width * texture.height / Mathf.Max(1f, texture.width);
            height *= _reducedMotion ? .83f : Mathf.Lerp(.22f, .93f, rise);
            ActivationArtwork.rectTransform.sizeDelta = new Vector2(width, height);
            ActivationArtwork.rectTransform.anchoredPosition = new Vector2(_bounds.center.x, _bounds.yMin + height * .36f);
            ActivationArtwork.color = new Color(1f, 1f, 1f, alpha);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_fade <= .001f) return;

            _height = _bounds.height;
            float gather = Ease(_age, 0f, .20f);
            float rise = _reducedMotion ? 1f : Ease(_age, .09f, .70f);
            _settle = Ease(_age, .72f, 1.1f);
            _radius = Mathf.Min(AvailableRadius, _bounds.width * .55f + 10f) * (_reducedMotion ? 1f : Mathf.Lerp(.55f, 1f, gather));
            _baseY = _bounds.yMin + _height * (.08f + .17f * ExitMotion);
            _span = _height * (_reducedMotion ? .64f : Mathf.Lerp(.93f, .64f, _settle) * Mathf.Lerp(.10f, 1f, rise));
            _cycle = _reducedMotion ? .18f : Mathf.Repeat(_age / LoopSeconds + .17f * rise, 1f);
            _opacity = gather * _fade * (1f - _exit) * Mathf.Lerp(1f, .78f, _settle) * (_reducedFlash ? .58f : 1f);

            AddGroundGather(mesh);
            AddRibbon(mesh, 0f, 1f);
            AddRibbon(mesh, .46f, .49f);
            if (rise > .10f) AddBubbles(mesh, rise);
        }

        private void AddGroundGather(VertexHelper mesh)
        {
            float alpha = _opacity * (1f - Ease(_age, .25f, .82f));
            if (alpha <= .002f) return;

            float startAngle = Rear ? Mathf.PI : 0f;
            float drawIn = _reducedMotion ? 0f : Ease(_age, .22f, .78f);
            float width = Mathf.Clamp(_height * .056f, 7f, 26f) * (1f - .34f * drawIn);
            float radius = _radius * Mathf.Lerp(.98f, .72f, drawIn);
            float y = _bounds.yMin + _height * (.035f + .08f * drawIn);
            for (int i = 0; i <= 22; i++)
            {
                float angle = startAngle + i * Mathf.PI / 22f;
                float x = Mathf.Cos(angle), z = -Mathf.Sin(angle) * .24f;
                float shine = .5f + .5f * Mathf.Cos(angle * 2f - _cycle * Turn);
                float u = angle / Mathf.PI - _cycle * 2f;
                int start = mesh.currentVertCount;
                Vertex(mesh, new Vector2(_bounds.center.x + x * (radius - width), y + z * (radius - width)), Color.white, 0f, new Vector2(u, .28f));
                Vertex(mesh, new Vector2(_bounds.center.x + x * radius, y + z * radius), Color.white, alpha * (.55f + .45f * shine), new Vector2(u, .81f));
                Vertex(mesh, new Vector2(_bounds.center.x + x * (radius + width), y + z * (radius + width)), Color.white, 0f, new Vector2(u, .98f));
                if (i == 0) continue;
                mesh.AddTriangle(start - 3, start, start + 1);
                mesh.AddTriangle(start - 3, start + 1, start - 2);
                mesh.AddTriangle(start - 2, start + 1, start + 2);
                mesh.AddTriangle(start - 2, start + 2, start - 1);
            }
        }

        private void AddRibbon(VertexHelper mesh, float offset, float strength)
        {
            float phase = (_cycle + offset) * Turn;
            for (int segment = 0; segment < Segments; segment++)
            {
                float from = (float)segment / Segments, to = (float)(segment + 1) / Segments;
                float a = Mathf.Sin(Angle(from, phase)), b = Mathf.Sin(Angle(to, phase));
                bool startsHere = Rear == (a < 0f), endsHere = Rear == (b < 0f);
                if (!startsHere && !endsHere) continue;
                if (startsHere != endsHere)
                {
                    float crossing = Mathf.Lerp(from, to, a / (a - b));
                    if (startsHere) to = crossing;
                    else from = crossing;
                }

                int start = mesh.currentVertCount;
                AddRibbonSlice(mesh, from, phase, strength);
                AddRibbonSlice(mesh, to, phase, strength);
                for (int row = 0; row < 4; row++)
                {
                    int index = start + row;
                    mesh.AddTriangle(index, index + 5, index + 1);
                    mesh.AddTriangle(index + 1, index + 5, index + 6);
                }
            }
        }

        private static float Angle(float height, float phase) => height * RibbonTurn - phase;

        private void AddRibbonSlice(VertexHelper mesh, float t, float phase, float strength)
        {
            float angle = Angle(t, phase), depth = Mathf.Sin(angle), side = Mathf.Cos(angle);
            float baseRadius = _radius * (1f + .10f * _recoil);
            float radius = baseRadius * (1f - .39f * t);
            float crest = .5f + .5f * Mathf.Cos(Turn * (t - _cycle) + strength * 2f);
            crest *= crest;
            float ends = Ease(t, 0f, .14f) * (1f - Ease(t, .59f, 1f));
            float faceClearance = Rear ? 1f : 1f - .63f * Ease(t, .54f, .96f) * (1f - Ease(Mathf.Abs(side), .18f, .74f));
            float alpha = _opacity * strength * ends * faceClearance * (.83f + .16f * depth) * (.76f + .24f * crest);
            float width = Mathf.Clamp(_height * Mathf.Lerp(.071f, .049f, _settle), 6f, 32f);
            width *= (.51f + .62f * crest) * Mathf.Lerp(.66f, 1f, strength) * (1f - .56f * ExitMotion);
            float depthHeight = _height * .075f;
            float projectedHeight = 1f - .42f * t;
            var point = new Vector2(_bounds.center.x + side * radius, _baseY + t * _span - depth * depthHeight * projectedHeight);
            // Keep the water’s cross-section perpendicular through the steep part of each curl.
            float dx = -depth * RibbonTurn * radius - side * baseRadius * .39f;
            float dy = _span - depthHeight * (side * RibbonTurn * projectedHeight - depth * .42f);
            var edge = new Vector2(-dy, dx).normalized * width;
            float u = 2f * (t - _cycle) + .37f * strength;
            Vertex(mesh, point - edge, Color.white, 0f, new Vector2(u, .08f));
            Vertex(mesh, point - edge * .73f, Color.white, alpha, new Vector2(u, .24f));
            Vertex(mesh, point - edge * .10f, Color.white, alpha, new Vector2(u, .58f));
            Vertex(mesh, point + edge * .52f, Color.white, alpha * (.81f + .19f * crest), new Vector2(u, .86f));
            Vertex(mesh, point + edge, Color.white, 0f, new Vector2(u, .98f));
        }

        private void AddBubbles(VertexHelper mesh, float rise)
        {
            for (int i = 0; i < DropCount; i++)
            {
                float travel = Mathf.Repeat(_cycle + i / (float)DropCount, 1f);
                float angle = Turn * (i * .381966f + travel * .84f - _cycle);
                float depth = Mathf.Sin(angle);
                if (Rear != (depth < 0f)) continue;

                bool droplet = i % 3 == 0;
                float radius = _radius * (1f - .52f * travel) * (droplet ? .94f : 1.02f);
                float x = _bounds.center.x + Mathf.Cos(angle) * radius;
                float y = _baseY + travel * _span * 1.14f - depth * _height * .085f;
                float size = Mathf.Clamp(_height * (droplet ? .014f : .022f), 2f, 10f) * (.90f + .18f * depth);
                float alpha = _opacity * rise * Ease(travel, .02f, .19f) * (1f - Ease(travel, .68f, 1f));
                AddBubble(mesh, x, y, size, droplet ? 1.63f : 1.04f, alpha);
            }
        }

        private void AddBubble(VertexHelper mesh, float x, float y, float size, float stretch, float alpha)
        {
            int start = mesh.currentVertCount;
            Vertex(mesh, x, y, _current, alpha * .15f);
            for (int i = 0; i <= BubbleSides; i++)
            {
                float angle = i * Turn / BubbleSides;
                float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                float light = Mathf.Clamp01(.41f + .43f * dy - .21f * dx);
                Vertex(mesh, x + dx * size * .79f, y + dy * size * .79f * stretch,
                    Color.Lerp(_deep, _glint, light), alpha * (.57f + .43f * light));
                Vertex(mesh, x + dx * size, y + dy * size * stretch, _current, 0f);
                if (i == 0) continue;
                int rim = start + i * 2 - 1;
                mesh.AddTriangle(start, rim, rim + 2);
                mesh.AddTriangle(rim, rim + 1, rim + 2);
                mesh.AddTriangle(rim + 1, rim + 3, rim + 2);
            }
        }

        private static void Vertex(VertexHelper mesh, float x, float y, Color tint, float alpha)
            => Vertex(mesh, new Vector2(x, y), tint, alpha, PearlUv);

        private static void Vertex(VertexHelper mesh, Vector2 point, Color tint, float alpha, Vector2 uv)
        {
            tint.a *= alpha;
            mesh.AddVert(point, tint, uv);
        }

        private static float Ease(float value, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    }
}
