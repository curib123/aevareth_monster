using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PersistentSkillUsesTests
    {
        private string _directory, _path;
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private MonsterDefinition _player, _enemy;
        private MapDefinition _map;
        private MonsterDefinition[] Catalog => new[] {_player, _enemy};
        [SetUp] public void SetUp()
        {
            _directory=Path.Combine(Path.GetTempPath(),"aevareth-move-uses-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_directory);
            _path=Path.Combine(_directory,"world.json");
            _player=Monster("leafkit"); _enemy=Monster("aquafin");
            _map=ScriptableObject.CreateInstance<MapDefinition>(); _assets.Add(_map); _map.Id="test-field";
            _map.EncounterPool=new[]{_enemy}; _map.Nodes=new[]{new MapNodeDefinition {Id="wild", Trigger=NodeTrigger.Wild}};
        }
        [TearDown] public void TearDown()
        {
            foreach(var asset in _assets) Object.DestroyImmediate(asset); _assets.Clear();
            if(Directory.Exists(_path)) Directory.Delete(_path);
            foreach(string file in Directory.GetFiles(_directory)) File.Delete(file); Directory.Delete(_directory);
        }
        private MonsterDefinition Monster(string id)
        {
            var m=ScriptableObject.CreateInstance<MonsterDefinition>(); _assets.Add(m); m.Id=m.DisplayName=id;
            m.SkillProgression=BattleSkills.NativeLearnset(MapElement.Grass).Take(4)
                .Concat(BattleSkills.NativeLearnset(MapElement.Water).Take(1))
                .Concat(BattleSkills.NativeLearnset(MapElement.Grass).Skip(4))
                .Concat(BattleSkills.NativeLearnset(MapElement.Water).Skip(1).Take(8)).Select(s=>s.Id).ToArray();
            m.MaxHp=100000; m.Attack=1; m.Defence=0; m.CritPercent=0; return m;
        }
        private static T Call<T>(object target,string method,params object[] args)
        {
            MethodInfo found=target.GetType().GetMethod(method); Assert.That(found,Is.Not.Null,method+" is required.");
            return (T)found.Invoke(target,args);
        }
        private static int Capacity(BattleSkill skill)
        {
            PropertyInfo property=typeof(BattleSkill).GetProperty("MaxUses"); Assert.That(property,Is.Not.Null,"Move capacities are required.");
            return (int)property.GetValue(skill);
        }
        private BattleState Enter(WorldSession session)
        { Assert.That(session.VisitNode(_map,"wild",0),Is.EqualTo(NodeVisitResult.Battle)); return session.CreateBattle(_player.Id,Catalog,0); }
        [TestCase(1)] [TestCase(7)] [TestCase(8)]
        public void LegacySavesStartWithFullAuthoredUsesWithoutRewriting(int version)
        {
            string original="{\"version\":"+version+"}"; File.WriteAllText(_path,original);
            var session=new WorldSession(_path);
            foreach (var skill in BattleSkills.All)
                Assert.That(session.Progress.GetSkillUses(_player.Id, skill), Is.EqualTo(skill.MaxUses), skill.Id);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(original));
        }
        [Test] public void ConfirmedMoveCommitsExactlyOneUseBeforeItsTurnAndSurvivesReload()
        {
            var session=new WorldSession(_path); var battle=Enter(session); var old=session.Progress; var skill=battle.Skills[0];
            Assert.That(Call<bool>(session,"TryUseBattleSkill",battle,0),Is.True);
            Assert.That(battle.TurnNumber,Is.EqualTo(1)); Assert.That(Call<int>(battle,"GetSkillUses",0),Is.EqualTo(Capacity(skill)-1));
            Assert.That(Call<int>(session.Progress,"GetSkillUses",_player.Id,skill),Is.EqualTo(Capacity(skill)-1));
            Assert.That(Call<int>(old,"GetSkillUses",_player.Id,skill),Is.EqualTo(Capacity(skill)),"Snapshots must not share the depletion dictionary.");
            Assert.That(Call<int>(new WorldSession(_path).Progress,"GetSkillUses",_player.Id,skill),Is.EqualTo(Capacity(skill)-1));
        }
        [Test] public void FailedWriteCannotSpendAUseDamageHpOrAdvanceTheTurn()
        {
            var session=new WorldSession(_path); var battle=Enter(session); var skill=battle.Skills[0];
            if(File.Exists(_path)) File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(Call<bool>(session,"TryUseBattleSkill",battle,0),Is.False);
            Assert.That(battle.TurnNumber,Is.Zero); Assert.That(battle.EnemyHp,Is.EqualTo(battle.EnemyMaxHp));
            Assert.That(Call<int>(battle,"GetSkillUses",0),Is.EqualTo(Capacity(skill)));
            Assert.That(Call<int>(session.Progress,"GetSkillUses",_player.Id,skill),Is.EqualTo(Capacity(skill)));
        }
        [Test] public void ExhaustionRejectsTheMoveEvenWhenLegacyEnergyWouldBeEmpty()
        {
            var session=new WorldSession(_path); var battle=Enter(session); var skill=battle.Skills[0];
            for(int i=0;i<Capacity(skill);i++) Assert.That(Call<bool>(session,"TryUseBattleSkill",battle,0),Is.True,"Uses govern availability.");
            int turn=battle.TurnNumber, hp=battle.EnemyHp;
            Assert.That(battle.CanUseSkill(0),Is.False); Assert.That(Call<bool>(session,"TryUseBattleSkill",battle,0),Is.False);
            Assert.That(battle.TurnNumber,Is.EqualTo(turn)); Assert.That(battle.EnemyHp,Is.EqualTo(hp));
            battle.Retreat(); Assert.That(session.ResolveBattle(battle),Is.True,"An exhausted companion can always retreat.");
        }
        [Test] public void ReequippingAndASecondBattleNeverRefillTheSpentMove()
        {
            File.WriteAllText(_path,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":"+MonsterGrowth.ExperienceForLevel(20)+"}],\"inventory\":[{\"itemId\":\"learn-skill-item\",\"count\":2}]}");
            var session=new WorldSession(_path); var battle=Enter(session); var skill=battle.Skills[0];
            Assert.That(Call<bool>(session,"TryUseBattleSkill",battle,0),Is.True); battle.Retreat(); Assert.That(session.ResolveBattle(battle),Is.True);
            string other=BattleSkills.ForElement(MapElement.Water)[0].Id;
            Assert.That(session.TryLearnSkill(_player.Id,other,0,skill.Id,_player.Id,Catalog,"equip-other"),Is.True);
            Assert.That(session.TryLearnSkill(_player.Id,skill.Id,0,other,_player.Id,Catalog,"restore-original"),Is.True);
            var loaded=new WorldSession(_path); var next=Enter(loaded);
            Assert.That(loaded.Progress.GetItemCount(ItemIds.LearnSkillItem),Is.Zero);
            Assert.That(Call<int>(next,"GetSkillUses",0),Is.EqualTo(Capacity(skill)-1));
            Assert.That(Call<bool>(session,"TryUseBattleSkill",battle,0),Is.False,"A stale battle cannot spend current progression.");
            var unrelated=new BattleState(_player,_enemy,false,0);
            Assert.That(Call<bool>(loaded,"TryUseBattleSkill",unrelated,0),Is.False,"Only the session-owned battle may spend uses.");
        }
        [Test]
        public void FixedVacanciesSurviveBattleCheckpointsWithoutFillingWithOtherUnlockedSkills()
        {
            string id = _player.SkillProgression[0];
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(20) + "}],\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"fixedSlots\":true,\"skillIds\":[\"\",\"\",\"" +
                id + "\",\"\"]}]}");
            var session = new WorldSession(_path);
            Assert.That(session.Progress.GetKnownSkillIds(_player).Count, Is.GreaterThan(1));
            Assert.That(Enter(session).Skills.Select(skill => skill.Id), Is.EqualTo(new[] { id }));
            var restored = new WorldSession(_path);
            Assert.That(restored.TryResumeItemBattle(new[] { _map }, Catalog, _player.Id), Is.True, restored.LastError);
            Assert.That(restored.CreateBattle(_player.Id, Catalog, 0).Skills.Select(skill => skill.Id), Is.EqualTo(new[] { id }));
            Assert.That(restored.Progress.GetEquippedSkills(_player).Select(skill => skill?.Id),
                Is.EqualTo(new[] { null, null, id, null }));
        }
        [Test] public void FreeSpringRecoversAllOwnedCompanionsAndPreservesUnknownRecords()
        {
            File.WriteAllText(_path,"{\"version\":9,\"capturedMonsterIds\":[\"aquafin\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":1},{\"monsterId\":\"aquafin\",\"hp\":0}],"+
                "\"skillUses\":[{\"monsterId\":\"leafkit\",\"skillId\":\"grass-leaf-dart\",\"spent\":8},{\"monsterId\":\"aquafin\",\"skillId\":\"water-bubble-shot\",\"spent\":25},{\"monsterId\":\"future-companion\",\"skillId\":\"future-move\",\"spent\":42}]}");
            var session=new WorldSession(_path); Assert.That(session.LastError,Is.Empty);
            Assert.That(Call<bool>(session,"TryRecoverCompanions",_player.Id,Catalog),Is.True);
            var loaded=new WorldSession(_path);
            foreach(var m in Catalog) Assert.That(loaded.Progress.GetMonsterHp(m),Is.EqualTo(loaded.Progress.GetMonsterStats(m).MaxHp));
            Assert.That(Call<int>(loaded.Progress,"GetSkillUses",_player.Id,BattleSkills.ForElement(MapElement.Grass)[0]),Is.EqualTo(25));
            string saved=File.ReadAllText(_path); Assert.That(saved,Does.Contain("future-move")); Assert.That(saved,Does.Contain("42"));
            Assert.That(loaded.Progress.HasStoryFlag("sanctuary-first-rest"),Is.True); Assert.That(loaded.Progress.Coins,Is.Zero);
        }
        [TestCase(-1)]
        public void InvalidDepletionLeavesTheOriginalSaveProtected(int spent)
        {
            string original="{\"version\":9,\"skillUses\":[{\"monsterId\":\"leafkit\",\"skillId\":\"grass-leaf-dart\",\"spent\":"+spent+"}]}";
            File.WriteAllText(_path,original); var session=new WorldSession(_path);
            Assert.That(session.LastError,Is.Not.Empty); Assert.That(session.Save(),Is.False); Assert.That(File.ReadAllText(_path),Is.EqualTo(original));
        }
    }
}
