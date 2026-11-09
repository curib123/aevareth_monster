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
        private static readonly string[] Lantern = { "lanterns-heart-failing", "lanterns-sea-beacon", "lanterns-echo-pearl",
            "lanterns-hidden-root-open", "lanterns-root-spark", "lanterns-beacon-restored", "lanterns-homecoming", "sanctuary-epilogue" };
        private static readonly string[] Worlds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach",
            "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
        private string _folder, _path;

        [SetUp] public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethChronicleTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        private WorldProgress Progress(IEnumerable<string> flags, IEnumerable<string> completed = null)
        {
            string Strings(IEnumerable<string> values) => string.Join(",", (values ?? new string[0]).Select(value => "\"" + value + "\""));
            File.WriteAllText(_path, "{\"version\":7,\"completedNodes\":[" + Strings(completed) + "],\"storyFlags\":[" + Strings(flags) + "]}");
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Empty);
            return session.Progress;
        }

        private static string[] Titles(WorldProgress progress) => StoryChronicle.Entries(progress).Select(entry => entry.Title).ToArray();

        [Test] public void ATaleThatHasNotBegunHasNoPagesAndSaysHowToStart()
        {
            Assert.That(StoryChronicle.Entries(Progress(new string[0])), Is.Empty);
            Assert.That(StoryChronicle.EmptyText, Does.Contain("Lira"));
            Assert.That(StoryChronicle.Entries(null), Is.Empty);
        }

        [Test] public void OnlyTheFirstPageExistsUntilMoreHasBeenDoneAndNothingAheadIsMentioned()
        {
            var pages = StoryChronicle.Entries(Progress(new[] { Lantern[0] }));
            Assert.That(pages.Select(page => page.Title), Is.EqualTo(new[] { "A Fading Light" }));
            string all = string.Join(" ", pages.Select(page => page.Title + " " + page.Text));
            foreach (string future in new[] { "Mira", "Tideglass", "echo pearl", "Emberfall", "Root Warden", "Concord" })
                Assert.That(all, Does.Not.Contain(future), "A page must never reveal what the player has not done yet: " + future);
        }

        [Test] public void PagesAreAddedInTheOrderThingsHappen()
        {
            int previous = 0; string[] previousTitles = new string[0];
            for (int count = 1; count <= Lantern.Length; count++)
            {
                var titles = Titles(Progress(Lantern.Take(count)));
                Assert.That(titles.Length, Is.GreaterThanOrEqualTo(previous));
                Assert.That(titles.Take(previousTitles.Length), Is.EqualTo(previousTitles), "Earlier pages never change or move.");
                previous = titles.Length; previousTitles = titles;
            }
            Assert.That(previousTitles, Is.EqualTo(new[] { "A Fading Light", "Across Root and Wave", "The Lost Song", "A Memory in the Roots", "The Hidden Heart",
                "Lanterns Beneath the Tide", "A New Dawn", "A Place to Belong" }));
        }

        [Test] public void AGuardianPageAppearsOnlyAfterTheGuardianIsBeaten()
        {
            Assert.That(Titles(Progress(new[] { Lantern[0] })), Does.Not.Contain("The Forest's Trust"));
            Assert.That(Titles(Progress(new[] { Lantern[0] }, new[] { "verdant-reach/guardian" })), Does.Contain("The Forest's Trust"));
        }

        [Test] public void AWorldTellsOnlyTheStepsDoneThereAndNeverTheNextWorld()
        {
            var pages = StoryChronicle.Entries(Progress(Lantern, new[] { "verdant-reach/guardian", "tideglass-coast/guardian", "emberfall-peaks/keeper" }));
            var titles = pages.Select(page => page.Title).ToArray();
            Assert.That(titles, Does.Contain("Emberfall Peaks: A Warm Welcome"));
            Assert.That(titles.Any(title => title.StartsWith("Emberfall Peaks") && title.Contains("Sentinel")), Is.False);
            Assert.That(titles.Any(title => title.Contains("Guardian's Answer")), Is.False);
            string text = string.Join(" ", pages.Where(page => page.Title.StartsWith("Emberfall")).Select(page => page.Text));
            Assert.That(text, Does.Contain("Kael"));
            Assert.That(text, Does.Not.Contain("Zephyr"), "The next world is not mentioned until it has opened.");
        }

        [Test] public void AFinishedJourneyTellsTheWholeTaleEndingWithTheConcord()
        {
            var completed = Worlds.Select(id => id + "/guardian").Concat(Worlds.Skip(2).SelectMany(id => new[] { id + "/keeper", id + "/lorekeeper", id + "/sentinel", id + "/shrine" }));
            var pages = StoryChronicle.Entries(Progress(Lantern.Concat(new[] { "concord-homecoming", AdventureFlags.EpilogueDone }), completed)).ToArray();
            Assert.That(pages.First().Title, Is.EqualTo("A Fading Light"));
            Assert.That(pages.Last().Title, Is.EqualTo("The Concord Shines"));
            Assert.That(pages.Select(page => page.Title), Does.Contain("Concord Homecoming"));
            Assert.That(pages.Count(page => page.Title.EndsWith("The Guardian's Answer")), Is.EqualTo(8));
            Assert.That(pages.Select(page => page.Title).Distinct().Count(), Is.EqualTo(pages.Length), "Every page is its own page.");
        }

        [Test] public void EveryPageIsPlainLanguageAScreenCanHold()
        {
            var completed = Worlds.Select(id => id + "/guardian").Concat(Worlds.Skip(2).SelectMany(id => new[] { id + "/keeper", id + "/lorekeeper", id + "/sentinel", id + "/shrine" }));
            var pages = StoryChronicle.Entries(Progress(Lantern.Concat(new[] { "concord-homecoming", AdventureFlags.EpilogueDone }), completed));
            string[] technical = { "flag", "node", "quest", "objective", "adventure-", "tower", "id ", "step ", "complete", "/", "_", "TODO", "Next:" };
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

            string one = StoryChronicle.Recap(Progress(new[] { Lantern[0] }));
            Assert.That(one, Is.EqualTo("1 page of your tale is written. The latest: A Fading Light."));
            foreach (string future in new[] { "Mira", "Tideglass", "echo pearl" })
                Assert.That(one, Does.Not.Contain(future), "The recap must not reveal what has not been done: " + future);

            string many = StoryChronicle.Recap(Progress(Lantern.Take(4)));
            Assert.That(many, Is.EqualTo("4 pages of your tale are written. The latest: A Memory in the Roots."));

            foreach (string guidance in new[] { "Next", "Go to", "Find ", "Talk to", "Reach", "objective", "quest" })
                Assert.That(many, Does.Not.Contain(guidance), "The recap is a record, not an instruction: " + guidance);
        }

        [Test] public void ReadingTheChronicleNeverChangesTheSave()
        {
            var progress = Progress(Lantern, new[] { "verdant-reach/guardian" });
            string before = File.ReadAllText(_path);
            StoryChronicle.Entries(progress);
            StoryChronicle.Entries(progress);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }
    }
}
