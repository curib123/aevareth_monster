using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator DistantAuthoredWildRetreatRestoresLivePositionWithoutReopening()
        {
            ValidationSession.RequireSafeStorage();
            const string worldId = "eclipse-eternum", wildId = "gameplay-wild-028";
            var catalog = RealmAdventureCatalog.Load();
            string completions = string.Join(",", catalog.Worlds.TakeWhile(map => map.Id != worldId)
                .Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"" + worldId + "\",\"completedNodes\":[" +
                completions + "],\"currentNodes\":[{\"mapId\":\"" + worldId + "\",\"nodeId\":\"" + wildId + "\"}]}");

            Assert.That(SceneManager.LoadSceneAsync(MapPath, LoadSceneMode.Single), Is.Not.Null);
            yield return WaitForScene(MapPath, 60f);
            var world = AppRoot.Instance.World;
            RecoveryTestClock.FreezeSystemClock(world);
            var screen = CurrentMapScreen();
            yield return WaitFor(() => screen.CurrentMap != null, "The Atlas must be ready before pointer interaction.");
            yield return EnterWorld(worldId);

            var course = ActiveCampaignCourse();
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = CampaignPlayerBody(motor);
            var capsule = body.GetComponent<CapsuleCollider2D>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(worldId, wildId));
            var trigger = point.GetComponent<BoxCollider2D>();
            var actorField = typeof(PlatformerStoryPresentation).GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic);
            var actors = (PlatformerStoryPresentation.Actor[])actorField.GetValue(course.GetComponent<PlatformerStoryPresentation>());
            var actor = actors.Single(item => item.LocationId == wildId);
            Assert.That(actor.Trigger, Is.SameAs(trigger));
            Assert.That(actor.ActivationDistance, Is.EqualTo(18f));
            Assert.That(point.GuidePosition.x, Is.EqualTo(334.5f));
            Assert.That(point.RequiresTap, Is.False);
            yield return WaitFor(() => motor.Grounded && screen.CanProcessPlatformerStory && trigger.enabled,
                "The saved late Wild checkpoint must settle before input.");
            Assert.That(body.position.x, Is.EqualTo(333.1f).Within(.08f));
            Assert.That(trigger.bounds.Intersects(capsule.bounds), Is.False);

            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.RightArrow));
            yield return WaitFor(() => world.Encounter != null, "Physical keyboard movement must enter the authored Wild sensor.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            Assert.That(world.Encounter.Node.Id, Is.EqualTo(wildId));
            yield return WaitFor(() => !screen.IsPlatformerDiscoveryPlaying && SceneComponent<StoryDialogueView>().IsOpen,
                "The authored Wild invitation must open.");
            Vector2 livePosition = body.position;
            Assert.That(livePosition.x - 333.1f, Is.GreaterThan(.3f));
            Assert.That(trigger.bounds.Intersects(capsule.bounds), Is.True);

            yield return FinishStorySection();
            yield return WaitForScene(BattlePath, 60f);
            yield return WaitFor(() => CurrentBattleScreen().AwaitingPlayerChoice &&
                FindButton("BattleRetreatButton", false).IsInteractable(), "The saved battle must release the retreat controls.");
            yield return WaitForBattleAction();
            yield return ConfirmBattleRetreat();
            yield return WaitForBattleAction();
            Assert.That(world.HasPendingBattle, Is.False);
            yield return ReturnFromBattle();
            yield return WaitForScene(MapPath, 60f);
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "Retreat must reopen the saved course.");

            var returnedScreen = CurrentMapScreen();
            var returnedCourse = ActiveCampaignCourse();
            var returnedMotor = returnedCourse.GetComponentInChildren<PlatformerMotor>();
            var returnedBody = CampaignPlayerBody(returnedMotor);
            var returnedPoint = returnedCourse.GetComponentsInChildren<PlatformerStoryPoint>(true)
                .Single(item => item.Matches(worldId, wildId));
            var returnedTrigger = returnedPoint.GetComponent<BoxCollider2D>();
            var returnedCapsule = returnedBody.GetComponent<CapsuleCollider2D>();
            var handled = typeof(PlatformerStoryPoint).GetField("_handled", BindingFlags.Instance | BindingFlags.NonPublic);
            yield return new WaitForSecondsRealtime(.8f);
            string result = $"body={returnedBody.position} live={livePosition} grounded={returnedMotor.Grounded} " +
                $"process={returnedScreen.CanProcessPlatformerStory} modal={returnedScreen.IsModalOpen} " +
                $"encounter={world.Encounter?.Node.Id ?? "none"} pending={returnedScreen.PendingNode?.Id ?? "none"} " +
                $"trigger={returnedTrigger.enabled} handled={handled.GetValue(returnedPoint)} " +
                $"overlap={returnedTrigger.bounds.Intersects(returnedCapsule.bounds)}";
            TestContext.WriteLine("DISTANT_WILD_RETREAT " + result);
            Assert.That(returnedBody.position.x, Is.EqualTo(livePosition.x).Within(.12f), result);
            Assert.That(returnedMotor.Grounded, Is.True, result);
            Assert.That(returnedTrigger.enabled && returnedTrigger.bounds.Intersects(returnedCapsule.bounds), Is.True, result);
            Assert.That(world.Encounter, Is.Null, result);
            Assert.That(returnedScreen.CanProcessPlatformerStory, Is.True, result);
            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(worldId), Is.EqualTo(wildId));
        }
    }
}
