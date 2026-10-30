using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Subdivides painted trails without replacing established location IDs or quest requirements.</summary>
    public static class ExplorationPacing
    {
        private static readonly string[] MainTrail = { "arrival", "keeper", "path-brook", "wild-meadow",
            "path-bridge", "wild-canopy", "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };

        public static void Configure(MapDefinition map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (map.Nodes.Any(node => node.Id.StartsWith("trail-", StringComparison.Ordinal)))
                throw new InvalidOperationException("Pace freshly authored locations, not already subdivided trails.");
            var nodes = map.Nodes.ToList();
            var byId = nodes.ToDictionary(node => node.Id);
            var neighbors = nodes.ToDictionary(node => node.Id, node => new List<string>());
            var counts = MainTrailCounts(byId);
            var routes = new List<MapRouteDefinition>();
            foreach (MapRouteDefinition route in map.FieldRoutes)
            {
                MapNodeDefinition from = byId[route.FromNodeId], to = byId[route.ToNodeId];
                if (!counts.TryGetValue(Key(from.Id, to.Id), out int count))
                    count = 0; // Keep optional shortcuts and directional junctions intact.
                Vector2[] pixels = route.Waypoints.Select(point => Vector2.Scale(point, map.FieldSize)).ToArray();
                string previous = from.Id;
                for (int i = 0; i <= count; i++)
                {
                    float start = i / (float)(count + 1), end = (i + 1f) / (count + 1f);
                    string next = to.Id;
                    if (i < count)
                    {
                        next = "trail-" + from.Id + "-" + to.Id + "-" + (i + 1);
                        Vector2 point = MapRoutePath.Evaluate(pixels, end);
                        string[] names = map.Element == MapElement.Grass
                            ? new[] { "Fern Walk", "Mossy Trail", "Rootway", "Woodland Clearing" }
                            : new[] { "Shell Path", "Saltwind Walk", "Tide Steps", "Coral Crossing" };
                        nodes.Add(new MapNodeDefinition { Id = next, Title = names[i % names.Length],
                            FieldPosition = new Vector2(point.x / map.FieldSize.x, point.y / map.FieldSize.y),
                            HideUntilUnlocked = from.HideUntilUnlocked || to.HideUntilUnlocked,
                            RequiredStoryFlag = from.HideUntilUnlocked ? from.RequiredStoryFlag
                                : to.HideUntilUnlocked ? to.RequiredStoryFlag : string.Empty,
                            Trigger = NodeTrigger.None, AllowReplay = false, RewardCoins = 0,
                            EventId = map.Id + "/" + next, Level = 1 });
                        neighbors.Add(next, new List<string>());
                    }
                    neighbors[previous].Add(next);
                    neighbors[next].Add(previous);
                    routes.Add(new MapRouteDefinition { FromNodeId = previous, ToNodeId = next,
                        Waypoints = Slice(pixels, map.FieldSize, start, end) });
                    previous = next;
                }
            }
            foreach (MapNodeDefinition node in nodes)
            {
                node.NeighborNodeIds = neighbors[node.Id].ToArray();
                node.Position = node.FieldPosition;
            }
            map.Nodes = nodes.ToArray();
            byId = nodes.ToDictionary(node => node.Id);
            foreach (MapRouteDefinition route in routes)
            {
                route.Waypoints[0] = byId[route.FromNodeId].FieldPosition;
                route.Waypoints[route.Waypoints.Length - 1] = byId[route.ToNodeId].FieldPosition;
            }
            map.FieldRoutes = routes.ToArray();
            map.Routes = routes.Select(route => new MapRouteDefinition { FromNodeId = route.FromNodeId,
                ToNodeId = route.ToNodeId, Waypoints = (Vector2[])route.Waypoints.Clone() }).ToArray();
        }

        private static Dictionary<string, int> MainTrailCounts(Dictionary<string, MapNodeDefinition> nodes)
        {
            var result = new Dictionary<string, int>();
            // Arrival is a rest stop, not a major encounter. Keep the first keeper immediately approachable.
            result.Add(Key("arrival", "keeper"), 0);
            int start = 1;
            for (int end = 2; end < MainTrail.Length; end++)
            {
                if (nodes[MainTrail[end]].Trigger == NodeTrigger.None) continue;
                int edges = end - start;
                int needed = 4 - (edges - 1);
                for (int i = 0; i < edges; i++)
                    result.Add(Key(MainTrail[start + i], MainTrail[start + i + 1]),
                        needed / edges + (i < needed % edges ? 1 : 0));
                start = end;
            }
            return result;
        }

        private static Vector2[] Slice(Vector2[] pixels, Vector2 size, float start, float end)
        {
            var points = new List<Vector2> { MapRoutePath.Evaluate(pixels, start) };
            float length = MapRoutePath.EstimateLength(pixels), distance = 0f;
            for (int i = 1; i < pixels.Length - 1; i++)
            {
                distance += Vector2.Distance(pixels[i - 1], pixels[i]);
                float t = length > 0f ? distance / length : 0f;
                if (t > start && t < end) points.Add(pixels[i]);
            }
            points.Add(MapRoutePath.Evaluate(pixels, end));
            return points.Select(point => new Vector2(point.x / size.x, point.y / size.y)).ToArray();
        }

        private static string Key(string a, string b) => string.CompareOrdinal(a, b) < 0 ? a + "/" + b : b + "/" + a;
    }
}
