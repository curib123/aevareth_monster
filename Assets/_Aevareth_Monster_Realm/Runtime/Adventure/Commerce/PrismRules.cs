using System;

namespace Aevareth.Adventure
{
    public static class PrismRules
    {
        public static double Chance(MapElement prism,MapElement target,int hp,int maximum,float resistance)
            =>Evaluate(prism,target,hp,maximum,resistance,CombatRuleSnapshot.From(GameBalance.Current));
        internal static double Evaluate(MapElement prism,MapElement target,int hp,int maximum,float resistance,CombatRuleSnapshot rules,bool divine=false,int failedAttempts=0)
        {
            if(!Elements.IsValid(prism)||!Elements.IsValid(target)||hp<=0||maximum<=0||hp>maximum||float.IsNaN(resistance)||float.IsInfinity(resistance))return 0;
            if (divine && rules.version >= 3)
            {
                bool matching = prism == target;
                int failures = rules.divineCaptureProtection ? failedAttempts : 0;
                if (rules.version >= 4 && matching && failures >= GameBalance.DivineCaptureGuaranteeFailures &&
                    MeetsDivineGuaranteeHealth(hp, maximum))
                    return 1;
                return ProtectedDivineChance(hp, maximum, matching, failures);
            }
            double value=rules.captureBase+rules.captureHpBonus*(1.0-(double)hp/maximum)-
                rules.captureResistancePenalty*Math.Max(0,Math.Min(3,resistance)-1);
            if(prism==target)value*=rules.captureMatchMultiplier;
            return Math.Max(rules.captureMinimum,Math.Min(rules.captureMaximum,value));
        }

        internal static bool MeetsDivineGuaranteeHealth(int hp, int maximum) => hp > 0 &&
            (long)hp * 100 <= (long)maximum * GameBalance.DivineCaptureGuaranteeHpPercent;

        /// <summary>Divine odds are based on remaining HP and the Prism match, not the Wild resistance floor.</summary>
        public static double DivineChance(int hp,int maximum,bool matching)
        {
            if(hp<=0||maximum<=0||hp>maximum)return 0;
            double health=(double)hp/maximum;
            // Linear segments through (HP%, odds%): (100,1), (75,3), (50,5), (25,10), (10,18), (1,25).
            double chance=health>=.5 ? .01+.08*(1-health) :
                health>=.25 ? .05+.20*(.5-health) :
                health>=.10 ? .10+(.08/.15)*(.25-health) :
                health>=.01 ? .18+(.07/.09)*(.10-health) : .25;
            return Math.Min(.25,chance)*(matching?1:.6);
        }

        /// <summary>Each accepted failed Prism adds 5% of the base odds, capped at ten percentage points.</summary>
        public static double ProtectedDivineChance(int hp,int maximum,bool matching,int failedAttempts)
        {
            double baseline=DivineChance(hp,maximum,matching);
            if(baseline<=0)return 0;
            double bonus=Math.Min(.10,baseline*.05*Math.Max(0,failedAttempts));
            return Math.Min(.35,baseline+bonus);
        }
    }
}
