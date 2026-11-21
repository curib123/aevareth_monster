using System;

namespace Aevareth.Adventure
{
    [Serializable]
    public sealed class CampaignExperienceMilestone
    {
        public string MapId,NodeId;
        public int StartLevel=1,TargetLevel=1;
        public bool IsValid => !string.IsNullOrWhiteSpace(MapId)&&!string.IsNullOrWhiteSpace(NodeId)&&
            StartLevel>=1&&TargetLevel>=StartLevel&&TargetLevel<=MonsterGrowth.MaxLevel;
    }

    /// <summary>One-time encounter EXP budgets, retaining existing chapter pacing until explicitly replaced.</summary>
    public static class CampaignBattleExperience
    {
        /// <summary>Call only for a winning encounter that completes its canonical battle step for the first time.</summary>
        public static int ForFirstVictory(MapDefinition map, MapNodeDefinition node, int leadExperience, int ordinaryReward, bool includeLegacy = true)
        {
            if(map==null||node==null)return ordinaryReward;
            var rules = GameBalance.Current;
            foreach(var milestone in rules.FirstClearExperienceMilestones)
                if(milestone.MapId==map.Id&&milestone.NodeId==node.Id)
                    return ForMilestone(milestone.StartLevel,milestone.TargetLevel,leadExperience,ordinaryReward);
            if(!includeLegacy || !rules.UseLegacyCampaignExperience)return ordinaryReward;
            var world = FallingStarStory.Find(map.Id);
            if (world == null) return ordinaryReward;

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

            return ForMilestone(startLevel,targetLevel,leadExperience,ordinaryReward);
        }

        public static int ForMilestone(int startLevel,int targetLevel,int leadExperience,int ordinaryReward)
        {
            if(startLevel<1||targetLevel<startLevel||targetLevel>MonsterGrowth.MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(targetLevel),"An EXP milestone needs an ordered level range from 1 to 100.");
            int target = MonsterGrowth.ExperienceForLevel(targetLevel);
            int budget = target - MonsterGrowth.ExperienceForLevel(startLevel);
            // An underleveled recipient can claim at most this battle's chapter budget.
            int needed = target - Math.Max(0,Math.Min(MonsterGrowth.MaxExperience,leadExperience));
            return Math.Max(ordinaryReward, Math.Min(budget, needed));
        }
    }
}
