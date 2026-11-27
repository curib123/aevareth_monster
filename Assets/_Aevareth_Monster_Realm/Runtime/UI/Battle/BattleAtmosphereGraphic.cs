using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Sparse, layered biome atmosphere using bounded native UI geometry and no textures.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleAtmosphereGraphic : MaskableGraphic
    {
        private static readonly Vector2 StageSize = new Vector2(1080f, 1920f);

        [SerializeField] private MapElement _element;
        [SerializeField] private bool _foreground;
        [SerializeField] private Vector2 _enemyGround = new Vector2(805f, 1205f);
        [SerializeField] private Vector2 _playerGround = new Vector2(315f, 835f);

        private float _time;
        private float _motion;
        private Rect _bounds;

        public MapElement Element => _element;
        public bool Foreground => _foreground;
        public float SampleTime => _time;
        public float MotionStrength => _motion;

        public void Configure(MapElement element, bool foreground)
        {
            _element = element;
            _foreground = foreground;
            raycastTarget = false;
            SetVerticesDirty();
        }

        public void SetGroundContacts(Vector2 enemyGround, Vector2 playerGround)
        {
            _enemyGround = enemyGround;
            _playerGround = playerGround;
            SetVerticesDirty();
        }

        public void Sample(float time, float motion)
        {
            time = !float.IsNaN(time) && !float.IsInfinity(time) ? Mathf.Max(0f, time) : 0f;
            motion = !float.IsNaN(motion) && !float.IsInfinity(motion) ? Mathf.Clamp01(motion) : 0f;
            if (_time == time && _motion == motion) return;
            _time = time;
            _motion = motion;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            raycastTarget = false;
            base.OnEnable();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (_motion <= 0f) return;
            _bounds = GetPixelAdjustedRect();
            switch (_element)
            {
                case MapElement.Water: AddWater(vertices); break;
                case MapElement.Fire: AddFire(vertices); break;
                case MapElement.Air: AddAir(vertices); break;
                case MapElement.Electric: AddElectric(vertices); break;
                case MapElement.Ice: AddIce(vertices); break;
                case MapElement.Light: AddLight(vertices); break;
                case MapElement.Dark: AddDark(vertices); break;
                case MapElement.Poison: AddPoison(vertices); break;
                case MapElement.Psychic: AddPsychic(vertices); break;
                case MapElement.Land: AddMineralAtmosphere(vertices); break;
                case MapElement.Dragonic: AddScaleAtmosphere(vertices); break;
                case MapElement.Mythic: AddWovenAtmosphere(vertices); break;
                case MapElement.Metal: case MapElement.Crystal: case MapElement.Wood:
                case MapElement.Glass: case MapElement.Hybrid: case MapElement.Tech: AddElementMotes(vertices); break;
                default: AddGrass(vertices); break;
            }
        }

        private void AddMineralAtmosphere(VertexHelper vertices)
        {
            for(int i=0;i<8;i++)
            {
                float x=110+i*125+Mathf.Sin(_time*.15f+i)*12;
                Vector2 p=new Vector2(x,850+Seed(i,51)*480);
                AddStroke(vertices,p,p+new Vector2(12,2),1.5f,new Color(.76f,.53f,.27f,.16f));
            }
        }
        private void AddScaleAtmosphere(VertexHelper vertices)
        {
            for(int i=0;i<6;i++)
            {
                Vector2 p=new Vector2(130+i*160,910+Seed(i,53)*500+Mathf.Sin(_time*.3f+i)*10);
                Color tint=new Color(.24f,.67f,.49f,.14f);
                AddStroke(vertices,p-new Vector2(8,0),p-new Vector2(0,10),1,tint);
                AddStroke(vertices,p-new Vector2(0,10),p+new Vector2(8,0),1,tint);
            }
        }
        private void AddElementMotes(VertexHelper vertices)
        {
            Color tint = MapElementGraphic.ElementColor(_element); tint.a = .14f;
            for (int i = 0; i < (_foreground ? 4 : 7); i++)
            {
                float phase = _time * (_foreground ? .34f : .21f) + i;
                var point = new Vector2(112f + i * 136f + Mathf.Sin(phase) * 12f,
                    880f + Seed(i, (int)_element) * 460f + Mathf.Cos(phase) * 10f);
                switch (_element)
                {
                    case MapElement.Metal:
                        AddStroke(vertices, point, point + new Vector2(15f, 3f), 1.4f, tint);
                        break;
                    case MapElement.Crystal:
                        AddStar(vertices, point, 4f + Mathf.Sin(phase), tint);
                        break;
                    case MapElement.Wood:
                        AddLeaf(vertices, point, 7f, .55f * Mathf.Sin(phase), tint);
                        break;
                    case MapElement.Glass:
                        AddStroke(vertices, point, point + new Vector2(5f, 13f), 1f, tint);
                        AddStroke(vertices, point + new Vector2(6f, 2f), point + new Vector2(9f, 10f), .85f, tint);
                        break;
                    case MapElement.Hybrid:
                        AddSoftEllipse(vertices, point, new Vector2(9f, 2.4f), phase * .09f, tint);
                        break;
                    case MapElement.Tech:
                        AddStroke(vertices, point, point + new Vector2(11f, 0f), 1.2f, tint);
                        AddStroke(vertices, point + new Vector2(4f, 4f), point + new Vector2(9f, 4f), 1f, tint);
                        break;
                }
            }
        }

        private void AddWovenAtmosphere(VertexHelper vertices)
        {
            for(int i=0;i<4;i++)
            {
                Vector2 p=new Vector2(170+i*230,1080+Mathf.Sin(i*2.3f)*210);
                AddStar(vertices,p,3,new Color(.92f,.69f,.78f,.18f));
                AddStroke(vertices,p,p+new Vector2(42,24+Mathf.Sin(_time*.2f+i)*4),.5f,new Color(.36f,.80f,.76f,.09f));
            }
        }

        private void AddGrass(VertexHelper vertices)
        {
            if (!_foreground)
            {
                AddShaft(vertices, new Vector2(255f + Mathf.Sin(_time * 0.12f) * 26f, 1630f),
                    new Vector2(430f, 1040f), 70f, new Color(1f, 0.93f, 0.65f, 0.045f));
                AddShaft(vertices, new Vector2(685f + Mathf.Sin(_time * 0.1f + 2f) * 22f, 1650f),
                    new Vector2(825f, 1140f), 90f, new Color(0.92f, 1f, 0.74f, 0.035f));
            }
            int mistCount = _foreground ? 2 : 3;
            for (int i = 0; i < mistCount; i++)
            {
                float phase = _time * 0.12f + i * 2.3f;
                Vector2 point = new Vector2(190f + i * 330f + Mathf.Sin(phase) * 95f,
                    (_foreground ? 860f : 1000f) + i * 195f + Mathf.Sin(phase * 0.8f) * 14f);
                AddSoftEllipse(vertices, point, new Vector2(_foreground ? 235f : 280f, 32f), 0f,
                    new Color(0.75f, 0.87f, 0.66f, _foreground ? 0.035f : 0.042f));
            }

            int leafCount = _foreground ? 5 : 10;
            for (int i = 0; i < leafCount; i++)
            {
                int seed = i + (_foreground ? 73 : 0);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * (_foreground ? 0.025f : 0.015f), 1f);
                Vector2 point = new Vector2(-70f + age * 1220f,
                    925f + Seed(seed, 2) * 650f - age * 105f + Mathf.Sin(_time * 0.6f + seed) * 22f);
                float size = (_foreground ? 16f : 9.5f) * (0.8f + Seed(seed, 3) * 0.6f);
                float alpha = Mathf.Sin(age * Mathf.PI) * (_foreground ? 0.60f : 0.45f);
                Color tint = Color.Lerp(new Color(0.48f, 0.70f, 0.29f, alpha),
                    new Color(0.96f, 0.85f, 0.43f, alpha), Seed(seed, 4));
                AddLeaf(vertices, point, size, _time * (0.45f + Seed(seed, 5) * 0.4f) + seed, tint);
            }

            int moteCount = _foreground ? 6 : 12;
            for (int i = 0; i < moteCount; i++)
            {
                int seed = i + (_foreground ? 117 : 31);
                float age = Mathf.Repeat(Seed(seed, 6) + _time * (_foreground ? 0.027f : 0.018f), 1f);
                Vector2 point = new Vector2(70f + Seed(seed, 7) * 940f + Mathf.Sin(_time * 0.35f + seed) * 28f,
                    815f + age * 830f);
                float radius = (_foreground ? 4.2f : 2.7f) * (0.7f + Seed(seed, 8));
                float alpha = Mathf.Sin(age * Mathf.PI) * (0.33f + 0.16f * Mathf.Sin(_time * 0.65f + seed));
                AddSoftEllipse(vertices, point, Vector2.one * radius, 0f, new Color(1f, 0.94f, 0.63f, alpha), 8, 2);
            }
        }

        private void AddWater(VertexHelper vertices)
        {
            int mistCount = _foreground ? 2 : 4;
            for (int i = 0; i < mistCount; i++)
            {
                float phase = _time * 0.15f + i * 1.9f;
                Vector2 point = new Vector2(150f + i * 280f + Mathf.Sin(phase) * 100f,
                    (_foreground ? 875f : 960f) + i * 170f + Mathf.Sin(phase * 0.7f) * 16f);
                AddSoftEllipse(vertices, point, new Vector2(_foreground ? 225f : 290f, 38f), -0.05f,
                    new Color(0.72f, 0.92f, 1f, _foreground ? 0.055f : 0.065f));
            }

            int sprayCount = _foreground ? 10 : 24;
            for (int i = 0; i < sprayCount; i++)
            {
                int seed = i + (_foreground ? 101 : 0);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * (0.026f + Seed(seed, 2) * 0.025f), 1f);
                float side = i % 2 == 0 ? 100f : 980f;
                Vector2 point = new Vector2(side + (Seed(seed, 3) - 0.5f) * 220f
                    + Mathf.Sin(_time * 0.5f + seed) * 35f, 800f + age * 850f);
                float size = (_foreground ? 4f : 2.5f) * (0.7f + Seed(seed, 4));
                float alpha = Mathf.Sin(age * Mathf.PI) * (_foreground ? 0.50f : 0.40f);
                AddSoftEllipse(vertices, point, new Vector2(size, size * 1.7f), -0.15f,
                    new Color(0.82f, 0.96f, 1f, alpha), 8, 2);
            }
            if (_foreground) return;
            for (int i = 0; i < 12; i++)
            {
                float phase = _time * 0.6f + i * 1.8f;
                float shine = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase)), 3f);
                Vector2 point = new Vector2(i % 2 == 0 ? 80f + Seed(i, 9) * 180f : 835f + Seed(i, 9) * 180f,
                    875f + Seed(i, 10) * 700f + Mathf.Sin(phase * 0.2f) * 6f);
                AddSoftEllipse(vertices, point, new Vector2(14f + Seed(i, 11) * 19f, 1.6f), 0f,
                    new Color(0.85f, 0.98f, 1f, shine * 0.23f), 8, 2);
            }
        }

        private void AddFire(VertexHelper vertices)
        {
            int glowCount = _foreground ? 2 : 4;
            for (int i = 0; i < glowCount; i++)
            {
                float phase = _time * 0.36f + i * 2.1f;
                Vector2 point = new Vector2(i % 2 == 0 ? 100f : 980f,
                    875f + i * 190f + Mathf.Sin(phase * 0.35f) * 18f);
                AddSoftEllipse(vertices, point, new Vector2(155f, 80f), 0f,
                    new Color(1f, 0.38f, 0.08f, 0.038f + Mathf.Sin(phase) * 0.012f));
            }

            int emberCount = _foreground ? 10 : 26;
            for (int i = 0; i < emberCount; i++)
            {
                int seed = i + (_foreground ? 83 : 0);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * (0.036f + Seed(seed, 2) * 0.032f), 1f);
                Vector2 point = new Vector2(45f + Seed(seed, 3) * 990f
                    + Mathf.Sin(_time * 0.65f + seed) * (16f + age * 18f), 790f + age * 870f);
                float size = (_foreground ? 4.5f : 2.8f) * (0.7f + Seed(seed, 4) * 0.7f);
                float alpha = Mathf.Sin(age * Mathf.PI) * (0.55f + Seed(seed, 5) * 0.25f);
                Color tint = Color.Lerp(new Color(1f, 0.36f, 0.08f, alpha),
                    new Color(1f, 0.87f, 0.35f, alpha), Seed(seed, 6));
                float angle = Mathf.Sin(_time * 0.5f + seed) * 0.3f;
                if (i % 4 == 0)
                    AddSoftEllipse(vertices, point, Vector2.one * (size * 3.2f), angle,
                        new Color(1f, 0.37f, 0.05f, alpha * 0.13f), 8, 2);
                AddSoftEllipse(vertices, point, new Vector2(size, size * (1.2f + Seed(seed, 7))), angle, tint, 8, 2);
            }
        }

        private void AddAir(VertexHelper vertices)
        {
            int mistCount = _foreground ? 1 : 2;
            for (int i = 0; i < mistCount; i++)
            {
                Vector2 point = new Vector2(220f + i * 560f + Mathf.Sin(_time * 0.14f + i) * 40f, 1000f + i * 420f);
                AddSoftEllipse(vertices, point, new Vector2(150f, 24f), 0.05f,
                    new Color(0.77f, 0.96f, 0.93f, 0.045f));
            }
            int count = _foreground ? 5 : 8;
            for (int i = 0; i < count; i++)
            {
                int seed = i + (_foreground ? 141 : 131);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * 0.025f, 1f);
                Vector2 point = new Vector2(100f + age * 880f, 900f + Seed(seed, 2) * 650f);
                float length = 40f + Seed(seed, 3) * 42f;
                Color tint = new Color(0.70f, 0.96f, 0.91f, Mathf.Sin(age * Mathf.PI) * 0.30f);
                AddStroke(vertices, point - Vector2.right * length * 0.5f,
                    point + new Vector2(length * 0.5f, 3f), _foreground ? 1.2f : 0.8f, tint);
                tint.a *= 0.6f;
                AddStroke(vertices, point + new Vector2(-length * 0.3f, 7f),
                    point + new Vector2(length * 0.4f, 8f), 0.6f, tint);
            }
        }

        private void AddElectric(VertexHelper vertices)
        {
            int count = _foreground ? 6 : 12;
            for (int i = 0; i < count; i++)
            {
                int seed = i + (_foreground ? 173 : 157);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * 0.035f, 1f);
                Vector2 point = new Vector2(80f + Seed(seed, 2) * 920f, 850f + age * 760f);
                float size = (_foreground ? 9f : 6f) * (0.7f + Seed(seed, 3) * 0.5f);
                // Slow, local shimmer keeps the sparks readable without rapid flashes.
                float alpha = (0.26f + Mathf.Sin(_time * 1.1f + seed) * 0.11f) * Mathf.Sin(age * Mathf.PI);
                Color tint = new Color(1f, 0.86f, 0.26f, alpha);
                AddSoftEllipse(vertices, point, Vector2.one * (size * 2.3f), 0f,
                    new Color(1f, 0.78f, 0.16f, alpha * 0.13f), 8, 2);
                AddStroke(vertices, point + new Vector2(size * 0.35f, size), point + new Vector2(-size * 0.35f, 0f), 0.9f, tint);
                AddStroke(vertices, point + new Vector2(-size * 0.35f, 0f), point + new Vector2(size * 0.4f, size * 0.1f), 0.9f, tint);
                AddStroke(vertices, point + new Vector2(size * 0.4f, size * 0.1f), point - Vector2.up * size, 0.9f, tint);
            }
        }

        private void AddIce(VertexHelper vertices)
        {
            if (!_foreground)
                for (int i = 0; i < 2; i++)
                    AddSoftEllipse(vertices, new Vector2(180f + i * 720f, 1000f + i * 470f), new Vector2(140f, 18f), 0f,
                        new Color(0.66f, 0.88f, 1f, 0.04f));
            int count = _foreground ? 7 : 14;
            for (int i = 0; i < count; i++)
            {
                int seed = i + (_foreground ? 211 : 193);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * 0.021f, 1f);
                Vector2 point = new Vector2(70f + Seed(seed, 2) * 940f + Mathf.Sin(_time * 0.3f + seed) * 18f,
                    1620f - age * 790f);
                float size = (_foreground ? 8f : 4.8f) * (0.7f + Seed(seed, 3) * 0.5f);
                Color tint = new Color(0.78f, 0.94f, 1f, Mathf.Sin(age * Mathf.PI) * (_foreground ? 0.36f : 0.28f));
                for (int spoke = 0; spoke < 6; spoke++)
                {
                    float angle = spoke * Mathf.PI / 3f + _time * 0.035f + seed;
                    Vector2 tip = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    AddStroke(vertices, point, point + tip * size, 0.65f, tint);
                    if (!_foreground) continue;
                    Vector2 branch = new Vector2(Mathf.Cos(angle + 0.7f), Mathf.Sin(angle + 0.7f));
                    AddStroke(vertices, point + tip * size * 0.5f,
                        point + tip * size * 0.5f + branch * size * 0.3f, 0.5f, tint);
                }
            }
        }

        private void AddLight(VertexHelper vertices)
        {
            if (!_foreground)
                for (int i = 0; i < 3; i++)
                    AddShaft(vertices, new Vector2(190f + i * 310f, 1640f), new Vector2(245f + i * 310f, 1020f),
                        27f, new Color(1f, 0.89f, 0.54f, 0.045f));
            int count = _foreground ? 6 : 11;
            for (int i = 0; i < count; i++)
            {
                int seed = i + (_foreground ? 251 : 233);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * 0.014f, 1f);
                Vector2 point = new Vector2(90f + Seed(seed, 2) * 900f, 850f + age * 740f);
                float size = _foreground ? 5.5f : 3.7f;
                float alpha = Mathf.Sin(age * Mathf.PI) * (0.24f + Mathf.Sin(_time * 0.45f + seed) * 0.06f);
                Color tint = new Color(1f, 0.89f, 0.54f, alpha);
                AddSoftEllipse(vertices, point, Vector2.one * size, 0f, tint, 8, 2);
                if (i % 2 == 0) AddStar(vertices, point, size * 1.6f, tint);
            }
        }

        private void AddDark(VertexHelper vertices)
        {
            int count = _foreground ? 4 : 8;
            for (int i = 0; i < count; i++)
            {
                int seed = i + (_foreground ? 283 : 269);
                float phase = _time * 0.18f + seed;
                Vector2 point = new Vector2(150f + Seed(seed, 1) * 780f + Mathf.Sin(phase) * 35f,
                    900f + Seed(seed, 2) * 610f + Mathf.Sin(phase * 0.8f) * 24f);
                float alpha = 0.13f + Mathf.Sin(phase * 0.7f) * 0.035f;
                AddSoftEllipse(vertices, point, new Vector2(38f, 10f), -0.3f,
                    new Color(0.45f, 0.32f, 0.79f, alpha), 12, 3);
                AddSoftEllipse(vertices, point + new Vector2(-28f, -9f), new Vector2(25f, 6f), 0.15f,
                    new Color(0.36f, 0.27f, 0.65f, alpha * 0.55f), 8, 2);
                if (i % 2 != 0) continue;
                Color star = new Color(0.69f, 0.57f, 0.91f, 0.25f);
                float size = _foreground ? 7f : 5f;
                AddStroke(vertices, point + Vector2.up * size, point + Vector2.right * size * 0.5f, 0.65f, star);
                AddStroke(vertices, point + Vector2.right * size * 0.5f, point - Vector2.up * size, 0.65f, star);
                AddStroke(vertices, point - Vector2.up * size, point - Vector2.right * size * 0.5f, 0.65f, star);
                AddStroke(vertices, point - Vector2.right * size * 0.5f, point + Vector2.up * size, 0.65f, star);
            }
        }

        private void AddPoison(VertexHelper vertices)
        {
            if (!_foreground)
                for (int i = 0; i < 2; i++)
                    AddSoftEllipse(vertices, new Vector2(180f + i * 700f, 970f + i * 490f), new Vector2(90f, 25f), 0f,
                        new Color(0.66f, 0.82f, 0.36f, 0.045f));
            int count = _foreground ? 6 : 12;
            for (int i = 0; i < count; i++)
            {
                int seed = i + (_foreground ? 317 : 307);
                float age = Mathf.Repeat(Seed(seed, 1) + _time * 0.018f, 1f);
                Vector2 point = new Vector2(100f + Seed(seed, 2) * 880f + Mathf.Sin(_time * 0.25f + seed) * 22f,
                    850f + age * 760f);
                float size = (_foreground ? 7.5f : 5f) * (0.7f + Seed(seed, 3) * 0.6f);
                float alpha = Mathf.Sin(age * Mathf.PI) * 0.34f;
                Color tint = Color.Lerp(new Color(0.75f, 0.45f, 0.91f, alpha),
                    new Color(0.72f, 0.89f, 0.34f, alpha), Seed(seed, 4));
                AddSoftEllipse(vertices, point, new Vector2(size, size * 0.7f), 0f, tint, 8, 2);
                tint.a *= 0.7f;
                AddStroke(vertices, point - Vector2.up * size * 0.2f, point - Vector2.up * size * 1.6f, 0.65f, tint);
                AddStroke(vertices, point + new Vector2(-size * 0.4f, -size * 0.3f),
                    point + new Vector2(-size * 0.6f, -size), 0.5f, tint);
                AddStroke(vertices, point + new Vector2(size * 0.4f, -size * 0.3f),
                    point + new Vector2(size * 0.6f, -size), 0.5f, tint);
            }
        }

        private void AddPsychic(VertexHelper vertices)
        {
            int count = _foreground ? 3 : 5;
            for (int i = 0; i < count; i++)
            {
                int seed = i + (_foreground ? 353 : 337);
                Vector2 center = new Vector2((_foreground ? 170f + i * 360f : 130f + i * 205f),
                    960f + Seed(seed, 1) * 500f);
                float radius = 26f + Seed(seed, 2) * 15f;
                float phase = _time * 0.14f + seed;
                Color tint = new Color(0.92f, 0.58f, 0.95f, 0.18f);
                AddSoftEllipse(vertices, center, new Vector2(radius * 1.2f, radius * 0.7f), 0f,
                    new Color(0.66f, 0.47f, 0.95f, 0.035f), 12, 2);
                for (int star = 0; star < 3; star++)
                {
                    float angle = phase + star * Mathf.PI * 2f / 3f;
                    float next = angle + Mathf.PI * 2f / 3f;
                    Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.65f) * radius;
                    Vector2 nextPoint = center + new Vector2(Mathf.Cos(next), Mathf.Sin(next) * 0.65f) * radius;
                    AddStroke(vertices, point, nextPoint, 0.55f, tint);
                    AddStar(vertices, point, _foreground ? 4f : 3f, new Color(1f, 0.7f, 0.95f, 0.27f));
                }
            }
        }

        private void AddStar(VertexHelper vertices, Vector2 point, float size, Color tint)
        {
            AddStroke(vertices, point - Vector2.up * size, point + Vector2.up * size, 0.6f, tint);
            AddStroke(vertices, point - Vector2.right * size * 0.65f, point + Vector2.right * size * 0.65f, 0.6f, tint);
        }

        private void AddStroke(VertexHelper vertices, Vector2 from, Vector2 to, float width, Color tint)
        {
            Color start = VisibleTint(from, tint);
            Color end = VisibleTint(to, tint);
            if (Mathf.Max(start.a, end.a) < 0.001f) return;
            Vector2 direction = (to - from).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * width;
            int first = vertices.currentVertCount;
            vertices.AddVert(Position(from - side), start, Vector2.zero);
            vertices.AddVert(Position(from + side), start, Vector2.zero);
            vertices.AddVert(Position(to + side), end, Vector2.zero);
            vertices.AddVert(Position(to - side), end, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
        }

        private void AddSoftEllipse(VertexHelper vertices, Vector2 point, Vector2 radius, float angle,
            Color tint, int segments = 16, int bands = 3)
        {
            tint = VisibleTint(point, tint);
            if (tint.a < 0.001f) return;
            int first = vertices.currentVertCount;
            vertices.AddVert(Position(point), tint, Vector2.zero);
            float cosine = Mathf.Cos(angle);
            float sine = Mathf.Sin(angle);
            for (int band = 1; band <= bands; band++)
            {
                float fraction = (float)band / bands;
                Color edge = tint;
                edge.a *= Mathf.Pow(1f - fraction * fraction, 2f);
                for (int segment = 0; segment < segments; segment++)
                {
                    float phase = segment * Mathf.PI * 2f / segments;
                    Vector2 offset = new Vector2(Mathf.Cos(phase) * radius.x, Mathf.Sin(phase) * radius.y) * fraction;
                    offset = new Vector2(offset.x * cosine - offset.y * sine, offset.x * sine + offset.y * cosine);
                    vertices.AddVert(Position(point + offset), edge, Vector2.zero);
                    int current = first + 1 + (band - 1) * segments + segment;
                    int next = first + 1 + (band - 1) * segments + (segment + 1) % segments;
                    if (band == 1) vertices.AddTriangle(first, next, current);
                    else
                    {
                        vertices.AddTriangle(current - segments, next, current);
                        vertices.AddTriangle(current - segments, next - segments, next);
                    }
                }
            }
        }

        private void AddLeaf(VertexHelper vertices, Vector2 point, float size, float angle, Color tint)
        {
            tint = VisibleTint(point, tint);
            if (tint.a < 0.001f) return;
            int first = vertices.currentVertCount;
            Color spine = Color.Lerp(tint, new Color(1f, 0.95f, 0.64f, tint.a), 0.25f);
            vertices.AddVert(Position(point), spine, Vector2.zero);
            float cosine = Mathf.Cos(angle);
            float sine = Mathf.Sin(angle);
            for (int i = 0; i < 8; i++)
            {
                float phase = i * Mathf.PI * 0.25f;
                float fold = 0.25f + Mathf.Abs(Mathf.Sin(angle * 0.65f)) * 0.75f;
                Vector2 offset = new Vector2(Mathf.Cos(phase) * size * 0.48f * fold,
                    Mathf.Sin(phase) * size);
                offset = new Vector2(offset.x * cosine - offset.y * sine, offset.x * sine + offset.y * cosine);
                Color edge = tint;
                edge.a *= 0.55f;
                vertices.AddVert(Position(point + offset), edge, Vector2.zero);
                vertices.AddTriangle(first, first + 1 + (i + 1) % 8, first + 1 + i);
            }
        }

        private void AddShaft(VertexHelper vertices, Vector2 top, Vector2 bottom, float width, Color tint)
        {
            tint = VisibleTint((top + bottom) * 0.5f, tint);
            if (tint.a < 0.001f) return;
            int first = vertices.currentVertCount;
            Color clear = tint;
            clear.a = 0f;
            Color baseTint = tint;
            baseTint.a *= 0.14f;
            vertices.AddVert(Position(top - Vector2.right * width), clear, Vector2.zero);
            vertices.AddVert(Position(top), tint, Vector2.zero);
            vertices.AddVert(Position(top + Vector2.right * width), clear, Vector2.zero);
            vertices.AddVert(Position(bottom - Vector2.right * width * 1.7f), clear, Vector2.zero);
            vertices.AddVert(Position(bottom), baseTint, Vector2.zero);
            vertices.AddVert(Position(bottom + Vector2.right * width * 1.7f), clear, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 3);
            vertices.AddTriangle(first + 1, first + 4, first + 3);
            vertices.AddTriangle(first + 1, first + 2, first + 4);
            vertices.AddTriangle(first + 2, first + 5, first + 4);
        }

        private Color VisibleTint(Vector2 point, Color tint)
        {
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(point.x, StageSize.x - point.x) / 65f);
            float lower = Mathf.SmoothStep(0f, 1f, (point.y - 745f) / 100f);
            float upper = Mathf.SmoothStep(0f, 1f, (1660f - point.y) / 105f);
            float clearance = 1f;
            if (_foreground)
            {
                clearance = Mathf.Min(FighterClearance(point, _enemyGround + Vector2.up * 145f, new Vector2(225f, 210f)),
                    FighterClearance(point, _playerGround + Vector2.up * 205f, new Vector2(275f, 245f)));
            }
            tint *= color;
            tint.a *= edge * lower * upper * clearance * _motion;
            return tint;
        }

        private static float FighterClearance(Vector2 point, Vector2 center, Vector2 radius)
        {
            Vector2 distance = point - center;
            distance = new Vector2(distance.x / radius.x, distance.y / radius.y);
            return Mathf.SmoothStep(0f, 1f, (distance.magnitude - 0.65f) / 0.55f);
        }

        private Vector2 Position(Vector2 stagePoint) => _bounds.min +
            new Vector2(stagePoint.x / StageSize.x * _bounds.width, stagePoint.y / StageSize.y * _bounds.height);

        private static float Seed(int index, int salt)
        {
            uint value = (uint)(index + salt * 57 + 1);
            value = (value ^ 61u) ^ (value >> 16);
            value *= 9u;
            value ^= value >> 4;
            value *= 0x27d4eb2du;
            value ^= value >> 15;
            return (value & 65535u) / 65535f;
        }
    }
}
