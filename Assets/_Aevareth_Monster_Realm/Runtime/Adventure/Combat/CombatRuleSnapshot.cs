using System;

namespace Aevareth.Adventure
{
    /// <summary>Accepted encounters keep their non-elemental damage and capture rules across reloads.</summary>
    [Serializable]
    public sealed class CombatRuleSnapshot
    {
        public int version=2,strongPercent=125,weakPercent=75,criticalPercent=150,defencePercent=50,minimumDamage=1;
        public double captureBase=.28,captureHpBonus=.50,captureMatchMultiplier=1.22,captureResistancePenalty=.12,captureMinimum=.05,captureMaximum=.95;
        public int renewalMaxHpPercent=15,renewalMaximumHeal=30,renewalDamagePercent=30;
        // Missing fields deserialize to false, preserving encounters accepted before these rules were introduced.
        public bool useUtilityTactics, divineCaptureProtection;
        public bool IsValid=>(version==1||version==2||version==3)&&
            (version==1||(renewalMaxHpPercent>=0&&renewalMaxHpPercent<=100&&renewalMaximumHeal>=0&&renewalMaximumHeal<=1000&&renewalDamagePercent>=0&&renewalDamagePercent<=50))&&strongPercent>=100&&strongPercent<=200&&weakPercent>0&&weakPercent<=100&&criticalPercent>=100&&criticalPercent<=200&&defencePercent>=0&&defencePercent<=100&&minimumDamage>=1&&minimumDamage<=100&&
            Finite(captureBase)&&captureBase>=0&&captureBase<=1&&Finite(captureHpBonus)&&captureHpBonus>=0&&captureHpBonus<=1&&
            Finite(captureMatchMultiplier)&&captureMatchMultiplier>=1&&captureMatchMultiplier<=3&&
            Finite(captureResistancePenalty)&&captureResistancePenalty>=0&&captureResistancePenalty<=1&&Finite(captureMinimum)&&Finite(captureMaximum)&&captureMinimum>0&&captureMaximum<1&&captureMaximum>=captureMinimum;
        private static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
        internal CombatRuleSnapshot Copy()=>(CombatRuleSnapshot)MemberwiseClone();
        internal int Effectiveness(MapElement attacker,MapElement defender)=>Elements.EffectivenessPercent(attacker,defender);
        internal static CombatRuleSnapshot From(GameBalance rules)=>new CombatRuleSnapshot{version=3,useUtilityTactics=true,divineCaptureProtection=true,strongPercent=rules.StrongPercent,weakPercent=rules.WeakPercent,criticalPercent=rules.CriticalPercent,defencePercent=rules.DamageDefencePercent,minimumDamage=rules.MinimumDamage,renewalMaxHpPercent=rules.RenewalMaxHpPercent,renewalMaximumHeal=rules.RenewalMaximumHeal,renewalDamagePercent=rules.RenewalDamagePercent,
            captureBase=rules.CaptureBase,captureHpBonus=rules.CaptureHpBonus,captureMatchMultiplier=rules.CaptureMatchMultiplier,captureResistancePenalty=rules.CaptureResistancePenalty,captureMinimum=rules.CaptureMinimum,captureMaximum=rules.CaptureMaximum};
    }
}
