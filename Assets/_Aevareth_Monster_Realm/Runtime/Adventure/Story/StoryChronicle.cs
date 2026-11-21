using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>One page of the tale so far.</summary>
    public readonly struct ChronicleEntry
    {
        public string Title { get; }
        public string Text { get; }
        public ChronicleEntry(string title, string text) { Title = title; Text = text; }
    }

    /// <summary>
    /// The Journal's "Story So Far": only what has already happened, told as a short storybook rather than a task list. It reads the
    /// same saved steps as <see cref="CampaignJournal"/> and never mentions anything the player has not yet done.
    /// </summary>
    public static class StoryChronicle
    {
        public static string Heading => "The Story So Far";

        public static string EmptyText =>
            "Your tale has not begun yet. Meet Lira in Verdant Reach, and the first page will write itself.";

        public static string EmptyTextFor(WorldSession session) => session != null && session.ScenariosEnabled
            ? "Your quest outcomes and the endings you reach will be recorded here." : EmptyText;

        public static string RecapFor(WorldSession session)
        {
            if (session == null || !session.ScenariosEnabled) return DescribePages(EntriesFor(session));
            int count = EntriesFor(session).Count;
            return count == 0 ? "Your tale is waiting for its first page." : count == 1
                ? "1 page of your tale is written." : count + " pages of your tale are written.";
        }

        /// <summary>Concluded scenario definitions and earned endings only; inactive hidden quests never leak into the recap.</summary>
        public static IReadOnlyList<ChronicleEntry> EntriesFor(WorldSession session)
        {
            if (session == null) return new List<ChronicleEntry>();
            if (!session.ScenariosEnabled) return Entries(session.Progress);
            var pages = new List<ChronicleEntry>();
            foreach (var quest in session.ScenarioCatalog.Scenarios)
            {
                if (quest == null) continue;
                var status = session.Progress.GetScenarioStatus(quest.Id);
                if (status == ScenarioQuestStatus.Completed || status == ScenarioQuestStatus.Failed)
                    pages.Add(new ChronicleEntry(quest.Title, status == ScenarioQuestStatus.Failed
                        ? "This quest ended without completion." : quest.Summary));
            }
            foreach (var ending in session.ScenarioCatalog.ScenarioEndings)
                if (ending != null && session.Progress.GetScenarioEnding(ending.GroupId) == ending.Id)
                    pages.Add(new ChronicleEntry(ending.Title, "An ending you reached."));
            return pages;
        }

        /// <summary>One calm line for the Journal header: how far the tale has been written, never what to do next.</summary>
        public static string Recap(WorldProgress p)
        {
            return DescribePages(Entries(p));
        }

        private static string DescribePages(IReadOnlyList<ChronicleEntry> pages)
        {
            if (pages.Count == 0) return "Your tale is waiting for its first page.";
            string written = pages.Count == 1 ? "1 page of your tale is written." : pages.Count + " pages of your tale are written.";
            return written + " The latest: " + pages[pages.Count - 1].Title + ".";
        }

        private static bool Done(WorldProgress p, StoryBeat beat) => p.HasStoryFlag(AdventureFlags.Done(beat.Id));

        /// <summary>Pages for everything completed so far, in the order they happened.</summary>
        public static IReadOnlyList<ChronicleEntry> Entries(WorldProgress p)
        {
            var pages = new List<ChronicleEntry>();
            if (p == null) return pages;
            foreach (var world in FallingStarStory.Worlds)
            {
                string keeper = world.Keeper.Split(',')[0];
                if (Done(p, world.Beats[0]))
                    pages.Add(new ChronicleEntry(world.Name + ": A Call for Help", keeper + " asked for your help. " + world.Summary));
                if (Done(p, world.Beats[4]))
                    pages.Add(new ChronicleEntry(world.Name + ": The Dark Fragment",
                        "You found a piece of the fallen dark star. Its dark light was hurting " + world.Name + " and its Guardian."));
                if (Done(p, world.Beats[5]))
                    pages.Add(new ChronicleEntry(world.Name + ": The Guardian's Trust",
                        "You and your monsters calmed the Guardian. The dark fragment grew quiet."));
                if (Done(p, world.Last))
                    pages.Add(world.Index + 1 < FallingStarStory.Worlds.Length
                        ? new ChronicleEntry(world.Name + ": A Brighter World", keeper + " thanked you, and " + world.Name + " shone again. A new road lay ahead.")
                        : new ChronicleEntry("The Falling Star Restored", "The star core grew calm, and friends from every world gathered to thank you. The worlds are safe."));
            }
            if (p.HasStoryFlag(AdventureFlags.EpilogueDone))
                pages.Add(new ChronicleEntry("Home at Last",
                    "Back Home, your companions gathered around you to celebrate. Every road is open for you to explore."));
            return pages;
        }
    }
}
