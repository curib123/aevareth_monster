using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>Read-only directions; inspecting the route never moves, saves, or enters encounters.</summary>
    public static class ExplorationGuidance
    {
        public static MapNodeDefinition NextStep(WorldSession session, MapDefinition map)
        {
            if (session == null || map == null || map.Nodes == null || !session.IsWorldUnlocked(map)) return null;
            MapNodeDefinition current = session.GetCurrentNode(map);
            if (current == null) return null;
            if (FreshEvent(session, map, current)) return current;
            var nodes = new Dictionary<string, MapNodeDefinition>(StringComparer.Ordinal);
            foreach (MapNodeDefinition node in map.Nodes)
                if (node != null && !string.IsNullOrEmpty(node.Id)) nodes[node.Id] = node;
            var queue = new Queue<MapNodeDefinition>();
            var visited = new HashSet<string>(StringComparer.Ordinal) { current.Id };
            var firstSteps = new Dictionary<string, MapNodeDefinition>(StringComparer.Ordinal);
            queue.Enqueue(current);
            MapNodeDefinition fallback = null;
            RealmAdventureCatalog catalog = RealmAdventureCatalog.Load();
            while (queue.Count > 0)
            {
                MapNodeDefinition from = queue.Dequeue();
                foreach (string id in from.NeighborNodeIds ?? Array.Empty<string>())
                {
                    if (!nodes.TryGetValue(id, out MapNodeDefinition next) || visited.Contains(id) ||
                        !Connected(next, from.Id) || !session.IsNodeVisible(map, next) ||
                        (!session.Progress.HasCompleted(map.Id, id) && !session.IsUnlocked(map, next))) continue;
                    visited.Add(id);
                    MapNodeDefinition first = from == current ? next : firstSteps[from.Id];
                    firstSteps[id] = first;
                    if (FreshEvent(session, map, next))
                    {
                        // A story-first route is preferred to branching side quests.
                        // Side quests remain in the saved map and can be revisited outside
                        // the guided field; they only become guidance when no main route is ready.
                        if (next.IsStory && !IsOptionalQuest(session, map, next, catalog)) return first;
                        if (fallback == null) fallback = first;
                    }
                    queue.Enqueue(next);
                }
            }
            return fallback;
        }

        public static string ActionLabel(WorldSession session, MapDefinition map, MapNodeDefinition node)
        {
            if (session == null || map == null || node == null || !session.HasNodeEvent(map, node)) return "RECENTER";
            switch (node.Trigger)
            {
                case NodeTrigger.Npc: return "TALK";
                case NodeTrigger.Wild: return "ENCOUNTER";
                case NodeTrigger.Trainer:
                case NodeTrigger.Boss: return "CHALLENGE";
                case NodeTrigger.Treasure: return "SEARCH";
                case NodeTrigger.Portal: return "PASSAGE";
                default: return "CONTINUE";
            }
        }

        public static int HabitatSpeciesCount(MapDefinition map, MapNodeDefinition node)
        {
            MonsterDefinition[] pool = node != null && node.WildPool != null && node.WildPool.Length > 0
                ? node.WildPool : map?.EncounterPool;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (pool != null)
                foreach (MonsterDefinition monster in pool)
                    if (monster != null && !string.IsNullOrEmpty(monster.Id)) ids.Add(monster.Id);
            return ids.Count;
        }

        private static bool FreshEvent(WorldSession session, MapDefinition map, MapNodeDefinition node)
        {
            var activity = session.GetAdventureActivity(map, node);
            if (activity != null)
            {
                // Camps are freely repeatable; treating them as unfinished story
                // strands the GO NEXT button at the same rest stop forever.
                if (activity.Kind == AdventureKind.Camp) return false;
                if (session.IsAdventureComplete(activity.Id) || activity.Postgame && !session.PostgameUnlocked ||
                    !PostgameRules.HasFlags(session.Progress, activity.RequiredFlags)) return false;
                foreach (var choice in activity.Choices ?? Array.Empty<AdventureChoice>())
                    if (choice != null && choice.Correct && PostgameRules.HasFlags(session.Progress, choice.RequiredFlags)) return true;
                return false;
            }
            return session.HasNodeEvent(map, node) && (!session.Progress.HasCompleted(map.Id, node.Id) ||
                session.GetActiveStoryPhase(map, node) != null ||
                (node.Trigger == NodeTrigger.Treasure || node.Trigger == NodeTrigger.Portal) &&
                !string.IsNullOrWhiteSpace(node.GrantedStoryFlag) && !session.Progress.HasStoryFlag(node.GrantedStoryFlag));
        }
        private static bool IsOptionalQuest(WorldSession session, MapDefinition map, MapNodeDefinition node,
            RealmAdventureCatalog catalog)
        {
            AdventureActivity activity = session.GetAdventureActivity(map, node);
            if (activity == null || catalog?.Quests == null) return false;
            foreach (RealmQuest quest in catalog.Quests)
                if (quest != null && quest.Id == activity.QuestId) return quest.Optional;
            return false;
        }

        private static bool Connected(MapNodeDefinition node, string id) =>
            node.NeighborNodeIds != null && Array.IndexOf(node.NeighborNodeIds, id) >= 0;
    }
}
