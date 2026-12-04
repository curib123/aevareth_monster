using System;

namespace Aevareth.Adventure
{
    public enum SkillCategory { Offensive, Defensive, Recovery, Support, Disruption, Hybrid }
    public enum SkillTarget { Opponent, Self }
    public enum SkillTier
    {
        Basic = 0, Common = 1, Advanced = 2, Expert = 3, Signature = 4,
        [Obsolete("Reserved legacy tier. Use the authored family progression for eligibility.")] Guardian = 5,
        [Obsolete("Reserved legacy tier. Use the authored family progression for eligibility.")] Legendary = 6,
        Divine = 7, HighestEvolution = 8
    }

    // Delivery describes how the cast reaches the recipient. Hit count and timing are independent of the motion.
    public enum SkillDeliveryMethod
    {
        Inferred, DirectStrike, Projectile, ContinuousBeam, PulsingBeam, Breath, GroundEruption,
        FallingStrike, AreaFormation, SummonedAttack, SelfActivation, EnemyActivation
    }

    [Flags]
    public enum SkillEffectComponents
    {
        None = 0,
        Damage = 1 << 0,
        MultiHit = 1 << 1,
        Healing = 1 << 2,
        LifeSteal = 1 << 3,
        Shield = 1 << 4,
        Reflection = 1 << 5,
        ShieldPiercing = 1 << 6,
        ShieldBreak = 1 << 7,
        DefencePiercing = 1 << 8,
        OffenceModifier = 1 << 9,
        DefenceModifier = 1 << 10,
        CriticalModifier = 1 << 11,
        StatusApplication = 1 << 12,
        StatusRemoval = 1 << 13,
        StatusConsumption = 1 << 14,
        UseDisruption = 1 << 15,
        ConditionalPower = 1 << 16,
        Finisher = 1 << 17
    }

    public sealed partial class BattleSkill
    {
        public SkillCategory Category { get; }
        public SkillDeliveryMethod DeliveryMethod { get; }
        public SkillTier Tier { get; }
        public SkillEffectComponents EffectComponents { get; }
        public SkillTarget Target => Kind == SkillKind.Buff || Kind == SkillKind.Shield ? SkillTarget.Self : SkillTarget.Opponent;
        public int HitCount => DealsDamage ? Effects?.Hits ?? 1 : 0;

        private SkillDeliveryMethod ResolveDeliveryMethod(SkillDeliveryMethod method)
        {
            if (method == SkillDeliveryMethod.Inferred)
            {
                if (Effects?.Delivery == SkillDelivery.Area) return SkillDeliveryMethod.AreaFormation;
                switch (Kind)
                {
                    case SkillKind.Direct: return SkillDeliveryMethod.DirectStrike;
                    case SkillKind.Ranged: return SkillDeliveryMethod.Projectile;
                    case SkillKind.Debuff: return SkillDeliveryMethod.EnemyActivation;
                    default: return SkillDeliveryMethod.SelfActivation;
                }
            }

            if (!Enum.IsDefined(typeof(SkillDeliveryMethod), method)) throw new ArgumentOutOfRangeException(nameof(method));
            if ((method == SkillDeliveryMethod.SelfActivation) != (Target == SkillTarget.Self) ||
                (method == SkillDeliveryMethod.DirectStrike) != (Kind == SkillKind.Direct))
                throw new ArgumentException("Delivery must match the cast's recipient and movement.", nameof(method));
            return method;
        }

        private static SkillTier TierAtLevel(int level) => level >= 50 ? SkillTier.Expert :
            level >= 20 ? SkillTier.Advanced : level >= 10 ? SkillTier.Common : SkillTier.Basic;

        private SkillEffectComponents ResolveComponents()
        {
            SkillEffectComponents components = DealsDamage ? SkillEffectComponents.Damage : SkillEffectComponents.None;
            var effects = Effects;
            bool self = Target == SkillTarget.Self;
            bool appliesStatus = Status != StatusKind.None && (Kind == SkillKind.Buff || Kind == SkillKind.Debuff);
            bool usesLegacyStatusModifiers = appliesStatus && !HasSupportModifiers;
            if (HitCount > 1) components |= SkillEffectComponents.MultiHit;
            if (self && effects?.SelfHealPercent > 0) components |= SkillEffectComponents.Healing;
            if (DealsDamage && (Behavior == SkillBehavior.Drain || effects?.LifestealPercent > 0)) components |= SkillEffectComponents.LifeSteal;
            if (Kind == SkillKind.Shield) components |= SkillEffectComponents.Shield;
            if (effects?.ReflectPercent > 0) components |= SkillEffectComponents.Reflection;
            if (effects?.ShieldPiercePercent > 0) components |= SkillEffectComponents.ShieldPiercing;
            if (Behavior == SkillBehavior.Shatter || effects?.BreakShield == true) components |= SkillEffectComponents.ShieldBreak;
            if (Behavior == SkillBehavior.Piercing || effects?.PiercePercent > 0) components |= SkillEffectComponents.DefencePiercing;
            if (SupportOffencePercent != 0 || usesLegacyStatusModifiers && (Status == StatusKind.Empower || Status == StatusKind.Weaken))
                components |= SkillEffectComponents.OffenceModifier;
            if (SupportDefencePercent != 0 || usesLegacyStatusModifiers && (Status == StatusKind.Guard || Status == StatusKind.Sunder))
                components |= SkillEffectComponents.DefenceModifier;
            if (SupportCriticalPoints != 0 || usesLegacyStatusModifiers && Status == StatusKind.Focus || effects?.CriticalBonusPoints > 0)
                components |= SkillEffectComponents.CriticalModifier;
            if (appliesStatus || effects != null && effects.Applies != ElementalCondition.None)
                components |= SkillEffectComponents.StatusApplication;
            if (self && (Behavior == SkillBehavior.Cleanse || effects?.CleanseSelf == true)) components |= SkillEffectComponents.StatusRemoval;
            if (effects?.ConsumesCondition == true || effects?.ConsumesPoison == true) components |= SkillEffectComponents.StatusConsumption;
            if (effects?.DisruptUses > 0) components |= SkillEffectComponents.UseDisruption;
            if (effects?.FinisherBonusPercent > 0) components |= SkillEffectComponents.Finisher;
            if (effects != null && (effects.Exploits != ElementalCondition.None || effects.ConsumesPoison || effects.FinisherBonusPercent > 0))
                components |= SkillEffectComponents.ConditionalPower;
            return components;
        }

        private SkillCategory ResolveCategory()
        {
            if (DealsDamage)
            {
                const SkillEffectComponents extra = SkillEffectComponents.LifeSteal | SkillEffectComponents.StatusApplication |
                    SkillEffectComponents.UseDisruption;
                return (EffectComponents & extra) != 0 ? SkillCategory.Hybrid : SkillCategory.Offensive;
            }
            if (Target == SkillTarget.Opponent) return SkillCategory.Disruption;
            bool heals = (EffectComponents & SkillEffectComponents.Healing) != 0;
            bool cleanses = (EffectComponents & SkillEffectComponents.StatusRemoval) != 0;
            if (Kind == SkillKind.Shield) return heals || cleanses ? SkillCategory.Hybrid : SkillCategory.Defensive;
            if (heals) return Status != StatusKind.None || cleanses ? SkillCategory.Hybrid : SkillCategory.Recovery;
            if (Status == StatusKind.Guard && SupportOffencePercent == 0 && SupportCriticalPoints == 0 && !cleanses)
                return SkillCategory.Defensive;
            return SkillCategory.Support;
        }
    }
}
