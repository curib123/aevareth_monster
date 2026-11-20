using System;

namespace Aevareth.Adventure
{
    /// <summary>Shared experience thresholds and battle stat growth for every monster species.</summary>
    public static class MonsterGrowth
    {
        public const int MaxLevel = 100;
        public static int MaxExperience => ExperienceForLevel(MaxLevel);

        public static int ClampLevel(int level)
        {
            return Math.Max(1, Math.Min(MaxLevel, level));
        }

        public static int EvolutionStageForLevel(int level, int stageCount = 5)
        {
            int value = ClampLevel(level);
            var rules=GameBalance.Current;
            int stage = value >= rules.EvolutionFive ? 5 : value >= rules.EvolutionFour ? 4 : value >= rules.EvolutionThree ? 3 : value >= rules.EvolutionTwo ? 2 : 1;
            return Math.Min(Math.Max(1, stageCount), stage);
        }

        public static int PointBudget(int level, int stageCount = 5) => ClampLevel(level) - 1 +
            5 * (EvolutionStageForLevel(level, stageCount) - 1);

        public static int ExperienceForLevel(int level)
        {
            int steps = ClampLevel(level) - 1;
            // Sum the level spans, each starting from 34 EXP with a linear and quadratic increase.
            return 34 * steps + 7 * steps * (steps - 1) + steps * (steps - 1) * (2 * steps - 1) / 168;
        }

        public static int LevelFromExperience(int experience) => LevelFromExperience(experience, false);

        private static int LevelFromExperience(int experience, bool legacy)
        {
            int first = 1, last = MaxLevel;
            while (first < last)
            {
                int middle = (first + last + 1) / 2;
                int threshold = legacy ? LegacyExperienceForLevel(middle) : ExperienceForLevel(middle);
                if (experience >= threshold) first = middle;
                else last = middle - 1;
            }
            return first;
        }

        public static int ExperienceIntoLevel(int experience)
        {
            int clamped = ClampExperience(experience);
            return clamped - ExperienceForLevel(LevelFromExperience(clamped));
        }

        /// <summary>The full experience span of the current level, or zero at the level cap.</summary>
        public static int ExperienceToNextLevel(int experience) => ExperienceSpanForLevel(LevelFromExperience(experience));

        internal static int ExperienceSpanForLevel(int level)
        {
            int clamped = ClampLevel(level);
            return clamped == MaxLevel ? 0 : ExperienceForLevel(clamped + 1) - ExperienceForLevel(clamped);
        }

        private static int LegacyExperienceForLevel(int level) => 10 * (level - 1) * (level + 2);
        internal static int LegacyMaxExperience => LegacyExperienceForLevel(MaxLevel);

        internal static int MigrateLegacyExperience(int experience)
        {
            int level = LevelFromExperience(experience, true);
            if (level == MaxLevel) return MaxExperience;

            int floor = LegacyExperienceForLevel(level);
            int oldSpan = LegacyExperienceForLevel(level + 1) - floor;
            int newSpan = ExperienceSpanForLevel(level);
            int withinLevel = ((experience - floor) * newSpan + oldSpan / 2) / oldSpan;
            // Rounding the last point in the old span must preserve the earned level.
            return ExperienceForLevel(level) + Math.Min(newSpan - 1, withinLevel);
        }

        public static int ScaleMaxHp(int baseHp, int level)
        {
            return ScaleStat(baseHp, level, GameBalance.Current.HpGrowthPercent);
        }

        public static int ScaleAttack(int baseAttack, int level)
        {
            return ScaleStat(baseAttack, level, GameBalance.Current.AttackGrowthPercent);
        }

        public static int RewardExperience(int encounterLevel, bool isTrainer, bool isBoss)
        {
            return RewardExperience(encounterLevel, isTrainer, isBoss, encounterLevel);
        }

        public static int RewardExperience(int encounterLevel, bool isTrainer, bool isBoss, int participantLevel, int difficultyTier = 0)
        {
            var rules = GameBalance.Current;
            int enemyLevel = ClampLevel(encounterLevel);
            int spanLevel = Math.Min(MaxLevel - 1, enemyLevel);
            int span = ExperienceSpanForLevel(spanLevel);
            if (enemyLevel == MaxLevel)
                span += span - ExperienceSpanForLevel(spanLevel - 1);

            // A peer wild win fills about half an early level and two-fifths of a late level.
            double pace = 1.1 - 0.003 * (enemyLevel - 1);
            double type = isBoss ? rules.BossExperienceMultiplier : isTrainer ? rules.TrainerExperienceMultiplier : 1;
            double difficulty = 1 + 0.10 * Math.Max(0, Math.Min(5, difficultyTier));
            double ratio = Math.Max(rules.MinimumExperienceRatio,
                Math.Min(rules.MaximumExperienceRatio, (enemyLevel + 10.0) / (ClampLevel(participantLevel) + 10.0)));
            return Math.Max(1, (int)Math.Round(span * rules.BattleExperienceScale * pace * type * difficulty * ratio,
                MidpointRounding.AwayFromZero));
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
