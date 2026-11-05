using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Core;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator PhysicalChestArrivalAndRepeatedCollectionKeepTheOneTimeReward()
        {
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var world = AppRoot.Instance.World;
            var chest = map.Nodes.Single(node => node.Id == "treasure-hollow");
            CompleteRequirements(map, chest, new HashSet<string>());
            MoveFixtureToNode(map, chest);
            int coins = world.Progress.Coins;
            yield return ReloadExploration();
            yield return ReachCourseLocation(chest);
            Assert.That(world.Progress.HasCompleted(map.Id, chest.Id), Is.True);
            int earned = world.Progress.Coins;
            Assert.That(chest.RandomTreasureRewards, Is.Not.Null);
            Assert.That(earned - coins, Is.InRange(chest.RandomTreasureRewards.MinimumCoins, chest.RandomTreasureRewards.MaximumCoins));
            var claimedItems = world.Progress.Inventory.ToDictionary(item => item.Key, item => item.Value);
            var dialogue = SceneComponent<StoryDialogueView>();
            for (int i = 0; i < 10 && !dialogue.IsOpen; i++) yield return null;
            Assert.That(dialogue.IsOpen, Is.True);
            Assert.That(dialogue.CurrentText, Does.Contain((earned - coins).ToString()));
            var rewardRoot = typeof(StoryDialogueView).GetField("_rewardRoot", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialogue) as GameObject;
            Assert.That(rewardRoot, Is.Not.Null); Assert.That(rewardRoot.activeInHierarchy, Is.True);
            Assert.That(rewardRoot.GetComponentsInChildren<Image>().All(icon => icon.sprite != null), Is.True);
            dialogue.Close();
            yield return null;
            Assert.That(CurrentMapScreen().TryCollectPlatformerTreasure(chest.Id, out bool collected, out _, out _), Is.True);
            Assert.That(collected, Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(earned));
            CollectionAssert.AreEquivalent(claimedItems, world.Progress.Inventory);
            var restored = new Aevareth.Adventure.WorldSession(WorldPath);
            Assert.That(restored.Progress.HasCompleted(map.Id, chest.Id), Is.True);
            Assert.That(restored.Progress.Coins, Is.EqualTo(earned));
            CollectionAssert.AreEquivalent(claimedItems, restored.Progress.Inventory);
        }

        [UnityTest] public IEnumerator AuthoredOptionalNodeRestoresItsCheckpointAndRetainsItsOneTimeReward()
        {
            yield return LoadScene(MapPath);
            var map = CurrentMapScreen().CurrentMap;
            var world = AppRoot.Instance.World;
            world.SelectMap(map);
            var traveler = map.Nodes.Single(node => node.Id == "traveler");
            Assert.That(CurrentMapScreen().CanEnterPlatformerWorld(map), Is.True);
            CompleteRequirements(map, traveler, new HashSet<string>());
            MoveFixtureToNode(map, traveler);
            int coins = world.Progress.Coins;
            Assert.That(world.VisitNode(map, traveler.Id, 0), Is.EqualTo(Aevareth.Adventure.NodeVisitResult.Dialogue));
            Assert.That(world.Progress.HasCompleted(map.Id, traveler.Id), Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            Assert.That(world.CompleteNode(map, traveler), Is.True, world.LastError);
            int earned = world.Progress.Coins;
            Assert.That(earned, Is.EqualTo(coins + traveler.RewardCoins));
            Assert.That(world.CompleteNode(map, traveler), Is.True, world.LastError);
            Assert.That(world.Progress.Coins, Is.EqualTo(earned));
            Assert.That(CurrentMapScreen().CanEnterPlatformerWorld(map), Is.True);
            world.RequestExplorationReturn();
            yield return LoadScene(MapPath);
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "The authored optional location must reopen its saved course.");
            var course = ActiveCampaignCourse();
            AssertCampaignCourseBindings(course, map);
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            yield return WaitFor(() => motor.Grounded, "The traveler checkpoint must settle on its authored platform.");
            Assert.That(Vector2.Distance(CampaignPlayerBody(motor).position, CampaignCheckpoint(course, map.Id, traveler.Id)), Is.LessThan(.2f));
            var restored = new Aevareth.Adventure.WorldSession(WorldPath);
            Assert.That(restored.GetCurrentNode(map).Id, Is.EqualTo(traveler.Id));
            Assert.That(restored.Progress.HasCompleted(map.Id, traveler.Id), Is.True);
            Assert.That(restored.Progress.Coins, Is.EqualTo(earned));
        }

    }
}
