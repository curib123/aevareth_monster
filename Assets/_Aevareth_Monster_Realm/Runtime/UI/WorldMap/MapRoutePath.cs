using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Shared logical-coordinate path for both visible routes and player travel.</summary>
    public static class MapRoutePath
    {
        private const int LegacyCurveSamples = 64;

        public static Vector2 NodePosition(MapDefinition map, MapNodeDefinition node, Vector2 size)
        {
            if (node == null) return Vector2.zero;
            Vector2 normalized = new Vector2(Mathf.Clamp01(node.Position.x), Mathf.Clamp01(node.Position.y));
            if (map != null && IsPositiveFinite(map.MapSize.x) && IsPositiveFinite(map.MapSize.y))
                return Vector2.Scale(normalized, size);
            return new Vector2(190f + normalized.x * 700f,
                230f + normalized.y * (size.y - 460f));
        }

        public static Vector2 FieldNodePosition(MapDefinition map, MapNodeDefinition node, Vector2 size)
        {
            if (node == null) return Vector2.zero;
            // Existing/custom definitions predate the separately authored exploration coordinates.
            Vector2 position = node.FieldPosition;
            if (position == Vector2.zero && (map == null || !IsPositiveFinite(map.FieldSize.x) ||
                !IsPositiveFinite(map.FieldSize.y))) position = node.Position;
            return Vector2.Scale(new Vector2(Mathf.Clamp01(position.x), Mathf.Clamp01(position.y)), size);
        }

        /// <summary>Resolves the permanent exploration trace, including reverse travel, in field coordinates.</summary>
        public static Vector2[] BuildField(MapDefinition map, MapNodeDefinition from, MapNodeDefinition to, Vector2 size)
        {
            Vector2 start = FieldNodePosition(map, from, size);
            Vector2 end = FieldNodePosition(map, to, size);
            if (map != null && from != null && to != null && map.FieldRoutes != null &&
                !string.IsNullOrEmpty(from.Id) && !string.IsNullOrEmpty(to.Id))
                foreach (MapRouteDefinition route in map.FieldRoutes)
                {
                    if (route == null) continue;
                    bool forward = route.FromNodeId == from.Id && route.ToNodeId == to.Id;
                    bool reverse = route.FromNodeId == to.Id && route.ToNodeId == from.Id;
                    if ((!forward && !reverse) || !HasValidWaypoints(route.Waypoints)) continue;
                    var path = new Vector2[route.Waypoints.Length];
                    for (int i = 0; i < path.Length; i++)
                        path[i] = Vector2.Scale(route.Waypoints[forward ? i : path.Length - 1 - i], size);
                    path[0] = start;
                    path[path.Length - 1] = end;
                    return path;
                }
            return SampleLegacyCurve(start, end);
        }

        /// <summary>Resolves one authored terrain trace in either direction, or samples the original curve.</summary>
        public static Vector2[] Resolve(MapDefinition map, MapNodeDefinition from, MapNodeDefinition to, Vector2 size)
        {
            Vector2 start = NodePosition(map, from, size);
            Vector2 end = NodePosition(map, to, size);
            if (map != null && from != null && to != null &&
                !string.IsNullOrEmpty(from.Id) && !string.IsNullOrEmpty(to.Id) && map.Routes != null)
            {
                foreach (MapRouteDefinition route in map.Routes)
                {
                    if (route == null) continue;
                    bool forward = route.FromNodeId == from.Id && route.ToNodeId == to.Id;
                    bool reverse = route.FromNodeId == to.Id && route.ToNodeId == from.Id;
                    if ((!forward && !reverse) || !HasValidWaypoints(route.Waypoints)) continue;
                    var path = new Vector2[route.Waypoints.Length];
                    for (int i = 0; i < path.Length; i++)
                    {
                        int sourceIndex = forward ? i : path.Length - 1 - i;
                        path[i] = Vector2.Scale(route.Waypoints[sourceIndex], size);
                    }
                    // Node positions own the endpoints so an edited landing never detaches from its route.
                    path[0] = start;
                    path[path.Length - 1] = end;
                    return path;
                }
            }
            return SampleLegacyCurve(start, end);
        }

        /// <summary>Evaluates travel progress by distance along a resolved path.</summary>
        public static Vector2 Evaluate(Vector2[] path, float t)
        {
            if (path == null || path.Length == 0) return Vector2.zero;
            if (path.Length == 1 || t <= 0f) return path[0];
            if (t >= 1f) return path[path.Length - 1];
            float distance = EstimateLength(path) * Mathf.Clamp01(t);
            for (int i = 1; i < path.Length; i++)
            {
                float length = Vector2.Distance(path[i - 1], path[i]);
                if (length <= 0f) continue;
                if (distance <= length) return Vector2.LerpUnclamped(path[i - 1], path[i], distance / length);
                distance -= length;
            }
            return path[path.Length - 1];
        }

        public static float EstimateLength(Vector2[] path)
        {
            float length = 0f;
            if (path == null) return length;
            for (int i = 1; i < path.Length; i++)
                length += Vector2.Distance(path[i - 1], path[i]);
            return length;
        }

        public static Vector2 Evaluate(Vector2 from, Vector2 to, float t)
        {
            t = Mathf.Clamp01(t);
            float inverse = 1f - t;
            Vector2 halfRise = Vector2.up * ((to.y - from.y) * 0.5f);
            Vector2 firstControl = from + halfRise;
            Vector2 secondControl = to - halfRise;
            return inverse * inverse * inverse * from + 3f * inverse * inverse * t * firstControl
                + 3f * inverse * t * t * secondControl + t * t * t * to;
        }

        public static float EstimateLength(Vector2 from, Vector2 to, int samples = 24)
        {
            samples = Mathf.Clamp(samples, 1, 128);
            float length = 0f;
            Vector2 previous = from;
            for (int i = 1; i <= samples; i++)
            {
                Vector2 position = Evaluate(from, to, (float)i / samples);
                length += Vector2.Distance(previous, position);
                previous = position;
            }
            return length;
        }

        internal static Vector2[] SampleLegacyCurve(Vector2 from, Vector2 to)
        {
            var path = new Vector2[LegacyCurveSamples + 1];
            for (int i = 0; i <= LegacyCurveSamples; i++)
                path[i] = Evaluate(from, to, (float)i / LegacyCurveSamples);
            return path;
        }

        private static bool HasValidWaypoints(Vector2[] waypoints)
        {
            if (waypoints == null || waypoints.Length < 2) return false;
            foreach (Vector2 point in waypoints)
                if (!IsFinite(point.x) || !IsFinite(point.y) ||
                    point.x < 0f || point.x > 1f || point.y < 0f || point.y > 1f)
                    return false;
            return true;
        }

        private static bool IsPositiveFinite(float value) => value > 0f && IsFinite(value);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
