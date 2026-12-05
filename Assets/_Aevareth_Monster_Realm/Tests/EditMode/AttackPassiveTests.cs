using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class AttackPassiveTests
    {
        private MonsterDefinition _player, _enemy;

        [SetUp]
        public void SetUp()
        {
            _player = ScriptableObject.CreateInstance<MonsterDefinition>();
            _enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            _player.Id = "passive-player";
            _enemy.Id = "passive-enemy";
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_player);
            Object.DestroyImmediate(_enemy);
        }

        private static BattleSkill Attack(string name, StatusKind status, string settings, int hits = 1)
        {
            string record = ModularCombatEffectTests.Fixture("proto-fixture-" + name, name, "Grass", "Ranged",
                80, 12, 1, status.ToString(), status == StatusKind.None ? 0 : 2, "\"applies\":\"None\"" + settings);
            record = record.Replace("\"hits\":1", "\"hits\":" + hits);
            return SkillPrototypeCatalog.Parse("{\"system\":\"AevarethSkillPrototypes\",\"version\":1,\"skills\":[" + record + "]}")
                .Single().Skill;
        }

        private BattleState Battle(BattleSkill[] player, BattleSkill[] enemy, int seed = 1) =>
            BattleLab.Create(_player, _enemy, seed, 20, 20, player, enemy,
                playerStats: new MonsterStats(2000, 100, 10, 0), enemyStats: new MonsterStats(2000, 100, 10, 0));

        [Test]
        public void ReplacingABuffPreservesTheDebuffAndShield()
        {
            var focus = Attack("focus", StatusKind.Focus, ",\"supportCriticalPoints\":10");
            var guard = Attack("guard", StatusKind.Guard, ",\"supportDefencePercent\":20");
            var sunder = Attack("sunder", StatusKind.Sunder, ",\"supportDefencePercent\":-15,\"shieldPierce\":25");
            var shield = BattleSkills.Find("grass-root-aegis");
            var quick = BattleSkills.Find("grass-leaf-dart");
            var battle = Battle(new[] { focus, shield, guard, quick }, new[] { sunder });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(2));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.TryUseSkill(2), Is.True);
            var status = battle.StatusAfterPlayerAction(false);
            Assert.That(status.Shield, Is.Positive);
            Assert.That(status.Hits(StatusKind.Sunder), Is.EqualTo(2));
            Assert.That(status.Hits(StatusKind.Focus), Is.Zero);
            Assert.That(status.Hits(StatusKind.Guard), Is.EqualTo(2));
            Assert.That(battle.PlayerCriticalChance, Is.Zero);
            Assert.That(battle.PlayerDefence, Is.EqualTo(10));
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.EqualTo(1));
            Assert.That(battle.TryUseSkill(3), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.Zero);
            Assert.That(battle.GetStatusHits(false, StatusKind.Sunder), Is.EqualTo(2));
        }

        [Test]
        public void ShieldBlocksTheProcWhenItAbsorbsTheWholeAttack()
        {
            var shield = BattleSkills.Find("grass-root-aegis");
            var sunder = Attack("sunder", StatusKind.Sunder, ",\"supportDefencePercent\":-20");
            var battle = Battle(new[] { shield }, new[] { sunder });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.Positive);
            Assert.That(battle.LastEnemyDamage, Is.Zero);
            Assert.That(battle.LastEnemyDebuffBlocked, Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Sunder), Is.Zero);
        }

        [Test]
        public void ThreeHitAttackRollsOnceAndKeepsItsFullNewBudget()
        {
            var attack = Attack("combo", StatusKind.Empower,
                ",\"supportOffencePercent\":20,\"applicationChancePercent\":35", hits: 3);
            var quiet = BattleSkills.Find("grass-leaf-dart");
            int procs = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var battle = Battle(new[] { attack, quiet }, new[] { quiet }, seed);
                Assert.That(battle.TryUseSkill(0), Is.True);
                Assert.That(battle.LastPlayerHits, Is.EqualTo(3));
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(11));
                int budget = battle.GetStatusHits(false, StatusKind.Empower);
                Assert.That(budget, Is.EqualTo(0).Or.EqualTo(2));
                if (budget == 2) procs++;
                Assert.That(battle.TryUseSkill(1), Is.True);
                Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(budget == 2 ? 1 : 0));
            }
            Assert.That(procs, Is.InRange(56, 84));
        }

        [Test]
        public void CatalogAndLearnsetsUseAttacksAndShieldsWithAuthoredStatIcons()
        {
            const string path = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Skills/ElementalSkillPresentations.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(path);
            Assert.That(BattleSkills.All.Count(skill => skill.HasAttackStatus), Is.GreaterThan(20));
            Assert.That(BattleSkills.All.Any(skill => skill.DealsDamage && !skill.HasAttackStatus), Is.True);
            foreach (var skill in BattleSkills.All)
            {
                Assert.That(skill.Kind, Is.EqualTo(SkillKind.Direct).Or.EqualTo(SkillKind.Ranged).Or.EqualTo(SkillKind.Shield), skill.Id);
                var prefab = catalog.Find(skill.Id);
                Assert.That(prefab, Is.Not.Null, skill.Id);
                if (skill.DealsDamage)
                    Assert.That(prefab.GetComponentInChildren<SkillStatusPresentation>(true), Is.Null, skill.Id);
            }
            foreach (var monster in ElementalLearnsetTests.LoadPublishedMonsters())
            {
                Assert.That(monster.SkillProgression, Is.Unique, monster.Id);
                Assert.That(monster.SkillProgression.All(BattleSkills.IsAvailable), Is.True, monster.Id);
            }
            Assert.That(BattleStatusHudAuthoring.HasSavedBindings(), Is.True);
            Assert.That(Resources.Load<SkillStatIcon>(SkillStatIcon.ResourcePath), Is.Not.Null);
            Assert.That(catalog.Find("fire-kiln-heart"), Is.Null);
            Assert.That(BattleSkills.Find(BattleSkills.MigrateRetiredId("fire-kiln-heart")).AppliesBuff, Is.True);
        }

        [Test]
        public void ATrainingCardKeepsThePassiveBadgeBelowItsLearningStatus()
        {
            const string path = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/AevarethCelestialSkillCard.prefab";
            var card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SkillCardPanel>(path));
            try
            {
                var skill = BattleSkills.Find("psychic-thought-siphon");
                card.Show(skill, null, skill.MaxUses, "Learned", false);
                var badge = card.GetComponentInChildren<SkillStatIcon>();
                Assert.That(badge, Is.Not.Null);
                Assert.That(badge.GetComponentInChildren<Text>().text, Does.Contain("-12 pp"));
                var state = (Text)new SerializedObject(card).FindProperty("_state").objectReferenceValue;
                Assert.That(((RectTransform)badge.transform).anchorMax.y, Is.LessThanOrEqualTo(state.rectTransform.anchorMin.y));
            }
            finally { Object.DestroyImmediate(card.gameObject); }
        }
    }
}
