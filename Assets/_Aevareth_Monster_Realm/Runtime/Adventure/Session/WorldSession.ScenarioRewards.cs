using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        internal bool ApplyScenarioReward(WorldProgress updated, string rewardId, string entitlement, BattleState battle = null)
        {
            if (string.IsNullOrEmpty(rewardId)) return true;
            if (!WorldProgress.ValidScenarioId(entitlement)) return CommerceFail("This reward needs a stable source identity.");
            string claim = "scenario-reward:" + entitlement;
            if (updated.HasCommerceClaim(claim)) return true;
            var reward = ScenarioCatalog?.FindScenarioReward(rewardId);
            if (reward == null || !reward.IsValid(_adventureCommerce)) return CommerceFail("This reward bundle needs valid configuration.");
            if (reward.MonsterExperience > 0)
            {
                if (reward.ExperienceMode == RewardMonsterExperienceMode.Contributors)
                {
                    if (battle == null) return CommerceFail("A contribution reward requires the completed battle.");
                    int[] shares = BattleExperienceDistribution.Calculate(reward.MonsterExperience, battle, updated);
                    for (int i = 0; i < shares.Length; i++) if (shares[i] > 0) updated.AddMonsterExperience(battle.GetPartyMember(i).Definition, shares[i]);
                }
                else
                {
                    var recipients = new List<MonsterDefinition>();
                    if (reward.ExperienceMode == RewardMonsterExperienceMode.Active)
                    {
                        var active = GetActiveMonster(_recoveryStarter, _recoveryCatalog);
                        if (active != null) recipients.Add(active);
                    }
                    else recipients.AddRange(GetEquippedMonsters(_recoveryStarter, _recoveryCatalog));
                    if (recipients.Count == 0) return CommerceFail("Choose an owned companion before claiming monster EXP.");
                    recipients.RemoveAll(monster => updated.GetMonsterExperience(monster.Id) >= MonsterGrowth.MaxExperience);
                    recipients.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
                    // The configured EXP is one pool, independent of party size. Remainders have a stable owner.
                    int share = recipients.Count == 0 ? 0 : reward.MonsterExperience / recipients.Count;
                    int remainder = recipients.Count == 0 ? 0 : reward.MonsterExperience % recipients.Count;
                    for (int i = 0; i < recipients.Count; i++) updated.AddMonsterExperience(recipients[i], share + (i < remainder ? 1 : 0));
                }
            }
            updated.AddPlayerExperience(reward.PlayerExperience);
            updated.AddCoins(reward.Coins);
            updated.AddCrystals(reward.Crystals);
            foreach (var item in reward.Items ?? Array.Empty<ItemGrant>()) updated.GrantRewardItem(item.ItemId, item.Count);
            foreach (string flag in reward.Flags ?? Array.Empty<string>()) updated.GrantStoryFlag(flag);
            foreach (string id in reward.Achievements ?? Array.Empty<string>()) updated.GrantScenarioAchievement(id);
            foreach (string id in reward.WorldUnlocks ?? Array.Empty<string>()) updated.UnlockScenarioWorld(id);
            foreach (string id in reward.WorldCompletions ?? Array.Empty<string>()) updated.CompleteScenarioWorld(id);
            foreach (string id in reward.CaptureOpportunities ?? Array.Empty<string>()) updated.GrantScenarioCaptureOpportunity(id);
            updated.ClaimCommerce(claim);
            if (entitlement.StartsWith("quest:", StringComparison.Ordinal) && entitlement.EndsWith("/complete", StringComparison.Ordinal))
                AddEarnedAdOffer(updated, Core.Advertising.AdOpportunity.QuestCompletion);
            return true;
        }

        private static void MigratePermanentRewardClaims(WorldProgress progress)
        {
            foreach (string key in progress.CompletedNodes) progress.ClaimCommerce("node-reward:" + key);
            const string prefix = "adventure-complete-";
            foreach (string flag in progress.StoryFlags)
                if (flag.StartsWith(prefix, StringComparison.Ordinal)) progress.ClaimCommerce("activity-reward:" + flag.Substring(prefix.Length));
            // The earlier reset discarded its activity/node evidence. Never guess it back or repay retired content.
            if (progress.HasStoryFlag(ExplorationResetFlag)) progress.ClaimCommerce("legacy-rewards-before-reset-retired");
        }

        private static bool ClaimLegacyActivityReward(WorldProgress progress, string activityId)
        {
            string claim = "activity-reward:" + activityId;
            if (progress.HasCommerceClaim("legacy-rewards-before-reset-retired"))
            { progress.ClaimCommerce(claim); return false; }
            return progress.ClaimCommerce(claim);
        }
    }
}
