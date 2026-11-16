using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class StarterBattleBalanceTests
    {
        [TestCase("leafkit")] [TestCase("aquafin")] [TestCase("flampio")]
        public void EachStarterCanUseItsOnlyOpeningSkill(string id)
        {
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + id + ".asset");
            var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + "leafkit.asset");
            var skills = SkillLearning.Generate(player, 1, MonsterStats.For(player, 1), 1);
            Assert.That(skills.Count, Is.EqualTo(1));
            var battle = new BattleState(player, enemy, false, 3, 1, 1, equippedSkills: skills);
            Assert.That(battle.CanUseSkill(0), Is.True);
            Assert.That(battle.PreviewSkillDamage(0), Is.GreaterThan(0));
            Assert.That(battle.TryUseSkill(0), Is.True);
        }

        [Test] public void SeededOpeningLoadoutsCanDefeatTheRetainedOpeningRenewalOpponent()
        {
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + "flampio.asset");
            var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(folder + "leafkit.asset");
            Assert.That(player, Is.Not.Null); Assert.That(enemy, Is.Not.Null);
            for (int seed = 1; seed <= 32; seed++)
            {
                var skills = SkillLearning.Generate(player, 1, MonsterStats.For(player, 1), SkillLearning.Seed(seed, player.Id));
                var battle = new BattleState(player, enemy, false, 3, 1, 2, null, null, skills,
                    null, SkillLearning.Seed(seed, enemy.Id),enemyStats:GameBalance.Current.EnemyStats(enemy,2,EnemyStrategy.Balanced,0));
                for (int turn = 0; turn < 15 && !battle.IsOver; turn++)
                {
                    int choice = Enumerable.Range(0, skills.Count).Where(battle.CanUseSkill)
                        .OrderByDescending(battle.PreviewSkillDamage).First();
                    battle.TryUseSkill(choice);
                }
                Assert.That(battle.Victory, Is.True, "Seed " + seed + ": " + string.Join(",", skills.Select(s => s.Id)) +
                    "; player " + battle.PlayerHp + ", enemy " + battle.EnemyHp + ", turn " + battle.TurnNumber);
            }
        }

        [Test] public void OpeningAllowanceTapersAndDoesNotWeakenEliteEncounters()
        {
            var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var ordinary=UnityEngine.Object.Instantiate(GameBalance.Current);
            try
            {
                ordinary.OpeningEnemyGraceLevels=0;
                var early=GameBalance.Current.EnemyStats(monster,2,EnemyStrategy.Balanced,0);
                var full=ordinary.EnemyStats(monster,2,EnemyStrategy.Balanced,0);
                Assert.That(early.MaxHp,Is.LessThan(full.MaxHp));Assert.That(early.Offence,Is.LessThan(full.Offence));
                foreach(var setting in new[]{(6,EnemyStrategy.Balanced,0),(2,EnemyStrategy.Balanced,1),(2,EnemyStrategy.Aggressive,0)})
                {
                    var actual=GameBalance.Current.EnemyStats(monster,setting.Item1,setting.Item2,setting.Item3);
                    var expected=ordinary.EnemyStats(monster,setting.Item1,setting.Item2,setting.Item3);
                    Assert.That(actual.MaxHp,Is.EqualTo(expected.MaxHp));Assert.That(actual.Offence,Is.EqualTo(expected.Offence));
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(ordinary);}
        }
    }
}
