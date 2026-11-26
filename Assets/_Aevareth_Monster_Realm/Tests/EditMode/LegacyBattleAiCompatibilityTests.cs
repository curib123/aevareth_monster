using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class LegacyBattleAiCompatibilityTests
    {
        [Test] public void AcceptedKnownEquipmentRestoresAcrossValidEvolutionThresholdRetuning()
        {
            const string monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "leafkit.asset");
            var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "aquafin.asset");
            var current=typeof(GameBalance).GetField("_current",BindingFlags.NonPublic|BindingFlags.Static);object previous=current.GetValue(null);GameBalance changed=null;
            try
            {
                var stats = MonsterStats.For(player, 80);
                var lateMove = BattleSkills.Find("grass-leafsplit-volley");
                var equipment = new[] { lateMove, BattleSkills.Find("grass-leaf-dart"),
                    BattleSkills.Find("grass-thornbind"), BattleSkills.Find("grass-seed-lance") };
                Assert.That(SkillLearning.UnlockLevel(player, lateMove), Is.EqualTo(70));
                Assert.That(player.GetEvolutionStage(80), Is.GreaterThan(1));
                var battle=new BattleState(player,enemy,false,5,80,80,null,stats,equipment);
                var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.NonPublic|BindingFlags.Instance);var saved=(BattleSnapshot)capture.Invoke(battle,null);
                changed=Object.Instantiate(GameBalance.Current);changed.EvolutionTwo=90;changed.EvolutionThree=91;changed.TrainingBonusLevelOne=92;changed.TrainingBonusLevelTwo=93;Assert.That(changed.IsValid,Is.True);current.SetValue(null,changed);
                Assert.That(player.GetEvolutionStage(80), Is.EqualTo(1));
                Assert.That(SkillLearning.Eligible(lateMove,player,80,stats),Is.True,"Authored level milestones are independent of evolution threshold tuning.");
                Assert.DoesNotThrow(()=>new BattleState(player,enemy,false,5,80,80,null,stats,equipment));
                var restore=typeof(BattleState).GetMethod("RestoreSnapshot",BindingFlags.NonPublic|BindingFlags.Static);BattleState resumed=null;
                Assert.DoesNotThrow(()=>resumed=(BattleState)restore.Invoke(null,new object[]{saved,player,enemy,stats}),"An already accepted known frozen move cannot become an unresumable checkpoint after configuration changes.");
                Assert.That(resumed.Skills[0].Id,Is.EqualTo(lateMove.Id));Assert.That(resumed.TryUseSkill(0),Is.True);Assert.That(resumed.GetSkillUses(0),Is.EqualTo(lateMove.MaxUses-1));
            }
            finally{current.SetValue(null,previous);if(changed!=null)Object.DestroyImmediate(changed);}
        }
        [TestCase(1)] [TestCase(2)]
        public void SavedLegacyShieldThenBuffIntentAndOutcomeSurviveRepeatedCheckpointRestore(int snapshotVersion)
        {
            var player=ScriptableObject.CreateInstance<MonsterDefinition>();var enemy=ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id=player.DisplayName="legacy-player";player.MaxHp=100;player.Attack=1;player.Defence=player.CritPercent=0;
                enemy.Id=enemy.DisplayName="legacy-enemy";enemy.MaxHp=100;enemy.Attack=10;enemy.Defence=enemy.CritPercent=0;
                player.SkillProgression=BattleSkills.NativeLearnset(MapElement.Grass).Select(skill=>skill.Id).ToArray();
                // Preserve an actual legacy loadout. The current default four attacks no longer contain a buff.
                var legacyMoves = new[] { BattleSkills.Find("grass-leaf-dart"), BattleSkills.Find("grass-root-aegis"), BattleSkills.Find("electric-capacitor-hum") };
                enemy.SkillProgression = legacyMoves.Select(move => move.Id).ToArray();
                enemy.SkillUnlockLevels = new[] { 1, 5, 10 };
                var stats=new MonsterStats(100,1,0,0);var battle=new BattleState(player,enemy,false,5,15,15,1,stats);
                var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.NonPublic|BindingFlags.Instance);
                var restore=typeof(BattleState).GetMethod("RestoreSnapshot",BindingFlags.NonPublic|BindingFlags.Static);
                var saved=(BattleSnapshot)capture.Invoke(battle,null);saved.version=snapshotVersion;saved.rules.version=1;saved.enemy.hp=40;
                // Version-one/two checkpoints recorded remaining casts under the original 25/10/10 caps.
                saved.enemyMoves=legacyMoves.Select((s,i)=>new BattleMoveSnapshot{id=s.Id,uses=i==0?25:10}).ToArray();
                var resumed=(BattleState)restore.Invoke(null,new object[]{saved,player,enemy,stats});
                Assert.That(resumed.EnemyIntentSkill.Kind,Is.EqualTo(SkillKind.Shield),"Legacy shield score1000 outranks its capped attack score even against playerHP1.");
                resumed.Attack(false);Assert.That(resumed.LastEnemySkill.Kind,Is.EqualTo(SkillKind.Shield));Assert.That(resumed.PlayerHp,Is.EqualTo(1));Assert.That(resumed.EnemyHp,Is.EqualTo(39));Assert.That(resumed.IsOver,Is.False);
                var secondSave=(BattleSnapshot)capture.Invoke(resumed,null);Assert.That(secondSave.rules.version,Is.EqualTo(1));
                var second=(BattleState)restore.Invoke(null,new object[]{secondSave,player,enemy,stats});
                Assert.That(second.EnemyIntentSkill.Kind,Is.EqualTo(SkillKind.Buff),"The original round1 buff score500 remains above capped attacks across another checkpoint.");
                resumed.Attack(false);second.Attack(false);Assert.That(second.PlayerHp,Is.EqualTo(1));Assert.That(second.LastEnemySkill.Id,Is.EqualTo("electric-capacitor-hum"));Assert.That(second.GetStatusHits(true,StatusKind.Empower),Is.EqualTo(legacyMoves[2].DurationHits));
                Assert.That(second.LastMessage,Is.EqualTo(resumed.LastMessage));Assert.That(second.EnemyHp,Is.EqualTo(resumed.EnemyHp));Assert.That(second.EnemyShield,Is.EqualTo(resumed.EnemyShield));Assert.That(second.IsOver,Is.False);
            }
            finally{Object.DestroyImmediate(player);Object.DestroyImmediate(enemy);}
        }
    }
}
