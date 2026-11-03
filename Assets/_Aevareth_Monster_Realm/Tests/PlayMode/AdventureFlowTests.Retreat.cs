using System.Collections;
using System.IO;
using Aevareth.Adventure;
using Aevareth.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator RetreatCancellationKeepsTheBattleAndCheckpointUnchanged()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var screen = CurrentBattleScreen();
            var state = screen.State;
            int turn = state.TurnNumber, playerHp = state.PlayerHp, enemyHp = state.EnemyHp;
            string saved = File.ReadAllText(WorldPath);

            yield return Click(FindButton("BattleRetreatButton"));
            Assert.That(state.IsOver, Is.False, "Opening confirmation must not retreat before a choice.");
            Assert.That(FindObject("Battle Retreat Confirmation").activeInHierarchy, Is.True);
            Assert.That(FindButton("BattleRetreatButton", false).interactable, Is.False);
            Assert.That(FindButton("BattleItemsButton", false).interactable, Is.False);
            screen.Fight();
            Assert.That(state.TurnNumber, Is.EqualTo(turn));
            yield return Click(FindButton("Battle Retreat No"));
            Assert.That(FindObject("Battle Retreat Confirmation").activeInHierarchy, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(FindButton("BattleRetreatButton").gameObject));
            Assert.That(state.IsOver, Is.False);
            Assert.That(state.PlayerHp, Is.EqualTo(playerHp));
            Assert.That(state.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));

            yield return Click(FindButton("BattleRetreatButton"));
            yield return PressCollectionKey(Key.Escape);
            Assert.That(FindObject("Battle Retreat Confirmation").activeInHierarchy, Is.False);
            Assert.That(state.IsOver, Is.False);
            Assert.That(state.TurnNumber, Is.EqualTo(turn));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator ConfirmedRetreatUsesTheExistingBattleTransactionOnce()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var screen = CurrentBattleScreen();
            yield return Click(FindButton("BattleRetreatButton"));
            var yes = FindButton("Battle Retreat Yes");
            yield return Click(yes);
            yes.onClick.Invoke();
            yield return WaitForBattleAction();
            Assert.That(screen.State.IsOver, Is.True);
            Assert.That(screen.State.Victory, Is.False);
            Assert.That(AppRoot.Instance.World.HasPendingBattle, Is.False);
        }

        [UnityTest]
        public IEnumerator DisablingBattleDismissesRetreatConfirmationWithoutRetreating()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var screen = CurrentBattleScreen();
            int turn = screen.State.TurnNumber;
            yield return Click(FindButton("BattleRetreatButton"));
            screen.enabled = false;
            Assert.That(FindObject("Battle Retreat Confirmation").activeSelf, Is.False);
            Assert.That(screen.State.IsOver, Is.False);
            Assert.That(screen.State.TurnNumber, Is.EqualTo(turn));
            screen.enabled = true;
            yield return null;
            Assert.That(FindButton("BattleRetreatButton").interactable, Is.True);
        }

        private IEnumerator ConfirmBattleRetreat()
        {
            yield return Click(FindButton("BattleRetreatButton"));
            yield return Click(FindButton("Battle Retreat Yes"));
        }
    }
}
