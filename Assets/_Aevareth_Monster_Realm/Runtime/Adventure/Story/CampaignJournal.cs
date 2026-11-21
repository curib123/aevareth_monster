namespace Aevareth.Adventure
{
    /// <summary>Read-only main-story directions. Scenario sessions use their single saved quest cursor.</summary>
    public static class CampaignJournal
    {
        public static string Title => FallingStarStory.Name;

        public static string ObjectiveFor(WorldSession session) => session == null ? string.Empty :
            session.ScenariosEnabled ? session.GetMainScenarioObjective() : Objective(session.Progress);

        public static bool TryGetDestinationFor(WorldSession session, out string mapId, out string nodeId)
        {
            mapId = null; nodeId = null;
            if (session == null) return false;
            if (!session.ScenariosEnabled) return TryGetDestination(session.Progress, out mapId, out nodeId);
            var quest = session.ScenarioCatalog.FindScenario(session.Progress.MainScenarioId);
            var node = quest != null ? session.GetActiveScenarioNode(quest.Id) : null;
            if (quest == null || node == null || string.IsNullOrWhiteSpace(node.LocationId)) return false;
            mapId = quest.WorldId; nodeId = node.LocationId;
            return true;
        }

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
