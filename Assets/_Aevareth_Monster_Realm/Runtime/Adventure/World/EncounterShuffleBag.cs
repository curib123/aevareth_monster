using System;
using System.Linq;
using System.Globalization;

namespace Aevareth.Adventure
{
    /// <summary>A deterministic bag of unique families. Authored duplicate entries weight their order.</summary>
    internal static class EncounterShuffleBag
    {
        internal static MonsterDefinition Pick(MonsterDefinition[] pool,int seed,int generation,string firstFamily=null)
        {
            if(pool==null||pool.Length==0)return null;
            var families=pool.Where(monster=>monster!=null&&!monster.IsRetired&&monster.Kind==MonsterKind.Wild)
                .GroupBy(monster=>monster.Id,StringComparer.Ordinal).OrderBy(group=>group.Key,StringComparer.Ordinal).ToArray();
            if(families.Length==0)return null;
            generation=Math.Max(0,generation);
            int cycle=generation/families.Length;
            // Weighted sampling without replacement: every family is offered before the next bag.
            var bag=families.OrderBy(group=>
                -Math.Log(1.0-new Random(SkillLearning.Seed(seed,cycle.ToString(CultureInfo.InvariantCulture)+"/"+group.Key)).NextDouble())/group.Count())
                .Select(group=>group.First()).ToList();
            if(cycle==0&&!string.IsNullOrEmpty(firstFamily))
            {
                int first=bag.FindIndex(monster=>monster.Id==firstFamily);
                if(first>0){var monster=bag[first];bag.RemoveAt(first);bag.Insert(0,monster);}
            }
            return bag[generation%bag.Count];
        }
    }
}
