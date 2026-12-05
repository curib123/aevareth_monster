using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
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
            object row=Simulate(_hero,_enemy,17);Assert.That(Field<bool>(row,"Victory"),Is.True);Assert.That(Field<int>(row,"Turns"),Is.InRange(1,120));
            var moves = Field<Array>(row,"Moves");
            Assert.That(moves.Length, Is.InRange(1, 4), "The audit may equip only actual legal moves.");
            Assert.That(Field<int>(row,"UsesSpent"),Is.EqualTo(1));Assert.That(Field<int>(row,"PlayerHp"),Is.InRange(1,60));Assert.That(Field<bool>(row,"Stalled"),Is.False);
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
            Assert.That(Field<int>(row,"UsesSpent"),Is.GreaterThanOrEqualTo(0));
            Assert.That(Field<int>(row,"MinimumRemainingUses"),Is.GreaterThanOrEqualTo(0));
            foreach (object move in row.GetType().GetField("Moves").GetValue(row) as Array)
            {
                int started = (int)move.GetType().GetField("Started").GetValue(move);
                int spent = (int)move.GetType().GetField("Spent").GetValue(move);
                int remaining = (int)move.GetType().GetField("Remaining").GetValue(move);
                Assert.That(spent, Is.InRange(0, started));
                Assert.That(remaining, Is.EqualTo(started - spent));
            }
        }
        [Test] public void ZephmothDefenceMirrorStressFinishesWithinTheAuditCap()
        {
            var zephmoth=UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/zephmoth.asset");
            Assert.That(zephmoth,Is.Not.Null);
            var method=AuditType().GetMethod("Simulate",BindingFlags.Public|BindingFlags.Static);
            foreach(int seed in new[]{0,7,47,143,2026})
            {
                object row=method.Invoke(null,new object[]{zephmoth,zephmoth,80,80,"defence",EnemyStrategy.Balanced,1,seed,120,false});
                Assert.That(Field<bool>(row,"Stalled"),Is.False,"seed "+seed);
                Assert.That(Field<int>(row,"Turns"),Is.LessThan(120),"seed "+seed);
            }
        }
        [Test] public void LegacyAuthoringGuardRequiresDisposableIdentityAndExternalOutput()
        {
            var method=AuditType().GetMethod("ValidateTarget",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);
            var rejected=Assert.Throws<TargetInvocationException>(()=>method.Invoke(null,new object[]{"C:/Users/studi/aevareth_monster","CodexValidation","AevarethExplorationValidated","C:/Temp/audit"}));
            Assert.That(rejected.InnerException,Is.TypeOf<InvalidOperationException>());
            rejected=Assert.Throws<TargetInvocationException>(()=>method.Invoke(null,new object[]{"C:/Users/studi/aevareth-sigil-validation","CodexValidation","AevarethExplorationValidated","C:/Users/studi/aevareth-sigil-validation/Assets/audit"}));
            Assert.That(rejected.InnerException,Is.TypeOf<InvalidOperationException>());
        }

        [TestCase("leafkit")]
        [TestCase("aquafin")]
        [TestCase("flampio")]
        [Timeout(600000)]
        public void MeasureCurrentCampaignWithARecruitingParty(string starter) => MeasureRecruitingJourney(starter, 7);

        [TestCase("leafkit", 43)]
        [TestCase("aquafin", 109)]
        [Timeout(600000)]
        public void MeasureAdditionalCampaignSeedsWithARecruitingParty(string starter, int seed) => MeasureRecruitingJourney(starter, seed);

        [TestCase("leafkit")]
        [TestCase("aquafin")]
        [TestCase("flampio")]
        [Timeout(600000)]
        public void MeasureCampaignThroughAllMainCacheAlternatives(string starter)
        {
            var result = RealmCampaignStrategyAudit.SimulateCacheRoute(starter, 7);
            TestContext.WriteLine(JsonUtility.ToJson(result));
            Assert.That(result.Completed, Is.True, result.Blocker);
            Assert.That(result.Worlds, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            Assert.That(result.Worlds.Sum(world => world.MainCacheAlternatives), Is.EqualTo(19));
        }

        [TestCase("leafkit", 43)]
        [TestCase("aquafin", 109)]
        [TestCase("flampio", 7)]
        [Timeout(600000)]
        public void EachStarterCarriesItsCampaignPartyThroughTheFirstOriginGates(string starter, int seed)
        {
            var result = RealmCampaignStrategyAudit.SimulateThroughOrigin(starter, seed, gates: 3);
            TestContext.WriteLine(JsonUtility.ToJson(result));
            Assert.That(result.Completed, Is.True, result.Blocker);
            Assert.That(result.Worlds, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            Assert.That(result.OriginGatesCleared, Is.EqualTo(3), result.Blocker);
            Assert.That(result.OriginBattles.Select(battle => battle.Outcome), Is.EqualTo(new[] { "victory", "victory", "victory" }));
        }

        [Test]
        [Timeout(1200000)]
        public void TheCampaignSaveContinuesIntoAdvancedOrigin()
        {
            const int gates = 53;
            var result = RealmCampaignStrategyAudit.SimulateThroughOrigin("aquafin", 109, gates);
            TestContext.WriteLine(JsonUtility.ToJson(result));
            Assert.That(result.Completed, Is.True, result.Blocker);
            Assert.That(result.Worlds, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
            Assert.That(result.OriginGatesCleared, Is.EqualTo(gates), result.Blocker);
            Assert.That(result.OriginBattles.Select(battle => battle.Outcome), Is.All.EqualTo("victory"));
            Assert.That(result.OriginRecoverySeconds, Is.Positive, "Include the timed recovery used between Origin gates.");
        }

        private static void MeasureRecruitingJourney(string starter, int seed)
        {
            var result = RealmCampaignStrategyAudit.Simulate(RealmCampaignStrategyAudit.Strategy.Balanced, starter, seed);
            TestContext.WriteLine(JsonUtility.ToJson(result));
            Assert.That(result.Worlds, Is.Not.Empty);
            Assert.That(result.Worlds[0].World, Is.EqualTo(RealmAdventureCatalog.Load().Worlds[0].Id));
            Assert.That(result.Worlds[0].Battles, Is.Not.Empty);
            Assert.That(result.Completed, Is.True, result.Blocker);
            Assert.That(result.Worlds, Has.Length.EqualTo(GameBalance.CampaignChapterCount));
        }

    }
}
