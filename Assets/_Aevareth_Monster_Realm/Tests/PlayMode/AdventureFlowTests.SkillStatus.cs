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
            Assert.That(screen.TryUseItem(item), Is.True);
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.Null, "Wait for the item's activation marker.");
            yield return WaitForBattleAction();
            var marker = statuses.Find(false, StatusKind.Empower);
            Assert.That(marker, Is.Not.Null);
            Assert.That(marker.RemainingTurns, Is.EqualTo(state.GetStatusTurns(false, StatusKind.Empower)));
            Assert.That(marker.RemainingHits, Is.Zero, "Empower Tonic uses the turn clock.");
            Assert.That(marker.Energy.StyleId, Is.EqualTo(item.Id));
            Assert.That(marker.raycastTarget, Is.False);
            Assert.That(marker.Energy.Rim.enabled, Is.True);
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
            int turn = state.TurnNumber;
            Assert.That(screen.TryUseItem(item), Is.True);
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.Null);
            string saved = File.ReadAllText(WorldPath);
            screen.enabled = false; yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            screen.enabled = true; yield return null;
            var restored = statuses.Find(false, StatusKind.Empower);
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.RemainingTurns, Is.EqualTo(state.GetStatusTurns(false, StatusKind.Empower)));
            Assert.That(restored.Energy.StyleId, Is.EqualTo(item.Id));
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

        /// <summary>One active effect per monster, live: a buff replaces the active shield and the two are never drawn together.</summary>
        [UnityTest]
        public IEnumerator ABuffReplacesTheActiveShieldOnScreenWithoutOverlap()
        {
            yield return OpenAuthoredSkillBattle("mosshellet", "grass-root-aegis", 40, 0, false, new[] { "grass-grovebark-bulwark" });
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            int buffSlot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "grass-grovebark-bulwark");
            int shieldSlot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "grass-root-aegis");
            yield return Click(FindButton("BattleMoveButton" + shieldSlot)); yield return WaitForBattleAction();
            Assume.That(battle.PlayerShield, Is.GreaterThan(0), "The opponent's attack must leave the shield standing for this check.");
            var shield = statuses.Find(false, StatusKind.None);
            Assert.That(shield, Is.Not.Null);

            yield return Click(FindButton("BattleMoveButton" + buffSlot));
            bool overlapped = false;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline && !FindButton("BattleRetreatButton", false).interactable)
            {
                if (statuses.Find(false, StatusKind.Guard) != null && shield.gameObject.activeSelf) overlapped = true;
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(overlapped, Is.False, "The shield is gone before the buff is revealed.");
            Assert.That(battle.PlayerShield, Is.Zero, "Combat replaced the shield: its protection ends with it.");
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.GreaterThan(0));
            Assert.That(statuses.Find(false, StatusKind.None), Is.Null);
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.Not.Null);
            Assert.That(statuses.ActiveCount, Is.EqualTo(1));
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
