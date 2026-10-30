using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class BattleSkillGraphic
    {
        private void AddTacticalMotif(VertexHelper vertices, Color tint)
        {
            if (_behavior == SkillBehavior.Standard || _progress < .27f) return;
            float travel = Mathf.Clamp01((_progress - .27f) / .26f);
            float impact = Mathf.Clamp01((_progress - .53f) / .47f);
            tint.a = _progress < .53f ? Mathf.Sin(travel * Mathf.PI) * .7f : (1f - impact) * .7f;
            Vector2 direction = (_to - _from).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector2.right;
            Vector2 normal = new Vector2(-direction.y, direction.x);
            switch (_behavior)
            {
                case SkillBehavior.Piercing:
                    Vector2 tip = Vector2.Lerp(_from, _to, travel);
                    AddStroke(vertices, tip - direction * 105f, tip, 3f, tint);
                    AddStroke(vertices, tip - direction * 30f + normal * 18f, tip, 5f, tint);
                    AddStroke(vertices, tip - direction * 30f - normal * 18f, tip, 5f, tint);
                    break;
                case SkillBehavior.Drain:
                    if (_progress < .53f) break;
                    for (int i = 0; i < 5; i++)
                    {
                        float age = _reducedMotion ? i / 5f : Mathf.Clamp01(impact * 1.8f - i * .12f);
                        Vector2 point = Vector2.Lerp(_to, _from, age) + normal * Mathf.Sin(age * Mathf.PI) * 45f;
                        AddElement(vertices, point, 12f, 0f, tint);
                    }
                    break;
                case SkillBehavior.Stance:
                    for (int i = 0; i < 3; i++)
                    {
                        float x = (i - 1) * 75f;
                        AddStroke(vertices, _from + new Vector2(x, -80), _from + new Vector2(x, 95), 2f, tint);
                        AddElement(vertices, _from + new Vector2(x, 95), 16f, 0, tint);
                    }
                    break;
                case SkillBehavior.Cleanse:
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = i * Mathf.PI * .5f + (_reducedMotion ? 0f : travel * .5f);
                        Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 150f;
                        AddStroke(vertices, _from + offset - Vector2.up * 20, _from + offset + Vector2.up * 20, 3f, tint);
                        AddStroke(vertices, _from + offset - Vector2.right * 20, _from + offset + Vector2.right * 20, 3f, tint);
                    }
                    break;
                case SkillBehavior.Sunder:
                case SkillBehavior.Shatter:
                    if (_progress < .53f) break;
                    int count = _behavior == SkillBehavior.Shatter ? 12 : 5;
                    for (int i = 0; i < count; i++)
                    {
                        float angle = i * Mathf.PI * 2f / count;
                        Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        float radius = _reducedMotion ? 95f : 60f + impact * 180f;
                        AddStroke(vertices, _to + ray * radius, _to + ray * (radius + 35) + normal * 12, 5f, tint);
                    }
                    break;
            }
        }
    }
}
