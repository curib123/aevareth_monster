using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class LanternFieldGeometryTests
    {
        [TestCase(MapElement.Grass, 25)]
        [TestCase(MapElement.Water, 26)]
        public void EveryConnectedLandingHasOnePermanentReversiblePaintedTrace(MapElement element, int expectedRoutes)
        {
            MapDefinition map = CreateMap(element);
            try
            {
                LanternFieldGeometry.Configure(map);
                Assert.That(map.Nodes, Has.Length.EqualTo(22));
                Assert.That(map.Nodes.Select(node => node.FieldPosition).Distinct().Count(), Is.EqualTo(22));
                Assert.That(map.FieldRoutes, Has.Length.EqualTo(expectedRoutes));
                Assert.That(map.FieldSize.x, Is.EqualTo(3200f));
                Assert.That(map.FieldSize.y, Is.EqualTo(3200f * 16f / 9f));
                foreach (MapNodeDefinition node in map.Nodes)
                {
                    Assert.That(node.FieldPosition.x, Is.InRange(0.05f, 0.95f), node.Id);
                    Assert.That(node.FieldPosition.y, Is.InRange(0.05f, 0.95f), node.Id);
                    foreach (string neighbor in node.NeighborNodeIds)
                    {
                        MapNodeDefinition target = map.Nodes.Single(candidate => candidate.Id == neighbor);
                        Assert.That(map.FieldRoutes.Count(route => (route.FromNodeId == node.Id && route.ToNodeId == neighbor) ||
                            (route.FromNodeId == neighbor && route.ToNodeId == node.Id)), Is.EqualTo(1), node.Id + "/" + neighbor);
                        Vector2[] path = MapRoutePath.BuildField(map, node, target, map.FieldSize);
                        Vector2[] reverse = MapRoutePath.BuildField(map, target, node, map.FieldSize);
                        Assert.That(path[0], Is.EqualTo(Vector2.Scale(node.FieldPosition, map.FieldSize)));
                        Assert.That(path[path.Length - 1], Is.EqualTo(Vector2.Scale(target.FieldPosition, map.FieldSize)));
                        Assert.That(reverse, Is.EqualTo(path.Reverse().ToArray()));
                    }
                }
            }
            finally { DestroyMap(map); }
        }

        [TestCase(MapElement.Grass)]
        [TestCase(MapElement.Water)]
        public void FourWayJunctionsOfferFourDistinctDominantPixelDirections(MapElement element)
        {
            MapDefinition map = CreateMap(element);
            try
            {
                LanternFieldGeometry.Configure(map);
                foreach (MapNodeDefinition node in map.Nodes.Where(candidate => candidate.NeighborNodeIds.Length == 4))
                {
                    var directions = new HashSet<NodeFacing>();
                    foreach (string id in node.NeighborNodeIds)
                    {
                        Vector2 delta = Vector2.Scale(map.Nodes.Single(candidate => candidate.Id == id).FieldPosition - node.FieldPosition, map.FieldSize);
                        directions.Add(Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? delta.x < 0 ? NodeFacing.Left : NodeFacing.Right
                            : delta.y < 0 ? NodeFacing.Backward : NodeFacing.Forward);
                    }
                    Assert.That(directions.Count, Is.EqualTo(4), node.Id);
                }
            }
            finally { DestroyMap(map); }
        }

        [Test]
        public void FieldSizeKeepsTheSourcePaintingAspectRatio()
        {
            MapDefinition map = CreateMap(MapElement.Grass);
            var texture = new Texture2D(94, 167);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 94, 167), Vector2.one * 0.5f);
            try
            {
                map.ExplorationArt = sprite;
                LanternFieldGeometry.Configure(map);
                Assert.That(map.FieldSize.y / map.FieldSize.x, Is.EqualTo(167f / 94f).Within(0.00001f));
            }
            finally { Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); DestroyMap(map); }
        }

        private static MapDefinition CreateMap(MapElement element)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = element == MapElement.Grass ? "verdant-reach" : "tideglass-coast";
            map.Element = element;
            map.Nodes = new[] { "arrival", "keeper", "wild-meadow", "traveler", "sparring", "wild-ruins", "sentinel",
                "shrine", "guardian", "path-brook", "path-bridge", "wild-canopy", "lorekeeper", "path-rise", "villager", "rival" }
                .Select(id => new MapNodeDefinition { Id = id }).ToArray();
            map.EncounterPool = Enumerable.Range(0, 5).Select(index => ScriptableObject.CreateInstance<MonsterDefinition>()).ToArray();
            Type content = typeof(LanternFieldGeometry).Assembly.GetType("Aevareth.Editor.LanternQuestContent", true);
            content.GetMethod("Configure", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { map });
            return map;
        }

        private static void DestroyMap(MapDefinition map)
        {
            foreach (MonsterDefinition monster in map.EncounterPool) Object.DestroyImmediate(monster);
            Object.DestroyImmediate(map);
        }
    }
}
