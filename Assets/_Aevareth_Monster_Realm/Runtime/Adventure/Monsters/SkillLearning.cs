using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>One eligibility boundary for learning, equipment, encounter AI and progression.</summary>
    public static class SkillLearning
    {
        public const int MaximumAutomaticSkills = 21;

        public static IReadOnlyList<BattleSkill> Progression(MonsterDefinition monster)
        {
            var skills = new List<BattleSkill>();
#if AEVARETH_ANDROID_CHEAT_TEST
            // Test APK only: every monster can learn every implemented skill,
            // including Lightning Strike, without modifying any production asset.
            if (monster == null) return skills.AsReadOnly();
            skills.AddRange(BattleSkills.All);
            var extra = BattleSkills.Find("electric-lightning-strike");
            if (extra != null) skills.Add(extra);
            return skills.AsReadOnly();
#endif
            if (monster?.SkillProgression == null) return skills.AsReadOnly();
            for (int i = 0; i < Math.Min(monster.SkillProgression.Length, MaximumAutomaticSkills); i++)
            {
                BattleSkill skill = BattleSkills.Find(monster.SkillProgression[i]);
                if (skill != null) skills.Add(skill);
            }
#if UNITY_EDITOR
            // An Editor-only temporary ninth move for the existing three
            // showcase monsters; production MonsterDefinition assets stay at 8.
            if (BattleSkills.LightningStrikeTestSession && IsLightningStrikeShowcaseMonster(monster))
            {
                var lightning = BattleSkills.Find("electric-lightning-strike");
                if (lightning != null) skills.Add(lightning);
            }
#endif
            return skills.AsReadOnly();
        }

#if UNITY_EDITOR
        private static bool IsLightningStrikeShowcaseMonster(MonsterDefinition monster) =>
            monster != null && (monster.Id == "leafkit" ||
                monster.Id == "barkskip" || monster.Id == "aquafin");
#endif

        // Zero means this skill does not belong to the monster's authored progression.
        public static int UnlockLevel(MonsterDefinition monster, BattleSkill skill)
        {
#if AEVARETH_ANDROID_CHEAT_TEST
            if (monster != null && skill != null && BattleSkills.Find(skill.Id) == skill)
                return 1; // All moves unlocked in the test-only APK.
#endif
            if (monster?.SkillProgression == null || skill == null || BattleSkills.Find(skill.Id) != skill) return 0;
#if UNITY_EDITOR
            if (BattleSkills.LightningStrikeTestSession &&
                skill.Id == "electric-lightning-strike" &&
                IsLightningStrikeShowcaseMonster(monster))
                return 1; // Test-only unlock; never modifies authored progression.
#endif
            int index = Array.IndexOf(monster.SkillProgression, skill.Id);
            return index < 0 || index >= MaximumAutomaticSkills ? 0 : index == 0 ? 1 : index * 5;
        }

        public static bool Eligible(BattleSkill skill, MonsterDefinition monster, int level, MonsterStats stats, bool nativeOnly = false)
        {
            int unlockLevel = UnlockLevel(monster, skill);
            return unlockLevel > 0 && unlockLevel <= MonsterGrowth.ClampLevel(level) &&
                (!nativeOnly || BattleSkills.IsAvailable(skill.Id)); // shared temporary eight-skill set
        }

        // Retained for save and encounter identity compatibility; it does not select skills.
        public static int Seed(int seed, string identity)
        {
            unchecked
            {
                uint hash = (uint)seed ^ 2166136261;
                foreach (char value in identity ?? string.Empty) { hash ^= value; hash *= 16777619; }
                hash ^= hash >> 16; hash *= 0x7feb352d; hash ^= hash >> 15;
                int result = (int)(hash & 0x7fffffff);
                return result == 0 ? 1 : result;
            }
        }

        public static IReadOnlyList<BattleSkill> Generate(MonsterDefinition monster, int level, MonsterStats stats, int seed)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            var skills = new List<BattleSkill>();
            foreach (BattleSkill skill in Progression(monster))
                if (Eligible(skill, monster, level, stats)) skills.Add(skill);
            return skills.AsReadOnly();
        }
    }
}
