using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>Read-only directions; inspecting the route never moves, saves, or enters encounters.</summary>
    public static partial class ExplorationGuidance
    {
        public static MapNodeDefinition NextStep(WorldSession session, MapDefinition map)
        {
            if (session == null || map == null || map.Nodes == null || !session.IsWorldUnlocked(map)) return null;
            MapNodeDefinition current = session.GetCurrentNode(map);
            if (current == null) return null;
            if (TryStoryStep(session, map, current, out MapNodeDefinition storyStep)) return storyStep;
            if (FreshEvent(session, map, current)) return current;
            var nodes = new Dictionary<string, MapNodeDefinition>(StringComparer.Ordinal);
            foreach (MapNodeDefinition node in map.Nodes)
                if (node != null && !string.IsNullOrEmpty(node.Id)) nodes[node.Id] = node;
            var queue = new Queue<MapNodeDefinition>();
            var visited = new HashSet<string>(StringComparer.Ordinal) { current.Id };
            var firstSteps = new Dictionary<string, MapNodeDefinition>(StringComparer.Ordinal);
            queue.Enqueue(current);
            MapNodeDefinition fallback = null;
            MapNodeDefinition primaryFallback = null;
            MapNodeDefinition mainStep = null;
            int mainIndex = int.MaxValue;
            RealmAdventureCatalog catalog = session.AdventureCatalog;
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
                        // The newly authored main route is sequential even when its nodes
                        // have Trigger=None and IsStory=false. Honor chapter activity order.
                        AdventureActivity activity = session.GetAdventureActivity(map, next);
                        int order = MainOrder(catalog, map.Id, activity?.Id);
                        if (order < mainIndex) { mainIndex = order; mainStep = first; }
                        else if (order == int.MaxValue && next.IsStory &&
                                 !IsOptionalQuest(activity, catalog) && primaryFallback == null) primaryFallback = first;
                        else if (order == int.MaxValue && fallback == null) fallback = first;
                    }
                    queue.Enqueue(next);
                }
            }
            return mainStep ?? primaryFallback ?? fallback;
        }

        public static string ActionLabel(WorldSession session, MapDefinition map, MapNodeDefinition node)
        {
            if(!RequiresContextAction(session,map,node))return "Continue";
            return node.Trigger==NodeTrigger.Treasure||session.GetAdventureActivity(map,node)?.Kind==AdventureKind.Supply?"Open":"Talk";
        }

        public static bool RequiresContextAction(WorldSession session,MapDefinition map,MapNodeDefinition node)
        {
            if(!HasUnfinishedInteraction(session,map,node))return false;
            var activity=session.GetAdventureActivity(map,node);
            if(node.Trigger==NodeTrigger.Treasure||activity?.Kind==AdventureKind.Supply)return true;
            return (node.Trigger==NodeTrigger.Npc||activity!=null)&&!node.IsStory&&MainOrder(session.AdventureCatalog,map.Id,activity?.Id)==int.MaxValue;
        }

        public static bool HasUnfinishedInteraction(WorldSession session,MapDefinition map,MapNodeDefinition node)
        {
            if(session==null||map==null||node==null)return false;
            var activity=session.GetAdventureActivity(map,node);
            if(activity?.Kind==AdventureKind.Camp)return !session.IsAdventureComplete(activity.Id);
            if(activity==null && session.IsStandaloneGameplayNode(map,node))return session.HasNodeEvent(map,node);
            return FreshEvent(session,map,node);
        }

        public static MapNodeDefinition StepTo(WorldSession session,MapDefinition map,MapNodeDefinition destination)
        {
            if(session==null||map?.Nodes==null||destination==null||!session.IsWorldUnlocked(map))return null;
            return new StoryRoute(session,map).FirstStep(destination);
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
                if (!session.IsLocalJobActionAvailable(activity) || session.IsAdventureComplete(activity.Id) || activity.Postgame && !session.PostgameUnlocked ||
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
        private static int MainOrder(RealmAdventureCatalog catalog, string mapId, string activityId)
        {
            if (catalog?.Chapters == null || string.IsNullOrEmpty(activityId)) return int.MaxValue;
            foreach (RealmChapter chapter in catalog.Chapters)
            {
                if (chapter == null || chapter.MapId != mapId || chapter.MainActivityIds == null) continue;
                for (int i = 0; i < chapter.MainActivityIds.Length; i++)
                    if (chapter.MainActivityIds[i] == activityId) return i;
            }
            return int.MaxValue;
        }

        private static bool IsOptionalQuest(AdventureActivity activity, RealmAdventureCatalog catalog)
        {
            if (activity == null || catalog?.Quests == null) return false;
            foreach (RealmQuest quest in catalog.Quests)
                if (quest != null && quest.Id == activity.QuestId) return quest.Optional;
            return false;
        }

        private static bool Connected(MapNodeDefinition node, string id) =>
            node.NeighborNodeIds != null && Array.IndexOf(node.NeighborNodeIds, id) >= 0;
    }
}
