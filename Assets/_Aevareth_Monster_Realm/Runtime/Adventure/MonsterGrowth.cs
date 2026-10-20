using System;

namespace Aevareth.Adventure
{
    /// <summary>Shared experience thresholds and battle stat growth for every monster species.</summary>
    public static class MonsterGrowth
    {
        public const int MaxLevel = 20;
        public static int MaxExperience => ExperienceForLevel(MaxLevel);

        public static int ClampLevel(int level)
        {
            return Math.Max(1, Math.Min(MaxLevel, level));
        }

        public static int ExperienceForLevel(int level)
        {
            int clamped = ClampLevel(level);
            return 10 * (clamped - 1) * (clamped + 2);
        }

        public static int LevelFromExperience(int experience)
        {
            int clamped = ClampExperience(experience);
            int level = 1;
            while (level < MaxLevel && clamped >= ExperienceForLevel(level + 1))
                level++;
            return level;
        }

        public static int ExperienceIntoLevel(int experience)
        {
            int clamped = ClampExperience(experience);
            return clamped - ExperienceForLevel(LevelFromExperience(clamped));
        }

        /// <summary>The full experience span of the current level, or zero at the level cap.</summary>
        public static int ExperienceToNextLevel(int experience)
        {
            int level = LevelFromExperience(experience);
            return level == MaxLevel ? 0 : ExperienceForLevel(level + 1) - ExperienceForLevel(level);
        }

        public static int ScaleMaxHp(int baseHp, int level)
        {
            return ScaleStat(baseHp, level, 4);
        }

        public static int ScaleAttack(int baseAttack, int level)
        {
            return ScaleStat(baseAttack, level, 3);
        }

        public static int RewardExperience(int encounterLevel, bool isTrainer, bool isBoss)
        {
            int bonus = isBoss ? 80 : isTrainer ? 30 : 0;
            return 20 + 10 * ClampLevel(encounterLevel) + bonus;
        }

        private static int ClampExperience(int experience)
        {
            return Math.Max(0, Math.Min(MaxExperience, experience));
        }

        private static int ScaleStat(int baseStat, int level, int percentPerLevel)
        {
            long percent = 100 + percentPerLevel * (ClampLevel(level) - 1);
            long scaled = (Math.Max(1L, baseStat) * percent + 50) / 100;
            return (int)Math.Min(int.MaxValue, scaled);
        }
    }
}
