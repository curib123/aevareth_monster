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
            return new Vector2(Mathf.Clamp(pitch,.8f,1.15f),Mathf.Clamp(gain,.2f,.8f));
        }
    }
}
