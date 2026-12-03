using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Core;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator MythveilTrailChestIsReachableFromTheOldPassageAndRestoresFromTheAtlas() =>
            CheckOptionalTrailChest("mythveil-gardens", false);

        [UnityTest, Timeout(600000)]
        public IEnumerator LateTrailChestIsReachableFromTheOldPassageAndRestoresFromTheAtlas(
            [Values("emberfrost-rift", "prismtide-lagoon", "stormroot-wilds", "twinfold-confluence", "psionic-crystal-nexus")] string worldId) =>
            CheckOptionalTrailChest(worldId, true);

        private IEnumerator CheckOptionalTrailChest(string worldId, bool isolateTerrain)
        {
            ValidationSession.RequireSafeStorage();
            var earlier = RealmAdventureCatalog.Load().Worlds.TakeWhile(map => map.Id != worldId);
            string completions = string.Join(",", earlier.Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"" + worldId + "\",\"completedNodes\":[" + completions +
                "],\"currentNodes\":[{\"mapId\":\"" + worldId + "\",\"nodeId\":\"world-passage\"}]}");
            Assert.That(SceneManager.LoadSceneAsync(MapPath, LoadSceneMode.Single), Is.Not.Null);
            yield return WaitForScene(MapPath, SceneLoadTimeoutSeconds);
            yield return EnterWorld(worldId);
            var screen = CurrentMapScreen();
            var course = ActiveCampaignCourse();
            var world = AppRoot.Instance.World;
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = CampaignPlayerBody(motor);
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var trail = course.transform.Find("Campaign Ground/Optional Trail");
            Assert.That(trail, Is.Not.Null, worldId);
            float trailStart = trail.GetComponentsInChildren<BoxCollider2D>().Min(floor => floor.bounds.min.x);
            var target = screen.CurrentMap.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure)
                .Select(node => (Node: node, Point: points.FirstOrDefault(item => item.Matches(worldId, node.Id))))
                .Where(site => site.Point != null && site.Point.GuidePosition.x >= trailStart)
                .OrderBy(site => site.Point.GuidePosition.x).First();
            var chest = target.Node;
            var point = target.Point;
            string chestId = chest.Id;
            yield return WaitFor(() => motor.Grounded && screen.CanProcessPlatformerStory, "The retained passage must accept input.");
            float start = body.position.x;
            Assert.That(point.GuidePosition.x - start, Is.GreaterThan(15f));
            int before = world.Progress.Coins;
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            var automatic = points.Where(item => item.isActiveAndEnabled && !item.RequiresTap)
                .Select(item => item.GetComponent<BoxCollider2D>()).Where(trigger => trigger != null && trigger.enabled).ToArray();
            if (isolateTerrain)
            {
                // Measure the walk independently of fights in the approach. Restore every encounter before the real tap.
                presentation.enabled = false;
                foreach (var trigger in automatic) trigger.enabled = false;
            }
            try { yield return WalkCourseIntoInteractionRange(course, point, 12f); }
            finally
            {
                if (isolateTerrain)
                {
                    foreach (var trigger in automatic) trigger.enabled = true;
                    presentation.enabled = true;
                }
            }
            Assert.That(motor.Grounded, Is.True);
            float tapX = body.position.x;
            Assert.That(world.Progress.CurrentMapId, Is.EqualTo(worldId));
            course.CourseCamera.GetComponent<PlatformerCamera>().SnapToTarget();
            yield return TapCoursePassage(course, point, touch: false);
            yield return WaitFor(() => world.Progress.HasCompleted(worldId, chestId) && SceneComponent<StoryDialogueView>().IsOpen,
                "Tapping the new chest commits its reward and shows the card.");
            int awarded = world.Progress.Coins;
            Assert.That(awarded - before, Is.InRange(chest.RandomTreasureRewards.MinimumCoins, chest.RandomTreasureRewards.MaximumCoins));
            yield return FinishStorySection();
            yield return ChooseCampaignDestination(course, "Adventure");
            yield return EnterWorld(worldId);
            course = ActiveCampaignCourse();
            motor = course.GetComponentInChildren<PlatformerMotor>();
            screen = CurrentMapScreen();
            yield return WaitFor(() => motor.Grounded && screen.CanProcessPlatformerStory, "The saved chest must reopen on solid ground.");
            Assert.That(Vector2.Distance(CampaignPlayerBody(motor).position, CampaignCheckpoint(course, worldId, chestId)), Is.LessThan(.2f));
            Assert.That(screen.TryCollectPlatformerTreasure(chestId, out bool repeated, out _, out _), Is.True);
            Assert.That(repeated, Is.False);
            var saved = new WorldSession(WorldPath).Progress;
            Assert.That(saved.GetCurrentNodeId(worldId), Is.EqualTo(chestId));
            Assert.That(saved.Coins, Is.EqualTo(awarded));
            TestContext.WriteLine(System.FormattableString.Invariant(
                $"OPTIONAL_TRAIL_WALK world={worldId} chest={chestId} start={start:F2} tap={tapX:F2} restored={CampaignPlayerBody(motor).position.x:F2} coins={awarded - before}"));
        }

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
