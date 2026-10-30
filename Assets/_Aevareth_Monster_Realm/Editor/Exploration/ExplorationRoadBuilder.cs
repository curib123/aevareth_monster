using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Moves activity landings onto existing painted roads without changing the adventure graph.</summary>
    public static class ExplorationRoadBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private sealed class Edge
        {
            internal Vector2[] Points;
            internal float Length;
            internal readonly List<Landing> Stops = new List<Landing>();
        }
        private sealed class Landing
        {
            internal MapNodeDefinition Node;
            internal Edge Road;
            internal float Progress;
            internal Vector2 Point;
        }
        private sealed class Link
        {
            internal int To;
            internal Vector2[] Points;
            internal float Length;
        }

        [MenuItem("Tools/Aevareth/Project/Refresh Saved World Route Geometry (Validation Only)")]
        public static void Author()
        {
            CommerceShellBuilder.Guard();
            string output = Environment.GetEnvironmentVariable("AEVARETH_ROADS_OUTPUT");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set an external AEVARETH_ROADS_OUTPUT receipt directory.");
            Directory.CreateDirectory(output);
            foreach (string id in PostgameRules.WorldIds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
                if (map == null) throw new InvalidOperationException("Missing existing world: " + id);
                Ground(map);
                EditorUtility.SetDirty(map);
                File.WriteAllText(Path.Combine(output, id + ".json"), JsonUtility.ToJson(map, true));
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Grounded all ten exploration maps; node IDs, connections and event content preserved.");
        }

        public static void Ground(MapDefinition map)
        {
            if (EditorUtility.IsPersistent(map)) CommerceShellBuilder.Guard(false);
            var byId = map.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
            // Only reviewed original traces form the road network. Generated activity links are never roads.
            var originals = map.FieldRoutes.Where(r => !Activity(r.FromNodeId) && !Activity(r.ToNodeId)).ToArray();
            if (map.Id == "tideglass-coast")
            {
                var passage = originals.Single(r => r.FromNodeId == "sigil-passage" || r.ToNodeId == "sigil-passage");
                var guardianRoad = originals.First(r => r != passage && (r.FromNodeId == "guardian" || r.ToNodeId == "guardian"));
                Vector2[] points = guardianRoad.Waypoints.Select(p => Vector2.Scale(p, map.FieldSize)).ToArray();
                bool forward = guardianRoad.FromNodeId == "guardian";
                byId["sigil-passage"].FieldPosition = Normalize(MapRoutePath.Evaluate(points, forward ? .55f : .45f), map.FieldSize);
                passage.Waypoints = new[] { byId[passage.FromNodeId].FieldPosition, byId[passage.ToNodeId].FieldPosition };
                // Preserve every bend between the crown and its nearby roadside exit.
                float a = forward ? 0f : 1f, b = forward ? .55f : .45f;
                passage.Waypoints = Slice(points, a, b).Select(p => Normalize(p, map.FieldSize)).ToArray();
                if (passage.FromNodeId != "guardian") Array.Reverse(passage.Waypoints);
            }
            var roads = originals.Select(r => new Edge { Points = r.Waypoints.Select(p => Vector2.Scale(p, map.FieldSize)).ToArray() }).ToArray();
            foreach (var road in roads) road.Length = MapRoutePath.EstimateLength(road.Points);
            var placed = map.Nodes.Where(n => !Activity(n.Id)).Select(n => new Landing { Node = n, Point = Vector2.Scale(n.FieldPosition, map.FieldSize) }).ToList();
            var landings = new Dictionary<string, Landing>(StringComparer.Ordinal);
            foreach (var node in map.Nodes.Where(n => Activity(n.Id)))
            {
                Vector2 desired = Vector2.Scale(node.FieldPosition, map.FieldSize);
                Landing best = null;
                float bestScore = float.PositiveInfinity;
                foreach (var road in roads)
                {
                    int samples = Mathf.Max(2, Mathf.CeilToInt(road.Length / 24f));
                    for (int i = 1; i < samples; i++)
                    {
                        float progress = i / (float)samples;
                        Vector2 point = MapRoutePath.Evaluate(road.Points, progress);
                        if (placed.Any(other => Vector2.Distance(point, other.Point) < (PresentedTogether(node, other.Node) ? 190f : 24f))) continue;
                        float score = (point - desired).sqrMagnitude;
                        if (score >= bestScore) continue;
                        bestScore = score;
                        best = new Landing { Node = node, Road = road, Progress = progress, Point = point };
                    }
                }
                if (best == null) throw new InvalidOperationException("No clear roadside landing for " + map.Id + "/" + node.Id);
                node.FieldPosition = Normalize(best.Point, map.FieldSize);
                landings.Add(node.Id, best); placed.Add(best); best.Road.Stops.Add(best);
            }
            var vertices = new List<Vector2>();
            var graph = new List<List<Link>>();
            int Vertex(Vector2 p)
            {
                int index = vertices.FindIndex(v => Vector2.Distance(v, p) < .05f);
                if (index >= 0) return index;
                vertices.Add(p); graph.Add(new List<Link>()); return vertices.Count - 1;
            }
            foreach (var road in roads)
            {
                var stops = new List<Landing>(road.Stops) {
                    new Landing { Progress = 0f, Point = road.Points.First() },
                    new Landing { Progress = 1f, Point = road.Points.Last() }
                };
                stops.Sort((a, b) => a.Progress.CompareTo(b.Progress));
                for (int i = 1; i < stops.Count; i++)
                {
                    int a = Vertex(stops[i - 1].Point), b = Vertex(stops[i].Point);
                    Vector2[] path = Slice(road.Points, stops[i - 1].Progress, stops[i].Progress);
                    float length = MapRoutePath.EstimateLength(path);
                    graph[a].Add(new Link { To = b, Points = path, Length = length });
                    graph[b].Add(new Link { To = a, Points = path.Reverse().ToArray(), Length = length });
                }
            }
            foreach (var route in map.FieldRoutes)
            {
                if (!Activity(route.FromNodeId) && !Activity(route.ToNodeId)) continue;
                int start = Vertex(Vector2.Scale(byId[route.FromNodeId].FieldPosition, map.FieldSize));
                int end = Vertex(Vector2.Scale(byId[route.ToNodeId].FieldPosition, map.FieldSize));
                route.Waypoints = FindPath(vertices, graph, start, end).Select(p => Normalize(p, map.FieldSize)).ToArray();
                route.Waypoints[0] = byId[route.FromNodeId].FieldPosition;
                route.Waypoints[route.Waypoints.Length - 1] = byId[route.ToNodeId].FieldPosition;
            }
            foreach (var node in map.Nodes) node.Position = node.FieldPosition;
            map.Routes = map.FieldRoutes.Select(r => new MapRouteDefinition { FromNodeId = r.FromNodeId, ToNodeId = r.ToNodeId, Waypoints = (Vector2[])r.Waypoints.Clone() }).ToArray();
        }

        private static bool Activity(string id) => id.StartsWith("adv-", StringComparison.Ordinal);
        private static bool PresentedTogether(MapNodeDefinition a, MapNodeDefinition b) =>
            a.NeighborNodeIds.Contains(b.Id) || a.NeighborNodeIds.Intersect(b.NeighborNodeIds).Any();
        private static Vector2 Normalize(Vector2 p, Vector2 size) => new Vector2(p.x / size.x, p.y / size.y);
        private static Vector2[] Slice(Vector2[] path, float from, float to)
        {
            bool reverse = from > to;
            float lower = Mathf.Min(from, to), upper = Mathf.Max(from, to);
            float total = MapRoutePath.EstimateLength(path), distance = 0f;
            var points = new List<Vector2> { MapRoutePath.Evaluate(path, lower) };
            for (int i = 1; i < path.Length - 1; i++)
            {
                distance += Vector2.Distance(path[i - 1], path[i]);
                if (distance > lower * total && distance < upper * total) points.Add(path[i]);
            }
            points.Add(MapRoutePath.Evaluate(path, upper));
            if (reverse) points.Reverse();
            return points.ToArray();
        }
        private static Vector2[] FindPath(List<Vector2> vertices, List<List<Link>> graph, int start, int end)
        {
            var distance = Enumerable.Repeat(float.PositiveInfinity, vertices.Count).ToArray();
            var visited = new bool[vertices.Count]; var previous = new int[vertices.Count]; var incoming = new Link[vertices.Count];
            distance[start] = 0f;
            for (int step = 0; step < vertices.Count; step++)
            {
                int current = -1;
                for (int i = 0; i < vertices.Count; i++)
                    if (!visited[i] && (current < 0 || distance[i] < distance[current])) current = i;
                if (current < 0 || float.IsPositiveInfinity(distance[current])) break;
                if (current == end) break;
                visited[current] = true;
                foreach (var link in graph[current])
                    if (distance[current] + link.Length < distance[link.To])
                    { distance[link.To] = distance[current] + link.Length; previous[link.To] = current; incoming[link.To] = link; }
            }
            if (start == end) return new[] { vertices[start], vertices[end] };
            if (incoming[end] == null) throw new InvalidOperationException("The painted road network is disconnected.");
            var legs = new List<Vector2[]>();
            for (int at = end; at != start; at = previous[at]) legs.Add(incoming[at].Points);
            legs.Reverse();
            return legs.SelectMany((leg, index) => index == 0 ? leg : leg.Skip(1)).ToArray();
        }
    }
}
