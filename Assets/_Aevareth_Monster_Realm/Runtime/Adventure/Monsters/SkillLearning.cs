using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>One eligibility boundary for learning, equipment, encounter AI and progression.</summary>
    public static class SkillLearning
    {
        public const int MaximumAutomaticSkills = 8;
        public static bool Eligible(BattleSkill skill, MonsterDefinition monster, int level, MonsterStats stats, bool nativeOnly = false)
        {
            if (skill == null || monster == null || BattleSkills.Find(skill.Id) != skill ||
                level < skill.UnlockLevel || stats.Offence < skill.MinimumOffence || stats.Defence < skill.MinimumDefence ||
                nativeOnly && skill.Element != monster.Element) return false;
            int forms = Math.Max(1, monster.EvolutionFront?.Length ?? 1);
            return monster.GetEvolutionStage(level) >= Math.Min(forms, skill.MinimumEvolutionStage);
        }

        // Stable across processes/platforms; never use string.GetHashCode for persistent randomization.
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
            var selected = new List<BattleSkill>();
            MonsterStats initial = MonsterStats.For(monster, 1);
            foreach (SkillRole role in new[] { SkillRole.Ranged, SkillRole.Direct, SkillRole.Buff, SkillRole.Shield })
                Choose(monster, 1, initial, Seed(seed, role.ToString()), selected, role, 1);
            foreach (int milestone in new[] { 10, 20, 40, 80 })
            {
                if (level < milestone) break;
                MonsterStats milestoneStats = MonsterStats.For(monster, milestone);
                Choose(monster, milestone, milestoneStats, Seed(seed, "level-" + milestone), selected,
                    milestone >= 40 ? SkillRole.Ultimate : SkillRole.Debuff, milestone);
            }
            selected.RemoveAll(skill => !Eligible(skill, monster, level, stats, true));
            return selected.AsReadOnly();
        }

        private static void Choose(MonsterDefinition monster, int level, MonsterStats stats, int seed,
            List<BattleSkill> selected, SkillRole role, int unlockLevel)
        {
            if (selected.Count >= MaximumAutomaticSkills) return;
            var pool = new List<BattleSkill>();
            foreach (BattleSkill skill in BattleSkills.NativeLearnset(monster.Element))
                if (skill.Role == role && skill.UnlockLevel == unlockLevel && Eligible(skill, monster, level, stats, true) &&
                    !selected.Contains(skill)) pool.Add(skill);
            if (pool.Count == 0) return;
            selected.Add(pool[seed % pool.Count]);
        }
    }
}
