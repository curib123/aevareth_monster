using System;

namespace Aevareth.Adventure
{
    public static class PrismRules
    {
        public static int LegendaryHpThreshold(int maximum)
            => (int)Math.Max(1L, ((long)maximum + 99) / 100);

        internal static bool IsLegendaryCaptureHp(int hp, int maximum)
            => hp > 0 && hp <= maximum && hp <= LegendaryHpThreshold(maximum);

        public static double Chance(MapElement prism,MapElement target,int hp,int maximum,int rarity,float resistance,bool legendary=false)
            =>Evaluate(prism,target,hp,maximum,rarity,resistance,legendary,CombatRuleSnapshot.From(GameBalance.Current));
        internal static double Evaluate(MapElement prism,MapElement target,int hp,int maximum,int rarity,float resistance,bool legendary,CombatRuleSnapshot rules,bool legacyLegendary=false)
        {
            if(!Elements.IsValid(prism)||!Elements.IsValid(target)||hp<=0||maximum<=0||hp>maximum||float.IsNaN(resistance)||float.IsInfinity(resistance))return 0;
            if(legendary && (prism != target || !IsLegendaryCaptureHp(hp, maximum))) return 0;
            double value=rules.captureBase+rules.captureHpBonus*(1.0-(double)hp/maximum)-rules.captureRarityPenalty*Math.Max(0,Math.Min(2,rarity))-
                rules.captureResistancePenalty*Math.Max(0,Math.Min(3,resistance)-1)-(legendary||legacyLegendary?rules.captureRarityPenalty:0);
            if(prism==target)value*=rules.captureMatchMultiplier;
            return Math.Max(rules.captureMinimum,Math.Min(rules.captureMaximum,value));
        }
    }
}
