using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator OriginAtlasEntersEndlessVisitsEveryWorldAndReturnsToCampaign()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            Assert.That(worlds, Has.Length.EqualTo(25));
            Assert.That(worlds.Select(world => world.Id), Is.Unique);
            var origin = worlds.Single(world => world.IsEndless);
            var campaignWorld = worlds.Single(world => world.Id == "eclipse-eternum");
            var remoteWorld = worlds.Single(world => world.Id == "verdant-reach");
            const string campaignLanding = "passage-next-landing";
            const string remoteCampaignLanding = "world-passage";
            string completions = string.Join(",", worlds.Where(world => !world.IsEndless)
                .Select(world => "\"" + world.Id + "/" + world.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"" + campaignWorld.Id +
                "\",\"completedNodes\":[" + completions + "],\"currentNodes\":[{\"mapId\":\"" + campaignWorld.Id +
                "\",\"nodeId\":\"" + campaignLanding + "\"},{\"mapId\":\"" + remoteWorld.Id +
                "\",\"nodeId\":\"" + remoteCampaignLanding + "\"}]}");

            yield return OpenMap();
            var screen = CurrentMapScreen();
            var session = AppRoot.Instance.World;
            Assert.That(session.IsPostgameAdventureAvailable, Is.True);
            Assert.That(session.IsPostgameAdventureActive, Is.False);
            AssertPassageLanding(ActiveCampaignCourse(), campaignWorld, campaignLanding);

            screen.ShowWorldMap();
            var atlas = SceneComponent<WorldSelectionView>();
            atlas.FocusRealm(origin);
            atlas.RestoreFocus(origin);
            yield return null;
            yield return Click(FindButton("WorldNode_" + origin.Id));
            Assert.That(atlas.InspectedMap, Is.SameAs(origin));
            Assert.That(screen.IsSelectingWorld || session.IsPostgameAdventureActive, Is.False,
                "Inspecting Origin leaves the campaign active until the player chooses the mode.");
            var action = FindButton("WorldSelectionExploreButton");
            Assert.That(action.GetComponentInChildren<Text>(true).text, Is.EqualTo("Enter Endless Adventure"));
#if UNITY_EDITOR
            double originDeparture = Time.realtimeSinceStartupAsDouble;
#endif
            yield return Click(action);
            yield return WaitFor(() => screen.IsPlatformerOpen && screen.CurrentMap == origin && !screen.IsSelectingWorld,
                "The explicit Atlas action enters Origin's authored course.", 90f);
            Assert.That(session.IsPostgameAdventureActive, Is.True);
            var originCourse = ActiveCampaignCourse();
            AssertPassageLanding(originCourse, origin, "arrival", firstEntry: true);
            yield return WaitFor(() => originCourse.GetComponentInChildren<PlatformerMotor>().Grounded,
                "The Origin entry supports the player.");
#if UNITY_EDITOR
            RecordEndlessAtlasArrival(origin.Id, originDeparture);
#endif
            int runSeed = session.Progress.Endless.RunSeed;
            int depth = session.Progress.Endless.Depth;

            var visited = new HashSet<PlatformerAdventureView> { originCourse };
            var previous = originCourse;
            foreach (var destination in worlds.Where(world => !world.IsEndless))
            {
#if UNITY_EDITOR
                double departure = Time.realtimeSinceStartupAsDouble;
#endif
                yield return ChooseCampaignDestination(previous, "Adventure");
                yield return EnterWorld(destination.Id);
                var course = ActiveCampaignCourse();
                Assert.That(visited.Add(course), Is.True, destination.Id + " opens its own authored course.");
                Assert.That(previous.gameObject.activeInHierarchy, Is.False, destination.Id);
                Assert.That(session.IsPostgameAdventureActive, Is.True, destination.Id);
                Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(runSeed), destination.Id);
                Assert.That(session.Progress.Endless.Depth, Is.EqualTo(depth), destination.Id);
                AssertPassageLanding(course, destination, "arrival", firstEntry: true);
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                yield return WaitFor(() => motor.Grounded, destination.Id + " supports the player at its arrival.");
#if UNITY_EDITOR
                RecordEndlessAtlasArrival(destination.Id, departure);
#endif
                previous = course;
            }
            Assert.That(visited.Count, Is.EqualTo(worlds.Length));
            Assert.That(session.Progress.GetCampaignCheckpointId(remoteWorld.Id), Is.EqualTo(remoteCampaignLanding));

            var resumed = new WorldSession(WorldPath);
            Assert.That(resumed.IsPostgameAdventureActive, Is.True, resumed.LastError);
            foreach (var world in worlds)
                Assert.That(resumed.Progress.GetCurrentNodeId(world.Id), Is.EqualTo("arrival"), world.Id + " saves its endless checkpoint.");

            screen.ShowWorldMap();
            yield return EnterWorld(origin.Id);
            Assert.That(ActiveCampaignCourse(), Is.SameAs(originCourse));
            AssertPassageLanding(originCourse, origin, "arrival", firstEntry: true);
            Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(runSeed));
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(depth));

            screen.ShowWorldMap();
            action = FindButton("WorldSelectionExploreButton");
            Assert.That(action.GetComponentInChildren<Text>(true).text, Is.EqualTo("Return to Campaign"));
            yield return Click(action);
            yield return WaitFor(() => screen.IsPlatformerOpen && screen.CurrentMap == campaignWorld && !screen.IsSelectingWorld,
                "Leaving Endless restores the campaign's saved course.", 90f);
            Assert.That(session.IsPostgameAdventureActive, Is.False);
            AssertPassageLanding(ActiveCampaignCourse(), campaignWorld, campaignLanding);

            var reopened = new WorldSession(WorldPath);
            Assert.That(reopened.IsPostgameAdventureActive, Is.False);
            Assert.That(reopened.CampaignCompleted, Is.True);
            Assert.That(reopened.Progress.GetCurrentNodeId(remoteWorld.Id), Is.EqualTo(remoteCampaignLanding));
            Assert.That(reopened.Progress.Endless.RunSeed, Is.EqualTo(runSeed));
            Assert.That(reopened.Progress.Endless.Depth, Is.EqualTo(depth));
        }

#if UNITY_EDITOR
        private static void RecordEndlessAtlasArrival(string worldId, double departure)
        {
            TestContext.WriteLine($"ENDLESS_ATLAS_ARRIVAL world={worldId} " +
                $"editorSeconds={Time.realtimeSinceStartupAsDouble - departure:F3} " +
                $"unityAllocatedBytes={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}");
        }
#endif
    }
}
