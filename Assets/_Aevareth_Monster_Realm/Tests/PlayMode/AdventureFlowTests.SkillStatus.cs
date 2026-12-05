using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator ItemStatusFollowsCompletedTurnsSurvivesViewResumeAndExpires()
        {
            yield return OpenTimedStatusBattle();
            var screen = CurrentBattleScreen(); BattleState state = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            Assert.That(statuses, Is.Not.Null); Assert.That(statuses.ActiveCount, Is.Zero);
            var item = CommerceCatalog.Load().FindItem(ItemIds.EmpowerTonic);
            var marks = NativeField<MonsterHealthPanel>(screen, "_playerHealthPanel").StatusIndicators.Buff;
            SetBuffIndicatorFixtureDamage(state, false);
            SetBuffIndicatorFixtureDamage(state, true);
            Assert.That(screen.TryUseItem(item), Is.True);
            Assert.That(marks.VisibleCount, Is.Positive, "An accepted stat item immediately displays its turn marks.");
            yield return WaitForBattleAction();
            var marker = statuses.Find(false, StatusKind.Empower);
            Assert.That(marker, Is.Not.Null);
            Assert.That(marker.RemainingTurns, Is.EqualTo(state.GetStatusTurns(false, StatusKind.Empower)));
            Assert.That(marker.RemainingHits, Is.Zero, "Empower Tonic uses the turn clock.");
            Assert.That(marks.UnitSprite.name, Does.Contain("stat_attack"));
            Assert.That(marker.raycastTarget, Is.False);
            Assert.That(marker.Energy, Is.Null);
            Assert.That(marks.VisibleCount, Is.EqualTo(marker.RemainingTurns));
            yield return UiAuditRecorder.Capture("item-status-actual-buff-turns");
            string saved = File.ReadAllText(WorldPath); int turn = state.TurnNumber;
            // Verify the controller's actual Unity lifecycle, separately from BattleScreen.Clear.
            statuses.enabled = false; Assert.That(statuses.ActiveCount, Is.Zero);
            statuses.enabled = true; statuses.Synchronize(state);
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.SameAs(marker));
            screen.enabled = false; yield return null; Assert.That(statuses.ActiveCount, Is.Zero);
            screen.enabled = true; yield return null;
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.SameAs(marker));
            Assert.That(state.TurnNumber, Is.EqualTo(turn));
            Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(item.Id), Is.Zero);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            int remaining = state.GetStatusTurns(false, StatusKind.Empower);
            Assert.That(remaining, Is.GreaterThan(0));
            for (int expected = remaining - 1; expected >= 0; expected--)
            {
                yield return Click(FindButton("BattleMoveButton0"));
                yield return WaitForBattleAction();
                Assert.That(state.IsOver, Is.False, "Expiry must be observed during the live battle, separately from result cleanup.");
                Assert.That(state.GetStatusTurns(false, StatusKind.Empower), Is.EqualTo(expected));
                Assert.That(marks.VisibleCount, Is.EqualTo(expected));
                if (expected > 0) Assert.That(statuses.Find(false, StatusKind.Empower).RemainingTurns, Is.EqualTo(expected));
            }
            Assert.That(state.GetStatusTurns(false, StatusKind.Empower), Is.Zero);
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.Null);
            yield return UiAuditRecorder.Capture("item-status-after-real-buff-expiry");
            yield return ConfirmBattleRetreat(); yield return WaitForBattleAction();
            Assert.That(statuses.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ItemStatusInterruptionRestoresActualSnapshotWithoutDuplicatingAUse()
        {
            yield return OpenTimedStatusBattle();
            var screen = CurrentBattleScreen(); BattleState state = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var item = CommerceCatalog.Load().FindItem(ItemIds.EmpowerTonic);
            var marks = NativeField<MonsterHealthPanel>(screen, "_playerHealthPanel").StatusIndicators.Buff;
            int turn = state.TurnNumber;
            Assert.That(screen.TryUseItem(item), Is.True);
            Assert.That(marks.VisibleCount, Is.Positive);
            Assert.That(screen.CanOpenItems, Is.False, "Interrupt the accepted action before battle controls resume.");
            string saved = File.ReadAllText(WorldPath);
            screen.enabled = false; yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            screen.enabled = true; yield return null;
            var restored = statuses.Find(false, StatusKind.Empower);
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.RemainingTurns, Is.EqualTo(state.GetStatusTurns(false, StatusKind.Empower)));
            Assert.That(marks.UnitSprite.name, Does.Contain("stat_attack"));
            Assert.That(restored.Energy, Is.Null);
            Assert.That(marks.VisibleCount, Is.EqualTo(restored.RemainingTurns));
            Assert.That(state.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(item.Id), Is.Zero);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            Assert.That(statuses.PooledCount, Is.LessThanOrEqualTo(14));
        }

        [UnityTest]
        public IEnumerator ShieldAndPassiveMarkersCoexistAtConfirmedActivation()
        {
            const string attack = "grass-thornspire-barrage";
            const string shield = "grass-root-aegis";
            yield return OpenAuthoredSkillBattle("mosshellet", attack, 25,
                additionalSkills: new[] { shield }, battleSeed: 1);
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var row = NativeField<MonsterHealthPanel>(screen, "_playerHealthPanel").StatusIndicators;

            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, attack)));
            yield return WaitForBattleAction();
            Assert.That(row.Buff.VisibleCount, Is.EqualTo(1));
            var guard = statuses.Find(false, StatusKind.Guard);
            Assert.That(guard, Is.Not.Null);

            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, shield)));
            yield return WaitFor(() => cinematic.HasImpacted && row.Shield.VisibleCount > 0,
                "The shield arrives at the confirmed activation.");
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.SameAs(guard));
            Assert.That(row.Buff.VisibleCount, Is.EqualTo(1));
            Assert.That(row.Shield.VisibleCount, Is.EqualTo(battle.StatusAfterPlayerAction(false).ShieldHits));
            yield return WaitForBattleAction();
        }

        /// <summary>The live screen holds distinct Guard and Shield views until retreat.</summary>
        [UnityTest]
        public IEnumerator AttackGuardCoexistsWithTheActiveShieldAndBothClearOnRetreat()
        {
            const string guardId = "grass-thornspire-barrage";
            const string shieldId = "grass-root-aegis";
            yield return OpenAuthoredSkillBattle("mosshellet", shieldId, 40, additionalSkills: new[] { guardId }, battleSeed: 1);
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            int buffSlot = BuffIndicatorSlot(battle, guardId);
            int shieldSlot = BuffIndicatorSlot(battle, shieldId);
            yield return Click(FindButton("BattleMoveButton" + shieldSlot)); yield return WaitForBattleAction();
            int shieldHp = battle.PlayerShield;
            Assert.That(shieldHp, Is.GreaterThan(0));
            var shield = statuses.Find(false, StatusKind.None);
            Assert.That(shield, Is.Not.Null);

            SetShieldFixtureEnemyMove(battle, BattleSkills.Find(shieldId));
            yield return Click(FindButton("BattleMoveButton" + buffSlot));
            yield return WaitForBattleAction();
            Assert.That(battle.PlayerShield, Is.EqualTo(shieldHp));
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.GreaterThan(0));
            Assert.That(statuses.Find(false, StatusKind.None), Is.SameAs(shield));
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.Not.Null);
            yield return ConfirmBattleRetreat(); yield return WaitForBattleAction();
            Assert.That(statuses.ActiveCount, Is.Zero);
        }

        private IEnumerator OpenTimedStatusBattle()
        {
            yield return OpenAuthoredSkillBattle("leafkit", "grass-leaf-dart", 75, encounterNodeId: "gameplay-wild-001",
                encounterWorldId: "dragonspire-aerie", battleSeed: 7);
            var world = AppRoot.Instance.World;
            typeof(WorldProgress).GetMethod("GrantRewardItem", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(world.Progress, new object[] { ItemIds.EmpowerTonic, 1 });
        }
    }
}
