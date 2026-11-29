using System;

namespace Aevareth.Adventure
{
    /// <summary>Shares one fixed reward: 40% for the party and 60% for meaningful battle outcomes.</summary>
    public static class BattleExperienceDistribution
    {
        public const int SharedPartyPercent = 40;

        internal static int EncounterReward(BattleState battle, NodeTrigger trigger, bool repeat = false)
        {
            if (!battle.Victory || (trigger != NodeTrigger.Wild && trigger != NodeTrigger.Trainer && trigger != NodeTrigger.Boss))
                return 0;

            // Freeze the budget against the strongest accepted party member. Reordering companions or
            // switching away from a weak lead must not increase the reward for the same encounter.
            int partyLevel = 1;
            for (int i = 0; i < battle.PlayerPartyCount; i++)
                partyLevel = Math.Max(partyLevel, battle.GetPartyMember(i).Level);
            bool isTrainer = trigger == NodeTrigger.Trainer || trigger == NodeTrigger.Boss;
            bool isBoss = trigger == NodeTrigger.Boss;
            long total = 0;
            int highest = 0;
            for (int i = 0; i < battle.EnemyTeamCount; i++)
            {
                var enemy = battle.GetEnemyTeamMember(i);
                int reward = MonsterGrowth.RewardExperience(enemy.Level, isTrainer, isBoss, partyLevel, enemy.DifficultyTier, repeat);
                total += reward;
                highest = Math.Max(highest, reward);
            }

            // Share one pool. Extra opponents increase it at a reduced rate, regardless of roster order.
            return (int)Math.Min(int.MaxValue,highest + Math.Round((total - highest) *
                GameBalance.Current.AdditionalEnemyExperienceMultiplier, MidpointRounding.AwayFromZero));
        }

        public static int[] Calculate(int reward, BattleState battle, WorldProgress progress)
        {
            if (battle == null) throw new ArgumentNullException(nameof(battle));
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            var result = new int[battle.PlayerPartyCount];
            if (reward <= 0) return result;
            if (!battle.HasTrackedPlayerParty)
            {
                if (result.Length > 0 && battle.GetPartyMember(0).Level < MonsterGrowth.MaxLevel &&
                    progress.GetMonsterExperience(battle.GetPartyMember(0).Id) < MonsterGrowth.MaxExperience)
                    result[0] = Math.Min(reward, MonsterGrowth.MaxExperience - progress.GetMonsterExperience(battle.GetPartyMember(0).Id));
                return result;
            }
            long encounterHealth = 0;
            for (int i = 0; i < battle.EnemyTeamCount; i++)
                encounterHealth = Math.Min(1000000L, encounterHealth + Math.Max(0, battle.GetEnemyTeamMember(i).MaxHp));
            encounterHealth = Math.Max(1, encounterHealth);
            var sharedWeights = new long[result.Length];
            var contributionWeights = new long[result.Length];
            var capacity = new int[result.Length];
            int highestLevel = 1;
            for (int i = 0; i < result.Length; i++)
                highestLevel = Math.Max(highestLevel, battle.GetPartyMember(i).Level);
            for (int i = 0; i < result.Length; i++)
            {
                var member = battle.GetPartyMember(i);
                int experience = progress.GetMonsterExperience(member.Id);
                if (member.Level >= MonsterGrowth.MaxLevel || experience >= MonsterGrowth.MaxExperience) continue;
                capacity[i] = MonsterGrowth.MaxExperience - experience;
                // Catch-up changes shares within the pool, never the reward itself. Frozen battle levels also make
                // an interrupted encounter reproducible. The +10 softens early gaps; no member gets over 2x weight.
                int catchUpWeight = Math.Min(200, (highestLevel + 10) * 100 / (Math.Max(1, member.Level) + 10));
                sharedWeights[i] = catchUpWeight;
                var contribution = battle.GetPartyContribution(i);
                long health = Math.Max(1, Math.Min(1000000, member.MaxHp));
                long defended = (long)contribution.DamageReceived + contribution.ShieldAbsorbed;
                // Inactive companions still receive the party share. Substantial hits, rather than trivial
                // switch-ins, qualify a defender for the additional contribution share.
                if (contribution.MeaningfulActions <= 0 && defended < Math.Max(1, (health + 3) / 4)) continue;
                long damage = Math.Min(encounterHealth, (long)contribution.DamageDealt + contribution.DamageToShield);
                long defence = Math.Min(health, defended);
                long healing = Math.Min(health, contribution.HealingPerformed);
                long support = Math.Min(3, contribution.SupportActions) * Math.Max(1, encounterHealth / 4);
                // Defensive and healing credit is bounded per fighter to prevent stalling for EXP.
                contributionWeights[i] = Math.Max(1, damage * 4 + defence * 2 + healing * 3 + support * 4) * catchUpWeight;
            }
            int sharedReward = (int)((long)reward * SharedPartyPercent / 100);
            int remaining = Distribute(sharedReward, sharedWeights, capacity, result);
            remaining += Distribute(reward - sharedReward, contributionWeights, capacity, result);
            // Capped contributors (or a victory without a recorded action) cannot strand the remaining reward.
            Distribute(remaining, sharedWeights, capacity, result);
            return result;
        }

        private static int Distribute(int reward, long[] weights, int[] capacity, int[] result)
        {
            var remainders = new long[result.Length];
            int remaining = reward;
            while (remaining > 0)
            {
                long totalWeight = 0;
                for (int i = 0; i < result.Length; i++)
                    if (capacity[i] > 0) totalWeight += weights[i];
                if (totalWeight == 0) break;
                int roundReward = remaining, granted = 0;
                for (int i = 0; i < result.Length; i++)
                {
                    if (weights[i] <= 0 || capacity[i] <= 0) { remainders[i] = -1; continue; }
                    long scaled = (long)roundReward * weights[i];
                    int share = (int)Math.Min(capacity[i], scaled / totalWeight);
                    result[i] += share; capacity[i] -= share; granted += share;
                    remainders[i] = capacity[i] > 0 ? scaled % totalWeight : -1;
                }
                remaining -= granted;
                for (int i = 0; i < result.Length && remaining > 0; i++)
                {
                    int best = -1;
                    for (int j = 0; j < result.Length; j++)
                        if (remainders[j] >= 0 && (best < 0 || remainders[j] > remainders[best])) best = j;
                    if (best < 0) break;
                    result[best]++; capacity[best]--; remaining--; granted++; remainders[best] = -1;
                }
                if (granted == 0) break;
            }
            return remaining;
        }
    }
}
