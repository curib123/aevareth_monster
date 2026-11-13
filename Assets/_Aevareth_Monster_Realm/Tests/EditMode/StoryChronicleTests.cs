using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Journal's "Story So Far": only what is done, in plain storybook language.</summary>
    public sealed class StoryChronicleTests
    {
        private string _folder, _path;

        [SetUp] public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethChronicleTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        private WorldProgress Progress(IEnumerable<string> flags)
        {
            string Strings(IEnumerable<string> values) => string.Join(",", values.Select(value => "\"" + value + "\""));
            File.WriteAllText(_path, "{\"version\":7,\"storyFlags\":[" + Strings(flags) + "]}");
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Empty);
            return session.Progress;
        }

        private static string[] Done(string worldId, int steps) =>
            FallingStarStory.Find(worldId).Beats.Take(steps).Select(beat => AdventureFlags.Done(beat.Id)).ToArray();

        private static string[] Everything() =>
            FallingStarStory.Worlds.SelectMany(world => Done(world.Id, FallingStarStory.BeatsPerWorld)).ToArray();

        private static string[] Titles(WorldProgress progress) => StoryChronicle.Entries(progress).Select(entry => entry.Title).ToArray();

        [Test] public void ATaleThatHasNotBegunHasNoPagesAndSaysHowToStart()
        {
            Assert.That(StoryChronicle.Entries(Progress(new string[0])), Is.Empty);
            Assert.That(StoryChronicle.EmptyText, Does.Contain("Lira"));
            Assert.That(StoryChronicle.Entries(null), Is.Empty);
        }

        [Test] public void OnlyTheFirstPageExistsUntilMoreHasBeenDoneAndNothingAheadIsMentioned()
        {
            var pages = StoryChronicle.Entries(Progress(Done("verdant-reach", 1)));
            Assert.That(pages.Select(page => page.Title), Is.EqualTo(new[] { "Verdant Reach: A Call for Help" }));
            string all = string.Join(" ", pages.Select(page => page.Title + " " + page.Text));
            foreach (string future in new[] { "Mira", "Tideglass", "Emberfall", "Guardian", "star core" })
                Assert.That(all, Does.Not.Contain(future), "A page must never reveal what the player has not done yet: " + future);
        }

        [Test] public void PagesAreAddedInTheOrderThingsHappen()
        {
            var flags = FallingStarStory.Worlds.Take(2).SelectMany(world => Done(world.Id, FallingStarStory.BeatsPerWorld)).ToArray();
            string[] previousTitles = new string[0];
            for (int count = 1; count <= flags.Length; count++)
            {
                var titles = Titles(Progress(flags.Take(count)));
                Assert.That(titles.Take(previousTitles.Length), Is.EqualTo(previousTitles), "Earlier pages never change or move.");
                previousTitles = titles;
            }
            Assert.That(previousTitles, Is.EqualTo(new[]
            {
                "Verdant Reach: A Call for Help", "Verdant Reach: The Dark Fragment", "Verdant Reach: The Guardian's Trust", "Verdant Reach: A Brighter World",
                "Tideglass Coast: A Call for Help", "Tideglass Coast: The Dark Fragment", "Tideglass Coast: The Guardian's Trust", "Tideglass Coast: A Brighter World",
            }));
        }

        [Test] public void AGuardianPageAppearsOnlyAfterTheGuardianStepIsDone()
        {
            Assert.That(Titles(Progress(Done("verdant-reach", 5))), Does.Not.Contain("Verdant Reach: The Guardian's Trust"));
            Assert.That(Titles(Progress(Done("verdant-reach", 6))), Does.Contain("Verdant Reach: The Guardian's Trust"));
        }

        [Test] public void AWorldTellsOnlyTheStepsDoneThereAndNeverTheNextWorld()
        {
            var flags = Done("verdant-reach", 7).Concat(Done("tideglass-coast", 7)).Concat(Done("emberfall-peaks", 1));
            var pages = StoryChronicle.Entries(Progress(flags));
            var titles = pages.Select(page => page.Title).ToArray();
            Assert.That(titles, Does.Contain("Emberfall Peaks: A Call for Help"));
            Assert.That(titles.Any(title => title.StartsWith("Emberfall Peaks") && title.Contains("Guardian")), Is.False);
            string text = string.Join(" ", pages.Where(page => page.Title.StartsWith("Emberfall")).Select(page => page.Text));
            Assert.That(text, Does.Contain("Kael"));
            Assert.That(text, Does.Not.Contain("Zephyr"), "The next world is not mentioned until it has opened.");
        }

        [Test] public void AFinishedJourneyTellsTheWholeTaleEndingAtHome()
        {
            var pages = StoryChronicle.Entries(Progress(Everything().Concat(new[] { AdventureFlags.EpilogueDone }))).ToArray();
            Assert.That(pages.First().Title, Is.EqualTo("Verdant Reach: A Call for Help"));
            Assert.That(pages.Last().Title, Is.EqualTo("Home at Last"));
            Assert.That(pages.Select(page => page.Title), Does.Contain("The Falling Star Restored"));
            Assert.That(pages.Count(page => page.Title.EndsWith("The Guardian's Trust")), Is.EqualTo(10));
            Assert.That(pages.Select(page => page.Title).Distinct().Count(), Is.EqualTo(pages.Length), "Every page is its own page.");
        }

        [Test] public void EveryPageIsPlainLanguageAScreenCanHold()
        {
            var pages = StoryChronicle.Entries(Progress(Everything().Concat(new[] { AdventureFlags.EpilogueDone })));
            string[] technical = { "flag", "node", "quest", "objective", "adventure-", "id ","step ", "complete", "/", "_", "TODO", "Next:" };
            foreach (var page in pages)
            {
                Assert.That(page.Title.Length, Is.InRange(5, 52), page.Title);
                Assert.That(page.Text.Length, Is.InRange(40, 260), page.Title);
                Assert.That(page.Text.EndsWith("."), Is.True, page.Title);
                foreach (string word in technical)
                    Assert.That((page.Title + " " + page.Text).Contains(word), Is.False, page.Title + " should not contain '" + word + "'");
                Assert.That(page.Text, Does.Contain(" "), page.Title);
            }
        }

        [Test] public void TheHeaderRecapSaysHowFarTheTaleIsWrittenAndNeverWhatToDoNext()
        {
            Assert.That(StoryChronicle.Recap(null), Does.Contain("waiting"));
            Assert.That(StoryChronicle.Recap(Progress(new string[0])), Does.Contain("first page"));

            string one = StoryChronicle.Recap(Progress(Done("verdant-reach", 1)));
            Assert.That(one, Is.EqualTo("1 page of your tale is written. The latest: Verdant Reach: A Call for Help."));
            foreach (string future in new[] { "Mira", "Tideglass", "Guardian" })
                Assert.That(one, Does.Not.Contain(future), "The recap must not reveal what has not been done: " + future);

            string many = StoryChronicle.Recap(Progress(Done("verdant-reach", 5)));
            Assert.That(many, Is.EqualTo("2 pages of your tale are written. The latest: Verdant Reach: The Dark Fragment."));

            foreach (string guidance in new[] { "Next", "Go to", "Find ", "Talk to", "Reach the", "Reach it", "objective", "quest" })
                Assert.That(many, Does.Not.Contain(guidance), "The recap is a record, not an instruction: " + guidance);
        }

        [Test] public void ReadingTheChronicleNeverChangesTheSave()
        {
            var progress = Progress(Done("verdant-reach", 7));
            string before = File.ReadAllText(_path);
            StoryChronicle.Entries(progress);
            StoryChronicle.Entries(progress);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }
    }
}
