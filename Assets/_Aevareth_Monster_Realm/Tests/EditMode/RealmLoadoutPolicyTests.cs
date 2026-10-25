using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmLoadoutPolicyTests
    {
        [TestCase("native-generated")] [TestCase("counter-trained")]
        public void TacticalLoadoutUsesFourLegalMovesFromItsExplicitLibrary(string policy)
        {
            var player=ScriptableObject.CreateInstance<MonsterDefinition>();var enemy=ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id="policy-player";player.MaxHp=72;player.Attack=12;player.Defence=6;player.EvolutionFront=new Sprite[5];enemy.Id="policy-air";enemy.Element=MapElement.Air;enemy.MaxHp=100;enemy.Attack=19;enemy.Defence=12;
                var type=typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmLoadoutPolicyAudit");Assert.That(type,Is.Not.Null,"Missing bounded explicit-library policy comparison.");
                var method=type.GetMethod("SelectEquipment",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);
                var equipment=(IReadOnlyList<BattleSkill>)method.Invoke(null,new object[]{player,enemy,40,"balanced",7,policy});
                Assert.That(equipment.Count,Is.EqualTo(4));Assert.That(equipment.Select(s=>s.Id).Distinct().Count(),Is.EqualTo(4));Assert.That(equipment.Count(s=>s.UnlockLevel>=40),Is.LessThanOrEqualTo(1));
                var stats=MonsterStats.For(player,40);foreach(var skill in equipment)Assert.That(SkillLearning.Eligible(skill,player,40,stats),Is.True,skill.Id);
                if(policy=="native-generated")
                {
                    var known=SkillLearning.Generate(player,40,stats,SkillLearning.Seed(7,player.Id)).Select(s=>s.Id).ToArray();foreach(var skill in equipment)Assert.That(known,Contains.Item(skill.Id));
                    Assert.That(equipment.Any(s=>s.Status==StatusKind.Weaken),Is.True,"The learned anti-burst debuff must be considered instead of blindly choosing the highest unlock-level Sunder.");
                }
                else Assert.That(equipment.Any(s=>s.PowerPercent>0&&Elements.EffectivenessPercent(s.Element,enemy.Element)>100),Is.True,"Explicit free counter training can equip an eligible advantageous element; it is not an initially learned claim.");
            }
            finally{Object.DestroyImmediate(player);Object.DestroyImmediate(enemy);}
        }
    }
}
