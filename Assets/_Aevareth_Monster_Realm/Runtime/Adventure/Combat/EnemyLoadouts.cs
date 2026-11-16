using System;
using System.Collections.Generic;
using System.Linq;
namespace Aevareth.Adventure
{
    /// <summary>New opponents equip four learned moves, with sustainable native pressure.</summary>
    public static class EnemyLoadouts
    {
        public static IReadOnlyList<BattleSkill> For(MonsterDefinition monster,int level,MonsterStats stats,int seed,EnemyStrategy strategy)
        {
            var known=SkillLearning.Generate(monster,level,stats,seed).ToList();var slots=new List<BattleSkill>();
            Action<BattleSkill> add=skill=>{if(skill!=null&&slots.Count<4&&!slots.Contains(skill))slots.Add(skill);};
            Func<BattleSkill,bool> damaging=s=>s.Kind==SkillKind.Ranged||s.Kind==SkillKind.Direct||s.Kind==SkillKind.Debuff&&s.PowerPercent>0;
            add(known.Where(s=>s.Type==SkillType.Attack).OrderByDescending(s=>SkillLearning.UnlockLevel(monster,s)).FirstOrDefault());
            add(known.Where(s=>s.Kind==SkillKind.Direct&&!slots.Contains(s)).OrderByDescending(s=>s.PowerPercent).FirstOrDefault()??known.FirstOrDefault(s=>damaging(s)&&!slots.Contains(s)));
            if(strategy==EnemyStrategy.Aggressive)add(known.FirstOrDefault(s=>s.Kind==SkillKind.Ranged&&!slots.Contains(s)));
            if(strategy!=EnemyStrategy.Aggressive)add(known.Where(s=>s.Kind==SkillKind.Shield).OrderByDescending(s=>strategy==EnemyStrategy.Adaptive&&s.Behavior==SkillBehavior.Cleanse).FirstOrDefault());
            add(strategy==EnemyStrategy.Guardian?known.FirstOrDefault(s=>s.Kind==SkillKind.Buff):known.Where(s=>s.Kind==SkillKind.Debuff).OrderByDescending(s=>s.UnlockLevel).FirstOrDefault());
            foreach(var skill in known)add(skill);
            return slots.AsReadOnly();
        }
    }
}
