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
                    Assert.That(mix.x,Is.InRange(.8f,1.15f)); Assert.That(mix.y,Is.InRange(.2f,.95f));
                    if(phase==2 && skill.Kind!=SkillKind.Buff && skill.Kind!=SkillKind.Shield)
                    {
                        var critical=(Vector2)sample.Invoke(null,new object[]{skill,phase,true});
                        Assert.That(critical.y,Is.GreaterThan(mix.y).And.LessThanOrEqualTo(.95f));
                    }
                }
        }
    }
}
