namespace Aevareth.Adventure
{
    /// <summary>
    /// Main-story directions. No main story is authored yet, so outside scenario sessions there is no objective or
    /// destination; scenario sessions use their single saved quest cursor. A new story plugs in here.
    /// </summary>
    public static class CampaignJournal
    {
        public static string Title => "Journey Journal";

        public static string ObjectiveFor(WorldSession session) => session == null ? string.Empty :
            session.GetGameplayObjective() ?? (session.ScenariosEnabled ? session.GetMainScenarioObjective() : Objective(session.Progress));

        public static bool TryGetDestinationFor(WorldSession session, out string mapId, out string nodeId)
        {
            mapId = null; nodeId = null;
            if (session == null) return false;
            var map = System.Array.Find(session.ScenarioCatalog?.Worlds ?? System.Array.Empty<MapDefinition>(),
                world => world != null && world.Id == session.Progress.CurrentMapId);
            if (session.TryGetGameplayObjectiveDestination(map, out nodeId))
            { mapId = map.Id; return true; }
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

        /// <summary>Location of the next main-story step. There is none until a main story is authored.</summary>
        public static bool TryGetDestination(WorldProgress p, out string mapId, out string nodeId)
        {
            mapId = null; nodeId = null;
            return false;
        }

        /// <summary>Short next main-story step. Empty until a main story is authored; reading it never writes a save.</summary>
        public static string Objective(WorldProgress p) => string.Empty;
    }
}
