using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SingleStatusSlotTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly StatusKind[] Buffs = { StatusKind.Empower, StatusKind.Guard, StatusKind.Focus };
        private static readonly StatusKind[] Debuffs = { StatusKind.Weaken, StatusKind.Poison, StatusKind.Sunder };
        private readonly List<Object> _assets = new List<Object>();
        private SkillStatusController _view;
        private CommerceCatalog _items;

        [SetUp]
        public void SetUp()
        {
            var root = new GameObject("Status fixture", typeof(RectTransform), typeof(SkillStatusController));
            _assets.Add(root);
            _view = root.GetComponent<SkillStatusController>();
            var player = new GameObject("Player", typeof(Image)).GetComponent<Image>();
            var enemy = new GameObject("Enemy", typeof(Image)).GetComponent<Image>();
            player.transform.SetParent(root.transform, false);
            enemy.transform.SetParent(root.transform, false);
            _view.Configure(null, player, enemy);
            _items = CommerceCatalog.CreateDefaults();
            _assets.Add(_items);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = id;
            monster.Element = MapElement.Grass;
            monster.SkillProgression = new[] { "grass-leaf-dart" };
            return monster;
        }

        private static BattleSkill Attack(string name, StatusKind status, string effects = "\"applies\":\"None\"")
        {
            string record = ModularCombatEffectTests.Fixture("proto-status-" + name, name, "Grass", "Ranged",
                80, 12, 1, status.ToString(), status == StatusKind.None ? 0 : 2, effects);
            return SkillPrototypeCatalog.Parse("{\"system\":\"AevarethSkillPrototypes\",\"version\":1,\"skills\":[" + record + "]}")
                .Single().Skill;
        }

        private BattleState Battle(BattleSkill[] moves, BattleSkill[] reply = null) =>
            BattleLab.Create(Monster("player"), Monster("enemy"), 1, 20, 20, moves,
                reply ?? new[] { BattleSkills.Find("grass-leaf-dart") },
                playerStats: new MonsterStats(10000, 100, 10, 0), enemyStats: new MonsterStats(10000, 10, 10, 0));

        private static object Fighter(BattleState battle, bool enemy) =>
            typeof(BattleState).GetField(enemy ? "_enemy" : "_player", Private).GetValue(battle);

        private static void Seed(BattleState battle, bool enemy, StatusKind status, int hits)
        {
            var fighter = Fighter(battle, enemy);
            ((int[])fighter.GetType().GetField("StatusTurns", Private).GetValue(fighter))[(int)status] = 1;
            ((int[])fighter.GetType().GetField("StatusHits", Private).GetValue(fighter))[(int)status] = hits;
        }

        private static void SeedShield(BattleState battle, bool enemy)
        {
            var fighter = Fighter(battle, enemy);
            fighter.GetType().GetField("Shield", Private).SetValue(fighter, 2000);
            fighter.GetType().GetField("ShieldTurns", Private).SetValue(fighter, 3);
            fighter.GetType().GetField("ShieldSkillId", Private).SetValue(fighter, "grass-root-aegis");
        }

        private bool Use(BattleState battle, string id) =>
            (bool)typeof(BattleState).GetMethod("TryUseItem", Private, null, new[] { typeof(ItemDefinition), typeof(int) }, null)
                .Invoke(battle, new object[] { _items.FindItem(id), 0 });

        private static int Active(BattleState battle, bool enemy, IEnumerable<StatusKind> group) =>
            group.Count(status => battle.GetStatusHits(enemy, status) > 0 || battle.GetStatusTurns(enemy, status) > 0);

        [Test]
        public void RecastingTheSameBuffRefreshesItsHitBudget()
        {
            var focus = Attack("focus", StatusKind.Focus);
            var battle = Battle(new[] { focus, BattleSkills.Find("grass-leaf-dart") });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(2));
            float critical = battle.PlayerCriticalChance;
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(1));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(2));
            Assert.That(battle.PlayerCriticalChance, Is.EqualTo(critical));
            Assert.That(Active(battle, false, Buffs), Is.EqualTo(1));
        }

        [Test]
        public void ANewDebuffReplacesThePriorDebuffWhileTheTargetsBuffAndShieldRemain()
        {
            var attack = Attack("weaken", StatusKind.Weaken, "\"applies\":\"None\",\"shieldPierce\":25");
            var battle = Battle(new[] { attack });
            Seed(battle, true, StatusKind.Poison, 3);
            Seed(battle, true, StatusKind.Guard, 3);
            SeedShield(battle, true);
            _view.Synchronize(battle);
            var shield = _view.Find(true, StatusKind.None);
            var guard = _view.Find(true, StatusKind.Guard);

            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.Positive);
            Assert.That(battle.LastPlayerDebuffApplied, Is.True);
            Assert.That(battle.EnemyShield, Is.Positive);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
            Assert.That(Active(battle, true, Debuffs), Is.EqualTo(1));
            _view.PresentActivation(battle, attack, enemyCaster: false);
            Assert.That(_view.Find(true, StatusKind.Poison), Is.Null);
            Assert.That(_view.Find(true, StatusKind.Weaken), Is.Not.Null);
            Assert.That(_view.Find(true, StatusKind.None), Is.SameAs(shield));
            Assert.That(_view.Find(true, StatusKind.Guard), Is.SameAs(guard));
        }

        [Test]
        public void ACompletelyBlockedAttackKeepsThePreviousDebuffAndShieldView()
        {
            var attack = Attack("sunder", StatusKind.Sunder);
            var battle = Battle(new[] { attack });
            SeedShield(battle, true);
            Seed(battle, true, StatusKind.Weaken, 3);
            _view.Synchronize(battle);
            var shield = _view.Find(true, StatusKind.None);
            var debuff = _view.Find(true, StatusKind.Weaken);
            _view.BeginReplacementFade(attack, false, .15f, false);
            Assert.That(debuff.IsReplacing, Is.False);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerDebuffBlocked, Is.True);
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            _view.PresentActivation(battle, attack, enemyCaster: false);
            Assert.That(_view.Find(true, StatusKind.None), Is.SameAs(shield));
            Assert.That(_view.Find(true, StatusKind.Weaken), Is.SameAs(debuff));
            Assert.That(_view.Find(true, StatusKind.Sunder), Is.Null);
        }

        [Test]
        public void ElementalConditionReplacesTheStatDebuffWithinTheSameCategory()
        {
            var soak = Attack("soak", StatusKind.None, "\"applies\":\"Soaked\",\"conditionTurns\":3");
            var battle = Battle(new[] { soak });
            Seed(battle, true, StatusKind.Weaken, 3);
            Seed(battle, true, StatusKind.Guard, 3);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyCondition, Is.EqualTo(ElementalCondition.Soaked));
            Assert.That(Active(battle, true, Debuffs), Is.Zero);
            Assert.That(Active(battle, true, Buffs), Is.EqualTo(1));
        }

        [Test]
        public void EmpowerAndShieldItemsKeepTheirSeparateCategories()
        {
            var battle = Battle(new[] { BattleSkills.Find("grass-leaf-dart") });
            Seed(battle, false, StatusKind.Guard, 3);
            SeedShield(battle, false);
            Assert.That(Use(battle, ItemIds.EmpowerTonic), Is.True);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Guard), Is.Zero);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.Positive);
            Assert.That(battle.PlayerShield, Is.Positive);
            battle = Battle(new[] { BattleSkills.Find("grass-leaf-dart") });
            Seed(battle, false, StatusKind.Empower, 3);
            Assert.That(Use(battle, ItemIds.AegisTonic), Is.True);
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(StatusKind.Empower), Is.Positive);
            Assert.That(battle.PlayerShield, Is.Positive);
            Seed(battle, true, StatusKind.Poison, 3);
            Seed(battle, true, StatusKind.Focus, 3);
            Assert.That(Use(battle, ItemIds.WeakeningFlask), Is.True);
            Assert.That(battle.GetStatusTurns(true, StatusKind.Poison), Is.Zero);
            Assert.That(battle.StatusAfterPlayerAction(true).Turns(StatusKind.Weaken), Is.Positive);
            Assert.That(battle.StatusAfterPlayerAction(true).Hits(StatusKind.Focus), Is.Positive);
        }

        [Test]
        public void RestoringAnOlderSnapshotKeepsOneEffectInEachCategory()
        {
            var player = Monster("player");
            var enemy = Monster("enemy");
            var stats = new MonsterStats(10000, 100, 10, 0);
            var battle = new BattleState(player, enemy, false, 7, 10, 10, playerStats: stats, enemyStats: stats);
            SeedShield(battle, false);
            Seed(battle, false, StatusKind.Empower, 3);
            Seed(battle, false, StatusKind.Focus, 2);
            Seed(battle, false, StatusKind.Weaken, 3);
            Seed(battle, true, StatusKind.Guard, 2);
            Seed(battle, true, StatusKind.Sunder, 3);
            var snapshot = typeof(BattleState).GetMethod("CaptureSnapshot", Private).Invoke(battle, null);
            var resumed = (BattleState)typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new[] { snapshot, player, enemy, (object)stats });
            Assert.That(resumed.PlayerShield, Is.EqualTo(2000));
            Assert.That(resumed.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(3));
            Assert.That(resumed.GetStatusHits(false, StatusKind.Focus), Is.Zero);
            Assert.That(resumed.GetStatusHits(false, StatusKind.Weaken), Is.EqualTo(3));
            Assert.That(resumed.GetStatusHits(true, StatusKind.Guard), Is.EqualTo(2));
            Assert.That(resumed.GetStatusHits(true, StatusKind.Sunder), Is.EqualTo(3));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReplacingAShieldFadesOnlyThatFightersPreviousShield(bool enemyCaster)
        {
            var shield = BattleSkills.Find("glass-clearvault-ward");
            var battle = Battle(new[] { shield }, new[] { shield });
            SeedShield(battle, false);
            SeedShield(battle, true);
            Seed(battle, false, StatusKind.Focus, 2);
            Seed(battle, true, StatusKind.Weaken, 2);
            _view.Synchronize(battle);
            var replacing = _view.Find(enemyCaster, StatusKind.None);
            var other = _view.Find(!enemyCaster, StatusKind.None);
            _view.BeginReplacementFade(shield, enemyCaster, .15f, true);
            Assert.That(replacing.IsReplacing, Is.False);
            _view.BeginReplacementFade(shield, enemyCaster, .15f, false);
            Assert.That(replacing.IsReplacing, Is.True);
            Assert.That(other.IsReplacing, Is.False);
            Assert.That(_view.Find(false, StatusKind.Focus).IsReplacing, Is.False);
            Assert.That(_view.Find(true, StatusKind.Weaken).IsReplacing, Is.False);
            Assert.That(battle.TurnNumber, Is.Zero);
            _view.CancelReplacementFade();
            Assert.That(replacing.IsReplacing, Is.False);
            Assert.That(_view.Find(enemyCaster, StatusKind.None), Is.SameAs(replacing));
        }

        [Test]
        public void RetreatClearsBothFightersAndEveryEffectCategoryFromPresentation()
        {
            var battle = Battle(new[] { BattleSkills.Find("grass-leaf-dart") });
            foreach (bool enemy in new[] { false, true })
            {
                Seed(battle, enemy, StatusKind.Focus, 2);
                Seed(battle, enemy, StatusKind.Weaken, 3);
                SeedShield(battle, enemy);
            }
            _view.Synchronize(battle);
            Assert.That(_view.ActiveCount, Is.EqualTo(6));
            battle.Retreat();
            _view.Synchronize(battle);
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.EnemyShield, Is.Zero);
            Assert.That(Active(battle, false, Buffs.Concat(Debuffs)), Is.Zero);
            Assert.That(Active(battle, true, Buffs.Concat(Debuffs)), Is.Zero);
            Assert.That(_view.ActiveCount, Is.Zero);
        }
    }
}
