using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A bounded, deterministic elemental projectile and impact in the arena's portrait coordinates.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleSkillGraphic : MaskableGraphic
    {
        private static readonly Vector2 StageSize = new Vector2(1080f, 1920f);
        private static readonly Vector2[] Leaf =
        {
            new Vector2(0f, 1f), new Vector2(0.5f, 0.45f), new Vector2(0.62f, -0.1f),
            new Vector2(0.35f, -0.65f), new Vector2(0f, -1f), new Vector2(-0.35f, -0.65f),
            new Vector2(-0.62f, -0.1f), new Vector2(-0.5f, 0.45f)
        };
        private static readonly Vector2[] Water =
        {
            new Vector2(0f, 1.3f), new Vector2(0.38f, 0.45f), new Vector2(0.6f, -0.2f),
            new Vector2(0.44f, -0.65f), new Vector2(0f, -0.85f), new Vector2(-0.44f, -0.65f),
            new Vector2(-0.6f, -0.2f), new Vector2(-0.38f, 0.45f)
        };
        private static readonly Vector2[] Fire =
        {
            new Vector2(0.1f, 1.45f), new Vector2(0.35f, 0.35f), new Vector2(0.65f, 0.65f),
            new Vector2(0.8f, -0.1f), new Vector2(0.5f, -0.75f), new Vector2(0f, -1f),
            new Vector2(-0.6f, -0.65f), new Vector2(-0.7f, 0.15f), new Vector2(-0.28f, 0.65f)
        };

        private MapElement _element;
        private Vector2 _from;
        private Vector2 _to;
        private float _progress;
        private int _powerPercent;
        private bool _visible;
        private Rect _bounds;

        public MapElement Element => _element;
        public float NormalizedTime => _progress;
        public bool IsVisible => _visible;
        public Vector2 From => _from;
        public Vector2 To => _to;

        public void Preview(MapElement element, Vector2 from, Vector2 to, float normalizedTime, int powerPercent = 200)
        {
            _element = element;
            _from = Finite(from) ? from : Vector2.zero;
            _to = Finite(to) ? to : _from;
            _powerPercent = Mathf.Clamp(powerPercent, 100, 350);
            _visible = true;
            raycastTarget = false;
            Sample(normalizedTime);
        }

        public void Sample(float normalizedTime)
        {
            _progress = float.IsNaN(normalizedTime) || float.IsInfinity(normalizedTime)
                ? 0f : Mathf.Clamp01(normalizedTime);
            SetVerticesDirty();
        }

        public void ResetEffect()
        {
            _visible = false;
            _progress = 0f;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            raycastTarget = false;
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            ResetEffect();
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (!_visible || _progress <= 0f || _progress >= 1f) return;
            _bounds = GetPixelAdjustedRect();
            Color tint = ElementColor(_element);
            float power = Mathf.Lerp(0.85f, 1.3f, (_powerPercent - 100f) / 250f);
            const float contact = 0.62f;
            if (_progress <= contact + 0.12f)
                AddProjectile(vertices, tint, power, contact);
            if (_progress >= contact)
                AddImpact(vertices, tint, power, (_progress - contact) / (1f - contact));
        }

        private void AddProjectile(VertexHelper vertices, Color tint, float power, float contact)
        {
            float travel = Mathf.Clamp01(_progress / contact);
            float fade = Mathf.SmoothStep(0f, 1f, _progress / 0.1f) *
                (1f - Mathf.Clamp01((_progress - contact) / 0.12f));
            Vector2 direction = (_to - _from).normalized;
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
            // Eighteen fixed particles retain a readable trail even on short or interrupted casts.
            for (int i = 17; i >= 0; i--)
            {
                float behind = i / 17f;
                float at = travel - behind * 0.37f;
                if (at < 0f) continue;
                Vector2 point = Flight(at) + perpendicular * Mathf.Sin(at * 26f + i * 1.2f) *
                    (7f + behind * 17f) * power;
                float size = (8f + (1f - behind) * 16f) * power;
                Color particle = tint;
                particle.a = fade * (1f - behind) * 0.8f;
                AddGlow(vertices, point, new Vector2(size * 2.3f, size * 1.7f), particle, 0.18f);
                AddElement(vertices, point, size, at * 9f + i * 1.7f, particle);
            }
            Vector2 head = Flight(travel);
            Color glow = tint;
            glow.a = fade;
            AddGlow(vertices, head, Vector2.one * (70f * power), glow, 0.25f);
            AddGlow(vertices, head, Vector2.one * (36f * power), Color.Lerp(glow, Color.white, 0.5f), 0.7f * fade);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * 0.4f + travel * 7f;
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 19f * power;
                AddElement(vertices, head + offset, 21f * power, angle - Mathf.PI * 0.5f, glow);
            }
        }

        private void AddImpact(VertexHelper vertices, Color tint, float power, float age)
        {
            float fade = 1f - Mathf.SmoothStep(0f, 1f, age);
            float radius = (22f + Mathf.Sin(age * Mathf.PI * 0.5f) * 115f) * power;
            Color glow = tint;
            glow.a = fade;
            AddGlow(vertices, _to, Vector2.one * (radius * 1.3f), glow, 0.35f * fade);
            AddRing(vertices, _to, radius, 4f * power * fade, glow, _element == MapElement.Water ? 0.65f : 1f);
            if (_element == MapElement.Water)
                AddRing(vertices, _to, radius * 0.67f, 3f * power * fade, glow, 0.65f);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8f + 0.25f;
                Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = _to + outward * radius * (0.65f + i % 3 * 0.2f);
                point.y -= age * age * (_element == MapElement.Fire ? -55f : 45f);
                float size = (9f + i % 4 * 3f) * power * fade;
                AddElement(vertices, point, size, angle + age * 3f, glow);
            }
            Color core = Color.Lerp(tint, Color.white, 0.7f);
            core.a = Mathf.Pow(fade, 3f);
            AddGlow(vertices, _to, Vector2.one * (50f * power), core, 0.85f * core.a);
        }

        private Vector2 Flight(float time) => Vector2.Lerp(_from, _to, time) +
            Vector2.up * (Mathf.Sin(time * Mathf.PI) * 62f);

        private void AddElement(VertexHelper vertices, Vector2 point, float size, float angle, Color tint)
        {
            if (size < 0.1f || tint.a <= 0.001f) return;
            Vector2[] shape = _element == MapElement.Water ? Water : _element == MapElement.Fire ? Fire : Leaf;
            int first = vertices.currentVertCount;
            Color center = Color.Lerp(tint, new Color(1f, 1f, 0.85f, tint.a), 0.48f);
            vertices.AddVert(Position(point), center * color, Vector2.zero);
            float cosine = Mathf.Cos(angle);
            float sine = Mathf.Sin(angle);
            for (int i = 0; i < shape.Length; i++)
            {
                Vector2 offset = shape[i] * size;
                offset = new Vector2(offset.x * cosine - offset.y * sine, offset.x * sine + offset.y * cosine);
                vertices.AddVert(Position(point + offset), tint * color, Vector2.zero);
                vertices.AddTriangle(first, first + 1 + (i + 1) % shape.Length, first + 1 + i);
            }
        }

        private void AddGlow(VertexHelper vertices, Vector2 point, Vector2 radius, Color tint, float alpha)
        {
            const int segments = 16;
            int first = vertices.currentVertCount;
            tint.a *= alpha;
            vertices.AddVert(Position(point), tint * color, Vector2.zero);
            tint.a = 0f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                vertices.AddVert(Position(point + new Vector2(Mathf.Cos(angle) * radius.x,
                    Mathf.Sin(angle) * radius.y)), tint, Vector2.zero);
                vertices.AddTriangle(first, first + 1 + (i + 1) % segments, first + 1 + i);
            }
        }

        private void AddRing(VertexHelper vertices, Vector2 point, float radius, float width, Color tint, float flatten)
        {
            const int segments = 32;
            int first = vertices.currentVertCount;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * flatten);
                vertices.AddVert(Position(point + outward * radius), tint * color, Vector2.zero);
                Color edge = tint;
                edge.a = 0f;
                vertices.AddVert(Position(point + outward * (radius + width * 3f)), edge, Vector2.zero);
                int at = first + i * 2;
                int next = first + (i + 1) % segments * 2;
                vertices.AddTriangle(at, next, at + 1);
                vertices.AddTriangle(at + 1, next, next + 1);
            }
        }

        private Vector2 Position(Vector2 point) => _bounds.min +
            new Vector2(point.x / StageSize.x * _bounds.width, point.y / StageSize.y * _bounds.height);

        private static bool Finite(Vector2 point) => !float.IsNaN(point.x) && !float.IsInfinity(point.x) &&
            !float.IsNaN(point.y) && !float.IsInfinity(point.y);

        public static Color ElementColor(MapElement element) => element == MapElement.Water
            ? new Color(0.24f, 0.78f, 1f) : element == MapElement.Fire
                ? new Color(1f, 0.42f, 0.08f) : new Color(0.61f, 0.94f, 0.23f);
    }
}
