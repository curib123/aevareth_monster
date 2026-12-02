using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
        [UnityTest, Timeout(240000)]
        public IEnumerator TerraGuideCheckpointRestoresUnderAOneWayTrailAndItsObjectiveCanBeCompleted()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            const string worldId = "terra-crown-badlands", guideId = "gameplay-guide-001", objectiveId = "trail-guide";
            var earlier = RealmAdventureCatalog.Load().Worlds.TakeWhile(map => map.Id != worldId);
            string completions = string.Join(",", earlier.Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"" + worldId + "\",\"completedNodes\":[" + completions +
                "],\"currentNodes\":[{\"mapId\":\"" + worldId + "\",\"nodeId\":\"" + guideId + "\"}]}");

            yield return OpenMap();
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            Assert.That(screen.CurrentMap.Id, Is.EqualTo(worldId));
            Assert.That(world.Progress.GetCurrentNodeId(worldId), Is.EqualTo(guideId));
            Assert.That(world.Progress.HasGameplayDiscovery(worldId, guideId), Is.False,
                "This legacy save predates gameplay discovery at its saved Guide checkpoint.");
            Assert.That(world.Progress.HasGameplayObjective(worldId, objectiveId), Is.False);
            var course = ActiveCampaignCourse();
            var guide = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(point => point.Matches(worldId, guideId));
            Assert.That(guide.RequiresTap, Is.True);
            var checkpoint = (Transform)typeof(PlatformerStoryPoint).GetField("_checkpoint",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(guide);
            var trail = course.transform.Find("Floating Platform Trails/Trail 1");
            Assert.That(trail, Is.Not.Null);
            var steps = trail.GetComponentsInChildren<BoxCollider2D>();
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = CampaignPlayerBody(motor);
            var capsule = body.GetComponent<CapsuleCollider2D>();
            yield return WaitFor(() => screen.CanProcessPlatformerStory && motor.Grounded,
                "The saved Terra checkpoint settles on the authored road and accepts input.");
            Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.08f));
            Assert.That(capsule.bounds.min.y, Is.EqualTo(0f).Within(.07f));
            Assert.That(steps.Any(step => step.bounds.min.x < checkpoint.position.x && step.bounds.max.x > checkpoint.position.x &&
                step.bounds.min.y < capsule.bounds.max.y && step.usedByEffector && step.GetComponent<PlatformEffector2D>().useOneWay),
                Is.True, "The restored checkpoint must physically exercise a one-way tread overlapping the standing capsule.");

            var controls = course.GetComponentInChildren<PlatformerTouchControls>();
            bool controlsEnabled = controls.enabled;
            controls.enabled = false;
            try
            {
                motor.SetInputEnabled(true);
                motor.SetMove(-1f);
                float west = checkpoint.position.x - 2f;
                float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
                while (body.position.x > west && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(capsule.bounds.min.y, Is.EqualTo(0f).Within(.07f), "Walking under the tread stays on the road.");
                }
                Assert.That(body.position.x, Is.LessThanOrEqualTo(west));
                Assert.That(motor.Grounded, Is.True);
            }
            finally
            {
                motor.ClearInput();
                controls.enabled = controlsEnabled;
            }

            yield return WalkCourseIntoInteractionRange(course, guide, 1f);
            Assert.That(motor.Grounded, Is.True);
            Assert.That(capsule.bounds.min.y, Is.EqualTo(0f).Within(.07f));
            yield return TapCoursePassage(course, guide, touch: false);
            yield return WaitFor(() => SceneComponent<StoryDialogueView>().IsOpen, "The authored Guide opens dialogue from its ground approach.");
            yield return FinishStorySection();
            Assert.That(world.Progress.HasGameplayDiscovery(worldId, guideId), Is.True);
            Assert.That(world.Progress.HasGameplayObjective(worldId, objectiveId), Is.True,
                "The Guide interaction opens the objective from its own legacy checkpoint.");
            var reopened = new WorldSession(WorldPath);
            Assert.That(reopened.Progress.HasGameplayDiscovery(worldId, guideId), Is.True);
            Assert.That(reopened.Progress.HasGameplayObjective(worldId, objectiveId), Is.True);
            Assert.That(reopened.Progress.GetCurrentNodeId(worldId), Is.EqualTo(guideId));
        }
    }
}
