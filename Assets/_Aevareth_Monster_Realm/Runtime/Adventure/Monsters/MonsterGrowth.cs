using System;

namespace Aevareth.Adventure
{
    /// <summary>Shared experience thresholds and battle stat growth for every monster species.</summary>
    public static class MonsterGrowth
    {
        public const int MaxLevel = 100;
        public const int MaxEvolutionStage = 3;
        internal const int LegacyEvolutionTwo = 10, LegacyEvolutionThree = 20;
        public static int MaxExperience => ExperienceForLevel(MaxLevel);

        public static int ClampLevel(int level)
        {
            return Math.Max(1, Math.Min(MaxLevel, level));
        }

        public static int EvolutionStageForLevel(int level, int stageCount = MaxEvolutionStage)
        {
            var rules = GameBalance.Current;
            int stage = level >= rules.EvolutionThree ? 3 : level >= rules.EvolutionTwo ? 2 : 1;
            return Math.Min(Math.Max(1, stageCount), stage);
        }

        // Save migration and the established stat-point budget retain the earlier earned milestones.
        internal static int LegacyEvolutionStageForLevel(int level) =>
            level >= LegacyEvolutionThree ? 3 : level >= LegacyEvolutionTwo ? 2 : 1;

        public static int PointBudget(int level, int stageCount = 5)
        {
            int value = ClampLevel(level);
            var rules = GameBalance.Current;
            // Visual evolution pacing must not take away either spent or unspent training points.
            int milestones = LegacyEvolutionStageForLevel(value) - 1;
            if (value >= rules.TrainingBonusLevelOne) milestones++;
            if (value >= rules.TrainingBonusLevelTwo) milestones++;
            return value - 1 + 5 * Math.Min(Math.Max(1, stageCount) - 1, milestones);
        }

        public static int ExperienceForLevel(int level)
        {
            return GameBalance.Current.ExperienceCurve.ExperienceForLevel(level);
        }

        public static int LevelFromExperience(int experience) => GameBalance.Current.ExperienceCurve.LevelFromExperience(experience);

        private static int LegacyLevelFromExperience(int experience)
        {
            int first = 1, last = MaxLevel;
            while (first < last)
            {
                int middle = (first + last + 1) / 2;
                int threshold = LegacyExperienceForLevel(middle);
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
            int level = LegacyLevelFromExperience(experience);
            if (level == MaxLevel) return MaxExperience;

            int floor = LegacyExperienceForLevel(level);
            int oldSpan = LegacyExperienceForLevel(level + 1) - floor;
            int newSpan = ExperienceSpanForLevel(level);
            int withinLevel = (int)((((long)experience - floor) * newSpan + oldSpan / 2) / oldSpan);
            // Rounding the last point in the old span must preserve the earned level.
            return ExperienceForLevel(level) + Math.Min(newSpan - 1, withinLevel);
        }

        public static int MigrateExperience(int experience, ExperienceCurveProfile source, ExperienceCurveProfile target)
        {
            if(source==null||!source.IsValid)throw new ArgumentException("The saved EXP curve is invalid.",nameof(source));
            if(target==null||!target.IsValid)throw new ArgumentException("The target EXP curve is invalid.",nameof(target));
            int value=Math.Max(0,Math.Min(source.MaxExperience,experience));
            int level=source.LevelFromExperience(value);
            if(level==MaxLevel)return target.MaxExperience;
            int oldSpan=source.ExperienceSpanForLevel(level),newSpan=target.ExperienceSpanForLevel(level);
            long within=((long)(value-source.ExperienceForLevel(level))*newSpan+oldSpan/2)/oldSpan;
            return target.ExperienceForLevel(level)+(int)Math.Min(newSpan-1,within);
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

        public static int RewardExperience(int encounterLevel, bool isTrainer, bool isBoss, int participantLevel, int difficultyTier = 0, bool repeat = false)
        {
            var rules = GameBalance.Current;
            int enemyLevel = ClampLevel(encounterLevel);
            int spanLevel = Math.Min(MaxLevel - 1, enemyLevel);
            int span = ExperienceSpanForLevel(spanLevel);
            if (enemyLevel == MaxLevel)
                span += span - ExperienceSpanForLevel(spanLevel - 1);

            // A peer wild win fills about half an early level and two-fifths of a late level.
            double pace = rules.BattleExperiencePaceBase - rules.BattleExperiencePaceDecay * (enemyLevel - 1);
            double type = isBoss ? rules.BossExperienceMultiplier : isTrainer ? rules.TrainerExperienceMultiplier : rules.WildExperienceMultiplier;
            double difficulty = 1 + rules.BattleExperienceDifficultyStep * Math.Max(0, Math.Min(5, difficultyTier));
            double ratio = Math.Max(rules.MinimumExperienceRatio,
                Math.Min(rules.MaximumExperienceRatio, (enemyLevel + 10.0) / (ClampLevel(participantLevel) + 10.0)));
            double multiplier=repeat?rules.RepeatBattleExperienceMultiplier:1;
            if(multiplier==0)return 0;
            double reward=Math.Round(span * rules.BattleExperienceScale * pace * type * difficulty * ratio * multiplier,
                MidpointRounding.AwayFromZero);
            return (int)Math.Max(1,Math.Min(int.MaxValue,reward));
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
