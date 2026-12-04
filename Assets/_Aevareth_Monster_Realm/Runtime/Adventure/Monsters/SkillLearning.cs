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
            if (monster == null) return skills.AsReadOnly();
#if AEVARETH_ANDROID_CHEAT_TEST
            // In this test APK regular moves are available without authored assignments.
            foreach (var skill in BattleSkills.All)
                if (!skill.IsDivineSignature) skills.Add(skill);
#else
            int count = Math.Min(monster.SkillProgression?.Length ?? 0, MaximumAutomaticSkills);
            for (int i = 0; i < count; i++)
            {
                BattleSkill skill = BattleSkills.Find(monster.SkillProgression[i]);
                if (skill != null && !skill.IsDivineSignature && !skills.Contains(skill)) skills.Add(skill);
            }
#endif
            var signature = BattleSkills.DivineSignatureFor(monster.Id);
            if (OwnsSignature(monster, signature)) skills.Add(signature);
            return skills.AsReadOnly();
        }

        // Zero means the skill has no legal assignment to this companion.
        public static int UnlockLevel(MonsterDefinition monster, BattleSkill skill)
        {
            if (monster == null || skill == null || BattleSkills.Find(skill.Id) != skill) return 0;
            if (skill.IsDivineSignature)
                return OwnsSignature(monster, skill) ? GameBalance.Current.DivineSignatureMinimumLevel : 0;
#if AEVARETH_ANDROID_CHEAT_TEST
            return 1; // Regular moves are available in the test-only APK.
#else
            if (monster.SkillProgression == null) return 0;
            int index = Array.IndexOf(monster.SkillProgression, skill.Id);
            if (index < 0 || index >= MaximumAutomaticSkills) return 0;
            if (monster.SkillUnlockLevels != null && monster.SkillUnlockLevels.Length > 0)
            {
                if (monster.SkillUnlockLevels.Length != monster.SkillProgression.Length) return 0;
                int level = monster.SkillUnlockLevels[index];
                return level >= 1 && level <= 100 && (level == 1 || level % 5 == 0) ? level : 0;
            }
            return index == 0 ? 1 : index * 5;
#endif
        }

        public static bool Eligible(BattleSkill skill, MonsterDefinition monster, int level, MonsterStats stats,
            bool nativeOnly = false, int stage = 0)
        {
            int unlockLevel = UnlockLevel(monster, skill);
            return unlockLevel > 0 && unlockLevel <= MonsterGrowth.ClampLevel(level) &&
                (!nativeOnly || skill.Element == monster.Element) &&
                (!skill.IsDivineSignature || InSignatureForm(monster, level, stage));
        }

        internal static bool CanTestSignature(BattleSkill skill, MonsterDefinition monster, int level, int stage) =>
            OwnsSignature(monster, skill) && MonsterGrowth.ClampLevel(level) >= GameBalance.Current.DivineSignatureMinimumLevel &&
            InSignatureForm(monster, level, stage);

        private static bool OwnsSignature(MonsterDefinition monster, BattleSkill skill) =>
            skill?.IsDivineSignature == true && monster != null && monster.Kind == MonsterKind.Divine && !monster.IsRetired &&
            string.Equals(monster.Id, skill.DivineFamilyId, StringComparison.Ordinal) &&
            (monster.SkillProgression?.Length ?? 0) < MaximumAutomaticSkills;

        private static bool InSignatureForm(MonsterDefinition monster, int level, int stage)
        {
            if (stage == 0) stage = monster.GetEvolutionStage(level);
            return stage >= GameBalance.Current.DivineSignatureMinimumStage && monster.HasEvolutionStage(stage);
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

        public static IReadOnlyList<BattleSkill> Generate(MonsterDefinition monster, int level, MonsterStats stats, int seed, int stage = 0)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            var skills = new List<BattleSkill>();
            foreach (BattleSkill skill in Progression(monster))
                if (Eligible(skill, monster, level, stats, stage: stage)) skills.Add(skill);
            return skills.AsReadOnly();
        }
    }
}
