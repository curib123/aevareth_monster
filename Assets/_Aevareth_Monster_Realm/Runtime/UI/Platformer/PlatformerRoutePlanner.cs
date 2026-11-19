using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Read-only route search over a course's own solid platforms and ladders. It never moves the player,
    /// never writes a save and creates no scene objects: <see cref="PlatformerQuestGuide"/> uses it to
    /// aim the small direction arrow at the next useful spot instead of a straight line through terrain.
    /// </summary>
    public static class PlatformerRoutePlanner
    {
        /// <summary>The top edge of one solid platform. One-way ledges can be jumped through from below.</summary>
        public readonly struct Surface
        {
            public readonly float Left, Right, Top;
            public readonly bool OneWay;
            public Surface(float left, float right, float top, bool oneWay = false)
            { Left = Mathf.Min(left, right); Right = Mathf.Max(left, right); Top = top; OneWay = oneWay; }
            public bool ContainsX(float x, float slack) => x >= Left - slack && x <= Right + slack;
        }

        /// <summary>A climb volume; connects every surface whose top lies inside its height.</summary>
        public readonly struct Ladder
        {
            public readonly float X, Bottom, Top;
            public Ladder(float x, float bottom, float top) { X = x; Bottom = Mathf.Min(bottom, top); Top = Mathf.Max(bottom, top); }
        }

        /// <summary>What the avatar can cross. Defaults follow PlatformerMotor (jump speed 8.3, gravity scale 3).</summary>
        [Serializable]
        public struct Reach
        {
            public float Rise;      // highest ledge one jump can reach
            public float Gap;       // widest horizontal gap one jump can cross
            public float Slack;     // standing tolerance beside a platform edge
            public static Reach Default => new Reach { Rise = 1.05f, Gap = 1.6f, Slack = .25f };
        }

        /// <summary>
        /// Reads solid platforms and ladders from a course's authored colliders (transform math only, so it
        /// works the same in a loaded prefab and in a running scene). Tall boundary walls, the avatar's own
        /// collider and rotated shapes are not platforms.
        /// </summary>
        public static Graph FromCourse(Transform root, bool includeInactive = false)
        {
            var surfaces = new List<Surface>();
            var ladders = new List<Ladder>();
            if (root == null) return new Graph(null, null, Reach.Default);
            foreach (var box in root.GetComponentsInChildren<BoxCollider2D>(includeInactive))
            {
                if (box == null || (!includeInactive && !box.enabled) || box.GetComponentInParent<PlatformerMotor>() != null) continue;
                Vector3 center = box.transform.TransformPoint(box.offset);
                Vector3 scale = box.transform.lossyScale;
                Vector2 half = new Vector2(box.size.x * Mathf.Abs(scale.x), box.size.y * Mathf.Abs(scale.y)) * .5f;
                if (box.GetComponent<PlatformerLadder>() != null)
                {
                    ladders.Add(new Ladder(center.x, center.y - half.y, center.y + half.y));
                    continue;
                }
                float turn = Mathf.Abs(Mathf.DeltaAngle(box.transform.eulerAngles.z, 0f));
                if (box.isTrigger || turn > 1f || half.y * 2f > 6f || half.x < .05f) continue;
                bool oneWay = box.usedByEffector && box.TryGetComponent<PlatformEffector2D>(out var effector) && effector.useOneWay;
                surfaces.Add(new Surface(center.x - half.x, center.x + half.x, center.y + half.y, oneWay));
            }
            return new Graph(surfaces.ToArray(), ladders.ToArray(), Reach.Default);
        }

        private struct Edge
        {
            public int To;
            public float Cost;
            public Vector2 Launch, Land;
        }

        /// <summary>Precomputed connectivity. Build once per course; searches are cheap.</summary>
        public sealed class Graph
        {
            internal readonly Surface[] Surfaces;
            private readonly List<Edge>[] Edges;
            internal readonly Reach Reach;
            private readonly float[] _cost;
            private readonly int[] _previous;
            private readonly Edge[] _via;
            private readonly List<int> _open;
            public int SurfaceCount => Surfaces.Length;

            public Graph(Surface[] surfaces, Ladder[] ladders, Reach reach)
            {
                Surfaces = MergeContiguous(surfaces);
                Reach = reach;
                _cost = new float[Surfaces.Length];
                _previous = new int[Surfaces.Length];
                _via = new Edge[Surfaces.Length];
                _open = new List<int>(Surfaces.Length);
                Edges = new List<Edge>[Surfaces.Length];
                for (int i = 0; i < Edges.Length; i++) Edges[i] = new List<Edge>(4);
                for (int i = 0; i < Surfaces.Length; i++)
                    for (int j = 0; j < Surfaces.Length; j++)
                        if (i != j) TryLink(i, j);
                foreach (var ladder in ladders ?? Array.Empty<Ladder>()) LinkLadder(ladder);
            }

            /// <summary>Joins touching strips at one height, so a long road is one walkable run.</summary>
            internal static Surface[] MergeContiguous(Surface[] surfaces)
            {
                if (surfaces == null || surfaces.Length == 0) return Array.Empty<Surface>();
                var sorted = new List<Surface>(surfaces);
                sorted.Sort((a, b) =>
                {
                    int byKind = a.OneWay.CompareTo(b.OneWay);
                    return byKind != 0 ? byKind : a.Top.CompareTo(b.Top);
                });
                var merged = new List<Surface>(sorted.Count);
                int index = 0;
                while (index < sorted.Count)
                {
                    // One cluster: the same kind of platform within a hair of the same height.
                    var first = sorted[index];
                    var cluster = new List<Surface>();
                    while (index < sorted.Count && sorted[index].OneWay == first.OneWay && Mathf.Abs(sorted[index].Top - first.Top) <= .02f)
                        cluster.Add(sorted[index++]);
                    cluster.Sort((a, b) => a.Left.CompareTo(b.Left));
                    var run = cluster[0];
                    for (int i = 1; i < cluster.Count; i++)
                    {
                        if (cluster[i].Left <= run.Right + .12f)
                            run = new Surface(run.Left, Mathf.Max(run.Right, cluster[i].Right), run.Top, run.OneWay);
                        else { merged.Add(run); run = cluster[i]; }
                    }
                    merged.Add(run);
                }
                return merged.ToArray();
            }

            private void TryLink(int from, int to)
            {
                Surface a = Surfaces[from], b = Surfaces[to];
                float gap = Mathf.Max(0f, Mathf.Max(a.Left - b.Right, b.Left - a.Right));
                float rise = b.Top - a.Top;
                if (gap > Reach.Gap || rise > Reach.Rise) return;
                float overlapLeft = Mathf.Max(a.Left, b.Left), overlapRight = Mathf.Min(a.Right, b.Right);
                float launchX, landX;
                if (gap <= 0f)
                {
                    // Directly above, below or touching: leave from the middle of the shared span.
                    launchX = landX = (overlapLeft + overlapRight) * .5f;
                }
                else if (b.Left > a.Right) { launchX = a.Right - .1f; landX = b.Left + .1f; }
                else { launchX = a.Left + .1f; landX = b.Right - .1f; }
                float cost = gap + Mathf.Abs(rise) * 1.5f + (gap <= 0f ? 0f : 1f);
                if (rise < -Reach.Rise) cost += 1f; // a long drop is allowed but never preferred
                Edges[from].Add(new Edge { To = to, Cost = Mathf.Max(.05f, cost), Launch = new Vector2(launchX, a.Top), Land = new Vector2(landX, b.Top) });
            }

            private void LinkLadder(Ladder ladder)
            {
                var attached = new List<int>();
                for (int i = 0; i < Surfaces.Length; i++)
                    if (Surfaces[i].ContainsX(ladder.X, .5f) && Surfaces[i].Top >= ladder.Bottom - .3f && Surfaces[i].Top <= ladder.Top + .3f)
                        attached.Add(i);
                foreach (int from in attached)
                    foreach (int to in attached)
                        if (from != to)
                            Edges[from].Add(new Edge
                            {
                                To = to, Cost = Mathf.Abs(Surfaces[to].Top - Surfaces[from].Top) * .8f + .1f,
                                Launch = new Vector2(ladder.X, Surfaces[from].Top), Land = new Vector2(ladder.X, Surfaces[to].Top)
                            });
            }

            /// <summary>The platform an avatar standing (or falling) at this spot would rest on.</summary>
            public int SurfaceAt(Vector2 position)
            {
                int best = -1; float bestTop = float.NegativeInfinity;
                for (int i = 0; i < Surfaces.Length; i++)
                {
                    var s = Surfaces[i];
                    if (!s.ContainsX(position.x, Reach.Slack) || s.Top > position.y + .6f) continue;
                    if (s.Top > bestTop) { best = i; bestTop = s.Top; }
                }
                if (best >= 0) return best;
                // Airborne beyond every edge: use the closest platform below, else the closest at all.
                float bestDistance = float.PositiveInfinity;
                for (int i = 0; i < Surfaces.Length; i++)
                {
                    var s = Surfaces[i];
                    float dx = Mathf.Max(0f, Mathf.Max(s.Left - position.x, position.x - s.Right));
                    float distance = dx + Mathf.Abs(s.Top - position.y) * .5f;
                    if (distance < bestDistance) { best = i; bestDistance = distance; }
                }
                return best;
            }

            /// <summary>
            /// Finds the next spot to walk or jump toward. Returns false when no route is known, in which
            /// case the caller keeps its straight-line fallback.
            /// </summary>
            public bool TryNext(Vector2 from, Vector2 to, out Vector2 next, out int hops)
            {
                next = to; hops = 0;
                int start = SurfaceAt(from), goal = SurfaceAt(to);
                if (start < 0 || goal < 0) return false;
                if (start == goal) return true;
                lock (_open)
                    return FindNext(start, goal, from, to, out next, out hops);
            }

            private bool FindNext(int start, int goal, Vector2 from, Vector2 to, out Vector2 next, out int hops)
            {
                next = to; hops = 0;
                for (int i = 0; i < _cost.Length; i++) { _cost[i] = float.PositiveInfinity; _previous[i] = -1; }
                _open.Clear();
                _open.Add(start);
                _cost[start] = 0f;
                while (_open.Count > 0)
                {
                    int bestIndex = 0;
                    for (int i = 1; i < _open.Count; i++) if (_cost[_open[i]] < _cost[_open[bestIndex]]) bestIndex = i;
                    int current = _open[bestIndex];
                    _open.RemoveAt(bestIndex);
                    if (current == goal) break;
                    foreach (var edge in Edges[current])
                    {
                        float candidate = _cost[current] + edge.Cost;
                        if (candidate >= _cost[edge.To]) continue;
                        if (float.IsPositiveInfinity(_cost[edge.To])) _open.Add(edge.To);
                        _cost[edge.To] = candidate; _previous[edge.To] = current; _via[edge.To] = edge;
                    }
                }
                if (_previous[goal] < 0) return false;
                int step = goal, count = 0;
                while (_previous[step] != start) { step = _previous[step]; count++; if (count > Surfaces.Length) return false; }
                Edge first = _via[step];
                hops = count + 1;
                // Walk to the take-off spot; once there, aim at the landing on the next platform.
                next = Mathf.Abs(from.x - first.Launch.x) > Reach.Slack + .35f || Mathf.Abs(from.y - first.Launch.y) > 1.5f
                    ? first.Launch : first.Land;
                return true;
            }
        }
    }
}
