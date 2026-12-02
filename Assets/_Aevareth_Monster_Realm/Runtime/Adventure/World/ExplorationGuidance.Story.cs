using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public static partial class ExplorationGuidance
    {
        /// <summary>The actual story event; NextStep returns the legal connected landing toward it.</summary>
        public static MapNodeDefinition Destination(WorldSession session, MapDefinition map)
        {
            if (session == null || map?.Nodes == null || !session.IsWorldUnlocked(map)) return null;
            return new StoryRoute(session, map).Destination();
        }

        public static bool ShouldReturnHome(WorldSession session, MapDefinition map)
        {
            if (session == null || map == null || session.ScenariosEnabled || session.FirstUnfinishedMainActivity(map.Id) != null) return false;
            return CampaignJournal.TryGetDestination(session.Progress, out string world, out _) && world == "home";
        }

        private static bool TryStoryStep(WorldSession session, MapDefinition map, MapNodeDefinition current,
            out MapNodeDefinition step)
        {
            step = null;
            if (session.ScenariosEnabled)
            {
                var scenarioRoute = new StoryRoute(session, map);
                var scenarioDestination = scenarioRoute.Destination();
                step = scenarioDestination != null ? scenarioRoute.FirstStep(scenarioDestination) : null;
                return true;
            }
            // Arrival events and earned legacy milestone repairs still require explicit acceptance.
            // An optional encounter at the current location never replaces the main objective.
            if (FreshEvent(session, map, current) && session.GetAdventureActivity(map, current) == null &&
                (current.IsStory || current.Trigger == NodeTrigger.None))
            { step = current; return true; }
            var route = new StoryRoute(session, map);
            MapNodeDefinition destination = route.Destination();
            if (destination == null) return Array.IndexOf(PostgameRules.WorldIds, map.Id) >= 0;
            step = route.FirstStep(destination);
            return true;
        }

        private sealed class StoryRoute
        {
            private readonly WorldSession _session;
            private readonly MapDefinition _map;
            private readonly RealmAdventureCatalog _catalog;
            private readonly Dictionary<string, MapNodeDefinition> _nodes = new Dictionary<string, MapNodeDefinition>(StringComparer.Ordinal);
            private readonly HashSet<string> _resolving = new HashSet<string>(StringComparer.Ordinal);
            public bool HasChapter { get; }

            public StoryRoute(WorldSession session, MapDefinition map)
            {
                _session = session; _map = map; _catalog = session.AdventureCatalog;
                foreach (var node in map.Nodes)
                    if (node != null && !string.IsNullOrEmpty(node.Id)) _nodes[node.Id] = node;
                if (_catalog?.Chapters != null)
                    foreach (var chapter in _catalog.Chapters)
                        if (chapter != null && chapter.MapId == map.Id) { HasChapter = true; break; }
            }

            public MapNodeDefinition Destination()
            {
                if (!_session.ScenariosEnabled)
                {
                    var job = _session.TrackedLocalJob(_map.Id);
                    if (job != null) return ResolveNode(Find(_session.NextLocalJobNode(job)));
                    var main = _session.FirstUnfinishedMainActivity(_map.Id);
                    if (main != null) return ResolveNode(Find(main.NodeId));
                }
                var scenarioCatalog = _session.ScenarioCatalog;
                int currentIndex = scenarioCatalog?.CampaignChapterIndex(_map.Id) ?? -1;
                if (currentIndex < 0) return null;
                if (!CampaignJournal.TryGetDestinationFor(_session, out string world, out string nodeId) || world == "home") return null;
                if (world == _map.Id)
                {
                    // A gameplay objective owns its destination: a boss or passage node's retired chapter prerequisites must not redirect it.
                    var target = Find(nodeId);
                    bool gameplay = _session.TryGetGameplayObjectiveDestination(_map, out string gameplayNode) && gameplayNode == nodeId;
                    return gameplay ? target : ResolveNode(target);
                }
                int targetIndex = scenarioCatalog.CampaignChapterIndex(world);
                MapNodeDefinition passage = null;
                foreach (var node in _map.Nodes)
                {
                    if (node == null || node.Trigger != NodeTrigger.Portal) continue;
                    if (node.TargetWorldId == world) { passage = node; break; }
                    int index = scenarioCatalog.CampaignChapterIndex(node.TargetWorldId);
                    if (index >= 0 && (targetIndex > currentIndex ? index > currentIndex : index < currentIndex)) passage = node;
                }
                return ResolveNode(passage);
            }

            private MapNodeDefinition Find(string id) => id != null && _nodes.TryGetValue(id, out var node) ? node : null;

            private MapNodeDefinition ResolveNode(MapNodeDefinition node)
            {
                // New scenarios own their conditions; retired chapter flags cannot become prerequisites for them.
                if (_session.ScenariosEnabled) return node;
                if (node == null || !_resolving.Add("node:" + node.Id)) return null;
                try
                {
                    foreach (string id in node.PrerequisiteNodeIds ?? Array.Empty<string>())
                        if (!_session.Progress.HasCompleted(_map.Id, id)) return ResolveNode(Find(id));
                    if (!ResolveFlags(new[] { node.RequiredStoryFlag }, true, out var prerequisite)) return null;
                    if (prerequisite != null) return prerequisite;
                    if (!PostgameRules.IsLegacy(_session.Progress))
                    {
                        if (!ResolveFlags(node.AdventureRequiredFlags, false, out prerequisite)) return null;
                        if (prerequisite != null) return prerequisite;
                    }
                    var activity = _session.GetAdventureActivity(_map, node);
                    if (activity == null) return node;
                    if (activity.Postgame && !_session.PostgameUnlocked) return null;
                    if (!ResolveFlags(activity.RequiredFlags, false, out prerequisite)) return null;
                    if (prerequisite != null) return prerequisite;
                    // Preserve the chosen witness route. An impossible alternative is skipped,
                    // while a missing earned-evidence dependency becomes the next destination.
                    foreach (var choice in activity.Choices ?? Array.Empty<AdventureChoice>())
                        if (choice != null && choice.Correct && ResolveFlags(choice.RequiredFlags, false, out prerequisite))
                            return prerequisite ?? node;
                    return null;
                }
                finally { _resolving.Remove("node:" + node.Id); }
            }

            private bool ResolveFlags(string[] flags, bool allowEmpty, out MapNodeDefinition prerequisite)
            {
                prerequisite = null;
                foreach (string flag in flags ?? Array.Empty<string>())
                {
                    if (allowEmpty && string.IsNullOrWhiteSpace(flag) || _session.Progress.HasStoryFlag(flag)) continue;
                    var source = ResolveFlag(flag);
                    if (source == null) return false;
                    if (prerequisite == null) prerequisite = source;
                }
                return true;
            }

            private MapNodeDefinition ResolveFlag(string flag)
            {
                if (string.IsNullOrEmpty(flag) || !_resolving.Add("flag:" + flag)) return null;
                try
                {
                    foreach (var node in _map.Nodes)
                    {
                        if (node == null) continue;
                        if (node.GrantedStoryFlag == flag) return ResolveNode(node);
                        foreach (var phase in node.StoryPhases ?? Array.Empty<NodeStoryPhase>())
                            if (phase != null && phase.GrantedStoryFlag == flag)
                            {
                                if (!ResolveFlags(phase.RequiredStoryFlags, false, out var source)) return null;
                                return source ?? ResolveNode(node);
                            }
                    }
                    foreach (var activity in _catalog?.Activities ?? Array.Empty<AdventureActivity>())
                    {
                        if (activity == null || activity.MapId != _map.Id || _session.IsAdventureComplete(activity.Id)) continue;
                        if (AdventureFlags.Done(activity.Id) == flag) return ResolveNode(Find(activity.NodeId));
                        foreach (var choice in activity.Choices ?? Array.Empty<AdventureChoice>())
                            if (choice != null && choice.Correct && (AdventureFlags.Choice(activity.Id, choice.Id) == flag ||
                                Array.IndexOf(choice.GrantedFlags ?? Array.Empty<string>(), flag) >= 0)) return ResolveNode(Find(activity.NodeId));
                    }
                    return null;
                }
                finally { _resolving.Remove("flag:" + flag); }
            }

            public MapNodeDefinition FirstStep(MapNodeDefinition destination)
            {
                var considered = new HashSet<string>(StringComparer.Ordinal);
                while (destination != null && considered.Add(destination.Id))
                {
                    var path = Path(destination, false);
                    if (path != null) return path.Count == 0 ? destination : path[0];
                    // Authored activity order can cross an original road gate. Resolve that
                    // gate's evidence rather than abandoning the main story for a side quest.
                    path = Path(destination, true);
                    if (path == null) return null;
                    MapNodeDefinition prerequisite = null;
                    foreach (var node in path)
                        if (!_session.IsNodeVisible(_map, node) ||
                            (!_session.Progress.HasCompleted(_map.Id, node.Id) && !_session.IsUnlocked(_map, node)))
                        { prerequisite = ResolveNode(node); break; }
                    destination = prerequisite;
                }
                return null;
            }

            private List<MapNodeDefinition> Path(MapNodeDefinition destination, bool inspectLocks)
            {
                var current = _session.GetCurrentNode(_map);
                if (current == null) return null;
                if (current == destination) return new List<MapNodeDefinition>();
                var queue = new Queue<MapNodeDefinition>();
                var previous = new Dictionary<string, MapNodeDefinition>(StringComparer.Ordinal) { [current.Id] = null };
                queue.Enqueue(current);
                while (queue.Count > 0)
                {
                    var from = queue.Dequeue();
                    foreach (string id in from.NeighborNodeIds ?? Array.Empty<string>())
                    {
                        var next = Find(id);
                        if (next == null || previous.ContainsKey(id) || !Connected(next, from.Id) ||
                            !inspectLocks && (!_session.IsNodeVisible(_map, next) ||
                            (!_session.Progress.HasCompleted(_map.Id, id) && !_session.IsUnlocked(_map, next)))) continue;
                        previous[id] = from;
                        if (next == destination)
                        {
                            var path = new List<MapNodeDefinition>();
                            for (var cursor = next; cursor != current; cursor = previous[cursor.Id]) path.Add(cursor);
                            path.Reverse(); return path;
                        }
                        // A portal changes worlds; it cannot be a shortcut through this map.
                        if (next.Trigger == NodeTrigger.Portal) continue;
                        queue.Enqueue(next);
                    }
                }
                return null;
            }
        }
    }
}
