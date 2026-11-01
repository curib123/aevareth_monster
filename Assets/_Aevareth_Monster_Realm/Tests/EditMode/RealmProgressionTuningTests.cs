using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmProgressionTuningTests
    {
        private string _folder,_path;private MonsterDefinition _hero,_enemy,_reserve;private MapDefinition _map;
        private MonsterDefinition[] Monsters=>new[]{_hero,_enemy,_reserve};
        [SetUp] public void Setup()
        {
            _folder=Path.Combine(Path.GetTempPath(),"AevarethProgressionTuning",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            _hero=Monster("hero",72,12);_enemy=Monster("enemy",30,2);_reserve=Monster("reserve",72,12);
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="tuning-realm";_map.DisplayName="Tuning Realm";_map.EncounterPool=new[]{_enemy};
            _map.Nodes=new[]{new MapNodeDefinition{Id="wild",Trigger=NodeTrigger.Wild,Level=1,WildPool=new[]{_enemy}}};
        }
        [TearDown] public void Cleanup()
        {
            Object.DestroyImmediate(_hero);Object.DestroyImmediate(_enemy);Object.DestroyImmediate(_reserve);Object.DestroyImmediate(_map);
            Assert.That(Path.GetFullPath(_folder).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(),"AevarethProgressionTuning"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),Is.True);
            if(Directory.Exists(_folder))Directory.Delete(_folder,true);
        }
        private static MonsterDefinition Monster(string id,int hp,int offence){var m=Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset"));m.Id=id;m.DisplayName=id;m.MaxHp=hp;m.Attack=offence;m.Defence=6;m.CritPercent=0;return m;}
        private WorldSession Load(string extra="")
        {File.WriteAllText(_path,"{\"version\":13,\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"inventory\":[{\"itemId\":\"prism-land\",\"count\":1}]"+extra+"}");return new WorldSession(_path);}
        private BattleState Battle(WorldSession world){world.SelectMap(_map);Assert.That(world.VisitNode(_map,"wild",1),Is.EqualTo(NodeVisitResult.Battle));return world.CreateBattle("hero",Monsters,1);}
        [Test] public void DefaultBattleExperienceScalePreservesThresholdsAndHalfPeerReward()
        {Assert.That(MonsterGrowth.ExperienceForLevel(40),Is.EqualTo(16380));Assert.That(MonsterGrowth.RewardExperience(40,false,false,40),Is.EqualTo(410));Assert.That(MonsterGrowth.RewardExperience(40,true,false,40),Is.EqualTo(615));Assert.That(MonsterGrowth.RewardExperience(40,true,true,40),Is.EqualTo(1025));}
        [Test] public void DefaultQuestRewardIsScaledOnceAndZeroRewardStaysZero()
        {
            var m=typeof(MonsterGrowth).GetMethod("RewardQuestExperience",BindingFlags.Public|BindingFlags.Static);Assert.That(m,Is.Not.Null);
            Assert.That(m.Invoke(null,new object[]{1000}),Is.EqualTo(80));Assert.That(m.Invoke(null,new object[]{0}),Is.EqualTo(0));Assert.That(m.Invoke(null,new object[]{120}),Is.EqualTo(10));
        }
        [Test] public void ExplicitFreeRestCatchesUpOwnedCompanionsWithoutChangingAllocationsSeedsOrOwnership()
        {
            var world=Load(",\"capturedMonsterIds\":[\"reserve\"],\"completedNodes\":[\"tideglass-coast/guardian\"],\"monsterExperience\":[{\"monsterId\":\"hero\",\"experience\":4180}],\"statAllocations\":[{\"monsterId\":\"hero\",\"offence\":10}],\"monsterSkillSeeds\":[{\"monsterId\":\"reserve\",\"seed\":123}]");
            Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True,world.LastError);
            Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(24));Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(24));Assert.That(world.Progress.GetAllocation("hero").Offence,Is.EqualTo(10));Assert.That(world.Progress.CapturedMonsterIds.Count,Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path),Does.Contain("\"seed\": 123"));Assert.That(world.Progress.GetMonsterHp(_hero),Is.EqualTo(world.Progress.GetMonsterStats(_hero).MaxHp));
            int exp=world.Progress.GetMonsterExperience("hero");Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True);Assert.That(world.Progress.GetMonsterExperience("hero"),Is.EqualTo(exp));
        }
        [Test] public void CatchUpNeverLowersTrainedExperienceAndSaveFailurePublishesNothing()
        {
            var world=Load(",\"capturedMonsterIds\":[\"reserve\"],\"completedNodes\":[\"tideglass-coast/guardian\"],\"monsterExperience\":[{\"monsterId\":\"hero\",\"experience\":64780}]");
            File.Delete(_path);Directory.CreateDirectory(_path);Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.False);Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(80));
            Directory.Delete(_path);Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True);Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(80));Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(24));
        }
        [TestCase(1)] [TestCase(12)] public void RenewalCannotHealMoreThanThirtyPercentOfActualDamage(int offence)
        {
            _hero.Attack=offence;_hero.Passive=PassiveKind.Renewal;_enemy.Defence=0;
            var battle=new BattleState(_hero,_enemy,false,1,1,1,30);battle.Attack(false);
            Assert.That(battle.LastPlayerHealing,Is.LessThanOrEqualTo(battle.LastPlayerDamage*30/100));
        }
        [Test] public void NewEnemiesHaveFourEquippedMovesRatherThanEightSimultaneousLearnedMoves()
        {
            var b=new BattleState(_hero,_reserve,true,7,100,100,enemySkillSeed:71);Assert.That(b.EnemySkills.Count,Is.EqualTo(4));
        }
        [Test] public void LegacyCheckpointLimitsMovesToFourAndKeepsOriginalRenewalUntilBattleEnds()
        {
            _hero.Passive=PassiveKind.Renewal;var stats=MonsterStats.For(_hero,100);
            var b=new BattleState(_hero,_reserve,true,7,100,100,enemySkillSeed:71);
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.NonPublic|BindingFlags.Instance);var state=(BattleSnapshot)capture.Invoke(b,null);
            state.rules.version=1;state.player.hp=100;
            state.enemyMoves=SkillLearning.Generate(_reserve,100,MonsterStats.For(_reserve,100),71).Take(8).Select(s=>new BattleMoveSnapshot{id=s.Id,uses=s.MaxUses,cooldown=0}).ToArray();Assert.That(state.enemyMoves.Length,Is.EqualTo(8));
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",BindingFlags.NonPublic|BindingFlags.Static);var restored=(BattleState)restore.Invoke(null,new object[]{state,_hero,_reserve,stats});
            Assert.That(restored.EnemySkills.Count,Is.EqualTo(4));Assert.That(state.enemyMoves.Length,Is.EqualTo(8));restored.Attack(false);Assert.That(restored.LastPlayerHealing,Is.EqualTo(30));
        }
        [Test] public void PendingEncounterRetainsSavedEnemyLevelAfterAuthoredNodeRetune()
        {
            var world=Load();var battle=Battle(world);_map.Nodes[0].Level=80;var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);Assert.That(reopened.Encounter.Level,Is.EqualTo(1));
            var restored=reopened.CreateBattle("hero",Monsters,999);Assert.That(restored.EnemyLevel,Is.EqualTo(1));
            var catalog=CommerceCatalog.CreateDefaults();try{Assert.That(reopened.TryCapturePrism(restored,"prism-land","capture",0),Is.True,reopened.LastError);}finally{Object.DestroyImmediate(catalog);}
            Assert.That(restored.Captured,Is.True);Assert.That(reopened.Progress.GetMonsterLevel("enemy"),Is.EqualTo(1));Assert.That(reopened.Progress.GetMonsterExperience("hero"),Is.EqualTo(20));
        }
    }
}
