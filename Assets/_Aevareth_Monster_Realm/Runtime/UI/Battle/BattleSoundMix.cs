using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Local phase dynamics retain headroom for overlapping elemental cues.</summary>
    public static class BattleSoundMix
    {
        public static Vector2 Sample(BattleSkill skill, int phase, bool critical)
        {
            bool support = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            bool finisher = skill.UnlockLevel >= 40;
            float pitch = finisher ? .86f : skill.Kind == SkillKind.Direct ? .93f : support ? 1.07f : 1f;
            float gain = phase == 4 ? .24f : phase == 0 ? .36f : phase == 1 ? .52f : phase == 3 ? .46f : .62f;
            if (skill.Behavior != SkillBehavior.Standard) { pitch += .025f; gain -= .025f; }
            if (phase == 0) pitch -= .04f;
            if (phase == 1) pitch += .03f;
            if (support) gain *= .82f;
            if (finisher) gain += phase == 2 ? .10f : .05f;
            if (critical && phase == 2 && !support) gain += .06f;
            // Preserve every original skill SFX clip. A restrained, repeatable
            // element/role variation gives each cast a recognizable timbre without
            // random playback pitch jumps or loudness spikes on mobile speakers.
            float elementAccent = (((int)skill.Element % 5) - 2) * .009f;
            pitch += elementAccent;
            if (phase == 2)
            {
                pitch += support ? -.018f :
                    skill.Kind == SkillKind.Direct ? -.035f : .016f;
                gain += support ? -.025f : .045f;
            }
            else if (phase == 1) gain += .018f;
            // Reserve headroom for overlapping release and impact transients.
            return new Vector2(Mathf.Clamp(pitch,.82f,1.13f),
                Mathf.Clamp(gain,.2f,.76f));
        }
    }
}
