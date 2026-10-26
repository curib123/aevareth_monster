using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class CampaignJournalTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly string[] WorldIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
            "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
        private static readonly string[] LanternFlags = { "lanterns-heart-failing", "lanterns-sea-beacon", "lanterns-echo-pearl",
            "lanterns-hidden-root-open", "lanterns-root-spark", "lanterns-beacon-restored", "lanterns-homecoming", "sanctuary-epilogue" };
        private string _directory, _path;

        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-concord-journal-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
        }
        [TearDown] public void TearDown()
        {
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [Test]
        public void OriginalFarmHomecomingContinuesTowardTheCoastGuardianInsteadOfEndingTheCampaign()
        {
            WorldSession session = Session(new[] { "verdant-reach/guardian" });
            string objective = CampaignJournal.Objective(session.Progress);
            Assert.That(objective, Does.Contain("Tideglass Coast"));
            Assert.That(objective.ToLowerInvariant(), Does.Contain("guardian"));
            Assert.That(objective, Does.Not.Contain("story complete"));
        }

        [Test]
        public void AllTenGuardianMilestonesRequireAnActualConcordHomecomingBeforeTheFinalConclusion()
        {
            WorldSession session = Session(WorldIds.Select(id => id + "/guardian"));
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("Concord Homecoming"));
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Not.Contain("story complete"));
            string before = File.ReadAllText(_path);
            CampaignJournal.Objective(session.Progress);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before), "Reading the journal must never save progress.");
            session = Session(WorldIds.Select(id => id + "/guardian").Concat(new[] { "astral-reverie/world-passage" }));
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("Concord Homecoming"),
                "Legacy passage credit must not announce a finale whose required homecoming flag is missing.");
            var finalMap = Map("astral-reverie");
            Assert.That(session.CompleteNode(finalMap, finalMap.Nodes.Single(node => node.Id == "world-passage")), Is.True);
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("story complete"));
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("ten realms"));
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("Home"));
        }

        [Test]
        public void EverySigilRealmHasAReachableLocalObjectiveAndItsGuardianOpensTheNextRealm()
        {
            WorldSession session = Session(new[] { "verdant-reach/guardian", "tideglass-coast/guardian" });
            string[] main = { "arrival", "keeper", "path-brook", "wild-meadow", "path-bridge", "wild-canopy", "lorekeeper",
                "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
            for (int index = 2; index < WorldIds.Length; index++)
            {
                MapDefinition map = Map(WorldIds[index]);
                Assert.That(session.IsWorldUnlocked(map), Is.True, map.Id);
                Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain(map.DisplayName));
                if (index + 1 < WorldIds.Length) Assert.That(session.IsWorldUnlocked(Map(WorldIds[index + 1])), Is.False);
                foreach (string id in main)
                {
                    MapNodeDefinition node = map.Nodes.Single(candidate => candidate.Id == id);
                    Assert.That(session.CompleteNode(map, node), Is.True, map.Id + "/" + id + ": " + session.LastError);
                    if (id != "guardian") Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain(map.DisplayName));
                }
                Assert.That(session.Progress.HasStoryFlag(map.Id + "-sigil"), Is.True, map.Id);
                if (index + 1 < WorldIds.Length)
                    Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain(Map(WorldIds[index + 1]).DisplayName));
            }
            MapDefinition final = Map(WorldIds.Last());
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("Concord Homecoming"));
            Assert.That(session.CompleteNode(final, final.Nodes.Single(node => node.Id == "world-passage")), Is.True);
            Assert.That(CampaignJournal.Objective(new WorldSession(_path).Progress), Does.Contain("story complete"));
        }

        [Test]
        public void CompletedLegacyFireGuardianAdvancesWithoutNeedingANewSigilFlag()
        {
            WorldSession session = Session(new[] { "verdant-reach/guardian", "tideglass-coast/guardian", "emberfall-peaks/guardian" });
            Assert.That(session.Progress.HasStoryFlag("emberfall-peaks-sigil"), Is.False);
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("Zephyr Heights"));
        }

        private WorldSession Session(IEnumerable<string> completed)
        {
            string Strings(IEnumerable<string> values) => string.Join(",", values.Select(value => "\"" + value + "\""));
            File.WriteAllText(_path, "{\"version\":7,\"completedNodes\":[" + Strings(completed) +
                "],\"storyFlags\":[" + Strings(LanternFlags) + "]}");
            var session = new WorldSession(_path); Assert.That(session.LastError, Is.Empty); return session;
        }
        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
    }
}
