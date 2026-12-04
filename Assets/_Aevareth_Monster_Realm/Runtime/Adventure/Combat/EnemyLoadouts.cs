using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    /// <summary>New opponents equip four learned moves, with sustainable native pressure.</summary>
    public static class EnemyLoadouts
    {
        public static IReadOnlyList<BattleSkill> For(MonsterDefinition monster, int level, MonsterStats stats, int seed,
            EnemyStrategy strategy, int difficultyTier = 0, int stage = 0)
        {
            var known = SkillLearning.Generate(monster, level, stats, seed, stage: stage);
            var slots = new List<BattleSkill>(4);
            int UnlockLevel(BattleSkill skill) => SkillLearning.UnlockLevel(monster, skill);
            void Add(BattleSkill skill)
            {
                if (skill != null && slots.Count < 4 && !slots.Contains(skill)) slots.Add(skill);
            }
            var signature = known.FirstOrDefault(s => s.IsDivineSignature);
            Add(signature);
            Add(known.Where(s => s.Type == SkillType.Attack && s != signature).OrderByDescending(UnlockLevel).FirstOrDefault());
            if (difficultyTier >= 3 && (strategy == EnemyStrategy.Controller || strategy == EnemyStrategy.Adaptive))
            {
                foreach (var payoff in known.Where(s => s.Effects != null).OrderByDescending(s => s.PowerPercent))
                {
                    var setup = known.FirstOrDefault(s => s != payoff && SetsUp(s, payoff));
                    if (setup == null) continue;
                    Add(setup);
                    Add(payoff);
                    break;
                }
            }
            if (slots.Count < 2)
                Add(known.Where(s => s.Kind == SkillKind.Direct && !slots.Contains(s)).OrderByDescending(s => s.PowerPercent).FirstOrDefault() ??
                    known.FirstOrDefault(s => s.DealsDamage && !slots.Contains(s)));
            if (strategy == EnemyStrategy.Aggressive)
                Add(known.FirstOrDefault(s => s.Kind == SkillKind.Ranged && !slots.Contains(s)));
            else
                Add(known.Where(s => s.Kind == SkillKind.Shield)
                    .OrderByDescending(s => strategy == EnemyStrategy.Adaptive && s.Behavior == SkillBehavior.Cleanse).FirstOrDefault());
            Add(strategy == EnemyStrategy.Guardian ? known.FirstOrDefault(s => s.Kind == SkillKind.Buff) :
                known.Where(s => s.Kind == SkillKind.Debuff).OrderByDescending(UnlockLevel).FirstOrDefault());
            foreach (var skill in known) Add(skill);
            return slots.AsReadOnly();
        }

        internal static bool SetsUp(BattleSkill setup, BattleSkill payoff) => payoff.Effects != null &&
            (payoff.Effects.ConsumesPoison && setup.Status == StatusKind.Poison ||
                payoff.Effects.Exploits != ElementalCondition.None && setup.Effects?.Applies == payoff.Effects.Exploits);
    }
}
