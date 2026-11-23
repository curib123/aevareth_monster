using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MapElementGraphicTests
    {
        [Test]
        public void EveryElementHasDistinctBoundedNativeIconGeometry()
        {
            var root = new GameObject("Element icon fixture", typeof(RectTransform), typeof(CanvasRenderer), typeof(MapElementGraphic));
            try
            {
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 100f);
                MapElementGraphic graphic = root.GetComponent<MapElementGraphic>();
                graphic.Symbol = MapNodeSymbol.Element;
                var signatures = new HashSet<string>();
                MethodInfo populate = typeof(MapElementGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null);
                foreach (MapElement element in Elements.All)
                {
                    graphic.Element = element;
                    using (var vertices = new VertexHelper())
                    {
                        populate.Invoke(graphic, new object[] { vertices });
                        var stream = new List<UIVertex>(); vertices.GetUIVertexStream(stream);
                        Assert.That(stream.Count, Is.InRange(3, 1500), element.ToString());
                        foreach (UIVertex vertex in stream)
                        {
                            Assert.That(vertex.position.x, Is.InRange(-50f, 50f), element.ToString());
                            Assert.That(vertex.position.y, Is.InRange(-50f, 50f), element.ToString());
                        }
                        string signature = string.Join(";", stream.Select(vertex => vertex.position.ToString("F3")));
                        Assert.That(signatures.Add(signature), Is.True, "Each element needs its own silhouette: " + element);
                    }
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ElementNamesAndPaletteDistinguishAllElements()
        {
            Assert.That(Elements.DisplayName(MapElement.Grass), Is.EqualTo("Grass"));
            Assert.That(Elements.All.Select(MapElementGraphic.ElementColor).Distinct().Count(), Is.EqualTo(Elements.All.Count));
            foreach (MapElement element in Elements.All)
            {
                Color color = MapElementGraphic.ElementColor(element);
                Assert.That(color.a, Is.EqualTo(1f));
                Assert.That(Mathf.Max(color.r, color.g, color.b), Is.GreaterThan((int)element < 10 ? .75f : .60f), element.ToString());
            }
        }
    }
}
