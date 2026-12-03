using System.Collections;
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
        [UnityTest]
        public IEnumerator MigratedCampaignKeepsItsProgressAndShowsTheCurrentOriginGate()
        {
            string completed = string.Join(",", PostgameRules.WorldIds.Select(id => "\"" + id + "/guardian\""));
            string flags = string.Join(",", PostgameRules.FinalStoryFlags.Select(flag => "\"" + flag + "\""));
            File.WriteAllText(WorldPath, "{\"version\":12,\"currentMapId\":\"verdant-reach\",\"completedNodes\":[" +
                completed + "],\"storyFlags\":[" + flags + "]}");
            yield return LoadScene(HomePath);
            var world = AppRoot.Instance.World;
            var catalog = RealmAdventureCatalog.Load();
            string saved = File.ReadAllText(WorldPath);
            Assert.That(world.CanBeginEpilogue(catalog), Is.True, "The migration retains the earned legacy milestones.");
            Assert.That(world.IsPostgameAdventureAvailable, Is.False);
            Assert.That(world.IsPostgameAdventureActive, Is.False);

            yield return Click(ActiveCommerceButton("Realm Journal Button"));
            yield return Click(ActiveCommerceButton("Journal Challenge Tab"));
            var journal = SceneComponent<AdventureJournalView>();
            Assert.That(journal.IsOpen, Is.True);
            var labels = journal.GetComponentsInChildren<Text>();
            Assert.That(labels.Single(label => label.name == "Postgame Requirement").text, Is.EqualTo("Endless Adventure"));
            Assert.That(labels.Single(label => label.name == "Postgame Gate Detail").text,
                Does.Contain("After Eclipse Eternum, the passage to Origin Realm opens."));
            Assert.That(journal.GetComponentsInChildren<Button>()
                .Any(button => button.name == "Complete Home Epilogue" || button.name.StartsWith("BeginChallenge_")), Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            var restored = new WorldSession(WorldPath);
            foreach (string flag in PostgameRules.FinalStoryFlags)
                Assert.That(restored.Progress.HasStoryFlag(flag), Is.True, flag);
            Assert.That(restored.CanBeginEpilogue(catalog), Is.True);
            Assert.That(restored.IsPostgameAdventureAvailable, Is.False);
            Assert.That(restored.IsPostgameAdventureActive, Is.False);
        }
    }
}
