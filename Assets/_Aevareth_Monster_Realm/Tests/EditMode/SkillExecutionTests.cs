using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillExecutionTests
    {
        private static IEnumerable<TestCaseData> Skills()
        {
            foreach (var skill in BattleSkills.All) yield return new TestCaseData(skill.Id).SetName("Execute_" + skill.Id);
        }
        [TestCaseSource(nameof(Skills))]
        public void EverySkillExecutesWithItsDeclaredTargetingAndCosts(string id)
        {
            var player = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                var skill = BattleSkills.Find(id);
                player.Id = "player"; player.Element = skill.Element; player.EvolutionFront = new Sprite[5];
                player.SkillProgression = new[] { skill.Id };
                enemy.Id = "enemy"; enemy.Element = skill.Element; enemy.MaxHp = 100000; enemy.Attack = 1; enemy.CritPercent = 0;
                // Keep the opponent's reply inert for this single-skill contract. Some native support moves
                // intentionally disrupt a player's finite uses, which belongs in the dedicated effect tests.
                enemy.SkillProgression = new[] { "grass-leaf-dart" };
                var battle = new BattleState(player, enemy, false, 1, skill.UnlockLevel, 1, 5000,
                    new MonsterStats(10000, 100, 20, 0), new[] { skill });
                Assert.That(battle.TryUseSkill(0), Is.True);
                Assert.That(battle.LastPlayerSkill, Is.SameAs(skill));
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(skill.MaxUses - 1));
                bool support = !skill.DealsDamage;
                Assert.That(battle.LastPlayerDamage, support ? Is.Zero : Is.GreaterThan(0));
                if (support) Assert.That(battle.EnemyHpAfterPlayerAction, Is.EqualTo(100000));
                Assert.That(battle.CanUseSkill(0), Is.True, skill.Id + " has no cooldown; remaining uses alone gate it.");
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }
        [Test] public void ShatterBreaksTheShieldBeforeDamageAndCleansePreventsTheNextPoisonTick()
        {
            var player = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id = "player"; player.EvolutionFront = new Sprite[5];
                enemy.Id = "enemy"; enemy.MaxHp = 1000; enemy.Attack = 1; enemy.Defence = 0; enemy.CritPercent = 0;
                player.SkillProgression = new[] { "grass-root-aegis", "psychic-orbitfall-breaker", "light-sanctum-aegis" };
                enemy.SkillProgression = new[] { "grass-root-aegis" };
                var battle = new BattleState(player, enemy, false, 1, 100, 1, null,
                    new MonsterStats(100000, 200, 20, 0), new[] { BattleSkills.Find("grass-root-aegis"), BattleSkills.Find("psychic-orbitfall-breaker") });
                for (int i = 0; i < 10 && battle.EnemyIntentSkill?.Kind != SkillKind.Shield; i++) battle.Attack(false);
                Assert.That(battle.EnemyIntentSkill.Kind, Is.EqualTo(SkillKind.Shield));
                Assert.That(battle.TryUseSkill(0), Is.True);
                var shield = BattleSkills.Find("grass-root-aegis");
                Assert.That(battle.EnemyShield, Is.EqualTo(battle.EnemyMaxHp * shield.ShieldHpPercent / 100));
                Assert.That(battle.TryUseSkill(1), Is.True);
                Assert.That(battle.LastPlayerShieldAbsorbed, Is.Zero);
                Assert.That(battle.EnemyShield, Is.Zero);
                Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));

                enemy.Element = MapElement.Poison; enemy.MaxHp = 100000;
                enemy.SkillProgression = new[] { "poison-venomglass-dart" };
                var cleanse = new BattleState(player, enemy, false, 1, 50, 20, null,
                    new MonsterStats(5000, 8, 20, 0), new[] { BattleSkills.Find("light-sanctum-aegis") });
                for (int i = 0; i < 10 && cleanse.GetStatusHits(false, StatusKind.Poison) == 0; i++) cleanse.Attack(false);
                Assert.That(cleanse.GetStatusHits(false, StatusKind.Poison), Is.GreaterThan(0));
                Assert.That(cleanse.TryUseSkill(0), Is.True);
                Assert.That(cleanse.GetStatusHits(false, StatusKind.Poison), Is.Zero);
                Assert.That(cleanse.LastEnemyPoisonDamage, Is.Zero);
                Assert.That(cleanse.PlayerShield, Is.InRange(1, 1000));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }
    }
}
