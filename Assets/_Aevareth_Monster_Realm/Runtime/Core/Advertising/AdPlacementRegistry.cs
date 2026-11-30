using System;
using UnityEngine;

namespace Aevareth.Core.Advertising
{
    [Serializable]
    public sealed class AdPlacementRule
    {
        public AdOpportunity Placement;
        public bool Enabled = true;
        [Range(0, 100)] public int Coins;
        [Range(0, 100)] public int CoinCap = 100;
        [Range(0, 1)] public float BattleCoinBonus;
        [Range(0, 25)] public int ExperiencePercent;
        [Range(1, 10)] public int RecoveryPercent = 5;
        public string ItemId = "";
        [Range(0, 1)] public int ItemCount;
        [Range(1, 8)] public int DailyLimit = 1;
        [Range(0, 7)] public int WeeklyLimit;
        [Min(120)] public int CooldownSeconds = 120;
    }

    public static class AdPlacementRegistry
    {
        public static AdPlacementRule Find(AdsConfiguration config, AdOpportunity placement)
        {
            AdPlacementRule found = null;
            foreach (var rule in config?.Placements ?? Array.Empty<AdPlacementRule>())
                if (rule != null && rule.Placement == placement)
                { if (found != null) return null; found = rule; }
            return found != null && found.Enabled ? found : null;
        }

        public static AdPlacementRule[] Defaults() => new[]
        {
            new AdPlacementRule { Placement = AdOpportunity.BattleVictory, BattleCoinBonus = 1, ExperiencePercent = 25, DailyLimit = 3 },
            new AdPlacementRule { Placement = AdOpportunity.ExplorationChest, Coins = 5, CoinCap = 25, DailyLimit = 2 },
            new AdPlacementRule { Placement = AdOpportunity.Recovery },
            new AdPlacementRule { Placement = AdOpportunity.DrawTicket, ItemId = "draw-ticket", ItemCount = 1, WeeklyLimit = 1 },
            new AdPlacementRule { Placement = AdOpportunity.DailyReward, Coins = 5 },
            new AdPlacementRule { Placement = AdOpportunity.WeeklyReward, Coins = 15, WeeklyLimit = 1 },
            new AdPlacementRule { Placement = AdOpportunity.ShopBonus, Coins = 10 },
            new AdPlacementRule { Placement = AdOpportunity.CaptureBonus, ItemCount = 1 },
            new AdPlacementRule { Placement = AdOpportunity.WorldCompletion, Coins = 25 },
            new AdPlacementRule { Placement = AdOpportunity.QuestCompletion, Coins = 5, DailyLimit = 2 },
            new AdPlacementRule { Placement = AdOpportunity.EndlessReward, Coins = 10, DailyLimit = 2 },
            new AdPlacementRule { Placement = AdOpportunity.OriginReward, Coins = 15, DailyLimit = 2 }
        };
    }
}
