using System;
using System.Reflection;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmBalanceSimulationTests
    {
        private MonsterDefinition _hero,_enemy;
        [SetUp] public void SetUp()
        {_hero=Monster("audit-hero",60,30,0);_enemy=Monster("audit-enemy",50,1,0);}
        [TearDown] public void TearDown(){Object.DestroyImmediate(_hero);Object.DestroyImmediate(_enemy);}
        private static MonsterDefinition Monster(string id,int hp,int attack,int defence)
        {var m=ScriptableObject.CreateInstance<MonsterDefinition>();m.Id=id;m.DisplayName=id;m.MaxHp=hp;m.Attack=attack;m.Defence=defence;m.CritPercent=0;m.SkillProgression=new[]{BattleSkills.ForElement(m.Element)[1].Id};return m;}
        private static Type AuditType()
        {var t=typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit");Assert.That(t,Is.Not.Null,"Missing actual seeded balance simulator.");return t;}
        private static object Simulate(MonsterDefinition hero,MonsterDefinition enemy,int seed,int cap=120)
        {var method=AuditType().GetMethod("Simulate",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);return method.Invoke(null,new object[]{hero,enemy,1,1,"none",EnemyStrategy.Balanced,0,seed,cap,false});}
        private static T Field<T>(object row,string field)=>(T)row.GetType().GetField(field).GetValue(row);
        [Test] public void SeededBotUsesAnActualLegalFinishingSkill()
        {
            object row=Simulate(_hero,_enemy,17);Assert.That(Field<bool>(row,"Victory"),Is.True);Assert.That(Field<int>(row,"Turns"),Is.EqualTo(1));
            Assert.That(Field<Array>(row,"Moves").Length,Is.EqualTo(1),"A level-one simulation uses its single unlocked move.");
            Assert.That(Field<int>(row,"UsesSpent"),Is.EqualTo(1));Assert.That(Field<int>(row,"PlayerHp"),Is.EqualTo(60));Assert.That(Field<bool>(row,"Stalled"),Is.False);
        }
        [Test] public void IdenticalSeedAndRulesProduceIdenticalObservedCombat()
        {
            _hero.Attack=8;_enemy.MaxHp=500;_enemy.Attack=4;
            var first=Simulate(_hero,_enemy,143);var second=Simulate(_hero,_enemy,143);
            Assert.That(JsonUtility.ToJson(first),Is.EqualTo(JsonUtility.ToJson(second)));Assert.That(Field<int>(first,"IllegalActions"),Is.Zero);
        }
        [Test] public void StallingFightStopsAtCapWithoutInventingOrRefillingMoveUses()
        {
            _hero.MaxHp=_enemy.MaxHp=100000;_hero.Attack=_enemy.Attack=10;_hero.Defence=_enemy.Defence=0;
            object row=Simulate(_hero,_enemy,3);Assert.That(Field<bool>(row,"Stalled"),Is.True);Assert.That(Field<int>(row,"Turns"),Is.EqualTo(120));
            Assert.That(Field<int>(row,"IllegalActions"),Is.Zero);Assert.That(Field<int>(row,"BasicStrikes"),Is.GreaterThan(0));
            Assert.That(Field<int>(row,"UsesSpent"),Is.InRange(15,60));Assert.That(Field<int>(row,"MinimumRemainingUses"),Is.GreaterThanOrEqualTo(0));
        }
        [Test] public void AuditEntryPointRequiresDisposableIdentityAndExternalOutput()
        {
            var method=AuditType().GetMethod("ValidateTarget",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);
            var rejected=Assert.Throws<TargetInvocationException>(()=>method.Invoke(null,new object[]{"C:/Users/studi/aevareth_monster","CodexValidation","AevarethExplorationValidated","C:/Temp/audit"}));
            Assert.That(rejected.InnerException,Is.TypeOf<InvalidOperationException>());
            rejected=Assert.Throws<TargetInvocationException>(()=>method.Invoke(null,new object[]{"C:/Users/studi/aevareth-sigil-validation","CodexValidation","AevarethExplorationValidated","C:/Users/studi/aevareth-sigil-validation/Assets/audit"}));
            Assert.That(rejected.InnerException,Is.TypeOf<InvalidOperationException>());
        }
        [Test] public void CanonicalCampaignAccountsForAllSixtyTrialsAndFiftyOneOriginalVictoriesOnce()
        {
            var catalog=RealmAdventureContent.CreateDefaults();var maps=new List<MapDefinition>();
            try
            {
                foreach(string id in RealmAdventureContent.WorldIds)
                {
                    var map=ScriptableObject.CreateInstance<MapDefinition>();map.Id=id;var nodes=new List<MapNodeDefinition>();
                    foreach(string battle in new[]{"wild-meadow","wild-canopy","wild-ruins","sentinel","guardian"})nodes.Add(new MapNodeDefinition{Id=battle,Level=1,Trigger=battle=="guardian"?NodeTrigger.Boss:battle=="sentinel"?NodeTrigger.Trainer:NodeTrigger.Wild});
                    if(id=="verdant-reach")nodes.Add(new MapNodeDefinition{Id="root-warden",Level=1,Trigger=NodeTrigger.Trainer});
                    foreach(var act in RealmAdventureContent.MainActs(catalog,id))foreach(string trial in new[]{"a","b"})
                    {string key=act.Id+"-trial-"+trial;nodes.Add(new MapNodeDefinition{Id="adv-"+key,Level=1,Trigger=NodeTrigger.Trainer,GrantedStoryFlag=AdventureFlags.Done(key),AdventureRequiredFlags=new[]{AdventureFlags.Done(act.Id+(trial=="a"?"-mechanism":"-balance"))}});}
                    map.Nodes=nodes.ToArray();maps.Add(map);
                }
                var method=AuditType().GetMethod("CampaignAudit",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);
                object curve=method.Invoke(null,new object[]{catalog,maps.ToArray(),"test-canonical",1,true});
                Assert.That(Field<int>(curve,"OriginalVictories"),Is.EqualTo(51));Assert.That(Field<int>(curve,"TrialVictories"),Is.EqualTo(60));Assert.That(Field<int>(curve,"Activities"),Is.GreaterThan(50));
            }
            finally{foreach(var map in maps)Object.DestroyImmediate(map);Object.DestroyImmediate(catalog);}
        }
    }
}
