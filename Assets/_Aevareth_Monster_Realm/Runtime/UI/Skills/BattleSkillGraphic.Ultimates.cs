using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    // Elemental finishers share the existing pooled graphic and contain no combat rules.
    public sealed partial class BattleSkillGraphic
    {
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
