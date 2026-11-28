using System;
using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MapRoutePathTests
    {
        private readonly List<MapDefinition> _maps = new List<MapDefinition>();

        [TearDown]
        public void TearDown()
        {
            foreach (MapDefinition map in _maps) Object.DestroyImmediate(map);
            _maps.Clear();
        }

        [Test]
        public void AuthoredNodesShareTheArtworkCoordinatesAtEveryContentSize()
        {
            MapDefinition map = Map();
            var node = Node("landing", 0.25f, 0.75f);

            AssertPosition(MapRoutePath.NodePosition(map, node, new Vector2(1080f, 3240f)),
                new Vector2(270f, 2430f));
            AssertPosition(MapRoutePath.NodePosition(map, node, new Vector2(540f, 1620f)),
                new Vector2(135f, 1215f));
        }

        [TestCase(0f, 0f)]
        [TestCase(-1080f, 3240f)]
        [TestCase(1080f, 0f)]
        [TestCase(float.NaN, 3240f)]
        [TestCase(1080f, float.PositiveInfinity)]
        public void UnauthoredOrInvalidMapSizesPreserveTheLegacyInsetLayout(float width, float height)
        {
            MapDefinition map = Map();
            map.MapSize = new Vector2(width, height);
            var node = Node("landing", 0.25f, 0.75f);

            AssertPosition(MapRoutePath.NodePosition(map, node, new Vector2(1080f, 3000f)),
                new Vector2(365f, 2135f));
        }

        [Test]
        public void AuthoredTraceScalesItsBendsAndUsesTheCurrentLandingEndpoints()
        {
            MapDefinition map = Map();
            var from = Node("from", 0.1f, 0.2f);
            var to = Node("to", 0.9f, 0.8f);
            var authored = new[] { Vector2.zero, new Vector2(0.25f, 0.4f),
                new Vector2(0.8f, 0.4f), Vector2.one };
            map.Routes = new[] { Route(from, to, authored) };

            Vector2[] path = MapRoutePath.Resolve(map, from, to, new Vector2(1000f, 3000f));

            Assert.That(path, Has.Length.EqualTo(4));
            AssertPosition(path[0], new Vector2(100f, 600f));
            AssertPosition(path[1], new Vector2(250f, 1200f));
            AssertPosition(path[2], new Vector2(800f, 1200f));
            AssertPosition(path[3], new Vector2(900f, 2400f));
            Assert.That(authored[0], Is.EqualTo(Vector2.zero), "Resolution must not edit authored waypoints.");
            Assert.That(authored[3], Is.EqualTo(Vector2.one));
        }

        [Test]
        public void BacktrackingRetracesEveryAuthoredBendAtTheSameTravelDistance()
        {
            MapDefinition map = Map();
            var from = Node("from", 0.1f, 0.1f);
            var to = Node("to", 0.8f, 0.9f);
            map.Routes = new[] { Route(from, to, from.Position, new Vector2(0.7f, 0.2f),
                new Vector2(0.3f, 0.6f), to.Position) };
            Vector2 size = new Vector2(1080f, 3240f);

            Vector2[] forward = MapRoutePath.Resolve(map, from, to, size);
            Vector2[] reverse = MapRoutePath.Resolve(map, to, from, size);

            Assert.That(reverse, Has.Length.EqualTo(forward.Length));
            for (int i = 0; i < forward.Length; i++)
                AssertPosition(reverse[i], forward[forward.Length - 1 - i]);
            Assert.That(MapRoutePath.EstimateLength(reverse),
                Is.EqualTo(MapRoutePath.EstimateLength(forward)).Within(0.001f));
            for (int i = 0; i <= 20; i++)
                AssertPosition(MapRoutePath.Evaluate(reverse, i / 20f),
                    MapRoutePath.Evaluate(forward, 1f - i / 20f), 0.002f);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void MalformedAuthoredTraceFallsBackToTheOriginalCurve(int malformed)
        {
            MapDefinition map = Map();
            var from = Node("from", 0.2f, 0.1f);
            var to = Node("to", 0.8f, 0.9f);
            Vector2[][] invalid = {
                null,
                Array.Empty<Vector2>(),
                new[] { Vector2.zero },
                new[] { Vector2.zero, new Vector2(float.NaN, 0.5f), Vector2.one },
                new[] { Vector2.zero, new Vector2(1.1f, 0.5f), Vector2.one }
            };
            map.Routes = new[] { Route(from, to, invalid[malformed]) };

            AssertLegacyFallback(map, from, to);
        }

        [Test]
        public void MissingRouteAndNullEntriesKeepExistingMapsTraversable()
        {
            MapDefinition map = Map();
            map.MapSize = Vector2.zero;
            var from = Node("from", 0.2f, 0.1f);
            var to = Node("to", 0.8f, 0.9f);
            map.Routes = null;
            AssertLegacyFallback(map, from, to);
            map.Routes = new[] { null, new MapRouteDefinition {
                FromNodeId = "other", ToNodeId = "elsewhere", Waypoints = new[] { Vector2.zero, Vector2.one }
            } };
            AssertLegacyFallback(map, from, to);
        }

        [Test]
        public void TravelProgressUsesDistanceRatherThanWaypointCount()
        {
            var path = new[] { Vector2.zero, new Vector2(3f, 0f), new Vector2(3f, 9f) };

            Assert.That(MapRoutePath.EstimateLength(path), Is.EqualTo(12f).Within(0.0001f));
            AssertPosition(MapRoutePath.Evaluate(path, 0.25f), new Vector2(3f, 0f));
            AssertPosition(MapRoutePath.Evaluate(path, 0.5f), new Vector2(3f, 3f));
            AssertPosition(MapRoutePath.Evaluate(path, 0.75f), new Vector2(3f, 6f));
            AssertPosition(MapRoutePath.Evaluate(path, -1f), path[0]);
            AssertPosition(MapRoutePath.Evaluate(path, 2f), path[path.Length - 1]);
        }

        [Test]
        public void RepeatedWaypointsAndStationaryTravelRemainFinite()
        {
            var path = new[] { Vector2.one, Vector2.one, new Vector2(1f, 5f), new Vector2(1f, 5f) };

            AssertPosition(MapRoutePath.Evaluate(path, 0.5f), new Vector2(1f, 3f));
            AssertPosition(MapRoutePath.Evaluate(new[] { Vector2.one, Vector2.one }, 0.5f), Vector2.one);
            AssertPosition(MapRoutePath.Evaluate(new[] { Vector2.one }, 0.5f), Vector2.one);
            AssertPosition(MapRoutePath.Evaluate(null, 0.5f), Vector2.zero);
            Assert.That(MapRoutePath.EstimateLength(null), Is.Zero);
        }

        private MapDefinition Map()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.MapSize = new Vector2(1080f, 3240f);
            _maps.Add(map);
            return map;
        }

        [Test]
        public void FieldLandingsUseTheirPermanentCoordinatesAtEveryContentSize()
        {
            MapDefinition map = Map();
            map.FieldSize = new Vector2(1080f, 2046f);
            var node = Node("landing", 0.8f, 0.1f);
            node.FieldPosition = new Vector2(0.25f, 0.75f);

            AssertPosition(MapRoutePath.FieldNodePosition(map, node, map.FieldSize), new Vector2(270f, 1534.5f));
            AssertPosition(MapRoutePath.FieldNodePosition(map, node, map.FieldSize * 0.5f), new Vector2(135f, 767.25f));
            Assert.That(node.Position, Is.EqualTo(new Vector2(0.8f, 0.1f)));
        }

        [Test]
        public void FieldTraceUsesItsOwnBendsAndTheCurrentLandingEndpoints()
        {
            MapDefinition map = Map();
            map.FieldSize = new Vector2(1080f, 2046f);
            var from = Node("from", 0.1f, 0.2f);
            var to = Node("to", 0.9f, 0.8f);
            from.FieldPosition = new Vector2(0.3f, 0.2f);
            to.FieldPosition = new Vector2(0.6f, 0.7f);
            Vector2[] authored = { Vector2.zero, new Vector2(0.8f, 0.4f), Vector2.one };
            map.FieldRoutes = new[] { Route(from, to, authored) };
            map.Routes = new[] { Route(from, to, Vector2.zero, Vector2.one) };

            Vector2[] path = MapRoutePath.BuildField(map, from, to, new Vector2(1000f, 2000f));

            Assert.That(path, Has.Length.EqualTo(3));
            AssertPosition(path[0], new Vector2(300f, 400f));
            AssertPosition(path[1], new Vector2(800f, 800f));
            AssertPosition(path[2], new Vector2(600f, 1400f));
            Assert.That(authored[0], Is.EqualTo(Vector2.zero));
            Assert.That(authored[2], Is.EqualTo(Vector2.one));
        }

        [Test]
        public void ReturningThroughAFieldRetracesEveryRenderedBendByDistance()
        {
            MapDefinition map = Map();
            map.FieldSize = new Vector2(1080f, 2046f);
            var from = Node("from", 0.9f, 0.8f);
            var to = Node("to", 0.1f, 0.2f);
            from.FieldPosition = new Vector2(0.3f, 0.2f);
            to.FieldPosition = new Vector2(0.6f, 0.7f);
            map.FieldRoutes = new[] { Route(from, to, from.FieldPosition,
                new Vector2(0.8f, 0.3f), new Vector2(0.4f, 0.6f), to.FieldPosition) };

            Vector2[] forward = MapRoutePath.BuildField(map, from, to, map.FieldSize);
            Vector2[] reverse = MapRoutePath.BuildField(map, to, from, map.FieldSize);

            for (int i = 0; i < forward.Length; i++) AssertPosition(reverse[i], forward[forward.Length - 1 - i]);
            for (int i = 0; i <= 20; i++)
                AssertPosition(MapRoutePath.Evaluate(reverse, i / 20f), MapRoutePath.Evaluate(forward, 1f - i / 20f), 0.002f);
        }

        [Test]
        public void MissingOrMalformedFieldTracesKeepTheFixedLandingEndpoints()
        {
            MapDefinition map = Map();
            map.FieldSize = new Vector2(1080f, 2046f);
            var from = Node("from", 0.9f, 0.8f);
            var to = Node("to", 0.1f, 0.2f);
            from.FieldPosition = new Vector2(0.3f, 0.2f);
            to.FieldPosition = new Vector2(0.6f, 0.7f);
            map.FieldRoutes = new[] { null, Route(from, to, Vector2.zero, new Vector2(float.NaN, 0.5f), Vector2.one) };

            Vector2[] path = MapRoutePath.BuildField(map, from, to, map.FieldSize);

            Assert.That(path.Length, Is.GreaterThan(2));
            AssertPosition(path[0], Vector2.Scale(from.FieldPosition, map.FieldSize));
            AssertPosition(path[path.Length - 1], Vector2.Scale(to.FieldPosition, map.FieldSize));
            Assert.That(MapRoutePath.EstimateLength(path), Is.GreaterThan(0f));
        }

        [Test]
        public void OlderFieldDefinitionsFallBackWithoutMovingAuthoredOriginLandings()
        {
            MapDefinition map = Map();
            var node = Node("landing", 0.25f, 0.75f);
            Vector2 size = new Vector2(1080f, 2046f);
            AssertPosition(MapRoutePath.FieldNodePosition(map, node, size), new Vector2(270f, 1534.5f));

            map.FieldSize = size;
            AssertPosition(MapRoutePath.FieldNodePosition(map, node, size), Vector2.zero);
        }

        private static MapNodeDefinition Node(string id, float x, float y)
        {
            return new MapNodeDefinition { Id = id, Position = new Vector2(x, y) };
        }

        private static MapRouteDefinition Route(MapNodeDefinition from, MapNodeDefinition to, params Vector2[] points)
        {
            return new MapRouteDefinition { FromNodeId = from.Id, ToNodeId = to.Id, Waypoints = points };
        }

        private static void AssertLegacyFallback(MapDefinition map, MapNodeDefinition from, MapNodeDefinition to)
        {
            Vector2 size = new Vector2(1080f, 3240f);
            Vector2 start = MapRoutePath.NodePosition(map, from, size);
            Vector2 end = MapRoutePath.NodePosition(map, to, size);
            Vector2[] path = MapRoutePath.Resolve(map, from, to, size);
            Assert.That(path.Length, Is.GreaterThan(2));
            for (int i = 0; i < path.Length; i++)
                AssertPosition(path[i], MapRoutePath.Evaluate(start, end, (float)i / (path.Length - 1)));
        }

        private static void AssertPosition(Vector2 actual, Vector2 expected, float tolerance = 0.0001f)
        {
            Assert.That(Vector2.Distance(actual, expected), Is.LessThanOrEqualTo(tolerance),
                "Expected " + expected + ", got " + actual);
        }
    }

    public sealed class MapRouteGraphicTests
    {
        [Test]
        public void SerializedRouteRetainsItsTerrainBendAndOwnsItsWaypointCopy()
        {
            var originalObject = new GameObject("Original route", typeof(RectTransform), typeof(MapRouteGraphic));
            var restoredObject = new GameObject("Restored route", typeof(RectTransform), typeof(MapRouteGraphic));
            var mesh = new Mesh();
            try
            {
                var original = originalObject.GetComponent<MapRouteGraphic>();
                var restored = restoredObject.GetComponent<MapRouteGraphic>();
                var path = new[] { new Vector2(100f, 100f), new Vector2(300f, 100f), new Vector2(300f, 500f) };
                original.Configure(path, Color.white);
                path[1] = new Vector2(900f, 900f);

                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original), restored);
                Populate(restored, mesh);

                var restoredPath = (Vector2[])typeof(MapRouteGraphic)
                    .GetField("_path", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(restored);
                Assert.That(restoredPath, Is.EqualTo(new[] {
                    new Vector2(100f, 100f), new Vector2(300f, 100f), new Vector2(300f, 500f) }));
                Assert.That(mesh.vertexCount, Is.Zero,
                    "Retained route metadata must not bring the retired dotted overlay back.");
                Assert.That(restored.raycastTarget, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(originalObject);
                Object.DestroyImmediate(restoredObject);
            }
        }

        [Test]
        public void ClearingAnAuthoredRouteDoesNotResurrectItsLegacyEndpoints()
        {
            var routeObject = new GameObject("Route", typeof(RectTransform), typeof(MapRouteGraphic));
            var mesh = new Mesh();
            try
            {
                var graphic = routeObject.GetComponent<MapRouteGraphic>();
                graphic.Configure(new[] { Vector2.zero, new Vector2(200f, 300f) }, Color.white);
                graphic.Configure(Array.Empty<Vector2>(), Color.white);

                Populate(graphic, mesh);

                Assert.That(mesh.vertexCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(routeObject);
            }
        }

        [Test]
        public void SavedAtlasStrokeHasAFeatheredCoreAndLeavesPointerInputToTheMap()
        {
            var routeObject = new GameObject("Atlas route", typeof(RectTransform), typeof(MapRouteGraphic));
            var mesh = new Mesh();
            try
            {
                var graphic = routeObject.GetComponent<MapRouteGraphic>();
                graphic.Configure(new[] { new Vector2(40f, 80f), new Vector2(240f, 120f), new Vector2(350f, 340f) }, Color.white);
                graphic.ConfigureAtlasStroke(8f);
                string saved = JsonUtility.ToJson(graphic);
                graphic.ConfigureAtlasStroke(0f);
                JsonUtility.FromJsonOverwrite(saved, graphic);

                Populate(graphic, mesh);

                Assert.That(mesh.vertexCount, Is.EqualTo(12));
                Assert.That(mesh.triangles, Has.Length.EqualTo(36));
                Assert.That(mesh.colors32[0].a, Is.Zero);
                Assert.That(mesh.colors32[1].a, Is.EqualTo(255));
                Assert.That(graphic.raycastTarget, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(routeObject);
            }
        }

        private static void Populate(MapRouteGraphic graphic, Mesh mesh)
        {
            using (var vertices = new VertexHelper())
            {
                typeof(MapRouteGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null)
                    .Invoke(graphic, new object[] { vertices });
                vertices.FillMesh(mesh);
            }
        }
    }
}
