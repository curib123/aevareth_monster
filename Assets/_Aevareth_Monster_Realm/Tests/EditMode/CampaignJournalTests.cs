using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>With the Falling Star removed, no main story is authored: the Journal shows no objective or destination.</summary>
    public sealed class CampaignJournalTests
    {
        private string _directory;

        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-journal-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }

        [Test]
        public void WithoutAMainStoryTheJournalHasNoObjectiveDestinationOrPages()
        {
            var session = new WorldSession(Path.Combine(_directory, "world-progress.json"));
            Assert.That(CampaignJournal.Objective(session.Progress), Is.Empty);
            Assert.That(CampaignJournal.ObjectiveFor(session), Is.Empty);
            Assert.That(CampaignJournal.TryGetDestination(session.Progress, out string map, out string node), Is.False);
            Assert.That(map, Is.Null); Assert.That(node, Is.Null);
            Assert.That(StoryChronicle.Entries(session.Progress), Is.Empty);
            Assert.That(StoryChronicle.EmptyText, Does.Not.Contain("Lira").And.Not.Contain("Falling Star"));
        }

        [Test]
        public void ReadingTheJournalNeverSavesProgress()
        {
            string path = Path.Combine(_directory, "world-progress.json");
            var session = new WorldSession(path);
            CampaignJournal.ObjectiveFor(session);
            StoryChronicle.RecapFor(session);
            Assert.That(File.Exists(path), Is.False);
        }
    }
}
