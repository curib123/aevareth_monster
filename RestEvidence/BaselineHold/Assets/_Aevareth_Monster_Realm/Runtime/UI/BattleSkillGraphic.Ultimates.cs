using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    // Elemental finishers share the existing pooled graphic and contain no combat rules.
    public sealed partial class BattleSkillGraphic
    {
        private void AddUltimate(VertexHelper vertices, Color tint, float releaseAge, float impactAge)
        {
            if (_blocked)
            {
                AddBeam(vertices, tint, releaseAge, impactAge);
                if (_progress >= BattleCinematicPlayer.ContactTime)
                    AddCinematicImpact(vertices, tint, 1.3f, impactAge);
                return;
            }

            bool contacted = _progress >= BattleCinematicPlayer.ContactTime;
            float strength = contacted ? 1f - Mathf.SmoothStep(0.35f, 1f, impactAge) : releaseAge * 0.55f;
            tint.a = strength;
            Color core = Color.Lerp(tint, Color.white, 0.65f);
            core.a = strength;
            float growth = contacted ? 1f : Mathf.SmoothStep(0f, 1f, releaseAge);
            AddRing(vertices, _to - Vector2.up * 85f, 155f + impactAge * 65f, 8f, tint, 0.32f);
            AddGlow(vertices, _to, new Vector2(220f, 230f), tint, 0.3f);
            if (!contacted)
            {
                AddBeam(vertices, tint, releaseAge, 0f);
                return;
            }

            switch (_element)
            {
                case MapElement.Grass:
                    for (int i = 0; i < 7; i++)
                    {
                        float x = (i - 3) * 46f;
                        Vector2 foot = _to + new Vector2(x, -110f);
                        Vector2 tip = _to + new Vector2(x * 0.65f, (165f + (i % 3) * 35f) * growth);
                        AddLance(vertices, foot, tip, 23f, tint, core);
                        AddElement(vertices, tip, 30f, -x * 0.005f, tint);
                    }
                    break;
                case MapElement.Water:
                    for (int i = 0; i < 5; i++)
                    {
                        Vector2 center = _to + new Vector2((i - 2) * 24f, -45f + i * 30f);
                        AddArc(vertices, center, new Vector2(175f - i * 13f, 120f + i * 10f),
                            -0.5f + impactAge * 0.4f, 2.4f, 22f, i % 2 == 0 ? tint : core);
                    }
                    AddSpray(vertices, core, impactAge, 180f, 18);
                    break;
                case MapElement.Fire:
                    for (int i = 0; i < 7; i++)
                    {
                        float height = (i % 3) * 65f + 85f;
                        Vector2 point = _to + new Vector2((i - 3) * 35f, height - impactAge * 70f);
                        AddElement(vertices, point, (i % 2 == 0 ? 95f : 70f) * growth,
                            Mathf.Sin(i * 2f + impactAge * 7f) * 0.18f, i % 2 == 0 ? tint : core);
                    }
                    AddGlow(vertices, _to + Vector2.up * 90f, new Vector2(150f, 230f), core, 0.65f);
                    break;
                case MapElement.Air:
                    for (int i = 0; i < 7; i++)
                    {
                        Vector2 point = _to + new Vector2(Mathf.Sin(i + impactAge * 8f) * 20f, -75f + i * 47f);
                        AddArc(vertices, point, new Vector2(155f - i * 12f, 32f),
                            i * 0.7f + impactAge * 7f, 4.8f, 9f, i % 2 == 0 ? tint : core);
                    }
                    AddSpray(vertices, tint, impactAge, 165f, 12);
                    break;
                case MapElement.Electric:
                    for (int branch = -1; branch <= 1; branch++)
                    {
                        Vector2 previous = _to + new Vector2(branch * 105f, 330f);
                        for (int i = 1; i <= 8; i++)
                        {
                            float fraction = i / 8f;
                            Vector2 point = Vector2.Lerp(_to + new Vector2(branch * 105f, 330f), _to, fraction);
                            if (i < 8) point.x += Mathf.Sin(i * 2.8f + branch + impactAge * 11f) * 36f;
                            AddLance(vertices, previous, point, branch == 0 ? 13f : 7f, tint, core);
                            previous = point;
                        }
                    }
                    AddSpray(vertices, core, impactAge, 180f, 12);
                    break;
                case MapElement.Ice:
                    for (int i = 0; i < 7; i++)
                    {
                        Vector2 point = _to + new Vector2((i - 3) * 47f, 110f + (i % 3) * 68f);
                        point.y -= Mathf.Min(impactAge * 150f, 100f);
                        AddElement(vertices, point, i % 2 == 0 ? 69f : 48f, (i - 3) * -0.09f, tint);
                        AddLance(vertices, _to + new Vector2((i - 3) * 30f, -90f),
                            _to + new Vector2((i - 3) * 34f, 100f + (i % 2) * 35f), 18f, tint, core);
                    }
                    AddRing(vertices, _to - Vector2.up * 70f, 170f, 12f, core, 0.35f);
                    break;
                case MapElement.Light:
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector2 top = _to + new Vector2(i * 64f, 340f);
                        Vector2 bottom = _to + new Vector2(i * 32f, -75f);
                        AddLance(vertices, top, bottom, i == 0 ? 28f : 13f, tint, core);
                    }
                    AddElement(vertices, _to + Vector2.up * 85f, 110f, impactAge * 0.6f, core);
                    AddSpray(vertices, tint, impactAge, 185f, 12);
                    break;
                case MapElement.Dark:
                    Color dark = new Color(0.07f, 0.025f, 0.14f, strength);
                    float radius = Mathf.Lerp(180f, 45f, Mathf.SmoothStep(0f, 1f, impactAge));
                    AddGlow(vertices, _to, Vector2.one * radius, dark, 0.95f);
                    AddRing(vertices, _to, radius, 17f, tint, 1f);
                    AddArc(vertices, _to, new Vector2(radius * 1.1f, radius * 0.6f), impactAge * 6f, 5.4f, 9f, core);
                    for (int i = 0; i < 12; i++)
                    {
                        float angle = i * Mathf.PI / 6f + impactAge * 4f;
                        Vector2 orbit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius + 45f);
                        AddLance(vertices, _to + orbit, _to + orbit * 0.6f, 7f, tint, core);
                    }
                    break;
                case MapElement.Poison:
                    Color venom = new Color(0.59f, 1f, 0.25f, strength);
                    AddGlow(vertices, _to - Vector2.up * 75f, new Vector2(200f, 60f), venom, 0.75f);
                    for (int i = 0; i < 14; i++)
                    {
                        float rise = Mathf.Repeat(impactAge * 170f + i * 31f, 260f);
                        Vector2 point = _to + new Vector2(Mathf.Sin(i * 2.4f) * 125f, rise - 85f);
                        float size = 18f + i % 4 * 8f;
                        AddGlow(vertices, point, Vector2.one * size * 1.8f, tint, 0.7f);
                        AddRing(vertices, point, size, 5f, i % 3 == 0 ? venom : core, 1f);
                    }
                    break;
                case MapElement.Psychic:
                    for (int i = 0; i < 4; i++)
                        AddArc(vertices, _to, new Vector2(170f - i * 18f, 95f + i * 20f),
                            i * Mathf.PI * 0.5f + impactAge * 6f, 5.1f, 8f, i % 2 == 0 ? tint : core);
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * Mathf.PI * 0.25f - impactAge * 4f;
                        Vector2 orbit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (180f - impactAge * 100f);
                        AddElement(vertices, _to + orbit, 26f, angle, core);
                    }
                    AddGlow(vertices, _to, Vector2.one * 85f, core, 0.7f);
                    break;
            }
            AddCinematicImpact(vertices, tint, 1.25f, impactAge);
        }

        private void AddBeam(VertexHelper vertices, Color tint, float releaseAge, float impactAge)
        {
            float strength = _progress < BattleCinematicPlayer.ContactTime ? Mathf.Sin(releaseAge * Mathf.PI * 0.5f) :
                1f - Mathf.SmoothStep(0f, 0.45f, impactAge);
            tint.a *= strength;
            if (tint.a <= 0.001f) return;
            Vector2 end = Vector2.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, releaseAge));
            Color core = Color.Lerp(tint, Color.white, 0.7f);
            core.a = tint.a;
            if (_element == MapElement.Electric)
            {
                Vector2 normal = new Vector2(-(_to - _from).y, (_to - _from).x).normalized;
                Vector2 previous = _from;
                for (int i = 1; i <= 12; i++)
                {
                    Vector2 point = Vector2.Lerp(_from, end, i / 12f);
                    if (i < 12) point += normal * Mathf.Sin(i * 2.3f + _progress * 12f) * 22f;
                    AddLance(vertices, previous, point, 9f, tint, core);
                    previous = point;
                }
            }
            else
            {
                AddLance(vertices, _from, end, _powerPercent >= 300 ? 20f : 12f, tint, core);
                AddGlow(vertices, end, Vector2.one * 72f, tint, 0.7f);
            }
        }

        private void AddLance(VertexHelper vertices, Vector2 from, Vector2 to, float width, Color tint, Color core)
        {
            Color glow = tint;
            glow.a *= 0.32f;
            AddStroke(vertices, from, to, width * 2.3f, glow);
            AddStroke(vertices, from, to, width, tint);
            AddStroke(vertices, from, to, width * 0.35f, core);
        }

        private void AddSpray(VertexHelper vertices, Color tint, float age, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = _to + direction * radius * (0.4f + age * 0.7f);
                AddElement(vertices, point, (12f + i % 3 * 5f) * (1f - age), angle, tint);
            }
        }

        private void AddArc(VertexHelper vertices, Vector2 center, Vector2 radius, float start, float sweep,
            float width, Color tint)
        {
            const int segments = 24;
            int first = vertices.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float progress = i / (float)segments;
                float angle = start + sweep * progress;
                Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float taper = Mathf.Sin(progress * Mathf.PI);
                vertices.AddVert(Position(center + Vector2.Scale(outward, radius)), tint * color, Vector2.zero);
                Color edge = tint;
                edge.a *= 0.15f;
                vertices.AddVert(Position(center + Vector2.Scale(outward, radius + Vector2.one * width * taper)),
                    edge * color, Vector2.zero);
                if (i == segments) continue;
                int at = first + i * 2;
                vertices.AddTriangle(at, at + 2, at + 1);
                vertices.AddTriangle(at + 1, at + 2, at + 3);
            }
        }
    }
}
