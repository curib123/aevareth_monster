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
    /// same saved milestones as <see cref="CampaignJournal"/> and never mentions anything the player has not yet done.
    /// </summary>
    public static class StoryChronicle
    {
        public static string Heading => "The Story So Far";

        public static string EmptyText =>
            "Your tale has not begun yet. Find Lira at the forest lantern in Verdant Reach, and the first page will write itself.";

        /// <summary>One calm line for the Journal header: how far the tale has been written, never what to do next.</summary>
        public static string Recap(WorldProgress p)
        {
            var pages = Entries(p);
            if (pages.Count == 0) return "Your tale is waiting for its first page.";
            string written = pages.Count == 1 ? "1 page of your tale is written." : pages.Count + " pages of your tale are written.";
            return written + " The latest: " + pages[pages.Count - 1].Title + ".";
        }

        /// <summary>Pages for everything completed so far, in the order they happened.</summary>
        public static IReadOnlyList<ChronicleEntry> Entries(WorldProgress p)
        {
            var pages = new List<ChronicleEntry>();
            if (p == null) return pages;
            if (!p.HasStoryFlag("lanterns-heart-failing")) return pages;

            pages.Add(new ChronicleEntry("A Fading Light",
                "The lanterns of Verdant Reach were growing dim. Lira asked for your help, and you promised to find out why."));
            if (p.HasCompleted("verdant-reach", "guardian"))
                pages.Add(new ChronicleEntry("The Forest's Trust",
                    "You followed the forest trail and met the Crown Guardian. It tested you, then gave you its blessing."));
            if (p.HasStoryFlag("lanterns-sea-beacon"))
                pages.Add(new ChronicleEntry("Across Root and Wave",
                    "A lantern passage carried you over the water to Tideglass Coast, where Mira tends the harbour beacon. Its song had gone quiet too."));
            if (p.HasStoryFlag("lanterns-echo-pearl"))
                pages.Add(new ChronicleEntry("The Lost Song",
                    "Deep in the sunken ruins, inside an old shipwreck, you found the echo pearl. It still hummed a song nobody remembered."));
            if (p.HasStoryFlag("lanterns-hidden-root-open"))
                pages.Add(new ChronicleEntry("A Memory in the Roots",
                    "When Lira heard the pearl's song, the old roots parted and showed a hidden path through the forest."));
            if (p.HasStoryFlag("lanterns-root-spark"))
                pages.Add(new ChronicleEntry("The Hidden Heart",
                    "At the Hollow Heart you faced the Root Warden and won a living spark of light, warm in your hands."));
            if (p.HasStoryFlag("lanterns-beacon-restored"))
                pages.Add(new ChronicleEntry("Lanterns Beneath the Tide",
                    "You carried the spark back to Mira. The harbour beacon woke up and its light shone across the water again."));
            if (p.HasStoryFlag("lanterns-homecoming"))
                pages.Add(new ChronicleEntry("A New Dawn",
                    "You told Lira what had happened and shared the restored song. Both lanterns glowed, root and wave together."));
            if (p.HasStoryFlag("sanctuary-epilogue"))
                pages.Add(new ChronicleEntry("A Place to Belong",
                    "Back Home, your companions gathered around you to celebrate. There is always a warm place to rest here."));
            if (p.HasCompleted("tideglass-coast", "guardian"))
                pages.Add(new ChronicleEntry("The Tidekeeper's Trust",
                    "You climbed the coast trail and won the trust of Tideglass Coast's Crown Guardian. The lantern road to Emberfall Peaks opened."));

            var worlds = CampaignJournal.SigilWorldIds;
            var names = CampaignJournal.SigilWorldNames;
            for (int i = 0; i < worlds.Length; i++)
            {
                string id = worlds[i], name = names[i];
                if (p.HasCompleted(id, "keeper") || p.HasStoryFlag(id + "-welcomed"))
                    pages.Add(new ChronicleEntry(name + ": A Warm Welcome",
                        CampaignJournal.Keepers[i] + " met you at the edge of " + name + " and told you the old story of its sigil, and why it might join the others."));
                if (p.HasCompleted(id, "lorekeeper") || p.HasStoryFlag(id + "-oath"))
                    pages.Add(new ChronicleEntry(name + ": A Promise Heard",
                        "You made friends with the wild companions there and listened at " + CampaignJournal.Promises[i] + ", where the realm's promise was spoken aloud."));
                if (p.HasCompleted(id, "sentinel"))
                    pages.Add(new ChronicleEntry(name + ": The Sentinel Steps Aside",
                        "The shrine sentinel heard the promise you carried and let you pass to the sigil altar."));
                if (p.HasCompleted(id, "shrine"))
                    pages.Add(new ChronicleEntry(name + ": The Sigil Shrine",
                        "Above the gate, the sigil shrine glowed softly as you stood before it."));
                if (p.HasCompleted(id, "guardian"))
                    pages.Add(new ChronicleEntry(name + ": The Guardian's Answer",
                        "The Crown Guardian tested you, then trusted you, and its sigil joined the circle of realms. " +
                        (i + 1 < worlds.Length ? "The road to " + names[i + 1] + " opened." : "The way back to Verdant Reach opened.")));
            }
            if (p.HasStoryFlag("concord-homecoming"))
                pages.Add(new ChronicleEntry("Concord Homecoming",
                    "All ten guardians had answered. You followed the passage beside Astral Reverie's crown back to Verdant Reach, and your companions welcomed you Home."));
            if (p.HasStoryFlag(AdventureFlags.EpilogueDone))
                pages.Add(new ChronicleEntry("The Concord Shines",
                    "All ten realms now answer one another. Home is full of friends, and every road is open for you to explore."));
            return pages;
        }
    }
}
