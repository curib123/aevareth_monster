using System;

namespace Aevareth.Adventure
{
    /// <summary>One-time EXP pacing for the two required battles in each Falling Star chapter.</summary>
    public static class CampaignBattleExperience
    {
        /// <summary>Call only for a winning encounter that completes its canonical battle step for the first time.</summary>
        public static int ForFirstVictory(MapDefinition map, MapNodeDefinition node, int leadExperience, int ordinaryReward)
        {
            var world = FallingStarStory.Find(map.Id);
            if (world == null) return ordinaryReward;

            var rules = GameBalance.Current;
            int startLevel, targetLevel;
            if (node.Trigger == NodeTrigger.Boss && node.Id == world.Beats[5].NodeId)
            {
                startLevel = rules.GuardianReadyLevel(world.Index);
                targetLevel = rules.CampaignArrivalLevel(world.Index);
            }
            else if ((node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Wild) &&
                node.Id == world.Beats[2].NodeId)
            {
                startLevel = world.Index == 0 ? rules.StarterLevel : rules.CampaignArrivalLevel(world.Index - 1);
                targetLevel = rules.GuardianReadyLevel(world.Index);
            }
            else return ordinaryReward;

            int target = MonsterGrowth.ExperienceForLevel(targetLevel);
            int budget = target - MonsterGrowth.ExperienceForLevel(startLevel);
            // An underleveled recipient can claim at most this battle's chapter budget.
            int needed = target - leadExperience;
            return Math.Max(ordinaryReward, Math.Min(budget, needed));
        }
    }
}
