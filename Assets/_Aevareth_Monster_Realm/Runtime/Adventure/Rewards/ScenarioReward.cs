using System;

namespace Aevareth.Adventure
{
    public enum RewardMonsterExperienceMode { Active, Equipped, Contributors }

    /// <summary>One editable bundle; its entitlement is the stable gameplay source, not this asset's revision.</summary>
    [Serializable]
    public sealed class ScenarioReward
    {
        public string Id;
        public int PlayerExperience, MonsterExperience, Coins, Crystals;
        public RewardMonsterExperienceMode ExperienceMode = RewardMonsterExperienceMode.Equipped;
        public ItemGrant[] Items = Array.Empty<ItemGrant>();
        public string[] Flags = Array.Empty<string>();
        public string[] Achievements = Array.Empty<string>();
        public string[] WorldUnlocks = Array.Empty<string>();
        public string[] WorldCompletions = Array.Empty<string>();
        public string[] CaptureOpportunities = Array.Empty<string>();

        public bool IsValid(CommerceCatalog commerce)
        {
            if (!WorldProgress.ValidScenarioId(Id) || PlayerExperience < 0 || MonsterExperience < 0 || Coins < 0 || Crystals < 0 ||
                !Enum.IsDefined(typeof(RewardMonsterExperienceMode), ExperienceMode)) return false;
            foreach (var item in Items ?? Array.Empty<ItemGrant>())
                if (item == null || item.Count <= 0 || string.IsNullOrWhiteSpace(item.ItemId) || commerce == null || commerce.FindItem(item.ItemId) == null) return false;
            foreach (var values in new[] { Flags, Achievements, WorldUnlocks, WorldCompletions, CaptureOpportunities })
                foreach (string value in values ?? Array.Empty<string>()) if (!WorldProgress.ValidScenarioId(value)) return false;
            foreach (string achievement in Achievements ?? Array.Empty<string>())
                if (achievement.StartsWith(WorldProgress.GameplayProofPrefix, StringComparison.Ordinal)) return false;
            foreach (string world in WorldUnlocks ?? Array.Empty<string>()) if (!RealmAdventureCatalog.IsKnownCampaignWorld(world)) return false;
            foreach (string world in WorldCompletions ?? Array.Empty<string>()) if (!RealmAdventureCatalog.IsKnownCampaignWorld(world)) return false;
            return true;
        }
    }
}
