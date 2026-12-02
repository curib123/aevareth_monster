using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator EclipseEasternLaneStaysGroundedAndRestoresTheNewWildCheckpoint()
        {
            ValidationSession.RequireSafeStorage();
            const string worldId = "eclipse-eternum", wildId = "gameplay-wild-029", passageId = "world-passage";
            const string landingId = "passage-next-landing";
            var earlier = RealmAdventureCatalog.Load().Worlds.TakeWhile(map => map.Id != worldId);
            string completions = string.Join(",", earlier.Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"" + worldId + "\",\"completedNodes\":[" +
                completions + "],\"currentNodes\":[{\"mapId\":\"" + worldId + "\",\"nodeId\":\"" + passageId + "\"}]}");
            var loading = SceneManager.LoadSceneAsync(MapPath, LoadSceneMode.Single);
            Assert.That(loading, Is.Not.Null);
            yield return WaitForEclipseLaneScene(MapPath, loading);
            Assert.That(AppRoot.Instance, Is.Not.Null);
            RecoveryTestClock.FreezeSystemClock(AppRoot.Instance.World);
            var screen = CurrentMapScreen();
            yield return WaitFor(() => screen.CurrentMap != null, "The World Map must be ready before pointer interaction.");
            Assert.That(screen.IsModalOpen, Is.False);
            yield return EnterWorld(worldId);
            var map = screen.CurrentMap;
            Assert.That(map.Id, Is.EqualTo(worldId));
            var course = ActiveCampaignCourse();
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var controls = course.GetComponentInChildren<PlatformerTouchControls>();
            var body = CampaignPlayerBody(motor);
            var feet = body.GetComponent<CapsuleCollider2D>();
            var wall = course.transform.Find("Course Boundaries/East Boundary").GetComponent<BoxCollider2D>();
            var extension = course.transform.Find("Campaign Ground/Eclipse Eastern Capacity");
            Assert.That(extension, Is.Not.Null);
            Assert.That(wall.bounds.min.x, Is.GreaterThan(500f));
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var wild = points.Single(point => point.Matches(worldId, wildId));
            var passage = points.Single(point => point.Matches(worldId, passageId));
            Assert.That(passage.RequiresTap, Is.True);
            Assert.That(wild.GuidePosition.x, Is.GreaterThan(passage.GuidePosition.x + 8f));
            var checkpoint = typeof(PlatformerStoryPoint).GetField("_checkpoint", BindingFlags.Instance | BindingFlags.NonPublic);
            var passageLanding = (Transform)checkpoint.GetValue(passage);
            var wildLanding = (Transform)checkpoint.GetValue(wild);
            float durableCheckpointX = wildLanding.position.x;
            var session = AppRoot.Instance.World;
            var landing = points.Single(point => point.Matches(worldId, landingId));
            var sensor = landing.GetComponent<BoxCollider2D>();
            yield return WaitFor(() => motor.Grounded && screen.CanProcessPlatformerStory &&
                session.Progress.GetCurrentNodeId(worldId) == landingId,
                "The restored passage checkpoint must make grounded contact with the authored landing sensor.");
            Assert.That(passageLanding.position, Is.EqualTo(new Vector3(365f, .03f, 0f)));
            Assert.That(CampaignCheckpoint(course, worldId, landingId), Is.EqualTo(new Vector2(364f, .03f)));
            Assert.That(body.position.x, Is.EqualTo(passageLanding.position.x).Within(.08f));
            Assert.That(landing.isActiveAndEnabled && !landing.RequiresTap && sensor.enabled && sensor.isTrigger, Is.True);
            Assert.That(sensor.bounds.Intersects(feet.bounds), Is.True);
            var savedLanding = new WorldSession(WorldPath).Progress;
            Assert.That(savedLanding.CurrentMapId, Is.EqualTo(worldId));
            Assert.That(savedLanding.GetCurrentNodeId(worldId), Is.EqualTo(landingId));

            var pausedTriggers = points.Where(point => point.isActiveAndEnabled && !point.RequiresTap)
                .Select(point => point.GetComponent<BoxCollider2D>())
                .Where(trigger => trigger != null && trigger.enabled && trigger.isTrigger).ToArray();
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            Assert.That(presentation.isActiveAndEnabled, Is.True);

            // Keep automatic encounters quiet while checking the treads. The presenter normally refreshes these colliders.
            presentation.enabled = false;
            foreach (var trigger in pausedTriggers) trigger.enabled = false;
            bool controlsEnabled = controls.enabled;
            controls.enabled = false;
            try
            {
                float walkHeight = body.position.y;
                float deadline = Time.realtimeSinceStartup + 2f * (wall.bounds.min.x - body.position.x) / motor.MoveSpeed + 20f;
                motor.SetInputEnabled(true);
                motor.SetMove(1f);
                while (feet.bounds.max.x < wall.bounds.min.x - .06f && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(walkHeight).Within(.09f), "The eastward route must stay on its original tread height.");
                }
                Assert.That(feet.bounds.max.x, Is.EqualTo(wall.bounds.min.x).Within(.06f));
                for (int i = 0; i < 12; i++) yield return new WaitForFixedUpdate();
                Assert.That(feet.bounds.max.x, Is.EqualTo(wall.bounds.min.x).Within(.06f));
                Assert.That(motor.Grounded, Is.True, "The wall keeps the character on the eastern edge.");
                Assert.That(session.Encounter?.Node.Id, Is.Null, "The wall walk must avoid automatic encounter sensors.");
                Assert.That(session.Progress.CurrentMapId, Is.EqualTo(worldId), "Walking past the portal does not enter Origin.");

                motor.ClearInput();
                motor.SetMove(-1f);
                deadline = Time.realtimeSinceStartup + 2f * (body.position.x - wild.GuidePosition.x) / motor.MoveSpeed + 20f;
                while (body.position.x > wild.GuidePosition.x + 4f && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(walkHeight).Within(.09f), "The return approach must remain grounded.");
                }
                Assert.That(body.position.x - wild.GuidePosition.x, Is.InRange(3f, 4f));
                foreach (var trigger in pausedTriggers) trigger.enabled = true;
                presentation.enabled = true;
                while (session.Encounter == null && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(walkHeight).Within(.09f), "The return approach must remain grounded.");
                }
                Assert.That(session.Encounter?.Node.Id, Is.EqualTo(wildId), session.LastError);
            }
            finally
            {
                if (motor != null) motor.ClearInput();
                if (controls != null) controls.enabled = controlsEnabled;
                if (presentation != null && !presentation.enabled)
                {
                    foreach (var trigger in pausedTriggers)
                        if (trigger != null) trigger.enabled = true;
                    presentation.enabled = true;
                }
            }

            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(worldId), Is.EqualTo(wildId));
            yield return WaitFor(() => session.Encounter?.Node.Id == wildId && !screen.IsPlatformerDiscoveryPlaying &&
                SceneComponent<StoryDialogueView>().IsOpen, "The new Wild opens its authored invitation.");
            Vector2 liveEncounterPosition = body.position;
            float liveEncounterX = liveEncounterPosition.x;
            TestContext.WriteLine($"ECLIPSE_LANE_ENTRY live={liveEncounterPosition} checkpoint={wildLanding.position} " +
                $"wildTrigger={wild.GetComponent<BoxCollider2D>().bounds} capsule={feet.bounds}");
            Assert.That(Mathf.Abs(liveEncounterX - durableCheckpointX), Is.GreaterThan(.3f),
                "The east approach must distinguish the live encounter position from the authored checkpoint.");
            yield return FinishStorySection();
            yield return WaitForEclipseLaneScene(BattlePath);
            yield return WaitFor(() => CurrentBattleScreen().AwaitingPlayerChoice &&
                FindButton("BattleRetreatButton", false).IsInteractable(), "The opening deployment must release battle controls.");
            yield return WaitForBattleAction();
            yield return ConfirmBattleRetreat();
            yield return WaitForBattleAction();
            yield return ReturnFromBattle();
            yield return WaitForEclipseLaneScene(MapPath);
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "The saved Eclipse course reopens after retreat.");
            var returnedScreen = CurrentMapScreen();
            var returnedCourse = ActiveCampaignCourse();
            var returned = returnedCourse.GetComponentInChildren<PlatformerMotor>();
            var returnedBody = CampaignPlayerBody(returned);
            var returnedPoint = returnedCourse.GetComponentsInChildren<PlatformerStoryPoint>(true)
                .Single(point => point.Matches(worldId, wildId));
            var returnedTrigger = returnedPoint.GetComponent<BoxCollider2D>();
            var returnedFeet = returnedBody.GetComponent<CapsuleCollider2D>();
            var handled = typeof(PlatformerStoryPoint).GetField("_handled", BindingFlags.Instance | BindingFlags.NonPublic);

            string ReturnState()
            {
                var world = AppRoot.Instance.World;
                var dialogue = returnedScreen.GetComponentsInChildren<StoryDialogueView>(true)
                    .FirstOrDefault(view => view.CoversInput);
                return $"body={returnedBody.position} velocity={returnedBody.linearVelocity} live={liveEncounterPosition} " +
                    $"grounded={returned.Grounded} process={returnedScreen.CanProcessPlatformerStory} modal={returnedScreen.IsModalOpen} " +
                    $"loading={returnedScreen.IsLoading} loader={GildedLoadingScreen.IsVisible} travel={returnedScreen.IsTravelling} " +
                    $"discovery={returnedScreen.IsPlatformerDiscoveryPlaying} unlock={returnedScreen.IsWorldUnlockOpen} " +
                    $"pause={returnedCourse.IsPauseOpen} scale={Time.timeScale} encounter={world.Encounter?.Node.Id ?? "none"} " +
                    $"pending={returnedScreen.PendingNode?.Id ?? "none"} saved={world.Progress.GetCurrentNodeId(worldId)} " +
                    $"trigger={returnedTrigger.enabled} handled={handled.GetValue(returnedPoint)} " +
                    $"overlap={returnedTrigger.bounds.Intersects(returnedFeet.bounds)} dialogue={dialogue?.CurrentText ?? "closed"}";
            }

            TestContext.WriteLine("ECLIPSE_LANE_RETREAT_OPEN " + ReturnState());
            var returnWatch = Stopwatch.StartNew();
            while ((!returned.Grounded || !returnedScreen.CanProcessPlatformerStory) &&
                returnWatch.Elapsed.TotalSeconds < TimeoutSeconds)
                yield return null;
            string returnState = ReturnState();
            TestContext.WriteLine("ECLIPSE_LANE_RETREAT_SETTLE " + returnState);
            Assert.That(returned.Grounded && returnedScreen.CanProcessPlatformerStory, Is.True,
                "The immediate retreat return must settle on the widened tread. " + returnState);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(worldId), Is.EqualTo(wildId));
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            float actualReturnX = returnedBody.position.x;
            Assert.That(actualReturnX, Is.EqualTo(liveEncounterX).Within(.12f),
                "Retreat returns to the live Wild entry position.");

            yield return ChooseCampaignDestination(returnedCourse, "Adventure");
            yield return EnterWorld(worldId);
            var reopened = ActiveCampaignCourse().GetComponentInChildren<PlatformerMotor>();
            yield return WaitFor(() => reopened.Grounded && CurrentMapScreen().CanProcessPlatformerStory,
                "The Atlas must reopen the saved Wild checkpoint on the widened tread.");
            var durable = new WorldSession(WorldPath).Progress;
            Assert.That(durable.CurrentMapId, Is.EqualTo(worldId));
            Assert.That(durable.GetCurrentNodeId(worldId), Is.EqualTo(wildId));
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            float reopenedX = CampaignPlayerBody(reopened).position.x;
            Assert.That(reopenedX, Is.EqualTo(durableCheckpointX).Within(.12f),
                "A normal Atlas reopen restores the authored Wild checkpoint.");
            TestContext.WriteLine(System.FormattableString.Invariant(
                $"ECLIPSE_LANE_RETURN enteredX={liveEncounterX:F3} immediateX={actualReturnX:F3} savedCheckpointX={durableCheckpointX:F3} atlasReopenX={reopenedX:F3}"));
        }

        private static IEnumerator WaitForEclipseLaneScene(string path, AsyncOperation operation = null)
        {
            var watch = Stopwatch.StartNew();
            yield return WaitFor(() => (operation == null || operation.isDone) && SceneManager.GetActiveScene().path == path,
                "The requested Eclipse journey scene must activate.", SceneLoadTimeoutSeconds);
            Assert.That(watch.Elapsed.TotalSeconds, Is.LessThanOrEqualTo(SceneLoadTimeoutSeconds), path + " activation budget");
            watch.Restart();
            yield return WaitFor(() => !GildedLoadingScreen.IsVisible,
                "The native scene load must release its loading overlay.", SceneLoadTimeoutSeconds);
            Assert.That(watch.Elapsed.TotalSeconds, Is.LessThanOrEqualTo(SceneLoadTimeoutSeconds), path + " overlay budget");
            yield return WaitForScene(path);
        }
    }
}
