using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmLoadoutPolicyTests
    {
        [TestCase(1,1)] [TestCase(40,4)]
        public void TacticalLoadoutUsesOnlyUnlockedAuthoredMoves(int level,int expectedCount)
        {
            const string folder="Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder+"leafkit.asset"));
            var enemy=Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder+"aerogryph.asset"));
            try
            {
                var type=typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmLoadoutPolicyAudit");Assert.That(type,Is.Not.Null,"Missing bounded explicit-library policy comparison.");
                var method=type.GetMethod("SelectEquipment",BindingFlags.Public|BindingFlags.Static);Assert.That(method,Is.Not.Null);
                var equipment=(IReadOnlyList<BattleSkill>)method.Invoke(null,new object[]{player,enemy,level,"balanced",7,"authored-progression"});
                Assert.That(equipment.Count,Is.EqualTo(expectedCount));Assert.That(equipment.Select(s=>s.Id).Distinct().Count(),Is.EqualTo(expectedCount));
                var stats=MonsterStats.For(player,level);
                var known=SkillLearning.Generate(player,level,stats,7).Select(s=>s.Id).ToArray();
                foreach(var skill in equipment)Assert.That(known,Contains.Item(skill.Id));
            }
            finally{Object.DestroyImmediate(player);Object.DestroyImmediate(enemy);}
        }

        [Test]
        public void GuardianTrialUsesTheSavedEncounterBudget()
        {
            const string data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
            var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(data + "Monsters/leafkit.asset");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(data + "Maps/umbral-hollow.asset");
            var node = map.Nodes.Single(candidate => candidate.Id == "guardian");
            var enemy = node.TrainerMonster;
            var defaultStats = GameBalance.Current.EnemyStats(enemy, node.Level, node.Strategy, node.DifficultyTier);
            var expected = GameBalance.Current.EnemyStats(map, node, enemy, node.Level);
            var moves = RealmLoadoutPolicyAudit.SelectEquipment(player, enemy, node.Level, "balanced", 7, "authored-progression");
            var trial = RealmBalanceAudit.SimulateGuardian(map, node, player, node.Level, "balanced", 7, moves);
            Assert.That(trial.EnemyMaxHp, Is.EqualTo(expected.MaxHp).And.LessThan(defaultStats.MaxHp));
            Assert.That(trial.EnemyOffence, Is.EqualTo(expected.Offence).And.LessThan(defaultStats.Offence));
        }
    }
}
