using System;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Prefab-owned presentation tuning; canonical phase landmarks never change combat timing.</summary>
    [Serializable]
    public sealed class SkillCinematicProfile
    {
        public string DesignKey;
        public string Title;
        public MapElement Element;
        public SkillRole Category;
        public SkillBehavior Behavior;
        public int DesignSeed;
        [Range(.01f, .12f)] public float AnticipationStart = .04f;
        [Range(1f, 3f)] public float AnticipationEase = 1.5f;
        [Range(1f, 3f)] public float RecoveryEase = 1.7f;
        [Range(0f, .065f)] public float Zoom = .035f;
        public Vector2 Pan = new Vector2(-10f, -5f);
        [Range(-1f, 1f)] public float Tilt = .3f;
        [Range(0f, 1f)] public float Impact = .6f;
        [Range(.06f, .19f)] public float ImpactRecovery = .14f;
        [Range(.55f, .78f)] public float RecoveryStart = .65f;
        [Range(0f, .74f)] public float CutInOpacity = .62f;
        [Range(0f, 80f)] public float CutInTravel = 46f;
        [Range(-.24f, .24f)] public float PanelSlope = .08f;
        [Range(3, 10)] public int AccentCount = 5;
        public Color Primary = Color.cyan;
        public Color Secondary = Color.white;

        public SkillCinematicFrame Sample(float canonicalTime, bool enemy, bool critical, bool reducedMotion, bool reducedFlash)
        {
            float time = float.IsNaN(canonicalTime) || float.IsInfinity(canonicalTime) ? 0f : Mathf.Clamp01(canonicalTime);
            if (time <= 0f || time >= 1f) return SkillCinematicFrame.Neutral;
            float direction = enemy ? -1f : 1f;
            float anticipation = Mathf.Pow(Smooth(Mathf.InverseLerp(Finite(AnticipationStart, .04f, .01f, .12f), .27f, time)), Finite(AnticipationEase, 1.5f, 1f, 3f));
            float recovery = Mathf.Pow(1f - Smooth(Mathf.InverseLerp(Finite(RecoveryStart, .65f, .55f, .78f), 1f, time)), Finite(RecoveryEase, 1.7f, 1f, 3f));
            float envelope = time < .27f ? anticipation : recovery;
            // Follow the action out of the caster's close-up as the release travels.
            // The existing per-skill pan remains the authored maximum and mirrors for enemies.
            float flight = Smooth(Mathf.InverseLerp(.27f, .53f, time));
            Vector2 authoredPan = Vector2.ClampMagnitude(new Vector2(Finite(Pan.x, -10f, -24f, 24f) * direction,
                Finite(Pan.y, -5f, -24f, 24f)), 24f);
            authoredPan.x *= 1f - .72f * flight;
            float hit = time < .53f ? 0f : 1f - Smooth(Mathf.InverseLerp(.53f, .53f + ImpactDuration, time));
            float cutIn = Smooth(Mathf.InverseLerp(.04f, .14f, time)) * (1f - Smooth(Mathf.InverseLerp(.27f, .46f, time)));
            // The authored arena framing gets a brief contact accent, scaled by this
            // skill's existing zoom and impact tuning and bounded by the same stage budget.
            float zoom = Finite(Zoom, .035f, 0f, .065f);
            float punch = hit * Finite(Impact, .6f, 0f, 1f) * zoom * .28f * (critical ? 1.15f : 1f);
            return new SkillCinematicFrame
            {
                Zoom = reducedMotion ? 1f : 1f + Mathf.Min(.065f, envelope * zoom + punch),
                Pan = reducedMotion ? Vector2.zero : authoredPan * envelope,
                Tilt = reducedMotion ? 0f : Finite(Tilt, 0f, -1f, 1f) * direction * envelope,
                Windup = reducedMotion || time >= .53f ? 0f : time < .27f ? anticipation : 1f - Smooth(Mathf.InverseLerp(.27f, .53f, time)),
                Impact = reducedMotion ? 0f : hit * Finite(Impact, .6f, 0f, 1f) * (critical ? 1.15f : 1f),
                Recovery = reducedMotion ? 0f : recovery,
                CutInAlpha = cutIn * Finite(CutInOpacity, .6f, 0f, reducedMotion || reducedFlash ? .46f : .74f),
                CutInOffset = reducedMotion ? 0f : (1f - anticipation) * Finite(CutInTravel, 46f, 0f, 80f) * -direction,
                CutInFlow = reducedMotion ? 0f : Smooth(Mathf.InverseLerp(.04f, .46f, time)),
                AccentLight = reducedFlash ? 0f : hit * .12f
            };
        }
        public float ImpactDuration => Finite(ImpactRecovery, .14f, .06f, .19f);
        public float SafePanelSlope => Finite(PanelSlope, .08f, -.24f, .24f);
        public Color SafePrimary => SafeColor(Primary);
        public Color SafeSecondary => SafeColor(Secondary);
        private static Color SafeColor(Color value) => new Color(Finite(value.r, .5f, 0f, 1f), Finite(value.g, .5f, 0f, 1f), Finite(value.b, .5f, 0f, 1f), 1f);
        private static float Finite(float value, float fallback, float min, float max) => Mathf.Clamp(float.IsNaN(value) || float.IsInfinity(value) ? fallback : value, min, max);
        private static float Smooth(float value) => value * value * (3f - 2f * value);
    }

    public struct SkillCinematicFrame
    {
        public float Zoom, Tilt, Windup, Impact, Recovery, CutInAlpha, CutInOffset, CutInFlow, AccentLight;
        public Vector2 Pan;
        public static SkillCinematicFrame Neutral => new SkillCinematicFrame { Zoom = 1f };
    }

    public static class SkillCinematicProfiles
    {
        public static SkillCinematicProfile For(BattleSkill skill)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            int seed = Seed(skill.Id), element = (int)skill.Element;
            bool ultimate = skill.Role == SkillRole.Ultimate;
            bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            bool direct = skill.Kind == SkillKind.Direct;
            float variation = (seed % 17) / 16f;
            var primary = BattleSkillGraphic.ElementColor(skill.Element);
            return new SkillCinematicProfile
            {
                DesignKey = skill.Id + "/" + skill.Role + "/" + skill.Behavior,
                Title = skill.DisplayName, Element = skill.Element, Category = skill.Role, Behavior = skill.Behavior,
                DesignSeed = seed, Primary = primary,
                Secondary = Color.Lerp(primary, element % 2 == 0 ? new Color(1f, .88f, .55f) : new Color(.7f, .94f, 1f), .65f),
                AnticipationStart = .035f + variation * .025f, AnticipationEase = self ? 1.8f : direct ? 1.2f : 1.45f + variation * .4f,
                RecoveryEase = ultimate ? 1.3f : 1.65f + variation * .5f,
                Zoom = ultimate ? .058f + variation * .006f : self ? .018f + variation * .006f : direct ? .041f + variation * .008f : .029f + variation * .008f,
                Pan = new Vector2((self ? -3 : direct ? -15 : -10) - variation * 3f, ultimate ? -12f : self ? -3f : -6f),
                Tilt = (element % 2 == 0 ? 1 : -1) * (ultimate ? .7f : direct ? .38f : .12f + variation * .14f),
                Impact = self ? .18f : ultimate ? .85f : direct ? .65f : .45f,
                ImpactRecovery = ultimate ? .18f : direct ? .13f : .1f + variation * .03f,
                RecoveryStart = ultimate ? .72f : self ? .59f : .63f,
                CutInOpacity = ultimate ? .7f : self ? .54f : .60f + variation * .06f,
                CutInTravel = self ? 22 : direct ? 62 : 35 + variation * 18,
                PanelSlope = (direct ? .17f : self ? -.04f : .06f) * (element % 2 == 0 ? 1 : -1),
                AccentCount = 4 + seed % 5
            };
        }
        private static int Seed(string value)
        { unchecked { uint hash = 2166136261; foreach (char c in value) { hash ^= c; hash *= 16777619; } return (int)(hash & 0x7fffffff); } }
    }
}
