using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CaptureProtectionTests
    {
        [TestCase(100,.01)] [TestCase(75,.03)] [TestCase(50,.05)]
        [TestCase(25,.10)] [TestCase(10,.18)] [TestCase(1,.25)]
        public void ProtectionAddsFivePercentOfBaseOddsAndCapsItsBonus(int hp,double baseline)
        {
            Assert.That(PrismRules.ProtectedDivineChance(hp,100,true,0),Is.EqualTo(baseline).Within(.000001));
            Assert.That(PrismRules.ProtectedDivineChance(hp,100,true,1),Is.EqualTo(baseline*1.05).Within(.000001));
            Assert.That(PrismRules.ProtectedDivineChance(hp,100,true,400),Is.EqualTo(Math.Min(.35,baseline+.10)).Within(.000001));
            Assert.That(PrismRules.ProtectedDivineChance(0,100,true,400),Is.Zero);
        }

        [Test] public void AcceptedFailureReloadsExactlyOnceAndFailedWriteRollsBack()
        {
            string folder=Path.Combine(Path.GetTempPath(),"AevarethCaptureProtection",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);string path=Path.Combine(folder,"world.json");
            var hero=Monster("protection-hero");var enemy=Monster("protection-divine");enemy.Kind=MonsterKind.Divine;enemy.Attack=1;
            var map=ScriptableObject.CreateInstance<MapDefinition>();var commerce=CommerceCatalog.CreateDefaults();
            try
            {
                map.Id="protection-world";map.EncounterPool=new[]{enemy};
                map.Nodes=new[]{new MapNodeDefinition{Id="wild",Trigger=NodeTrigger.Wild,FixedMonster=enemy,RequiresCapture=true,StandaloneGameplay=true}};
                var prism=commerce.FindItem(ItemIds.Prism(MapElement.Grass));var monsters=new[]{hero,enemy};
                File.WriteAllText(path,"{\"version\":27,\"skillSeed\":7,\"activeMonsterId\":\"protection-hero\",\"inventory\":[{\"itemId\":\""+prism.Id+"\",\"count\":3}]}");
                var world=new WorldSession(path);world.SelectMap(map);
                Assert.That(world.VisitNode(map,"wild",0),Is.EqualTo(NodeVisitResult.Battle),world.LastError);
                var battle=world.CreateBattle(hero.Id,monsters,0);
                Assert.That(world.TryUseBattleItem(battle,prism,"failure"),Is.True,world.LastError);
                Assert.That(battle.Captured||battle.IsOver,Is.False);
                Assert.That(world.Progress.GetDivineCaptureFailures(enemy.Id),Is.EqualTo(1));
                Assert.That(world.TryUseBattleItem(battle,prism,"failure"),Is.True);
                Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(2));
                var restored=new WorldSession(path);
                Assert.That(restored.TryResumeItemBattle(new[]{map},monsters,hero.Id),Is.True,restored.LastError);
                var resumed=restored.CreateBattle(hero.Id,monsters,999);
                Assert.That(resumed.PrismChance(prism.PrismElement),Is.EqualTo(battle.PrismChance(prism.PrismElement)));
                Assert.That(restored.TryUseBattleItem(resumed,prism,"failure"),Is.True);
                Assert.That(restored.Progress.GetDivineCaptureFailures(enemy.Id),Is.EqualTo(1));
                int turn=resumed.TurnNumber;
                File.Delete(path);Directory.CreateDirectory(path);
                Assert.That(restored.TryUseBattleItem(resumed,prism,"failed-write"),Is.False);
                Assert.That(resumed.TurnNumber,Is.EqualTo(turn));
                Assert.That(resumed.DivineCaptureFailures,Is.EqualTo(1));
                Assert.That(restored.Progress.GetItemCount(prism.Id),Is.EqualTo(2));
                Assert.That(restored.Progress.GetDivineCaptureFailures(enemy.Id),Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(hero);Object.DestroyImmediate(enemy);Object.DestroyImmediate(map);Object.DestroyImmediate(commerce);
                Directory.Delete(folder,true);
            }
        }

        [TestCase(false, false)] [TestCase(false, true)]
        [TestCase(true, false)] [TestCase(true, true)]
        public void PrismReceiptRetriesAreExactAndLegacyReceiptsRemainReadable(bool captured, bool legacy)
        {
            string folder=Path.Combine(Path.GetTempPath(),"AevarethPrismReceipt",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);string path=Path.Combine(folder,"world.json");
            var hero=Monster("receipt-hero");var enemy=Monster("receipt-divine");enemy.Kind=MonsterKind.Divine;enemy.Attack=1;
            var map=ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id="receipt-world";map.EncounterPool=new[]{enemy};
                map.Nodes=new[]{new MapNodeDefinition{Id="wild",Trigger=NodeTrigger.Wild,FixedMonster=enemy,RequiresCapture=true,StandaloneGameplay=true}};
                string prismId=ItemIds.Prism(MapElement.Grass),token="capture-retry";var monsters=new[]{hero,enemy};
                File.WriteAllText(path,"{\"version\":"+WorldSession.CurrentSaveVersion+",\"skillSeed\":7,\"activeMonsterId\":\"receipt-hero\","+
                    "\"inventory\":[{\"itemId\":\""+prismId+"\",\"count\":3}]}");
                var world=new WorldSession(path);world.SelectMap(map);
                Assert.That(world.VisitNode(map,"wild",0),Is.EqualTo(NodeVisitResult.Battle),world.LastError);
                int seed=captured?Enumerable.Range(0,10000).First(value=>new System.Random(value).NextDouble()<.01):0;
                var battle=world.CreateBattle(hero.Id,monsters,seed);int turn=battle.TurnNumber;
                string operation="battle-item:"+prismId+":"+world.Encounter.InstanceId+":"+turn+":-1";
                Assert.That(world.TryCapturePrism(battle,prismId,token,turn),Is.True,world.LastError);
                Assert.That(battle.Captured,Is.EqualTo(captured));
                int acceptedTurn=battle.TurnNumber,acceptedHp=battle.PlayerHp;
                string accepted=File.ReadAllText(path);
                StringAssert.Contains(operation,accepted);
                Assert.That(world.TryCapturePrism(battle,prismId,token,turn),Is.True,world.LastError);
                Assert.That(world.TryCapturePrism(battle,prismId,token,turn+1),Is.False);
                Assert.That(world.TryCapturePrism(battle,ItemIds.Prism(MapElement.Fire),token,turn),Is.False);
                Assert.That(world.TryCapturePrism(battle,prismId,token,turn),Is.True,world.LastError);
                Assert.That(battle.TurnNumber,Is.EqualTo(acceptedTurn));Assert.That(battle.PlayerHp,Is.EqualTo(acceptedHp));
                Assert.That(world.Progress.GetItemCount(prismId),Is.EqualTo(2));Assert.That(File.ReadAllText(path),Is.EqualTo(accepted));
                if(legacy)File.WriteAllText(path,accepted.Replace(operation,operation.Substring(0,operation.Length-3)));
                var loaded=new WorldSession(path);
                Assert.That(loaded.LastError,Is.Empty);
                Assert.That(loaded.Progress.GetItemCount(prismId),Is.EqualTo(2));
                Assert.That(loaded.Progress.GetDivineCaptureFailures(enemy.Id),Is.EqualTo(captured?0:1));
                if(captured)
                {
                    Assert.That(loaded.Progress.CapturedMonsterIds,Does.Contain(enemy.Id));
                    Assert.That(loaded.HasPendingItemBattle,Is.False);
                    return;
                }
                Assert.That(loaded.TryResumeItemBattle(new[]{map},monsters,hero.Id),Is.True,loaded.LastError);
                var resumed=loaded.CreateBattle(hero.Id,monsters,999);accepted=File.ReadAllText(path);
                Assert.That(loaded.TryCapturePrism(resumed,prismId,token,turn),Is.True,loaded.LastError);
                Assert.That(loaded.TryCapturePrism(resumed,prismId,"unused-stale-request",turn),Is.False);
                Assert.That(loaded.TryCapturePrism(resumed,prismId,token,turn+1),Is.False);
                Assert.That(resumed.TurnNumber,Is.EqualTo(acceptedTurn));Assert.That(resumed.PlayerHp,Is.EqualTo(acceptedHp));
                Assert.That(loaded.Progress.GetItemCount(prismId),Is.EqualTo(2));
                Assert.That(loaded.Progress.GetDivineCaptureFailures(enemy.Id),Is.EqualTo(1));
                Assert.That(File.ReadAllText(path),Is.EqualTo(accepted));
            }
            finally
            {
                Object.DestroyImmediate(hero);Object.DestroyImmediate(enemy);Object.DestroyImmediate(map);
                Directory.Delete(folder,true);
            }
        }

        [Test] public void WeightedBagsCoverEveryFamilyAndDoNotChangeOnRepeatedReads()
        {
            var pool=Enumerable.Range(0,6).Select(index=>Monster("bag-family-"+index)).ToArray();
            try
            {
                var weighted=pool.Concat(new[]{pool[0],pool[0]}).ToArray();
                for(int cycle=0;cycle<10;cycle++)
                {
                    var ids=Enumerable.Range(cycle*pool.Length,pool.Length).Select(index=>BagPick(weighted,91,index).Id).ToArray();
                    Assert.That(ids.Distinct().Count(),Is.EqualTo(pool.Length));
                    Assert.That(ids,Is.EqualTo(Enumerable.Range(cycle*pool.Length,pool.Length)
                        .Select(index=>BagPick(weighted.Reverse().ToArray(),91,index).Id).ToArray()));
                }
            }
            finally { foreach(var monster in pool)Object.DestroyImmediate(monster); }
        }

        [Test] public void EndlessChallengesRotateAtTheLevelCapAndRemainBounded()
        {
            var stats=new MonsterStats(1000,200,100,.1f);
            Assert.That(Enumerable.Range(6,4).Select(depth=>EndlessChallenge.For(depth,17)).Distinct().Count(),Is.EqualTo(4));
            foreach(int depth in new[]{0,5,6,20,1000,int.MaxValue})
            {
                var kind=EndlessChallenge.For(depth,17);var result=EndlessChallenge.Apply(stats,kind);
                Assert.That(result.MaxHp,Is.InRange(900,1150));Assert.That(result.Offence,Is.InRange(180,230));
                Assert.That(result.Defence,Is.InRange(90,120));Assert.That(result.CriticalChance,Is.InRange(.1f,.16f));
                if(depth<6)Assert.That(kind,Is.EqualTo(EndlessChallengeKind.None));
            }
        }

        private static MonsterDefinition Monster(string id)
        {
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();monster.Id=id;monster.DisplayName=id;
            monster.MaxHp=10000;monster.SkillProgression=new[]{BattleSkills.ForElement(MapElement.Grass)[0].Id};return monster;
        }

        private static MonsterDefinition BagPick(MonsterDefinition[] pool,int seed,int generation) =>
            (MonsterDefinition)typeof(WorldSession).Assembly.GetType("Aevareth.Adventure.EncounterShuffleBag")
                .GetMethod("Pick",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{pool,seed,generation,null});
    }
}
