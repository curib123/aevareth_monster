using System.Collections.Generic;
using Aevareth.Adventure;

namespace Aevareth.UI
{
    /// <summary>Readable attack matchups drawn from the combat table.</summary>
    public static class ElementMatchupText
    {
        public static string ForElement(MapElement attacker)
        {
            var strong=new List<string>();var resisted=new List<string>();
            foreach(var defender in Elements.All)
            {
                int percent=Elements.EffectivenessPercent(attacker,defender);
                if(percent>100)strong.Add(Elements.DisplayName(defender));
                else if(percent<100)resisted.Add(Elements.DisplayName(defender));
            }
            return "Attacks strong vs: "+string.Join(", ",strong)+"\nAttacks resisted by: "+string.Join(", ",resisted);
        }
        public static string ForSkill(BattleSkill skill)=>skill!=null&&skill.PowerPercent>0?"\n"+ForElement(skill.Element):string.Empty;
    }
}
