using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    public sealed class CampaignJournalTests
    {
        private string _directory, _path;

        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-star-journal-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
        }
        [TearDown] public void TearDown()
        {
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        private WorldSession Session(IEnumerable<string> flags)
        {
            string Strings(IEnumerable<string> values) => string.Join(",", values.Select(value => "\"" + value + "\""));
            File.WriteAllText(_path, "{\"version\":7,\"storyFlags\":[" + Strings(flags) + "]}");
            var session = new WorldSession(_path); Assert.That(session.LastError, Is.Empty); return session;
        }

        private static IEnumerable<string> Done(StoryWorld world, int steps) => world.Beats.Take(steps).Select(beat => AdventureFlags.Done(beat.Id));

        [Test] public void ANewPlayerIsToldToMeetTheFirstKeeper()
        {
            var session = Session(new string[0]);
            Assert.That(CampaignJournal.Objective(session.Progress), Is.EqualTo("Verdant Reach — Meet Lira at the village edge."));
            Assert.That(CampaignJournal.TryGetDestination(session.Progress, out string map, out string node), Is.True);
            Assert.That(map, Is.EqualTo("verdant-reach"));
            Assert.That(node, Is.EqualTo(FallingStarStory.Find("verdant-reach").Beats[0].NodeId));
        }

        [Test] public void TheObjectiveIsAlwaysTheFirstUnfinishedStepWhereverThatPlaceIs()
        {
            var verdant = FallingStarStory.Find("verdant-reach");
            for (int done = 0; done < verdant.Beats.Length; done++)
            {
                var session = Session(Done(verdant, done));
                var expected = verdant.Beats[done];
                Assert.That(CampaignJournal.Objective(session.Progress), Is.EqualTo(verdant.Name + " — " + expected.Objective + "."));
                CampaignJournal.TryGetDestination(session.Progress, out _, out string node);
                Assert.That(node, Is.EqualTo(expected.NodeId), "Step " + (done + 1) + " is where the arrow points, ahead or behind the player.");
            }
        }

        [Test] public void FinishingAWorldMovesTheJourneyToTheNextWorldInOrder()
        {
            var flags = new List<string>();
            for (int index = 0; index < FallingStarStory.Worlds.Length; index++)
            {
                var world = FallingStarStory.Worlds[index];
                var session = Session(flags);
                Assert.That(CampaignJournal.Objective(session.Progress), Does.StartWith(world.Name + " — "), world.Id);
                CampaignJournal.TryGetDestination(session.Progress, out string map, out _);
                Assert.That(map, Is.EqualTo(world.Id));
                flags.AddRange(Done(world, FallingStarStory.BeatsPerWorld));
            }
        }

        [Test] public void AfterAllTenWorldsTheJourneyGoesHomeAndThenIsComplete()
        {
            var flags = FallingStarStory.Worlds.SelectMany(world => Done(world, FallingStarStory.BeatsPerWorld)).ToList();
            var session = Session(flags);
            Assert.That(CampaignJournal.Objective(session.Progress), Does.StartWith("Home"));
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Not.Contain("story complete"));
            CampaignJournal.TryGetDestination(session.Progress, out string map, out _);
            Assert.That(map, Is.EqualTo("home"));
            flags.Add(AdventureFlags.EpilogueDone);
            session = Session(flags);
            Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("story complete"));
            Assert.That(CampaignJournal.TryGetDestination(session.Progress, out _, out _), Is.False);
        }

        [Test] public void ReadingTheJournalNeverSavesProgress()
        {
            var session = Session(Done(FallingStarStory.Find("verdant-reach"), 3));
            string before = File.ReadAllText(_path);
            CampaignJournal.Objective(session.Progress);
            CampaignJournal.TryGetDestination(session.Progress, out _, out _);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before), "Reading the journal must never save progress.");
        }
    }
}
