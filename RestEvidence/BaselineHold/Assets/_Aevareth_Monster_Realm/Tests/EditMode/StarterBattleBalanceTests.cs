using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class StarterBattleBalanceTests
    {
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
                    null, SkillLearning.Seed(seed, enemy.Id));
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
    }
}
