using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator StatItemsUseHudMarksAndTheAegisItemKeepsItsEnergyEffect()
        {
            yield return OpenAuthoredSkillBattle("flampio", "fire-cinder-brand", 40, battleSeed: 1);
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            var statuses = screen.GetComponent<SkillStatusController>();
            var player = screen.GetComponentsInChildren<MonsterHealthPanel>(true)
                .Single(panel => panel.name == "Player Health Panel").StatusIndicators;
            var enemy = screen.GetComponentsInChildren<MonsterHealthPanel>(true)
                .Single(panel => panel.name == "Enemy Health Panel").StatusIndicators;
            var playerEnergy = NativeField<MonsterEnergyVfx>(screen, "_playerItemEnergy");
            var enemyEnergy = NativeField<MonsterEnergyVfx>(screen, "_enemyItemEnergy");
            var pulse = NativeField<Image>(screen, "_itemPulse");
            var commerce = CommerceCatalog.Load();
            var world = AppRoot.Instance.World;
            var grant = typeof(WorldProgress).GetMethod("GrantRewardItem", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (string itemId in new[] { ItemIds.AegisTonic, ItemIds.EmpowerTonic, ItemIds.WeakeningFlask })
                grant.Invoke(world.Progress, new object[] { itemId, 1 });

            Assert.That(screen.TryUseItem(commerce.FindItem(ItemIds.AegisTonic)), Is.True);
            yield return WaitFor(() => playerEnergy.StyleId == ItemIds.AegisTonic, "Aegis still plays its authored item buildup.");
            yield return WaitForBattleAction();
            var shield = statuses.Find(false, StatusKind.None);
            Assert.That(shield, Is.Not.Null);
            Assert.That(player.Shield.VisibleCount, Is.Positive);

            foreach (bool weaken in new[] { false, true })
            {
                var item = commerce.FindItem(weaken ? ItemIds.WeakeningFlask : ItemIds.EmpowerTonic);
                var marks = weaken ? enemy.Debuff : player.Buff;
                var energy = weaken ? enemyEnergy : playerEnergy;
                var status = weaken ? StatusKind.Weaken : StatusKind.Empower;
                int turn = battle.TurnNumber;
                int stock = world.Progress.GetItemCount(item.Id);
                Assert.That(screen.TryUseItem(item), Is.True);
                yield return WaitFor(() =>
                {
                    Assert.That(energy.StyleId, Is.Empty, "A stat item must not bind monster energy.");
                    Assert.That(pulse.gameObject.activeSelf, Is.False, "A stat item uses the health-panel row.");
                    return marks.VisibleCount > 0;
                }, "The confirmed stat item immediately shows its marks.");
                Assert.That(marks.UnitSprite.name, Does.Contain("stat_attack"));
                var marker = statuses.Find(weaken, status);
                Assert.That(marker.Energy, Is.Null);
                Assert.That(marker.Aura, Is.Null);
                if (!weaken)
                    Assert.That(statuses.Find(false, StatusKind.None), Is.SameAs(shield));
                yield return WaitForBattleAction();
                Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
                Assert.That(world.Progress.GetItemCount(item.Id), Is.EqualTo(stock - 1));
                Assert.That(marks.VisibleCount, Is.EqualTo(battle.GetStatusTurns(weaken, status)));
            }

            screen.enabled = false;
            yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            screen.enabled = true;
            yield return null;
            Assert.That(statuses.Find(true, StatusKind.Weaken), Is.Not.Null);
            Assert.That(enemy.Debuff.VisibleCount, Is.EqualTo(battle.GetStatusTurns(true, StatusKind.Weaken)));
        }
    }
}
