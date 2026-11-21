using System;

namespace Aevareth.Adventure
{
    /// <summary>Splits one existing encounter reward among companions with meaningful battle outcomes.</summary>
    public static class BattleExperienceDistribution
    {
        internal static int EncounterReward(BattleState battle, NodeTrigger trigger, bool repeat = false)
        {
            if (!battle.Victory || (trigger != NodeTrigger.Wild && trigger != NodeTrigger.Trainer && trigger != NodeTrigger.Boss))
                return 0;

            int leadLevel = battle.GetPartyMember(0).Level;
            bool isTrainer = trigger == NodeTrigger.Trainer || trigger == NodeTrigger.Boss;
            bool isBoss = trigger == NodeTrigger.Boss;
            long total = 0;
            int highest = 0;
            for (int i = 0; i < battle.EnemyTeamCount; i++)
            {
                var enemy = battle.GetEnemyTeamMember(i);
                int reward = MonsterGrowth.RewardExperience(enemy.Level, isTrainer, isBoss, leadLevel, enemy.DifficultyTier, repeat);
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
                if (result.Length > 0 && progress.GetMonsterExperience(battle.GetPartyMember(0).Id) < MonsterGrowth.MaxExperience)
                    result[0] = Math.Min(reward, MonsterGrowth.MaxExperience - progress.GetMonsterExperience(battle.GetPartyMember(0).Id));
                return result;
            }
            long encounterHealth = 0;
            for (int i = 0; i < battle.EnemyTeamCount; i++)
                encounterHealth = Math.Min(1000000L, encounterHealth + Math.Max(0, battle.GetEnemyTeamMember(i).MaxHp));
            encounterHealth = Math.Max(1, encounterHealth);
            var weights = new long[result.Length];
            var capacity = new int[result.Length];
            for (int i = 0; i < result.Length; i++)
            {
                var member = battle.GetPartyMember(i);
                var contribution = battle.GetPartyContribution(i);
                long health = Math.Max(1, Math.Min(1000000, member.MaxHp));
                long defended = (long)contribution.DamageReceived + contribution.ShieldAbsorbed;
                // Taking a substantial hit is a real defensive contribution; trivial switch-ins are not.
                if ((contribution.MeaningfulActions <= 0 && defended < Math.Max(1, (health + 3) / 4)) ||
                    progress.GetMonsterExperience(member.Id) >= MonsterGrowth.MaxExperience) continue;
                capacity[i] = MonsterGrowth.MaxExperience - progress.GetMonsterExperience(member.Id);
                long damage = Math.Min(encounterHealth, (long)contribution.DamageDealt + contribution.DamageToShield);
                long defence = Math.Min(health, defended);
                long healing = Math.Min(health, contribution.HealingPerformed);
                long support = Math.Min(3, contribution.SupportActions) * Math.Max(1, encounterHealth / 4);
                // Defensive and healing credit is bounded per fighter to prevent stalling for EXP.
                weights[i] = Math.Max(1, damage * 4 + defence * 2 + healing * 3 + support * 4);
            }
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
            return result;
        }
    }
}
