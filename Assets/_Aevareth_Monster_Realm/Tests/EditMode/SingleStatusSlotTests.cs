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
    /// <summary>
    /// One active Buff, Debuff or Shield per monster, whichever side applied it. The newest successfully applied effect
    /// replaces the previous one (its modifiers, protection and remaining duration end first); a debuff whose hit the
    /// shield absorbs completely is blocked and leaves that shield in place. Combat and presentation follow the same rule.
    /// </summary>
    public sealed class SingleStatusSlotTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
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

        private static BattleSkill Skill(string id) => BattleSkills.Find(id);
        private static BattleSkill Empower => Skill("fire-kiln-heart");
        private static BattleSkill Aegis => Skill("grass-root-aegis");    // Shield
        private static BattleSkill Thorns => Skill("grass-thornbind");    // Debuff: Weaken, with a 75% hit

        private BattleState Battle(params string[] enemySkills) => Battle(20, enemySkills);

        private BattleState Battle(int playerOffence, params string[] enemySkills)
        {
            var player = Monster("player"); var enemy = Monster("enemy");
            var skills = new[] { Empower, Aegis, Thorns, Skill("grass-leaf-dart") };
            player.SkillProgression = skills.Select(s => s.Id).ToArray();
            var equipment = (enemySkills.Length > 0 ? enemySkills : new[] { "grass-leaf-dart" }).Select(BattleSkills.Find).ToArray();
            enemy.SkillProgression = equipment.Select(s => s.Id).ToArray();
            return new BattleState(player, enemy, false, 0, 100, 100, null, new MonsterStats(100000, playerOffence, 10, 0), skills,
                enemyStats: new MonsterStats(100000, 1, 100, 0), enemyEquipment: equipment);
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); _owned.Add(monster);
            monster.Id = monster.DisplayName = id; monster.Element = MapElement.Grass;
            monster.MaxHp = 100000; monster.Attack = 20; monster.Defence = 10; monster.Passive = PassiveKind.None;
            return monster;
        }

        private static object Fighter(BattleState battle, bool enemy) => typeof(BattleState).GetField(enemy ? "_enemy" : "_player", Private).GetValue(battle);

        /// <summary>Installs a status that an earlier cast, item or checkpoint could have left on the monster.</summary>
        private static void Seed(BattleState battle, bool enemy, StatusKind status, int hits)
        {
            object fighter = Fighter(battle, enemy);
            ((int[])fighter.GetType().GetField("StatusTurns", Private).GetValue(fighter))[(int)status] = 1;
            ((int[])fighter.GetType().GetField("StatusHits", Private).GetValue(fighter))[(int)status] = hits;
        }

        private static void SeedShield(BattleState battle, bool enemy, int amount, int turns = 3)
        {
            object fighter = Fighter(battle, enemy);
            fighter.GetType().GetField("Shield", Private).SetValue(fighter, amount);
            fighter.GetType().GetField("ShieldTurns", Private).SetValue(fighter, turns);
            fighter.GetType().GetField("ShieldHits", Private).SetValue(fighter, 0);
        }

        /// <summary>The opponent's own move, resolved through the same combat owner as the player's.</summary>
        private static void OpponentUses(BattleState battle, BattleSkill skill) =>
            typeof(BattleState).GetMethod("ResolveMove", Private).Invoke(battle, new[] { Fighter(battle, true), Fighter(battle, false), skill, (object)false });

        private static bool Use(BattleState battle, ItemDefinition item) =>
            (bool)typeof(BattleState).GetMethod("TryUseItem", Private, null, new[] { typeof(ItemDefinition), typeof(int) }, null)
                .Invoke(battle, new object[] { item, 0 });

        private static readonly StatusKind[] Statuses = { StatusKind.Empower, StatusKind.Guard, StatusKind.Focus, StatusKind.Weaken, StatusKind.Poison, StatusKind.Sunder };

        private static int Active(BattleState b, bool enemy, params StatusKind[] kinds) =>
            kinds.Count(k => b.GetStatusHits(enemy, k) > 0 || b.GetStatusTurns(enemy, k) > 0);

        /// <summary>Every active effect on one monster: shield, buffs, debuffs and an elemental condition.</summary>
        private static int Effects(BattleState b, bool enemy) =>
            Active(b, enemy, Statuses) + ((enemy ? b.EnemyShield : b.PlayerShield) > 0 ? 1 : 0) +
            ((enemy ? b.EnemyCondition : b.PlayerCondition) != ElementalCondition.None ? 1 : 0);

        // ------------------------------------------------------------------ same type

        [Test] public void ANewBuffSkillReplacesTheOtherBuffAndLeavesNoModifierBehind()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2);
            Assert.That(battle.PlayerCriticalChance, Is.GreaterThan(0.1f));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.Zero);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Focus), Is.Zero);
            Assert.That(battle.PlayerCriticalChance, Is.EqualTo(0f), "The replaced buff's critical bonus is gone.");
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(Empower.DurationHits));
            Assert.That(Effects(battle, false), Is.EqualTo(1));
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
            Assert.That(Effects(battle, true), Is.EqualTo(1));
            Assert.That(battle.StatusAfterPlayerAction(true).Hits(StatusKind.Poison), Is.Zero);
            Assert.That(battle.StatusAfterPlayerAction(true).Hits(StatusKind.Sunder), Is.Zero);
            Assert.That(battle.EnemyDefence, Is.GreaterThan(sunderedDefence), "The replaced Sunder no longer lowers defence.");
        }

        [Test] public void ARecastRefreshesItsEffectInsteadOfStacking()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True); battle.Attack(false);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(Empower.DurationHits - 1));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(Empower.DurationHits));
            Assert.That(battle.TryUseSkill(1), Is.True);
            int shield = battle.PlayerShield;
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.PlayerShield, Is.LessThanOrEqualTo(battle.PlayerMaxHp * Aegis.ShieldHpPercent / 100),
                "A recast shield never stacks above one shield.");
            Assert.That(shield, Is.GreaterThan(0));
            Assert.That(Effects(battle, false), Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ the six cross-type replacements

        [Test] public void AShieldReplacesTheBuffAndItsModifier()
        {
            var battle = Battle();
            int plainDefence = battle.PlayerDefence;
            Seed(battle, false, StatusKind.Guard, 3);
            Assert.That(battle.PlayerDefence, Is.GreaterThan(plainDefence));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            Assert.That(Active(battle, false, Statuses), Is.Zero, "Buff to Shield: the buff is removed.");
            Assert.That(battle.PlayerDefence, Is.EqualTo(plainDefence), "Its defence bonus is gone with it.");
            Assert.That(Effects(battle, false), Is.EqualTo(1));
        }

        [Test] public void ABuffReplacesTheShieldAndItsProtection()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.PlayerShield, Is.Zero, "Shield to Buff: the shield is removed.");
            Assert.That(battle.PlayerShieldTurns, Is.Zero); Assert.That(battle.PlayerShieldHits, Is.Zero);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.GreaterThan(0));
            Assert.That(Effects(battle, false), Is.EqualTo(1));
            battle.Attack(false);
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.Zero, "Only the active buff influences combat; nothing is absorbed.");
        }

        [Test] public void ASuccessfulDebuffReplacesTheTargetsBuff()
        {
            var battle = Battle();
            Seed(battle, true, StatusKind.Guard, 3);
            int guardedDefence = battle.EnemyDefence;
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(Active(battle, true, StatusKind.Empower, StatusKind.Guard, StatusKind.Focus), Is.Zero, "Buff to Debuff: the buff is removed.");
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.GreaterThan(0));
            Assert.That(battle.EnemyDefence, Is.LessThan(guardedDefence), "The removed Guard no longer raises defence.");
            Assert.That(Effects(battle, true), Is.EqualTo(1));
        }

        [Test] public void ABuffReplacesTheMonstersDebuff()
        {
            var battle = Battle(400);
            int plain = battle.PreviewSkillDamage(3);
            Seed(battle, false, StatusKind.Weaken, 3);
            Assert.That(battle.PreviewSkillDamage(3), Is.LessThan(plain), "Fixture: Weaken lowers the player's offence.");
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(Active(battle, false, StatusKind.Weaken, StatusKind.Poison, StatusKind.Sunder), Is.Zero, "Debuff to Buff: the debuff is removed.");
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(Empower.DurationHits), "The new buff receives its own full budget.");
            Assert.That(battle.PreviewSkillDamage(3), Is.GreaterThan(plain), "Only Empower now modifies offence; Weaken's penalty is gone.");
            Assert.That(Effects(battle, false), Is.EqualTo(1));
        }

        [Test] public void ADebuffThatBreaksThroughTheShieldReplacesIt()
        {
            var battle = Battle(600);
            SeedShield(battle, true, 40);
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.LastPlayerShieldAbsorbed, Is.EqualTo(40)); Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(battle.EnemyShield, Is.Zero, "Shield to Debuff: the debuff that got through ends the shield.");
            Assert.That(battle.EnemyShieldTurns, Is.Zero); Assert.That(battle.EnemyShieldHits, Is.Zero);
            Assert.That(battle.StatusAfterPlayerAction(true).Hits(StatusKind.Weaken), Is.EqualTo(BattleSkills.Find("grass-thornbind").DurationHits),
                "The debuff starts with a full, fresh budget (the opponent's own attack then spends one, as usual).");
            Assert.That(battle.StatusAfterPlayerAction(true).Shield, Is.Zero);
            Assert.That(Effects(battle, true), Is.EqualTo(1));
        }

        [Test] public void AnIntactShieldBlocksDebuffsThatCannotGetThroughIt()
        {
            var battle = Battle();
            SeedShield(battle, true, 5000);
            var flask = _catalog.FindItem(ItemIds.WeakeningFlask);
            Assert.That(battle.ItemUseError(flask, 0), Does.Contain("shield"), "A Weaken item cannot strip an intact shield, so it is not wasted.");
            Assert.That(Use(battle, flask), Is.False);
            Assert.That(battle.EnemyShield, Is.EqualTo(5000));
            Assert.That(battle.GetStatusTurns(true, StatusKind.Weaken), Is.Zero);
            Assert.That(Effects(battle, true), Is.EqualTo(1));
        }

        [Test] public void ADebuffWhoseHitTheShieldAbsorbsIsBlockedAndTheShieldStays()
        {
            var battle = Battle();
            SeedShield(battle, true, 90000);
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.Zero); Assert.That(battle.LastPlayerShieldAbsorbed, Is.GreaterThan(0));
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken) + battle.GetStatusTurns(true, StatusKind.Weaken), Is.Zero, "The blocked debuff applies nothing.");
            Assert.That(battle.EnemyShield, Is.EqualTo(90000 - battle.LastPlayerShieldAbsorbed), "The shield keeps protecting, minus what it absorbed.");
            Assert.That(battle.LastMessage, Does.Contain("blocked"));
            Assert.That(Effects(battle, true), Is.EqualTo(1));
        }

        [Test] public void AShieldReplacesTheMonstersDebuff()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Sunder, 3);
            int sundered = battle.PlayerDefence;
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(Active(battle, false, StatusKind.Weaken, StatusKind.Poison, StatusKind.Sunder), Is.Zero, "Debuff to Shield: the debuff is removed.");
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            Assert.That(battle.PlayerDefence, Is.GreaterThan(sundered));
            Assert.That(Effects(battle, false), Is.EqualTo(1));
        }

        [Test] public void TheOpponentFollowsTheSameRules()
        {
            var battle = Battle();
            SeedShield(battle, true, 4000);
            OpponentUses(battle, Empower);
            Assert.That(battle.EnemyShield, Is.Zero, "The opponent's own buff replaces its shield.");
            Assert.That(battle.GetStatusHits(true, StatusKind.Empower), Is.GreaterThan(0));
            OpponentUses(battle, Aegis);
            Assert.That(Active(battle, true, Statuses), Is.Zero, "Its shield replaces its buff.");
            Assert.That(battle.EnemyShield, Is.GreaterThan(0));

            Seed(battle, false, StatusKind.Empower, 3);
            OpponentUses(battle, Thorns);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.Zero, "The opponent's debuff replaces the player's buff.");
            Assert.That(battle.GetStatusHits(false, StatusKind.Weaken), Is.GreaterThan(0));
            Assert.That(Effects(battle, false), Is.EqualTo(1)); Assert.That(Effects(battle, true), Is.EqualTo(1));
        }

        [Test] public void AMonsterNeverHoldsMoreThanOneEffectThroughAMixedSequence()
        {
            var battle = Battle();
            var sequence = new[] { 0, 1, 2, 0, 2, 1, 1, 0, 3, 2 };
            foreach (int slot in sequence)
            {
                Assert.That(battle.TryUseSkill(slot), Is.True, battle.LastMessage);
                Assert.That(Effects(battle, false), Is.LessThanOrEqualTo(1), "Player after slot " + slot);
                Assert.That(Effects(battle, true), Is.LessThanOrEqualTo(1), "Opponent after slot " + slot);
            }
        }

        // ------------------------------------------------------------------ items, conditions, battle end

        [Test] public void ItemsFollowTheSameOneEffectRule()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Guard, 2);
            Assert.That(Use(battle, _catalog.FindItem(ItemIds.EmpowerTonic)), Is.True);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Guard), Is.Zero, "An Empower item replaces the active buff.");
            Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.GreaterThan(0));
            Assert.That(Use(battle, _catalog.FindItem(ItemIds.AegisTonic)), Is.True);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.Zero, "A shield item replaces the buff.");
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            Assert.That(Effects(battle, false), Is.EqualTo(1));

            Seed(battle, true, StatusKind.Poison, 2);
            Assert.That(Use(battle, _catalog.FindItem(ItemIds.WeakeningFlask)), Is.True);
            Assert.That(battle.GetStatusTurns(true, StatusKind.Weaken), Is.GreaterThan(0));
            Assert.That(battle.GetStatusTurns(true, StatusKind.Poison), Is.Zero, "A Weaken item replaces the active debuff.");
            Assert.That(Effects(battle, true), Is.EqualTo(1));
        }

        [Test] public void ElementalConditionsAreDebuffsUnderTheSameRule()
        {
            string soak = ModularCombatEffectTests.Fixture("proto-fixture-soak", "Soak", "Water", "Debuff", 0, 4, 1, "None", 0,
                "\"applies\":\"Soaked\",\"conditionTurns\":3");
            string burn = ModularCombatEffectTests.Fixture("proto-fixture-burn", "Burn", "Fire", "Ranged", 90, 4, 1, "None", 0,
                "\"applies\":\"Burn\",\"conditionTurns\":3");
            var moves = SkillPrototypeCatalog.Parse("{\"system\":\"AevarethSkillPrototypes\",\"version\":1,\"skills\":[" + soak + "," + burn + "]}")
                .ToDictionary(prototype => prototype.Record.name, prototype => prototype.Skill);
            var lab = BattleLab.Create(Monster("hero"), Monster("foe"), 11, 20, 20,
                new[] { moves["Soak"], moves["Burn"], Empower, Aegis }, new[] { Skill("grass-leaf-dart") });
            Seed(lab, true, StatusKind.Guard, 3);
            Assert.That(lab.TryUseSkill(0), Is.True, lab.LastMessage);
            Assert.That(lab.EnemyCondition, Is.EqualTo(ElementalCondition.Soaked));
            Assert.That(Active(lab, true, Statuses), Is.Zero, "A condition replaces the target's buff.");
            Assert.That(Effects(lab, true), Is.EqualTo(1));

            SeedShield(lab, true, 90000);
            Assert.That(Effects(lab, true), Is.EqualTo(2), "Fixture: a shield seeded beside the condition.");
            Assert.That(lab.TryUseSkill(1), Is.True, lab.LastMessage);
            Assert.That(lab.LastPlayerDamage, Is.Zero);
            Assert.That(lab.EnemyCondition, Is.Not.EqualTo(ElementalCondition.Burn), "A fully absorbed Burn is blocked.");
            Assert.That(lab.EnemyShield, Is.GreaterThan(0));
            int shield = lab.EnemyShield;
            Assert.That(lab.TryUseSkill(0), Is.True, lab.LastMessage);
            Assert.That(lab.EnemyShield, Is.EqualTo(shield), "A condition without a hit cannot get past an intact shield.");
            Assert.That(lab.LastMessage, Does.Contain("blocked"));

            Assert.That(lab.TryUseSkill(2), Is.True, lab.LastMessage);
            Assert.That(lab.PlayerCondition, Is.EqualTo(ElementalCondition.None));
            Assert.That(Effects(lab, false), Is.EqualTo(1));
        }

        [Test] public void BattleEndClearsEveryEffect()
        {
            var battle = Battle();
            battle.TryUseSkill(0); battle.TryUseSkill(1); battle.TryUseSkill(2);
            battle.Retreat();
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(Effects(battle, false), Is.Zero);
            Assert.That(Effects(battle, true), Is.Zero);
            _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.Zero);
        }

        [Test] public void ASavedBattleFromBeforeTheRuleResumesWithOneEffect()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Empower, 3); Seed(battle, false, StatusKind.Weaken, 3); SeedShield(battle, false, 2000);
            Seed(battle, true, StatusKind.Focus, 3); Seed(battle, true, StatusKind.Sunder, 3);
            var snapshot = typeof(BattleState).GetMethod("CaptureSnapshot", Private).Invoke(battle, null);
            var restore = typeof(BattleState).GetMethod("RestoreSnapshot", PrivateStatic);
            var player = Monster("player"); var enemy = Monster("enemy");
            player.SkillProgression = battle.Skills.Select(s => s.Id).ToArray(); enemy.SkillProgression = new[] { "grass-leaf-dart" };
            var resumed = (BattleState)restore.Invoke(null, new[] { snapshot, player, enemy, (object)new MonsterStats(100000, 20, 10, 0) });
            Assert.That(Effects(resumed, false), Is.EqualTo(1));
            Assert.That(resumed.PlayerShield, Is.EqualTo(2000), "The shield is kept first.");
            Assert.That(Effects(resumed, true), Is.EqualTo(1));
            Assert.That(resumed.GetStatusHits(true, StatusKind.Focus), Is.EqualTo(3), "Without a shield, the buff is kept.");
        }

        // ------------------------------------------------------------------ opponent tactics

        [Test] public void TheOpponentNeverTradesItsActiveShieldForABuff()
        {
            var battle = Battle(Empower.Id, "grass-leaf-dart");
            var plan = typeof(BattleState).GetMethod("PlanEnemyIntent", Private);
            typeof(BattleState).GetProperty(nameof(BattleState.TurnNumber)).SetValue(battle, 1);
            plan.Invoke(battle, null);
            Assert.That(battle.EnemyIntentSkill, Is.SameAs(Empower), "Fixture: without a shield the opponent buffs on this beat.");
            SeedShield(battle, true, 3000);
            plan.Invoke(battle, null);
            Assert.That(battle.EnemyIntentSkill, Is.Not.SameAs(Empower), "Its buff would replace its own shield.");
            typeof(BattleState).GetProperty(nameof(BattleState.DifficultyTier)).SetValue(battle, 3);
            plan.Invoke(battle, null);
            Assert.That(battle.EnemyIntentSkill, Is.Not.SameAs(Empower), "Tiered tactics keep the shield too.");
        }

        // ------------------------------------------------------------------ presentation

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

        [Test] public void AShieldViewReplacesTheBuffViewAndABuffViewReplacesTheShield()
        {
            var battle = Battle();
            _view.Synchronize(battle);
            Assert.That(battle.TryUseSkill(0), Is.True);
            _view.PresentActivation(battle, battle.Skills[0], false);
            Assert.That(battle.TryUseSkill(1), Is.True);
            _view.PresentActivation(battle, battle.Skills[1], false);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Null, "The shield removes the buff art.");
            Assert.That(_view.Find(false, StatusKind.None), Is.Not.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
            Assert.That(battle.TryUseSkill(0), Is.True);
            _view.PresentActivation(battle, battle.Skills[0], false);
            Assert.That(_view.Find(false, StatusKind.None), Is.Null, "The buff removes the shield art.");
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Not.Null);
            _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test] public void ABlockedDebuffLeavesTheShieldViewInPlace()
        {
            var battle = Battle();
            SeedShield(battle, true, 90000);
            _view.Synchronize(battle);
            var shield = _view.Find(true, StatusKind.None);
            Assert.That(shield, Is.Not.Null);
            _view.BeginReplacementFade(battle.Skills[2], false, .15f, false);
            Assert.That(shield.IsReplacing, Is.False, "A debuff that may still be blocked never pre-fades the shield.");
            Assert.That(battle.TryUseSkill(2), Is.True);
            _view.PresentActivation(battle, battle.Skills[2], false);
            Assert.That(_view.Find(true, StatusKind.None), Is.SameAs(shield), "The blocked debuff leaves the shield's own art.");
            Assert.That(_view.HudRole(true), Is.EqualTo(SkillRole.Shield), "The HP panel must not advertise a blocked debuff.");
            Assert.That(_view.Find(true, StatusKind.Weaken), Is.Null);
            _view.Synchronize(battle);
            Assert.That(_view.Find(true, StatusKind.None), Is.SameAs(shield));
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test] public void ReplacementFadeTouchesTheReceiversCurrentEffectAndNeverChangesCombat()
        {
            var battle = Battle();
            Seed(battle, false, StatusKind.Focus, 2); Seed(battle, true, StatusKind.Poison, 2);
            _view.Synchronize(battle);
            var buff = _view.Find(false, StatusKind.Focus); var debuff = _view.Find(true, StatusKind.Poison);
            Assert.That(buff, Is.Not.Null); Assert.That(debuff, Is.Not.Null);
            int turn = battle.TurnNumber, hits = battle.GetStatusHits(false, StatusKind.Focus);

            _view.BeginReplacementFade(battle.Skills[1], false, .15f, true);
            Assert.That(buff.IsReplacing, Is.False, "Reduced motion keeps the immediate removal.");
            _view.BeginReplacementFade(battle.Skills[1], false, .15f, false);
            Assert.That(buff.IsReplacing, Is.True, "A shield fades the buff it replaces.");
            Assert.That(debuff.IsReplacing, Is.False, "The other monster's effect is untouched.");
            _view.CancelReplacementFade(); Assert.That(buff.IsReplacing, Is.False);

            _view.BeginReplacementFade(battle.Skills[0], true, .15f, false);
            Assert.That(debuff.IsReplacing, Is.True, "The opponent's buff replaces its own debuff.");
            Assert.That(buff.IsReplacing, Is.False);
            _view.CancelReplacementFade();

            _view.BeginReplacementFade(battle.Skills[2], false, .15f, false);
            Assert.That(debuff.IsReplacing, Is.True, "A new debuff fades the old debuff on the receiver.");
            Assert.That(buff.IsReplacing, Is.False);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(hits));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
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
