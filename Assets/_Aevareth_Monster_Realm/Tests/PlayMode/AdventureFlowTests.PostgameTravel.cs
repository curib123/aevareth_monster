using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator OriginAtlasEntersEndlessVisitsAnotherWorldAndReturnsToCampaign()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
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
            yield return Click(action);
            yield return WaitFor(() => screen.IsPlatformerOpen && screen.CurrentMap == origin && !screen.IsSelectingWorld,
                "The explicit Atlas action enters Origin's authored course.", 90f);
            Assert.That(session.IsPostgameAdventureActive, Is.True);
            AssertPassageLanding(ActiveCampaignCourse(), origin, "arrival", firstEntry: true);
            int runSeed = session.Progress.Endless.RunSeed;
            int depth = session.Progress.Endless.Depth;

            screen.ShowWorldMap();
            yield return EnterWorld(remoteWorld.Id);
            Assert.That(session.IsPostgameAdventureActive, Is.True);
            AssertPassageLanding(ActiveCampaignCourse(), remoteWorld, "arrival", firstEntry: true);
            Assert.That(session.Progress.GetCampaignCheckpointId(remoteWorld.Id), Is.EqualTo(remoteCampaignLanding));

            screen.ShowWorldMap();
            yield return EnterWorld(origin.Id);
            AssertPassageLanding(ActiveCampaignCourse(), origin, "arrival", firstEntry: true);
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
    }
}
