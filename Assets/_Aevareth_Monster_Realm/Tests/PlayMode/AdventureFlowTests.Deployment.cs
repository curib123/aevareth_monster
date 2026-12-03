using System;
using System.Collections;
using System.Collections.Generic;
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
        private IEnumerator WatchDeployments(Action<BattlePrismDeployment> started)
        {
            var playing = new HashSet<BattlePrismDeployment>();
            while (true)
            {
                var current = Resources.FindObjectsOfTypeAll<BattlePrismDeployment>()
                    .Where(item => item.gameObject.scene.IsValid() && item.IsPlaying).ToArray();
                playing.RemoveWhere(item => item == null || !item.IsPlaying);
                foreach (var item in current) if (playing.Add(item)) started(item);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PlayerPrismDeploysAtEntryAndSwitchWithoutConsumingInventory()
        {
            SeedPartyUiFixture();
            var seeded = new WorldSession(WorldPath);
            Assert.That(seeded.LastError, Is.Empty);
            Assert.That(seeded.Progress.EquippedMonsterIds.Count, Is.EqualTo(4), "The deployment fixture must contain its equipped party before loading.");
            yield return LoadScene(MapPath);
            Assert.That(AppRoot.Instance.World.Progress.EquippedMonsterIds.Count, Is.EqualTo(4),
                "The Atlas must load the seeded party. Captured=" + string.Join(",", AppRoot.Instance.World.Progress.CapturedMonsterIds) +
                "; error=" + AppRoot.Instance.World.LastError);
            int playerDeployments = 0, enemyDeployments = 0;
            AppRoot.Instance.StartCoroutine(WatchDeployments(item =>
            {
                if (item.name.StartsWith("Player")) playerDeployments++; else enemyDeployments++;
                Assert.That(FindButton("BattleRetreatButton", false).interactable, Is.False);
            }));
            var map = WorldMaps().Single(candidate => candidate.Element == MapElement.Grass);
            yield return OpenFixtureBattle(map, PilotNode(map, "gameplay-wild-001", NodeTrigger.Wild),
                requireRegisteredCourse: true);
            Assert.That(playerDeployments, Is.EqualTo(1));
            Assert.That(enemyDeployments, Is.Zero, "Wild opponents do not arrive from a trainer prism.");
            var battle = CurrentBattleScreen().State;
            Assert.That(battle.TurnNumber, Is.Zero, "Initial deployment is presentation, not a turn.");
            var inventory = AppRoot.Instance.World.Progress.Inventory.ToDictionary(pair => pair.Key, pair => pair.Value);
            yield return Click(FindButton("BattleSwitchButton"));
            yield return Click(FindButton("Party Slot 2"));
            yield return WaitForBattleAction();
            Assert.That(playerDeployments, Is.EqualTo(2));
            Assert.That(battle.ActivePlayerIndex, Is.EqualTo(1));
            Assert.That(battle.TurnNumber, Is.EqualTo(1), "The existing switch still consumes exactly one turn.");
            CollectionAssert.AreEquivalent(inventory, AppRoot.Instance.World.Progress.Inventory);
        }
    }
}
