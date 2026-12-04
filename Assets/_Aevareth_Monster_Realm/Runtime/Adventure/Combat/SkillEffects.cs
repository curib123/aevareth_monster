using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>
    /// One elemental affliction per monster. It replaces the shield, buff or debuff in the single effect slot.
    /// A later installed effect replaces the condition. Durations may count incoming attacks or completed rounds.
    /// </summary>
    public enum ElementalCondition
    {
        None = 0,
        /// <summary>Fire: loses 5% of maximum HP at the end of each round.</summary>
        Burn = 1,
        /// <summary>Water: takes 30% more from Electric skills and 20% less from Fire skills.</summary>
        Soaked = 2,
        /// <summary>Electric: its critical chance drops by 15 points.</summary>
        Shock = 3,
        /// <summary>Ice: Piercing skills ignore all of its defence instead of half.</summary>
        Frostbite = 4,
        /// <summary>Grass: Direct skills treat its defence as 30% lower.</summary>
        Rooted = 5,
        /// <summary>Dark: healing it receives from skills and passives is halved.</summary>
        Curse = 6,
        /// <summary>Psychic: the next hit against it gains 25 points of critical chance, then the mark fades.</summary>
        Mark = 7
    }

    /// <summary>
    /// Contact contract layered on the existing Ranged and Direct kinds. SkillDeliveryMethod describes the primary visual
    /// motion. Gameplay stays single-target:
    /// an Area skill never damages anything but the one opposing monster, and every Multi-Hit strike is a real resolved hit.
    /// </summary>
    public enum SkillDelivery
    {
        Standard = 0,
        /// <summary>One resolved hit whose effect expands, surrounds or converges on the target; the caster never moves toward it.</summary>
        Area = 1,
        /// <summary>Two to four distinct strikes, each one a confirmed hit with its own contact beat.</summary>
        MultiHit = 2
    }

    /// <summary>
    /// Immutable, bounded modular effects layered on one skill. The battle resolver stays the single authority: these values
    /// only change how that resolver calculates the one confirmed turn. Published skills can use them alongside the standard
    /// cast path. Unpublished prototypes exercise them in Editor lab battles.
    /// </summary>
    public sealed class SkillEffects
    {
        public const int MaxHits = 4, MaxBonusPercent = 60, MaxConditionTurns = 4, PoisonChargeBonusPercent = 12, MaxPoisonCharges = 3;
        private const int MaxLifestealPercent = 50;

        /// <summary>True gameplay hits (1-4). Power is split evenly; one critical roll covers the cast; the cast counts as one qualifying hit.</summary>
        public int Hits { get; }
        /// <summary>Extra share of the target's defence ignored (0-100), on top of the Piercing behaviour.</summary>
        public int PiercePercent { get; }
        /// <summary>Removes the target's shield before damage.</summary>
        public bool BreakShield { get; }
        /// <summary>Share of each hit that passes through a shield (0-50).</summary>
        public int ShieldPiercePercent { get; }
        /// <summary>Share of damage dealt restored to the caster (0-50); a Curse halves it.</summary>
        public int LifestealPercent { get; }
        /// <summary>Extra critical chance points for this cast (0-30); the overall 75% ceiling still applies.</summary>
        public int CriticalBonusPoints { get; }
        /// <summary>Finisher: target HP at or below this share of its maximum (0-60)...</summary>
        public int FinisherThresholdPercent { get; }
        /// <summary>...adds this much power (0-60).</summary>
        public int FinisherBonusPercent { get; }
        /// <summary>Condition installed on the target by a landed hit (or by a non-damaging Debuff cast).</summary>
        public ElementalCondition Applies { get; }
        public int ConditionTurns { get; }
        public int ConditionHits { get; }
        /// <summary>Combo: if the target carries this condition, the cast gains <see cref="ExploitBonusPercent"/> power.</summary>
        public ElementalCondition Exploits { get; }
        public int ExploitBonusPercent { get; }
        /// <summary>The exploited condition ends after the combo lands.</summary>
        public bool ConsumesCondition { get; }
        /// <summary>Venom finisher: each remaining Poison charge (at most three) adds 12% power, then the Poison ends.</summary>
        public bool ConsumesPoison { get; }
        /// <summary>Controlled recovery for the caster on a non-damaging cast (0-30% of maximum HP); a Curse halves it.</summary>
        public int SelfHealPercent { get; }
        /// <summary>Removes the caster's Weaken, Poison, Sunder and elemental condition.</summary>
        public bool CleanseSelf { get; }
        /// <summary>Shield skills: share of absorbed damage reflected once to the attacker (0-40). Reflection never chains.</summary>
        public int ReflectPercent { get; }
        /// <summary>Removes one use from the opponent's planned or last skill when it has more than one left (0 or 1).</summary>
        public int DisruptUses { get; }
        /// <summary>Area or Multi-Hit delivery; Standard for every skill authored before the two were introduced.</summary>
        public SkillDelivery Delivery { get; }

        public SkillEffects(int hits = 1, int piercePercent = 0, bool breakShield = false, int shieldPiercePercent = 0,
            int lifestealPercent = 0, int criticalBonusPoints = 0, int finisherThresholdPercent = 0, int finisherBonusPercent = 0,
            ElementalCondition applies = ElementalCondition.None, int conditionTurns = 0,
            ElementalCondition exploits = ElementalCondition.None, int exploitBonusPercent = 0, bool consumesCondition = false,
            bool consumesPoison = false, int selfHealPercent = 0, bool cleanseSelf = false, int reflectPercent = 0, int disruptUses = 0,
            SkillDelivery delivery = SkillDelivery.Standard, int conditionHits = 0)
        {
            if (!Enum.IsDefined(typeof(SkillDelivery), delivery)) throw new ArgumentOutOfRangeException(nameof(delivery));
            Delivery = delivery;
            Hits = Range(hits, 1, MaxHits, nameof(hits));
            PiercePercent = Range(piercePercent, 0, 100, nameof(piercePercent));
            BreakShield = breakShield;
            ShieldPiercePercent = Range(shieldPiercePercent, 0, 50, nameof(shieldPiercePercent));
            LifestealPercent = Range(lifestealPercent, 0, MaxLifestealPercent, nameof(lifestealPercent));
            CriticalBonusPoints = Range(criticalBonusPoints, 0, 30, nameof(criticalBonusPoints));
            FinisherThresholdPercent = Range(finisherThresholdPercent, 0, 60, nameof(finisherThresholdPercent));
            FinisherBonusPercent = Range(finisherBonusPercent, 0, MaxBonusPercent, nameof(finisherBonusPercent));
            if ((FinisherThresholdPercent == 0) != (FinisherBonusPercent == 0)) throw new ArgumentException("A finisher needs both a threshold and a bonus.");
            if (!Enum.IsDefined(typeof(ElementalCondition), applies) || !Enum.IsDefined(typeof(ElementalCondition), exploits))
                throw new ArgumentOutOfRangeException(nameof(applies));
            Applies = applies;
            ConditionHits = Range(conditionHits, 0, applies == ElementalCondition.None ? 0 : MaxConditionTurns, nameof(conditionHits));
            ConditionTurns = applies == ElementalCondition.None ? Range(conditionTurns, 0, 0, nameof(conditionTurns)) :
                Range(conditionTurns, 1, MaxConditionTurns, nameof(conditionTurns));
            Exploits = exploits;
            ExploitBonusPercent = exploits == ElementalCondition.None ? Range(exploitBonusPercent, 0, 0, nameof(exploitBonusPercent)) :
                Range(exploitBonusPercent, 0, MaxBonusPercent, nameof(exploitBonusPercent));
            if (consumesCondition && exploits == ElementalCondition.None) throw new ArgumentException("Only an exploited condition can be consumed.");
            ConsumesCondition = consumesCondition;
            ConsumesPoison = consumesPoison;
            SelfHealPercent = Range(selfHealPercent, 0, 30, nameof(selfHealPercent));
            CleanseSelf = cleanseSelf;
            ReflectPercent = Range(reflectPercent, 0, 40, nameof(reflectPercent));
            DisruptUses = Range(disruptUses, 0, 1, nameof(disruptUses));
        }

        private static int Range(int value, int minimum, int maximum, string name)
        {
            if (value < minimum || value > maximum) throw new ArgumentOutOfRangeException(name, value, "Expected " + minimum + "-" + maximum + ".");
            return value;
        }

        /// <summary>Damage-only effects are meaningless on support skills, and support-only effects on attacks.</summary>
        internal void Validate(SkillKind kind, int power, SkillBehavior behavior)
        {
            bool damaging = BattleSkill.HasDamage(kind, power);
            if (!damaging && (Hits > 1 || PiercePercent > 0 || BreakShield || ShieldPiercePercent > 0 || LifestealPercent > 0 ||
                    CriticalBonusPoints > 0 || FinisherBonusPercent > 0 || Exploits != ElementalCondition.None || ConsumesPoison || DisruptUses > 0))
                throw new ArgumentException("Damage effects need a damaging skill.");
            if (ReflectPercent > 0 && kind != SkillKind.Shield) throw new ArgumentException("Only a shield reflects damage.");
            if (Applies != ElementalCondition.None && kind != SkillKind.Debuff && !damaging)
                throw new ArgumentException("A condition is applied by a damaging hit or a Debuff cast.");
            if (Delivery != SkillDelivery.Standard && kind != SkillKind.Ranged && kind != SkillKind.Direct)
                throw new ArgumentException("Area and Multi-Hit delivery belong to Ranged and Direct attacks.");
            if (Delivery == SkillDelivery.Area && (Hits != 1 || kind != SkillKind.Ranged))
                throw new ArgumentException("An Area skill is one resolved hit from a caster that stays at its anchor.");
            if (Delivery == SkillDelivery.MultiHit && Hits < 2)
                throw new ArgumentException("A Multi-Hit skill resolves at least two hits.");
            if ((SelfHealPercent > 0 || CleanseSelf) && kind != SkillKind.Buff && kind != SkillKind.Shield)
                throw new ArgumentException("Controlled recovery and self-cleansing require a self-targeted cast.");
            if (behavior == SkillBehavior.Drain && LifestealPercent + 20 > MaxLifestealPercent)
                throw new ArgumentException("Legacy Drain and modular lifesteal together may restore at most 50% of damage.");
        }

        /// <summary>Short, player-facing wording appended to the skill's description.</summary>
        public string Describe()
        {
            var parts = new List<string>();
            if (Delivery == SkillDelivery.Area) parts.Add("Area: the effect engulfs the target.");
            if (Hits > 1) parts.Add("Hits " + Hits + " times.");
            if (BreakShield) parts.Add("Breaks the enemy shield first.");
            if (ShieldPiercePercent > 0) parts.Add(ShieldPiercePercent + "% of each hit passes through shields.");
            if (PiercePercent > 0) parts.Add("Ignores " + PiercePercent + "% more defence.");
            if (CriticalBonusPoints > 0) parts.Add("+" + CriticalBonusPoints + " critical chance.");
            if (LifestealPercent > 0) parts.Add("Restores " + LifestealPercent + "% of damage as HP.");
            if (FinisherBonusPercent > 0) parts.Add("+" + FinisherBonusPercent + "% power at or below " + FinisherThresholdPercent + "% target HP.");
            if (Exploits != ElementalCondition.None)
                parts.Add("+" + ExploitBonusPercent + "% power against " + Exploits + (ConsumesCondition ? ", ending it." : "."));
            if (ConsumesPoison) parts.Add("Consumes Poison for +" + PoisonChargeBonusPercent + "% power per charge.");
            if (Applies != ElementalCondition.None) parts.Add("Inflicts " + Applies + " for " +
                (ConditionHits > 0 ? ConditionHits + " incoming attacks." : ConditionTurns + (ConditionTurns == 1 ? " round." : " rounds.")));
            if (DisruptUses > 0) parts.Add("Removes one use from the opponent's next skill.");
            if (SelfHealPercent > 0) parts.Add("Restores " + SelfHealPercent + "% maximum HP.");
            if (CleanseSelf) parts.Add("Cleanses the caster's harmful effects.");
            if (ReflectPercent > 0) parts.Add("Returns " + ReflectPercent + "% of each absorbed hit to the attacker.");
            return string.Join(" ", parts);
        }
    }
}
