using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleSoundMixTests
    {
        [Test] public void EverySkillHasBoundedPhaseDynamicsAndFinishersHaveWeight()
        {
            var type=typeof(BattleCinematicPlayer).Assembly.GetType("Aevareth.UI.BattleSoundMix");
            Assert.That(type,Is.Not.Null,"Skill audio needs phase and move-specific dynamics.");
            MethodInfo sample=type.GetMethod("Sample",BindingFlags.Public|BindingFlags.Static);
            foreach(var skill in BattleSkills.All)
                for(int phase=0;phase<4;phase++)
                {
                    var mix=(Vector2)sample.Invoke(null,new object[]{skill,phase,false});
                    Assert.That(mix.x,Is.InRange(.8f,1.15f)); Assert.That(mix.y,Is.InRange(.2f,.8f));
                    if(phase==2 && skill.Kind!=SkillKind.Buff && skill.Kind!=SkillKind.Shield)
                    {
                        var critical=(Vector2)sample.Invoke(null,new object[]{skill,phase,true});
                        Assert.That(critical.y,Is.GreaterThan(mix.y).And.LessThanOrEqualTo(.8f));
                    }
                }
            var basic=BattleSkills.All.First(s=>s.Element==MapElement.Fire && s.Kind==SkillKind.Ranged && s.UnlockLevel==1);
            var finisher=BattleSkills.All.First(s=>s.Element==MapElement.Fire && s.UnlockLevel==40);
            var ordinary=(Vector2)sample.Invoke(null,new object[]{basic,2,false});
            var ultimate=(Vector2)sample.Invoke(null,new object[]{finisher,2,false});
            Assert.That(ultimate.x,Is.LessThan(ordinary.x)); Assert.That(ultimate.y,Is.GreaterThan(ordinary.y));
        }
    }
}
