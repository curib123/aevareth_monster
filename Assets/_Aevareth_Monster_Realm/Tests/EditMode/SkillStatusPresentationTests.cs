using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillStatusPresentationTests
    {
        private readonly List<Object> _owned = new List<Object>();
        private SkillStatusController _view;
        private Image _player, _enemy;

        [SetUp]
        public void SetUp()
        {
            var root = new GameObject("Status fixture", typeof(RectTransform), typeof(SkillStatusController));
            _owned.Add(root); _view = root.GetComponent<SkillStatusController>();
            _player = Art(root.transform, "Player"); _enemy = Art(root.transform, "Enemy");
            _view.Configure(null, _player, _enemy);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _owned) if (item != null) Object.DestroyImmediate(item);
            _owned.Clear();
        }

        [Test]
        public void BuffReflectsRealTurnsAndExpiresWithoutPresentationAdvancingCombat()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2);
            int hp = battle.PlayerHp, turn = battle.TurnNumber, uses = battle.GetSkillUses(2);
            _view.Synchronize(battle);
            var marker = _view.Find(false, StatusKind.Empower);
            Assert.That(marker, Is.Not.Null);
            Assert.That(marker.RemainingTurns, Is.EqualTo(battle.Skills[2].DurationTurns - 1),
                "The cast turn already decays one real turn; original and variant durations differ.");
            Assert.That(marker.RemainingTurns, Is.EqualTo(battle.GetStatusTurns(false, StatusKind.Empower)));
            Assert.That(marker.SourceSkillId, Is.EqualTo(battle.LastPlayerSkill.Id));
            _view.Synchronize(battle); _view.Sample(1000f, true, true);
            Assert.That(battle.PlayerHp, Is.EqualTo(hp)); Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(battle.GetSkillUses(2), Is.EqualTo(uses));
            int remaining = marker.RemainingTurns;
            for (int expected = remaining - 1; expected >= 0; expected--)
            {
                battle.Attack(false); _view.Synchronize(battle);
                Assert.That(battle.IsOver, Is.False);
                Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.EqualTo(expected));
                if (expected > 0)
                    Assert.That(_view.Find(false, StatusKind.Empower).RemainingTurns, Is.EqualTo(expected));
            }
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Null);
        }

        [Test]
        public void ShieldShowsAbsorbableHpAndTurnsThenClearsOnBreakOrExpiry()
        {
            BattleState battle = Battle(); battle.TryUseSkill(3); _view.Synchronize(battle);
            var shield = _view.Find(false, StatusKind.None);
            Assert.That(shield, Is.Not.Null);
            Assert.That(shield.ShieldHp, Is.EqualTo(battle.PlayerShield));
            Assert.That(shield.RemainingTurns, Is.EqualTo(battle.PlayerShieldTurns));
            Assert.That(shield.RemainingTurns, Is.EqualTo(battle.Skills[3].DurationTurns - 1));
            Assert.That(shield.CounterText, Does.Contain("HP"));
            int remaining = shield.RemainingTurns;
            for (int expected = remaining - 1; expected >= 0; expected--)
            {
                battle.Attack(false); _view.Synchronize(battle);
                Assert.That(battle.IsOver, Is.False);
                Assert.That(battle.PlayerShieldTurns, Is.EqualTo(expected));
                if (expected > 0)
                {
                    Assert.That(_view.Find(false, StatusKind.None).RemainingTurns, Is.EqualTo(expected));
                    Assert.That(_view.Find(false, StatusKind.None).ShieldHp, Is.EqualTo(battle.PlayerShield));
                    Assert.That(battle.PlayerShield, Is.GreaterThan(0), "This fixture verifies expiry rather than shield consumption.");
                }
            }
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(_view.Find(false, StatusKind.None), Is.Null);
        }

        [Test]
        public void OpposingCasterDebuffUsesReceiverSlotAndOriginalSkillIdentity()
        {
            BattleSkill debuff = BattleSkills.NativeLearnset(MapElement.Poison)[4];
            BattleState battle = Battle(enemySkill: debuff);
            battle.Attack(false); battle.Attack(false); battle.Attack(false); _view.Synchronize(battle);
            Assert.That(battle.LastEnemySkill, Is.SameAs(debuff));
            var marker = _view.Find(false, StatusKind.Poison);
            Assert.That(marker, Is.Not.Null);
            Assert.That(marker.SourceSkillId, Is.EqualTo(debuff.Id));
            Assert.That(marker.RemainingTurns, Is.EqualTo(battle.GetStatusTurns(false, StatusKind.Poison)));
            Assert.That(_view.Find(true, StatusKind.Poison), Is.Null);
        }

        [Test]
        public void InstantDrainHealingDoesNotInventAStatusAndBattleReplacementClearsOldViews()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2); _view.Synchronize(battle);
            Assert.That(_view.ActiveCount, Is.GreaterThan(0));
            BattleSkill drain = BattleSkills.NativeLearnset(MapElement.Grass)[7];
            BattleState replacement = Battle(playerSkill: drain, currentHp: 500); replacement.TryUseSkill(0);
            _view.Synchronize(replacement);
            Assert.That(replacement.LastPlayerHealing, Is.GreaterThan(0));
            Assert.That(_view.ActiveCount, Is.Zero);
            Assert.That(SkillStatusPresentation.Supports(drain), Is.False);
        }

        [Test]
        public void CleanseRemovesDebuffMarkerAndRetainsOnlyItsActualShield()
        {
            BattleSkill cleanse = BattleSkills.NativeLearnset(MapElement.Grass)[9];
            BattleSkill poison = BattleSkills.NativeLearnset(MapElement.Poison)[4];
            BattleState battle = Battle(playerSkill: cleanse, enemySkill: poison);
            battle.Attack(false); battle.Attack(false); battle.Attack(false); _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Poison), Is.Not.Null);
            battle.TryUseSkill(0); _view.Synchronize(battle);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Poison), Is.Zero);
            Assert.That(_view.Find(false, StatusKind.Poison), Is.Null);
            Assert.That(_view.Find(false, StatusKind.None).ShieldHp, Is.EqualTo(battle.PlayerShield));
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void ShieldConsumedWithinTheResolvedTurnCannotLeaveAFakeAura()
        {
            BattleState battle = Battle(enemyOffence: 1000);
            battle.TryUseSkill(3); _view.Synchronize(battle);
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(_view.Find(false, StatusKind.None), Is.Null);
        }

        [Test]
        public void SimultaneousPlayerAndEnemyBuffsKeepSeparateSourceAndTurnValues()
        {
            BattleSkill enemyBuff = BattleSkills.ForElement(MapElement.Water)[2];
            BattleState battle = Battle(enemySkill: enemyBuff);
            battle.Attack(false);
            battle.TryUseSkill(2); _view.Synchronize(battle);
            Assert.That(battle.LastEnemySkill, Is.SameAs(enemyBuff));
            Assert.That(_view.Find(false, StatusKind.Empower).SourceSkillId, Is.EqualTo(battle.LastPlayerSkill.Id));
            Assert.That(_view.Find(true, StatusKind.Focus).SourceSkillId, Is.EqualTo(enemyBuff.Id));
            Assert.That(_view.Find(true, StatusKind.Focus).RemainingTurns, Is.EqualTo(battle.GetStatusTurns(true, StatusKind.Focus)));
        }

        [Test]
        public void ReducedPresentationKeepsCountersAndBattleEndClearsEveryMarker()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2); _view.Synchronize(battle);
            var marker = _view.Find(false, StatusKind.Empower); string before = marker.CounterText;
            _view.Sample(100, true, true); Assert.That(marker.CounterText, Is.EqualTo(before));
            battle.Retreat(); _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.Zero);
        }

        [Test]
        public void DisabledSynchronizationAndRepeatedRefreshReuseTheBoundedPool()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2); _view.Synchronize(battle);
            var first = _view.Find(false, StatusKind.Empower);
            for (int i = 0; i < 20; i++) _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.SameAs(first));
            Assert.That(_view.PooledCount, Is.LessThanOrEqualTo(14));
            // Non-ExecuteAlways lifecycle events require PlayMode; the native Battle tests
            // verify actual OnDisable. Here verify the disabled synchronization boundary.
            _view.enabled = false; _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.Zero);
            _view.enabled = true; _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.SameAs(first));
            _view.Synchronize(null); Assert.That(_view.ActiveCount, Is.Zero);
        }

        [Test]
        public void ReauthoringPreservesArtistAccentCounterAndLayoutAndKeepsCastTemplateDormant()
        {
            BattleSkill skill = BattleSkills.ForElement(MapElement.Grass)[2];
            var marker = SkillStatusAuthoring.ConfigurePrefab(_player.gameObject, skill);
            var counter = marker.GetComponentInChildren<Text>(true);
            marker.ConfigureDesign(skill, new Color(.33f, .22f, .77f), counter);
            counter.fontSize = 26; counter.color = Color.cyan; counter.rectTransform.sizeDelta = new Vector2(140, 40);
            marker.rectTransform.sizeDelta = new Vector2(420, 340);
            marker.rectTransform.anchoredPosition = new Vector2(17, 23);
            string serialized = EditorJsonUtility.ToJson(marker);
            var repeated = SkillStatusAuthoring.ConfigurePrefab(_player.gameObject, skill);
            Assert.That(repeated, Is.SameAs(marker));
            Assert.That(EditorJsonUtility.ToJson(marker), Is.EqualTo(serialized));
            Assert.That(counter.fontSize, Is.EqualTo(26)); Assert.That(counter.color, Is.EqualTo(Color.cyan));
            Assert.That(counter.rectTransform.sizeDelta, Is.EqualTo(new Vector2(140, 40)));
            Assert.That(marker.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(17, 23)));
            Assert.That(marker.gameObject.activeSelf, Is.False);
            Assert.That(_player.GetComponentsInChildren<SkillStatusPresentation>(true).Length, Is.EqualTo(1));
            Assert.That(SkillStatusAuthoring.ConfigurePrefab(_enemy.gameObject, BattleSkills.ForElement(MapElement.Grass)[0]), Is.Null);
        }

        private BattleState Battle(BattleSkill playerSkill = null, BattleSkill enemySkill = null, int? currentHp = null, int enemyOffence = 1)
        {
            var player = Monster(MapElement.Grass, "player");
            var enemy = Monster(enemySkill != null ? enemySkill.Element : MapElement.Water, "enemy");
            player.SkillProgression = playerSkill == null ? BattleSkills.ForElement(MapElement.Grass).Select(skill => skill.Id).ToArray() : new[] { playerSkill.Id };
            enemy.SkillProgression = new[] { (enemySkill ?? BattleSkills.ForElement(enemy.Element)[0]).Id };
            return new BattleState(player, enemy, false, 0, 100, 100, currentHp,
                new MonsterStats(1000, 10, 10, 0), playerSkill == null ? BattleSkills.ForElement(MapElement.Grass) : new[] { playerSkill },
                enemyStats: new MonsterStats(10000, enemyOffence, 0, 0),
                enemyEquipment: new[] { enemySkill ?? BattleSkills.ForElement(enemy.Element)[0] });
        }

        private MonsterDefinition Monster(MapElement element, string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); _owned.Add(monster);
            monster.Id = monster.DisplayName = id; monster.Element = element;
            monster.MaxHp = 1000; monster.Attack = 10; monster.Defence = 10; monster.Passive = PassiveKind.None;
            return monster;
        }

        private static Image Art(Transform parent, string name)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            root.transform.SetParent(parent, false); root.GetComponent<RectTransform>().sizeDelta = new Vector2(350, 300);
            return root.GetComponent<Image>();
        }
    }
}
