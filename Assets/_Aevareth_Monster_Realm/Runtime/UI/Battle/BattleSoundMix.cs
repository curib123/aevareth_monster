using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Local phase dynamics retain headroom for overlapping elemental cues.</summary>
    public static class BattleSoundMix
    {
        /// <summary>
        /// Every production skill owns five original cues whose beats are baked at the real-time
        /// offsets of their animation frames (tools/audio/render-skill-sfx.py). Playing them at any
        /// other rate would stretch those beats away from the frames and detune their tonal layers,
        /// so cues always play at their authored pitch. (The earlier role/element pitch offsets only
        /// existed to tell apart skills that shared generic clips.)
        /// </summary>
        public const float AuthoredPitch = 1f;
        /// <summary>Skill sounds are 1.3x (about +2.3 dB) the original phase gains so they sit above the battle music.</summary>
        public const float SkillLevel = 1.3f, MaxGain = .95f;

        public static Vector2 Sample(BattleSkill skill, int phase, bool critical)
        {
            bool support = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            float gain = phase == 4 ? .24f : phase == 0 ? .36f : phase == 1 ? .52f : phase == 3 ? .46f : .62f;
            if (skill.Behavior != SkillBehavior.Standard) gain -= .025f;
            if (support) gain *= .82f;
            if (critical && phase == 2 && !support) gain += .06f;
            if (phase == 2) gain += support ? -.025f : .045f;
            else if (phase == 1) gain += .018f;
            // Reserve headroom for overlapping release and impact transients.
            return new Vector2(AuthoredPitch, Mathf.Clamp(gain * SkillLevel,.2f,MaxGain));
        }
    }
}
