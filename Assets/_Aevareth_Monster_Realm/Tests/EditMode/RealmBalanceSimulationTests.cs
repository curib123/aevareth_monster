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

        [Test] public void FirstClearAuditValidatesCurrentBattleBindingsInsteadOfRetiredTrials()
        {
            var catalog = RealmAdventureCatalog.Load();
            var maps = RealmAdventureContent.WorldIds.Select(id => UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset")).ToArray();
            Assert.That(() => RealmBalanceAudit.ValidateFirstClearBattles(catalog, maps), Throws.Nothing);
            var broken = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                broken.Id = maps[0].Id;
                broken.Nodes = maps[0].Nodes.Where(node => node.Id != "guardian").ToArray();
                Assert.That(() => RealmBalanceAudit.ValidateFirstClearBattles(catalog, new[] { broken }),
                    Throws.InvalidOperationException.With.Message.Contains(broken.Id));
            }
            finally { Object.DestroyImmediate(broken); }
        }

        [TestCase(RealmCampaignStrategyAudit.Strategy.MainStory, "leafkit", 7)]
        [TestCase(RealmCampaignStrategyAudit.Strategy.Balanced, "aquafin", 43)]
        [TestCase(RealmCampaignStrategyAudit.Strategy.OptionalQuests, "flampio", 109)]
        [TestCase(RealmCampaignStrategyAudit.Strategy.Practice, "leafkit", 43)]
        public void SeededCampaignPlaysRealBattleCommandsAndPaysProgression(RealmCampaignStrategyAudit.Strategy strategy, string starter, int seed)
        {
            var report = RealmCampaignStrategyAudit.Simulate(strategy, starter, seed);
            var path = Path.Combine(JourneySavePaths.DirectoryPath, $"campaign-{strategy}-{starter}-{seed}.json");
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            TestContext.WriteLine("CAMPAIGN_RECEIPT " + JsonUtility.ToJson(report));
            Assert.That(report.StartingPrisms, Is.EqualTo(GameBalance.Current.FreePrismFloor), "The fresh journey receives its actual starter kit.");
            Assert.That(report.Completed, Is.True, report.Blocker);
            Assert.That(report.Worlds.Select(world => world.World), Is.EqualTo(RealmAdventureContent.WorldIds));
            foreach (var world in report.Worlds)
            {
                Assert.That(world.Camps, Is.Positive, world.World);
                var guardian = world.Battles.Last(battle => battle.Location == "guardian");
                Assert.That(guardian.Outcome, Is.EqualTo("victory"), world.World);
                Assert.That(guardian.Turns, Is.Positive, world.World);
                if (guardian.LeadLevel < MonsterGrowth.MaxLevel)
                    Assert.That(guardian.Xp, Is.Positive, world.World + " grants XP to the uncapped lead.");
                Assert.That(guardian.Coins, Is.Positive, world.World);
                Assert.That(world.Battles.Any(battle => battle.Outcome == "stalled"), Is.False, world.World);
                TestContext.WriteLine($"{world.World}: {string.Join(", ", world.Party)}, Guardian {guardian.LeadLevel}/{guardian.EnemyLevel}" +
                    $" in {guardian.AttemptsAtLocation} attempt(s), {guardian.Turns} turns, {world.Coins} coins, " +
                    $"{world.BattleXp}/{world.QuestXp}/{world.CatchUpXp} battle/quest/catch-up XP, {world.Camps} camps.");
                switch (strategy)
                {
                    case RealmCampaignStrategyAudit.Strategy.MainStory:
                        Assert.That(world.Battles.Select(battle => battle.Location).Distinct().Count(), Is.EqualTo(2), world.World);
                        break;
                    case RealmCampaignStrategyAudit.Strategy.Balanced:
                        Assert.That(world.Chests, Is.EqualTo(1), world.World);
                        Assert.That(world.Battles.Any(battle => battle.Location.StartsWith("roaming-wild-", StringComparison.Ordinal)), Is.True, world.World);
                        break;
                    case RealmCampaignStrategyAudit.Strategy.OptionalQuests:
                        Assert.That(world.Jobs, Is.EqualTo(LocalAdventure.Jobs(FallingStarStory.Find(world.World).Index).Length), world.World);
                        break;
                    case RealmCampaignStrategyAudit.Strategy.Practice:
                        Assert.That(world.PracticeWins, Is.EqualTo(2), world.World);
                        break;
                }
            }
        }
        [Test] public void MandatoryFallingStarFightsAndStepsProjectThePartyLevelAtEachGuardian()
        {
            // Reported for the record, not a pass mark: only the story's mandatory steps earn experience here. Optional wild battles,
            // trainers and the earned catch-up (in the second row) are what the player adds on top.
            var catalog=RealmAdventureCatalog.Load();
            var maps=RealmAdventureContent.WorldIds.Select(id=>UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/"+id+".asset")).ToArray();
            var method=AuditType().GetMethod("CampaignAudit",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);
            object curve=method.Invoke(null,new object[]{catalog,maps,"report",1,true});
            var worlds=(System.Collections.IEnumerable)curve.GetType().GetField("Worlds").GetValue(curve);
            var lines=new List<string>();
            foreach(object world in worlds)
            {
                var type=world.GetType();
                lines.Add(type.GetField("World").GetValue(world)+": guardian level "+type.GetField("GuardianLevel").GetValue(world)+
                    ", active level before guardian "+type.GetField("ActiveBeforeGuardian").GetValue(world)+
                    ", quest xp "+type.GetField("QuestExperience").GetValue(world)+", battle xp "+type.GetField("BattleExperience").GetValue(world));
            }
            TestContext.WriteLine("FALLING_STAR_LEVEL_REPORT"+System.Environment.NewLine+string.Join(System.Environment.NewLine,lines));
            Assert.That(lines.Count,Is.EqualTo(10));
        }
        [Test] public void EarnedCatchUpProjectsTheAuthoredGuardianCampFloor()
        {
            Assert.That(GameBalance.Current.EarnedCatchUpEnabled, Is.True);
            Assert.That(GameBalance.Current.CatchUpLevelOffset, Is.EqualTo(5));
            var catalog=RealmAdventureCatalog.Load();
            var maps=RealmAdventureContent.WorldIds.Select(id=>UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/"+id+".asset")).ToArray();
            var method=AuditType().GetMethod("CampaignAuditWithCatchUp",BindingFlags.NonPublic|BindingFlags.Static);Assert.That(method,Is.Not.Null);
            object curve=method.Invoke(null,new object[]{catalog,maps,"earned-catch-up-policy",3,true,true});
            var worlds=((System.Collections.IEnumerable)curve.GetType().GetField("Worlds").GetValue(curve)).Cast<object>().ToArray();
            Assert.That(worlds.Length,Is.EqualTo(10));
            for(int i=0;i<worlds.Length;i++)
            {
                var type=worlds[i].GetType();int guardian=(int)type.GetField("GuardianLevel").GetValue(worlds[i]);int active=(int)type.GetField("ActiveBeforeGuardian").GetValue(worlds[i]);
                Assert.That(active,Is.InRange(GameBalance.Current.GuardianReadyLevel(i),guardian),
                    "World "+i+" uses the earned preparation floor at its authored Guardian camp.");
            }
        }
        [Test] public void CanonicalCampaignAccountsForEveryMandatoryFallingStarFightOnce()
        {
            var catalog=RealmAdventureContent.CreateDefaults();var maps=new List<MapDefinition>();
            try
            {
                foreach(string id in RealmAdventureContent.WorldIds)
                {
                    var map=ScriptableObject.CreateInstance<MapDefinition>();map.Id=id;var nodes=new List<MapNodeDefinition>();
                    // One node per fought step (a friendly duel and the Guardian), as the story names them.
                    foreach(var beat in FallingStarStory.Find(id).Beats.Where(b=>b.Kind==StoryBeatKind.Battle))
                        nodes.Add(new MapNodeDefinition{Id=beat.NodeId,Level=1,Trigger=beat.NodeId=="guardian"?NodeTrigger.Boss:NodeTrigger.Trainer});
                    map.Nodes=nodes.ToArray();maps.Add(map);
                }
                var method=AuditType().GetMethod("CampaignAudit",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);
                object curve=method.Invoke(null,new object[]{catalog,maps.ToArray(),"test-canonical",1,true});
                Assert.That(Field<int>(curve,"OriginalVictories"),Is.EqualTo(20),"Two fought steps in each of ten worlds.");
                Assert.That(Field<int>(curve,"TrialVictories"),Is.EqualTo(0),"The earlier mandatory trials are retired.");
                Assert.That(Field<int>(curve,"Activities"),Is.GreaterThan(40));
            }
            finally{foreach(var map in maps)Object.DestroyImmediate(map);Object.DestroyImmediate(catalog);}
        }
    }
}
