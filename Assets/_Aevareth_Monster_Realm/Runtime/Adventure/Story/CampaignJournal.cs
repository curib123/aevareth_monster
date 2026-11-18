namespace Aevareth.Adventure
{
    /// <summary>Derives the next story step from the saved, migration-safe main-story milestones of the Falling Star.</summary>
    public static class CampaignJournal
    {
        public static string Title => FallingStarStory.Name;

        /// <summary>The one primary HUD objective for a chapter's next main stop: its short instruction when authored.</summary>
        public static string StopObjective(RealmChapter chapter, AdventureActivity activity) =>
            chapter.Title + " · " + (string.IsNullOrWhiteSpace(activity.Objective)
                ? activity.Title + ". Follow its clue in the Journey Journal." : activity.Objective);

        private static StoryBeat NextBeat(WorldProgress p, out StoryWorld world)
        {
            foreach (var candidate in FallingStarStory.Worlds)
                foreach (var beat in candidate.Beats)
                    if (p == null || !p.HasStoryFlag(AdventureFlags.Done(beat.Id)))
                    {
                        world = candidate;
                        if (beat.Number == 5)
                            foreach (var link in LocalAdventure.Investigations(candidate.Index))
                                if (!p.HasStoryFlag(AdventureFlags.Done(link.Id(candidate.Id))))
                                    return new StoryBeat { WorldId=candidate.Id, NodeId=link.SiteNode, Objective=link.Title };
                        return beat;
                    }
            world = null;
            return null;
        }

        /// <summary>Location of the next main-story step; this reads saved milestones only.</summary>
        public static bool TryGetDestination(WorldProgress p, out string mapId, out string nodeId)
        {
            var beat = NextBeat(p, out var world);
            if (beat != null) { mapId = world.Id; nodeId = beat.NodeId; return true; }
            mapId = "home"; nodeId = null;
            return p != null && !p.HasStoryFlag(AdventureFlags.EpilogueDone);
        }

        /// <summary>Short, plain next step in the form "Place — what to do". Reading it never writes a save.</summary>
        public static string Objective(WorldProgress p)
        {
            var beat = NextBeat(p, out var world);
            if (beat != null) return world.Name + " — " + beat.Objective + ".";
            if (p != null && !p.HasStoryFlag(AdventureFlags.EpilogueDone))
                return "Home — celebrate with your companions. Rest happens automatically.";
            return "The Falling Star is restored — story complete. Enjoy exploring with your companions.";
        }

        public static string Story => "A dark star fell from the sky and broke into pieces. One piece landed in each of the ten worlds, " +
            "and each one caused a problem: vines, silence, cold flames, missing wind, and more. " +
            "Help the keepers, calm the Guardians and follow the trail of fragments. " +
            "In the last world, the star's core waits. Every companion you befriend has a place waiting at Home.";
    }
}
