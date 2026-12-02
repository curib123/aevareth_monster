using System.Collections;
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
            var chest = PilotNode(map, "gameplay-chest-001", NodeTrigger.Treasure);
            Assert.That(world.Progress.HasCompleted(map.Id, chest.Id), Is.False);
            Assert.That(world.CanReachPlatformerLocation(map, chest, out string reason), Is.True, reason);
            int coins = world.Progress.Coins;
            yield return WalkToPilotActorAndTap(map, chest);
            yield return WaitFor(() => world.Progress.HasCompleted(map.Id, chest.Id), "The chest commits its reward.");
            int earned = world.Progress.Coins;
            Assert.That(chest.RandomTreasureRewards, Is.Not.Null);
            Assert.That(earned - coins, Is.InRange(chest.RandomTreasureRewards.MinimumCoins, chest.RandomTreasureRewards.MaximumCoins));
            var claimedItems = world.Progress.Inventory.ToDictionary(item => item.Key, item => item.Value);
            var dialogue = SceneComponent<StoryDialogueView>();
            yield return WaitFor(() => dialogue.IsOpen, "The chest displays the saved reward card.");
            Assert.That(dialogue.CurrentText, Does.Contain((earned - coins).ToString()));
            var rewardRoot = typeof(StoryDialogueView).GetField("_rewardRoot", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialogue) as GameObject;
            Assert.That(rewardRoot, Is.Not.Null); Assert.That(rewardRoot.activeInHierarchy, Is.True);
            Assert.That(rewardRoot.GetComponentsInChildren<Image>().All(icon => icon.sprite != null), Is.True);
            yield return FinishStorySection();
            var screen = CurrentMapScreen();
            yield return WaitFor(() => screen.CanProcessPlatformerStory, "The course resumes after the reward card.");
            Assert.That(screen.TryCollectPlatformerTreasure(chest.Id, out bool collected, out _, out _), Is.True);
            Assert.That(collected, Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(earned));
            CollectionAssert.AreEquivalent(claimedItems, world.Progress.Inventory);
            var restored = new WorldSession(WorldPath);
            Assert.That(restored.Progress.HasCompleted(map.Id, chest.Id), Is.True);
            Assert.That(restored.Progress.Coins, Is.EqualTo(earned));
            CollectionAssert.AreEquivalent(claimedItems, restored.Progress.Inventory);
        }

        [UnityTest] public IEnumerator AuthoredOptionalNodeRestoresItsCheckpointAndRetainsItsOneTimeReward()
        {
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var world = AppRoot.Instance.World;
            var chest = PilotNode(map, "gameplay-chest-002", NodeTrigger.Treasure);
            Assert.That(world.Progress.HasCompleted(map.Id, chest.Id), Is.False);
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "verdant-second-cache"), Is.False);
            Assert.That(world.CanReachPlatformerLocation(map, chest, out string reason), Is.True, reason);
            int coins = world.Progress.Coins;
            yield return WalkToPilotActorAndTap(map, chest);
            yield return WaitFor(() => world.Progress.HasCompleted(map.Id, chest.Id), "The exploration chest commits its reward.");
            int earned = world.Progress.Coins;
            Assert.That(earned - coins, Is.InRange(chest.RandomTreasureRewards.MinimumCoins, chest.RandomTreasureRewards.MaximumCoins));
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "verdant-second-cache"), Is.True);
            var claimedItems = world.Progress.Inventory.ToDictionary(item => item.Key, item => item.Value);
            yield return WaitFor(() => SceneComponent<StoryDialogueView>().IsOpen, "The exploration chest displays its reward card.");
            yield return FinishStorySection();
            Assert.That(CurrentMapScreen().CanEnterPlatformerWorld(map), Is.True);
            world.RequestExplorationReturn();
            yield return LoadScene(MapPath);
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "The authored optional location must reopen its saved course.");
            var course = ActiveCampaignCourse();
            AssertCampaignCourseBindings(course, map);
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            yield return WaitFor(() => motor.Grounded, "The exploration chest checkpoint must settle on its authored platform.");
            Assert.That(Vector2.Distance(CampaignPlayerBody(motor).position, CampaignCheckpoint(course, map.Id, chest.Id)), Is.LessThan(.2f));
            var screen = CurrentMapScreen();
            yield return WaitFor(() => screen.CanProcessPlatformerStory, "The restored course accepts input.");
            Assert.That(screen.TryCollectPlatformerTreasure(chest.Id, out bool collected, out _, out _), Is.True);
            Assert.That(collected, Is.False);
            var restored = new WorldSession(WorldPath);
            Assert.That(restored.GetCurrentNode(map).Id, Is.EqualTo(chest.Id));
            Assert.That(restored.Progress.HasCompleted(map.Id, chest.Id), Is.True);
            Assert.That(restored.Progress.HasGameplayObjective(map.Id, "verdant-second-cache"), Is.True);
            Assert.That(restored.Progress.Coins, Is.EqualTo(earned));
            CollectionAssert.AreEquivalent(claimedItems, restored.Progress.Inventory);
        }

    }
}
