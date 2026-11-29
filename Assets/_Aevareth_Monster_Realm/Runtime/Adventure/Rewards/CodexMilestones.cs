using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public readonly struct CodexMilestone
    {
        public int RequiredOwned { get; }
        public int RewardIndex { get; }
        public string ClaimId { get; }

        internal CodexMilestone(int requiredOwned, int rewardIndex, string claimId)
        { RequiredOwned = requiredOwned; RewardIndex = rewardIndex; ClaimId = claimId; }
    }

    public static class CodexMilestones
    {
        private static readonly int[] FixedThresholds = { 10, 25, 50, 75, 100, 125, 150 };

        public static IReadOnlyList<CodexMilestone> ForCatalog(MonsterDefinition[] catalog)
        {
            var milestones = new List<CodexMilestone>(FixedThresholds.Length + 1);
            for (int index = 0; index < FixedThresholds.Length; index++)
                milestones.Add(new CodexMilestone(FixedThresholds[index], index, "codex-owned-" + FixedThresholds[index]));
            var activeIds = new HashSet<string>(StringComparer.Ordinal);
            if (catalog != null) foreach (var monster in catalog)
                if (monster != null && !monster.IsRetired && !string.IsNullOrWhiteSpace(monster.Id) && monster.MaxHp > 0 && monster.Attack > 0)
                    activeIds.Add(monster.Id);
            // A stable claim survives roster additions/retirements without paying the completion reward again.
            if (activeIds.Count > 0)
                milestones.Add(new CodexMilestone(activeIds.Count, FixedThresholds.Length, "codex-owned-full"));
            return milestones.AsReadOnly();
        }
    }
}
