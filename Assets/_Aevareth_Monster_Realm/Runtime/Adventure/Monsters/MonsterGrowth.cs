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
            return ScaleStat(baseHp, level, GameBalance.Current.HpGrowthPercent);
        }

        public static int ScaleAttack(int baseAttack, int level)
        {
            return ScaleStat(baseAttack, level, GameBalance.Current.AttackGrowthPercent);
        }

        public static int RewardExperience(int encounterLevel, bool isTrainer, bool isBoss)
        {
            // One peer wild encounter fills roughly one level. Story opponents grant a larger step,
            // allowing the complete realm circuit to reach the final evolution without a grind wall.
            int span = 20 * (ClampLevel(encounterLevel) + 1);
            return (int)Math.Round(span*GameBalance.Current.BattleExperienceScale*(isBoss?GameBalance.Current.BossExperienceMultiplier:isTrainer?GameBalance.Current.TrainerExperienceMultiplier:1),MidpointRounding.AwayFromZero);
        }

        public static int RewardQuestExperience(int configured)
        {
            if(configured<=0||GameBalance.Current.QuestExperienceScale<=0)return 0;
            return Math.Max(1,(int)Math.Min(int.MaxValue,Math.Round(configured*(double)GameBalance.Current.QuestExperienceScale,MidpointRounding.AwayFromZero)));
        }

        public static int RewardExperience(int encounterLevel,bool isTrainer,bool isBoss,int participantLevel)
        {
            var rules=GameBalance.Current;
            double ratio=Math.Max(rules.MinimumExperienceRatio,Math.Min(rules.MaximumExperienceRatio,(ClampLevel(encounterLevel)+10.0)/(ClampLevel(participantLevel)+10.0)));
            return Math.Max(1,(int)Math.Round(RewardExperience(encounterLevel,isTrainer,isBoss)*ratio,MidpointRounding.AwayFromZero));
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
