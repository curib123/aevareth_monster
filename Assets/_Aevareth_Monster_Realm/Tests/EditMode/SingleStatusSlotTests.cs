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
    /// <summary>One Buff, one Debuff and one Shield per monster, each category in its own independent slot.</summary>
    public sealed class SingleStatusSlotTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<Object> _owned = new List<Object>();
        private SkillStatusController _view;
        private Image _player, _enemy;
        private CommerceCatalog _catalog;

        [SetUp] public void SetUp()
        {
            var root = new GameObject("Status fixture", typeof(RectTransform), typeof(SkillStatusController));
            _owned.Add(root); _view = root.GetComponent<SkillStatusController>();
            _player = Art(root.transform, "Player"); _enemy = Art(root.transform, "Enemy");
            _view.Configure(null, _player, _enemy);
            _catalog = CommerceCatalog.CreateDefaults();
        }

        [TearDown] public void TearDown()
        {
            foreach (var item in _owned) if (item != null) Object.DestroyImmediate(item);
            _owned.Clear(); Object.DestroyImmediate(_catalog);
        }

        private static Image Art(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 300);
            return go.GetComponent<Image>();
        }

        private BattleState Battle()
        {
            var player = Monster("player"); var enemy = Monster("enemy");
            var skills = new[] { "grass-grove-focus", "grass-root-aegis", "grass-thornbind", "grass-leaf-dart" }.Select(BattleSkills.Find).ToArray();
            player.SkillProgression = skills.Select(s => s.Id).ToArray();
            enemy.SkillProgression = new[] { "grass-leaf-dart" };
            return new BattleState(player, enemy, false, 0, 100, 100, null, new MonsterStats(100000, 20, 10, 0), skills,
                enemyStats: new MonsterStats(100000, 1, 100, 0), enemyEquipment: new[] { BattleSkills.Find("grass-leaf-dart") });
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); _owned.Add(monster);
            monster.Id = monster.DisplayName = id; monster.Element = MapElement.Grass;
            monster.MaxHp = 100000; monster.Attack = 20; monster.Defence = 10; monster.Passive = PassiveKind.None;
            return monster;
        }

        /// <summary>Installs a status that an earlier cast, item or checkpoint could have left on the monster.</summary>
        private static void Seed(BattleState battle, bool enemy, StatusKind status, int hits)
        {
            object fighter = typeof(BattleState).GetField(enemy ? "_enemy" : "_player", Private).GetValue(battle);
            ((int[])fighter.GetType().GetField("StatusTurns", Private).GetValue(fighter))[(int)status] = 1;
            ((int[])fighter.GetType().GetField("StatusHits", Private).GetValue(fighter))[(int)status] = hits;
        }

        private static bool Use(BattleState battle, ItemDefinition item) =>
            (bool)typeof(BattleState).GetMethod("TryUseItem", Private, null, new[] { typeof(ItemDefinition), typeof(int) }, null)
                .Invoke(battle, new object[] { item, 0 });

        private static int Active(BattleState b, bool enemy, params StatusKind[] kinds) =>
            kinds.Count(k => b.GetStatusHits(enemy, k) > 0 || b.GetStatusTurns(enemy, k) > 0);

        [Test] public void ANewBuffSkillReplacesTheOtherBuffAndLeavesNoModifierBehind()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2);
            Assert.That(battle.PlayerCriticalChance, Is.GreaterThan(0.1f));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.Zero);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Focus), Is.Zero);
            Assert.That(battle.PlayerCriticalChance, Is.EqualTo(0f), "The replaced buff's critical bonus is gone.");
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(3));
            Assert.That(Active(battle, false, StatusKind.Empower, StatusKind.Guard, StatusKind.Focus), Is.EqualTo(1));
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(StatusKind.Focus), Is.Zero);
        }

        [Test] public void ANewDebuffSkillReplacesTheOtherDebuffsAndTheirModifiers()
        {
            var battle = Battle();
            Seed(battle, true, StatusKind.Poison, 2); Seed(battle, true, StatusKind.Sunder, 2);
            int sunderedDefence = battle.EnemyDefence;
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.GreaterThan(0));
            Assert.That(Active(battle, true, StatusKind.Poison, StatusKind.Sunder), Is.Zero);
            Assert.That(Active(battle, true, StatusKind.Weaken, StatusKind.Poison, StatusKind.Sunder), Is.EqualTo(1));
            Assert.That(battle.StatusAfterPlayerAction(true).Hits(StatusKind.Poison), Is.Zero);
            Assert.That(battle.StatusAfterPlayerAction(true).Hits(StatusKind.Sunder), Is.Zero);
            Assert.That(battle.EnemyDefence, Is.GreaterThan(sunderedDefence), "The replaced Sunder no longer lowers defence.");
        }

        [Test] public void ABuffADebuffAndAShieldAreIndependentSlotsThatMayAllBeActive()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.GreaterThan(0), "The buff survives a shield and a debuff.");
            Assert.That(battle.PlayerShield, Is.GreaterThan(0), "The shield survives the buff and the debuff.");
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.GreaterThan(0));
        }

        [Test] public void ARecastRefreshesItsSlotInsteadOfStacking()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True); battle.Attack(false);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(2));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(3), "Refreshed to its budget, not 5.");
            Assert.That(battle.TryUseSkill(1), Is.True);
            int shield = battle.PlayerShield;
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.PlayerShield, Is.LessThanOrEqualTo(battle.PlayerMaxHp * 30 / 100), "A recast shield never stacks above one shield.");
            Assert.That(shield, Is.GreaterThan(0));
        }

        [Test] public void ItemsFollowTheSameSingleSlotRules()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Guard, 2);
            Assert.That(Use(battle, _catalog.FindItem(ItemIds.EmpowerTonic)), Is.True);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Guard), Is.Zero, "An Empower item replaces the active buff.");
            Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.GreaterThan(0));
            Assert.That(Use(battle, _catalog.FindItem(ItemIds.AegisTonic)), Is.True);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.GreaterThan(0), "A shield item keeps the buff.");
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));

            Seed(battle, true, StatusKind.Poison, 2);
            Assert.That(Use(battle, _catalog.FindItem(ItemIds.WeakeningFlask)), Is.True);
            Assert.That(battle.GetStatusTurns(true, StatusKind.Weaken), Is.GreaterThan(0));
            Assert.That(battle.GetStatusTurns(true, StatusKind.Poison), Is.Zero, "A Weaken item replaces the active debuff.");
        }

        [Test] public void BattleEndClearsEveryCategory()
        {
            var battle = Battle();
            battle.TryUseSkill(0); battle.TryUseSkill(1); battle.TryUseSkill(2);
            battle.Retreat();
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(Active(battle, false, StatusKind.Empower, StatusKind.Guard, StatusKind.Focus), Is.Zero);
            Assert.That(Active(battle, true, StatusKind.Weaken, StatusKind.Poison, StatusKind.Sunder), Is.Zero);
            _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.Zero);
        }

        [Test] public void ThePresentationRemovesTheReplacedBuffViewAtTheActivationMarker()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2);
            _view.Synchronize(battle);
            var old = _view.Find(false, StatusKind.Focus);
            Assert.That(old, Is.Not.Null);

            Assert.That(battle.TryUseSkill(0), Is.True);
            _view.PresentActivation(battle, battle.Skills[0], false);
            Assert.That(_view.Find(false, StatusKind.Focus), Is.Null, "The old buff's art is gone before the new one forms.");
            Assert.That(old.gameObject.activeSelf, Is.False);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Not.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
            _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test] public void ThePresentationRemovesTheReplacedDebuffViewOnTheReceiver()
        {
            var battle = Battle();
            Seed(battle, true, StatusKind.Poison, 2);
            _view.Synchronize(battle);
            Assert.That(_view.Find(true, StatusKind.Poison), Is.Not.Null);

            Assert.That(battle.TryUseSkill(2), Is.True);
            _view.PresentActivation(battle, battle.Skills[2], false);
            Assert.That(_view.Find(true, StatusKind.Poison), Is.Null);
            Assert.That(_view.Find(true, StatusKind.Weaken), Is.Not.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
            _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test] public void ABuffAndAShieldViewAreShownTogether()
        {
            var battle = Battle();
            _view.Synchronize(battle);
            Assert.That(battle.TryUseSkill(0), Is.True);
            _view.PresentActivation(battle, battle.Skills[0], false);
            Assert.That(battle.TryUseSkill(1), Is.True);
            _view.PresentActivation(battle, battle.Skills[1], false);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Not.Null, "The shield does not remove the buff art.");
            Assert.That(_view.Find(false, StatusKind.None), Is.Not.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(2));
        }

        [Test] public void ReplacementFadeTouchesOnlyTheSameCategoryOnTheReceiverAndNeverChangesCombat()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2); Seed(battle, true, StatusKind.Poison, 2);
            Assert.That(battle.TryUseSkill(1), Is.True);
            _view.Synchronize(battle);
            var buff = _view.Find(false, StatusKind.Focus); var debuff = _view.Find(true, StatusKind.Poison);
            var shield = _view.Find(false, StatusKind.None);
            Assert.That(buff, Is.Not.Null); Assert.That(debuff, Is.Not.Null); Assert.That(shield, Is.Not.Null);
            int turn = battle.TurnNumber, hits = battle.GetStatusHits(false, StatusKind.Focus);

            _view.BeginReplacementFade(battle.Skills[1], false, .15f, false);
            Assert.That(buff.IsReplacing, Is.False, "A shield never fades the buff.");
            Assert.That(shield.IsReplacing, Is.False, "A shield recast refreshes in place.");
            _view.BeginReplacementFade(battle.Skills[0], true, .15f, false);
            Assert.That(buff.IsReplacing, Is.False, "The opponent's cast never fades this monster's buff.");
            _view.BeginReplacementFade(battle.Skills[0], false, .15f, true);
            Assert.That(buff.IsReplacing, Is.False, "Reduced motion keeps the immediate removal.");

            _view.BeginReplacementFade(battle.Skills[0], false, .15f, false);
            Assert.That(buff.IsReplacing, Is.True, "A new buff fades the old buff.");
            Assert.That(debuff.IsReplacing, Is.False); Assert.That(shield.IsReplacing, Is.False);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(hits));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            _view.CancelReplacementFade(); Assert.That(buff.IsReplacing, Is.False);

            _view.BeginReplacementFade(battle.Skills[2], false, .15f, false);
            Assert.That(debuff.IsReplacing, Is.True, "A new debuff fades the old debuff on the enemy.");
            Assert.That(buff.IsReplacing, Is.False);
        }

        private static void BackdateFade(SkillStatusPresentation view) =>
            typeof(SkillStatusPresentation).GetField("_replaceFadeAt", Private).SetValue(view, Time.unscaledTime - 1f);

        [Test] public void AFadedReplacementIsRemovedWhenItFinishesAndLeavesNothingBehind()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2);
            _view.Synchronize(battle);
            var buff = _view.Find(false, StatusKind.Focus);
            _view.BeginReplacementFade(battle.Skills[0], false, .15f, false);
            Assert.That(buff.ReplaceFadeFinished, Is.False);
            BackdateFade(buff);
            Assert.That(buff.ReplaceFadeFinished, Is.True);
            _view.Sample(1f, false, false);
            Assert.That(buff.gameObject.activeSelf, Is.False, "A fully faded effect is removed.");
            Assert.That(buff.IsReplacing, Is.False, "The pooled view is clean for its next use.");
            Assert.That(_view.ActiveCount, Is.Zero);

            Assert.That(battle.TryUseSkill(0), Is.True);
            _view.PresentActivation(battle, battle.Skills[0], false);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Not.Null);
            Assert.That(_view.Find(false, StatusKind.Focus), Is.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test] public void AFadeThatHasJustBegunIsCutByTheActivationMarker()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2);
            _view.Synchronize(battle);
            var started = _view.Find(false, StatusKind.Focus);
            _view.BeginReplacementFade(battle.Skills[0], false, .15f, false);
            Assert.That(battle.TryUseSkill(0), Is.True);
            _view.PresentActivation(battle, battle.Skills[0], false);
            Assert.That(started.gameObject.activeSelf, Is.False);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test] public void ARejectedReplacementRestoresTheFadingEffect()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2);
            _view.Synchronize(battle);
            var buff = _view.Find(false, StatusKind.Focus);
            _view.BeginReplacementFade(battle.Skills[0], false, .15f, false);
            BackdateFade(buff);
            _view.Sample(1f, false, false);
            Assert.That(_view.ActiveCount, Is.Zero, "The fade finished before the replacing cast was rejected.");

            _view.CancelReplacementFade();
            _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Focus), Is.SameAs(buff), "Combat still holds the buff, so it returns.");
            Assert.That(buff.IsReplacing, Is.False);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }
    }
}
