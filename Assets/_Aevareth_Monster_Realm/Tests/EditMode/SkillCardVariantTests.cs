using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillCardVariantTests
    {
        [Test] public void RootAegisHintMatchesTheFortyPercentCombatShield()
        {
            var player = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id = "player"; enemy.Id = "enemy"; enemy.MaxHp = 10000; enemy.Attack = 1;
                var skill = BattleSkills.Find("grass-root-aegis");
                player.SkillProgression = new[] { skill.Id };
                enemy.SkillProgression = new[] { BattleSkills.ForElement(enemy.Element)[0].Id };
                var battle = new BattleState(player, enemy, false, 1, 15, 1, null,
                    new MonsterStats(100, 12, 20, 0), new[] { skill });
                Assert.That(battle.TryUseSkill(0), Is.True);
                Assert.That(battle.PlayerShield + battle.LastEnemyShieldAbsorbed, Is.EqualTo(40));
                string hint = BattleSkillCardView.EffectHint(skill, 0, 100);
                Assert.That(hint, Does.Contain("40 HP (40%)"));
                Assert.That(hint, Does.Contain("4 absorbed hits"));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }
        [Test] public void SunderHintIdentifiesDefenceInsteadOfOffence()
        {
            var sunder = BattleSkills.Find("terra-silt-burden");
            Assert.That(sunder.Status, Is.EqualTo(StatusKind.Sunder));
            string hint = BattleSkillCardView.EffectHint(sunder, 0, 100);
            Assert.That(hint, Does.Contain("-20% Defense").And.Contain("90% application chance"));
            Assert.That(hint, Does.Not.Contain("Offense").And.Not.Contain("0 damage"));
        }
        [TestCase("grass-seed-lance", "Pierce")]
        [TestCase("dark-moonclaw-rend", "Drain")]
        [TestCase("psychic-orbitfall-breaker", "Shatter")]
        public void DamagingTacticalVariantsExplainTheirDistinctCombatTrait(string id, string trait)
        {
            Assert.That(BattleSkillCardView.EffectHint(BattleSkills.Find(id), 40, 100), Does.Contain(trait));
        }
    }
}
