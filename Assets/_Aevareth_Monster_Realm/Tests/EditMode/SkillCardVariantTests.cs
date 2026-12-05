using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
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
        [Test] public void SunderAttackCardShowsDefenceIconWithDownArrowAndActualEffectValues()
        {
            const string path = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/AevarethCelestialSkillCard.prefab";
            var panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SkillCardPanel>(path));
            try
            {
                var skill = BattleSkills.Find("metal-anneal-crack");
                Assert.That(skill, Is.Not.Null);
                Assert.That(skill.DealsDamage && skill.AppliesDebuff, Is.True);
                Assert.That(skill.Status, Is.EqualTo(StatusKind.Sunder));
                panel.Show(skill, null, skill.MaxUses, "Learned", false);
                var effect = panel.GetComponentInChildren<SkillStatIcon>();
                Assert.That(effect, Is.Not.Null);
                var stat = effect.transform.Find("Stat").GetComponent<Image>();
                var arrow = effect.transform.Find("Direction").GetComponent<Image>();
                Assert.That(stat.sprite.name, Is.EqualTo("stat_defense"));
                Assert.That(arrow.sprite, Is.Not.Null);
                Assert.That(arrow.rectTransform.localEulerAngles.z, Is.EqualTo(270f).Within(.1f));
                Assert.That(effect.GetComponentInChildren<Text>().text,
                    Does.Contain("-20%").And.Contain("65%").And.Contain(skill.DurationHits + " hits"));
            }
            finally { Object.DestroyImmediate(panel.gameObject); }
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
