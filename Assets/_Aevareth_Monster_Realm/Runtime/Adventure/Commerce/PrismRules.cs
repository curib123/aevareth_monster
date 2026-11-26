using System;

namespace Aevareth.Adventure
{
    public static class PrismRules
    {
        public static double Chance(MapElement prism,MapElement target,int hp,int maximum,float resistance)
            =>Evaluate(prism,target,hp,maximum,resistance,CombatRuleSnapshot.From(GameBalance.Current));
        internal static double Evaluate(MapElement prism,MapElement target,int hp,int maximum,float resistance,CombatRuleSnapshot rules)
        {
            if(!Elements.IsValid(prism)||!Elements.IsValid(target)||hp<=0||maximum<=0||hp>maximum||float.IsNaN(resistance)||float.IsInfinity(resistance))return 0;
            double value=rules.captureBase+rules.captureHpBonus*(1.0-(double)hp/maximum)-
                rules.captureResistancePenalty*Math.Max(0,Math.Min(3,resistance)-1);
            if(prism==target)value*=rules.captureMatchMultiplier;
            return Math.Max(rules.captureMinimum,Math.Min(rules.captureMaximum,value));
        }
    }
}
