using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillCardVariantTests
    {
        [Test] public void CleansingShieldHintMatchesTheTwentyPercentCombatShield()
        {
            var player = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id = "player"; enemy.Id = "enemy"; enemy.MaxHp = 10000; enemy.Attack = 1;
                var skill = BattleSkills.Find("grass-cleansing-grove");
                player.SkillProgression = new[] { skill.Id };
                enemy.SkillProgression = new[] { BattleSkills.ForElement(enemy.Element)[0].Id };
                var battle = new BattleState(player, enemy, false, 1, 1, 1, null,
                    new MonsterStats(100, 12, 20, 0), new[] { skill });
                battle.TryUseSkill(0);
                Assert.That(battle.PlayerShield + battle.LastEnemyShieldAbsorbed, Is.EqualTo(20));
                string hint = BattleSkillCardView.EffectHint(skill, 0, 100);
                Assert.That(hint, Does.Contain("20 HP (20%)"));
                Assert.That(hint, Does.Contain("Cleanse"));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }
        [Test] public void SunderHintIdentifiesDefenceInsteadOfOffence()
        {
            string hint = BattleSkillCardView.EffectHint(BattleSkills.Find("grass-eroding-roots"), 12, 100);
            Assert.That(hint, Does.Contain("Sunder"));
            Assert.That(hint, Does.Contain("defence"));
            Assert.That(hint, Does.Not.Contain("offence"));
        }
        [TestCase("grass-seed-lance", "Pierce")]
        [TestCase("grass-bramble-feast", "Drain")]
        [TestCase("grass-worldroot-rupture", "Shatter")]
        public void DamagingTacticalVariantsExplainTheirDistinctCombatTrait(string id, string trait)
        {
            Assert.That(BattleSkillCardView.EffectHint(BattleSkills.Find(id), 40, 100), Does.Contain(trait));
        }
    }
}
