using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A bounded, deterministic elemental projectile and impact in the arena's portrait coordinates.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class BattleSkillGraphic : MaskableGraphic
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
        private static readonly Vector2[] Air =
        {
            new Vector2(-1.2f, -0.3f), new Vector2(-0.6f, 0.5f), new Vector2(0.2f, 0.85f),
            new Vector2(1.15f, 0.65f), new Vector2(0.3f, 0.25f), new Vector2(0.05f, -0.45f)
        };
        private static readonly Vector2[] Electric =
        {
            new Vector2(0.4f, 1.4f), new Vector2(-0.65f, -0.05f), new Vector2(-0.05f, -0.05f),
            new Vector2(-0.35f, -1.4f), new Vector2(0.7f, 0.2f), new Vector2(0.12f, 0.2f)
        };
        private static readonly Vector2[] Ice =
        {
            new Vector2(0f, 1.4f), new Vector2(0.6f, 0.35f), new Vector2(0.5f, -0.6f),
            new Vector2(0f, -1.1f), new Vector2(-0.5f, -0.6f), new Vector2(-0.6f, 0.35f)
        };
        private static readonly Vector2[] Light =
        {
            new Vector2(0f, 1.3f), new Vector2(0.23f, 0.24f), new Vector2(1.15f, 0f),
            new Vector2(0.23f, -0.24f), new Vector2(0f, -1.3f), new Vector2(-0.23f, -0.24f),
            new Vector2(-1.15f, 0f), new Vector2(-0.23f, 0.24f)
        };
        private static readonly Vector2[] Dark =
        {
            new Vector2(0f, 1.25f), new Vector2(0.9f, 0.4f), new Vector2(0.5f, -0.8f),
            new Vector2(0f, -1.25f), new Vector2(-0.9f, -0.4f), new Vector2(-0.5f, 0.8f)
        };
        private static readonly Vector2[] Poison =
        {
            new Vector2(-0.7f, 0.8f), new Vector2(0f, 1.1f), new Vector2(0.7f, 0.8f),
            new Vector2(0.85f, 0f), new Vector2(0f, -1f), new Vector2(-0.85f, 0f)
        };
        private static readonly Vector2[] Psychic =
        {
            new Vector2(0f, 1.25f), new Vector2(0.3f, 0.35f), new Vector2(1f, 0f),
            new Vector2(0.3f, -0.35f), new Vector2(0f, -1.25f), new Vector2(-0.3f, -0.35f),
            new Vector2(-1f, 0f), new Vector2(-0.3f, 0.35f)
        };

        private static readonly Vector2[] MetalShape = { new Vector2(.87f,.5f),new Vector2(0,1f),new Vector2(-.87f,.5f),new Vector2(-.87f,-.5f),new Vector2(0,-1f),new Vector2(.87f,-.5f) };
        private static readonly Vector2[] CrystalShape = { new Vector2(0,1.3f),new Vector2(.35f,.2f),new Vector2(.8f,.6f),new Vector2(.55f,-.9f),new Vector2(-.55f,-.9f),new Vector2(-.8f,.6f),new Vector2(-.35f,.2f) };
        private static readonly Vector2[] WoodShape = { new Vector2(1f,0),new Vector2(.7f,.65f),new Vector2(0,.9f),new Vector2(-.7f,.65f),new Vector2(-1f,0),new Vector2(-.7f,-.65f),new Vector2(0,-.9f),new Vector2(.7f,-.65f) };
        private static readonly Vector2[] GlassShape = { new Vector2(0,1.2f),new Vector2(.6f,.1f),new Vector2(.55f,-.6f),new Vector2(0,-.95f),new Vector2(-.55f,-.6f),new Vector2(-.6f,.1f) };
        private static readonly Vector2[] HybridShape = { new Vector2(-1f,0),new Vector2(-.6f,.7f),new Vector2(0,.3f),new Vector2(.6f,.7f),new Vector2(1f,0),new Vector2(.6f,-.7f),new Vector2(0,-.3f),new Vector2(-.6f,-.7f) };
        private static readonly Vector2[] TechShape = { new Vector2(-.6f,-.9f),new Vector2(.6f,-.9f),new Vector2(.9f,-.6f),new Vector2(.9f,.6f),new Vector2(.6f,.9f),new Vector2(-.6f,.9f),new Vector2(-.9f,.6f),new Vector2(-.9f,-.6f) };
        private static readonly Vector2[] Land = { new Vector2(-1f,-.6f),new Vector2(-.7f,.3f),new Vector2(-.1f,.65f),new Vector2(.8f,.4f),new Vector2(1f,-.6f) };
        private static readonly Vector2[] Dragonic = { new Vector2(0,1.3f),new Vector2(.7f,.4f),new Vector2(.5f,-.4f),new Vector2(0,-1f),new Vector2(-.5f,-.4f),new Vector2(-.7f,.4f) };
        private static readonly Vector2[] Mythic = { new Vector2(0,1.2f),new Vector2(.4f,.6f),new Vector2(.9f,.3f),new Vector2(.55f,-.3f),new Vector2(.3f,-1f),new Vector2(-.4f,-.5f),new Vector2(-1f,-.2f),new Vector2(-.5f,.4f) };

        private SkillBehavior _behavior;
        public void ConfigureBehavior(SkillBehavior behavior) => _behavior = behavior;
        private MapElement _element;
        private Vector2 _from;
        private Vector2 _to;
        private float _progress;
        private int _powerPercent;
        private bool _visible;
        private Rect _bounds;
        private bool _cinematic;
        private SkillKind _kind;
        private bool _reducedMotion;
        private bool _blocked;

        public MapElement Element => _element;
        public float NormalizedTime => _progress;
        public bool IsVisible => _visible;
        public Vector2 From => _from;
        public Vector2 To => _to;

        public void Preview(MapElement element, Vector2 from, Vector2 to, float normalizedTime, int powerPercent = 200)
        {
            _cinematic = false;
            _element = element;
            _from = Finite(from) ? from : Vector2.zero;
            _to = Finite(to) ? to : _from;
            _powerPercent = Mathf.Clamp(powerPercent, 100, 350);
            _visible = true;
            raycastTarget = false;
            Sample(normalizedTime);
        }

        /// <summary>The shared charge, release, contact and recovery timeline used by all authored prefabs.</summary>
        public void Present(MapElement element, SkillKind kind, Vector2 from, Vector2 to,
            float normalizedTime, int powerPercent, bool reducedMotion, bool blocked)
        {
            Preview(element, from, to, normalizedTime, powerPercent);
            _cinematic = true;
            _kind = kind;
            _reducedMotion = reducedMotion;
            _blocked = blocked;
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
            if (_cinematic)
            {
                AddCinematic(vertices, tint, power);
                AddTacticalMotif(vertices, tint);
                return;
            }
            const float contact = 0.62f;
            if (_progress <= contact + 0.12f)
                AddProjectile(vertices, tint, power, contact);
            if (_progress >= contact)
                AddImpact(vertices, tint, power, (_progress - contact) / (1f - contact));
        }

        private void AddCinematic(VertexHelper vertices, Color tint, float power)
        {
            const float release = BattleCinematicPlayer.ReleaseTime;
            const float contact = BattleCinematicPlayer.ContactTime;
            if (_progress < release)
            {
                float age = _progress / release;
                float fade = Mathf.Sin(age * Mathf.PI);
                Color aura = tint;
                aura.a = fade * 0.75f;
                float chargeSize = _powerPercent >= 300 ? 1.45f : 1f;
                float radius = (_reducedMotion ? 75f : Mathf.Lerp(125f, 60f, age)) * chargeSize;
                AddRing(vertices, _from, radius, 3f, aura, 0.65f);
                AddGlow(vertices, _from, new Vector2(155f, 195f) * chargeSize, aura, 0.4f);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI * 0.25f + (_reducedMotion ? 0f : age * 1.4f);
                    AddElement(vertices, _from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius,
                        12f * power, angle, aura);
                }
                return;
            }

            float releaseAge = Mathf.Clamp01((_progress - release) / (contact - release));
            float impactAge = Mathf.Clamp01((_progress - contact) / (1f - contact));
            if (_kind == SkillKind.Ranged)
            {
                if ((_element == MapElement.Electric || _element == MapElement.Light) && !_reducedMotion)
                {
                    AddBeam(vertices, tint, releaseAge, impactAge);
                    if (_progress >= contact) AddCinematicImpact(vertices, tint, power, impactAge);
                    return;
                }
                // Reuse the projectile geometry while preserving the legacy Preview timeline.
                float saved = _progress;
                _progress = _progress < contact ? releaseAge * 0.62f : 0.62f + impactAge * 0.38f;
                AddProjectile(vertices, tint, power, 0.62f);
                if (saved >= contact) AddCinematicImpact(vertices, tint, power, impactAge);
                _progress = saved;
            }
            else if (_kind == SkillKind.Direct)
            {
                if (_progress < contact)
                {
                    tint.a = Mathf.Sin(releaseAge * Mathf.PI) * 0.85f;
                    Vector2 direction = (_to - _from).normalized;
                    Vector2 normal = new Vector2(-direction.y, direction.x);
                    Vector2 center = Vector2.Lerp(_from, _to, releaseAge);
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 offset = normal * ((i - 1) * 27f);
                        AddStroke(vertices, center + offset - direction * 70f,
                            center + offset + direction * 55f, 8f * power, tint);
                    }
                }
                if (_progress >= contact)
                {
                    if (!_blocked && !_reducedMotion)
                    {
                        Color slash = Color.Lerp(tint, Color.white, 0.5f);
                        slash.a = 1f - Mathf.SmoothStep(0f, 0.65f, impactAge);
                        for (int i = 0; i < 3; i++)
                            AddArc(vertices, _to + new Vector2((i - 1) * 28f, (i - 1) * 12f),
                                new Vector2(130f, 85f), -0.7f + i * 0.12f, 1.8f + impactAge * 0.4f,
                                13f - i * 2f, slash);
                    }
                    AddCinematicImpact(vertices, tint, power, impactAge);
                }
            }
            else if (_kind == SkillKind.Shield)
            {
                float age = Mathf.Clamp01((_progress - release) / (1f - release));
                tint.a = Mathf.Sin(age * Mathf.PI) * 0.9f;
                float radius = _reducedMotion ? 165f : 125f + Mathf.Sin(age * Mathf.PI * 0.5f) * 65f;
                AddGlow(vertices, _to, new Vector2(radius, radius * 1.25f), tint, 0.2f);
                AddRing(vertices, _to, radius, 7f, tint, 1.2f);
                AddRing(vertices, _to, radius * 0.8f, 3f, tint, 1.2f);
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.PI / 3f;
                    Vector2 point = _to + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 1.2f) * radius;
                    Vector2 next = _to + new Vector2(Mathf.Cos(angle + Mathf.PI / 3f),
                        Mathf.Sin(angle + Mathf.PI / 3f) * 1.2f) * radius;
                    AddStroke(vertices, point, next, 4f, tint);
                }
            }
            else if (_kind == SkillKind.Buff)
            {
                float age = Mathf.Clamp01((_progress - release) / (1f - release));
                tint.a = Mathf.Sin(age * Mathf.PI) * 0.85f;
                AddRing(vertices, _from - Vector2.up * 85f, 145f + age * 40f, 5f, tint, 0.38f);
                AddGlow(vertices, _from, new Vector2(145f, 195f), tint, 0.3f);
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6f + (_reducedMotion ? 0f : age * 1.4f);
                    float height = _reducedMotion ? (i % 3 - 1) * 50f : (age * 200f + i * 39f) % 240f - 100f;
                    AddElement(vertices, _from + new Vector2(Mathf.Cos(angle) * 70f, height),
                        14f * power, 0f, tint);
                }
            }
            else
            {
                float age = Mathf.Clamp01((_progress - release) / (1f - release));
                tint.a = Mathf.Sin(age * Mathf.PI) * 0.8f;
                AddRing(vertices, _to, 125f + age * 32f, 5f, tint, 0.6f);
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * Mathf.PI / 5f - (_reducedMotion ? 0f : age);
                    Vector2 offset = new Vector2(Mathf.Cos(angle) * 135f, Mathf.Sin(angle) * 125f);
                    if (!_reducedMotion) offset.y += 45f - age * 90f;
                    AddElement(vertices, _to + offset, 19f, -angle, tint);
                }
            }
        }

        private void AddCinematicImpact(VertexHelper vertices, Color tint, float power, float age)
        {
            if (_blocked)
            {
                Color block = Color.Lerp(tint, new Color(0.8f, 0.97f, 1f), 0.65f);
                block.a = 1f - age;
                AddRing(vertices, _to, 145f + age * 30f, 11f * (1f - age), block, 1.15f);
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.PI / 3f;
                    AddElement(vertices, _to + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (50f + age * 50f),
                        10f * (1f - age), angle, block);
                }
            }
            else if (_reducedMotion)
            {
                tint.a = (1f - age) * 0.75f;
                AddRing(vertices, _to, 90f, 4f, tint, 1f);
                AddElement(vertices, _to, 36f, 0f, tint);
            }
            else AddImpact(vertices, tint, power, age);
        }

        private void AddStroke(VertexHelper vertices, Vector2 from, Vector2 to, float width, Color tint)
        {
            Vector2 direction = (to - from).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * width;
            int first = vertices.currentVertCount;
            vertices.AddVert(Position(from - side), tint * color, Vector2.zero);
            vertices.AddVert(Position(from + side), tint * color, Vector2.zero);
            vertices.AddVert(Position(to + side), tint * color, Vector2.zero);
            vertices.AddVert(Position(to - side), tint * color, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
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
            Vector2[] shape;
            switch (_element)
            {
                case MapElement.Water: shape = Water; break;
                case MapElement.Fire: shape = Fire; break;
                case MapElement.Air: shape = Air; break;
                case MapElement.Electric: shape = Electric; break;
                case MapElement.Ice: shape = Ice; break;
                case MapElement.Light: shape = Light; break;
                case MapElement.Dark: shape = Dark; break;
                case MapElement.Poison: shape = Poison; break;
                case MapElement.Psychic: shape = Psychic; break;
                case MapElement.Land: shape = Land; break;
                case MapElement.Dragonic: shape = Dragonic; break;
                case MapElement.Mythic: shape = Mythic; break;
                case MapElement.Metal: shape = MetalShape; break;
                case MapElement.Crystal: shape = CrystalShape; break;
                case MapElement.Wood: shape = WoodShape; break;
                case MapElement.Glass: shape = GlassShape; break;
                case MapElement.Hybrid: shape = HybridShape; break;
                case MapElement.Tech: shape = TechShape; break;
                default: shape = Leaf; break;
            }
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
            new Vector2(Mathf.Clamp01(point.x / StageSize.x) * _bounds.width,
                Mathf.Clamp01(point.y / StageSize.y) * _bounds.height);

        private static bool Finite(Vector2 point) => !float.IsNaN(point.x) && !float.IsInfinity(point.x) &&
            !float.IsNaN(point.y) && !float.IsInfinity(point.y);

        public static Color ElementColor(MapElement element)
        {
            switch (element)
            {
                case MapElement.Water: return new Color(0.24f, 0.78f, 1f);
                case MapElement.Fire: return new Color(1f, 0.42f, 0.08f);
                case MapElement.Air: return new Color(0.64f, 1f, 0.86f);
                case MapElement.Electric: return new Color(1f, 0.87f, 0.18f);
                case MapElement.Ice: return new Color(0.61f, 0.92f, 1f);
                case MapElement.Light: return new Color(1f, 0.91f, 0.62f);
                case MapElement.Dark: return new Color(0.64f, 0.43f, 0.95f);
                case MapElement.Poison: return new Color(0.79f, 0.46f, 1f);
                case MapElement.Psychic: return new Color(1f, 0.46f, 0.79f);
                case MapElement.Land: return new Color(.76f,.53f,.27f);
                case MapElement.Dragonic: return new Color(.24f,.67f,.49f);
                case MapElement.Mythic: return new Color(.92f,.69f,.78f);
                case MapElement.Metal: return new Color(.66f,.71f,.78f);
                case MapElement.Crystal: return new Color(.40f,.50f,.98f);
                case MapElement.Wood: return new Color(.64f,.36f,.24f);
                case MapElement.Glass: return new Color(.22f,.76f,.70f);
                case MapElement.Hybrid: return new Color(.90f,.28f,.42f);
                case MapElement.Tech: return new Color(.78f,.30f,1f);
                default: return new Color(0.61f, 0.94f, 0.23f);
            }
        }
    }
}
