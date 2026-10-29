using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationRoadTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCaseSource(nameof(Worlds))]
        public void ReauthoringDoesNotMoveSavedRoadLandings(string id)
        {
            var original = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
            var copy = UnityEngine.Object.Instantiate(original);
            try
            {
                string before = JsonUtility.ToJson(copy);
                ExplorationRoadBuilder.Ground(copy);
                Assert.That(JsonUtility.ToJson(copy), Is.EqualTo(before), "Explicit rebuilds must preserve the reviewed layout.");
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [TestCaseSource(nameof(Worlds))]
        public void ActivitiesAndTravelStayOnTheAuthoredRoad(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
            var roads = map.FieldRoutes.Where(r => !Activity(r.FromNodeId) && !Activity(r.ToNodeId)).ToArray();
            float Distance(Vector2 point) => roads.Min(r => Enumerable.Range(1, r.Waypoints.Length - 1)
                .Min(i => DistanceToSegment(Vector2.Scale(point, map.FieldSize),
                    Vector2.Scale(r.Waypoints[i - 1], map.FieldSize), Vector2.Scale(r.Waypoints[i], map.FieldSize))));
            foreach (var node in map.Nodes)
                Assert.That(Distance(node.FieldPosition), Is.LessThan(.5f), id + "/" + node.Id + " must stand on a road.");
            foreach (var route in map.FieldRoutes)
            {
                var from = map.Nodes.Single(n => n.Id == route.FromNodeId);
                var to = map.Nodes.Single(n => n.Id == route.ToNodeId);
                Assert.That(Vector2.Distance(route.Waypoints.First(), from.FieldPosition), Is.LessThan(.00001f));
                Assert.That(Vector2.Distance(route.Waypoints.Last(), to.FieldPosition), Is.LessThan(.00001f));
                for (int i = 1; i < route.Waypoints.Length; i++)
                    for (int sample = 0; sample <= 4; sample++)
                        Assert.That(Distance(Vector2.Lerp(route.Waypoints[i - 1], route.Waypoints[i], sample / 4f)),
                            Is.LessThan(.5f), id + "/" + from.Id + " -> " + to.Id + " crosses outside its road.");
                Vector2[] reverse = MapRoutePath.BuildField(map, to, from, map.FieldSize);
                Assert.That(Vector2.Distance(reverse.First(), Vector2.Scale(to.FieldPosition, map.FieldSize)), Is.LessThan(.1f));
            }
        }

        private static string[] Worlds() => PostgameRules.WorldIds;
        private static bool Activity(string id) => id.StartsWith("adv-", StringComparison.Ordinal);
        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 direction = b - a;
            float t = direction.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, direction) / direction.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + direction * t);
        }
    }
}
