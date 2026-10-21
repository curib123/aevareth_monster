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
    public sealed class BattleAtmosphereElementTests
    {
        private static IEnumerable<TestCaseData> ElementsToTest()
        {
            foreach (MapElement element in Elements.All)
                yield return new TestCaseData(element).SetName("BoundedAmbient_" + Elements.DisplayName(element));
        }

        [TestCaseSource(nameof(ElementsToTest))]
        public void EveryElementHasFiniteSparseGeometryInBothDepthLayers(MapElement element)
        {
            var root = new GameObject("Elemental atmosphere geometry", typeof(RectTransform), typeof(BattleAtmosphereGraphic));
            try
            {
                var rect = root.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(1080f, 1920f);
                BattleAtmosphereGraphic graphic = root.GetComponent<BattleAtmosphereGraphic>();
                foreach (bool foreground in new[] { false, true })
                {
                    graphic.Configure(element, foreground);
                    graphic.SetGroundContacts(new Vector2(832f, 1210f), new Vector2(313f, 768f));
                    foreach (float time in new[] { 0f, 2.3f, 17.5f })
                    {
                        graphic.Sample(time, 1f);
                        List<UIVertex> stream = Geometry(graphic);
                        Assert.That(stream.Count, Is.InRange(12, 12000), element + " / " + foreground);
                        Assert.That(stream.Count(vertex => vertex.color.a > 4), Is.GreaterThan(8),
                            "Each layer needs visible ambient detail: " + element);
                        Rect allowed = rect.rect;
                        // Retain the original three biomes' intentionally feathered mist beyond the portrait edges.
                        if ((int)element <= (int)MapElement.Fire) allowed = Rect.MinMaxRect(
                            allowed.xMin - 300f, allowed.yMin, allowed.xMax + 300f, allowed.yMax);
                        foreach (UIVertex vertex in stream)
                        {
                            Vector3 point = vertex.position;
                            if (!Finite(point.x) || !Finite(point.y) || !Finite(point.z))
                                Assert.Fail(element + " produced non-finite atmosphere at " + time);
                            if (point.x < allowed.xMin - 1f || point.x > allowed.xMax + 1f ||
                                point.y < allowed.yMin - 1f || point.y > allowed.yMax + 1f)
                                Assert.Fail(element + " escaped its ambient bounds at " + time + ": " + point);
                        }
                    }
                    graphic.Sample(2.3f, 0f);
                    Assert.That(Geometry(graphic), Is.Empty, "A stopped or reduced-motion atmosphere must emit no mesh.");
                }
                Assert.That(graphic.raycastTarget, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TenElementsHaveDifferentGeometryRatherThanRecoloredFallingLeaves(bool foreground)
        {
            var root = new GameObject("Distinct elemental atmosphere", typeof(RectTransform), typeof(BattleAtmosphereGraphic));
            try
            {
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080f, 1920f);
                var graphic = root.GetComponent<BattleAtmosphereGraphic>();
                var signatures = new HashSet<string>();
                foreach (MapElement element in Elements.All)
                {
                    graphic.Configure(element, foreground);
                    graphic.Sample(2.3f, 1f);
                    List<UIVertex> mesh = Geometry(graphic);
                    string signature = string.Join(";", mesh.Select(vertex => vertex.position.ToString("F3")));
                    Assert.That(signatures.Add(signature), Is.True, element + " must have its own ambient motifs.");
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static List<UIVertex> Geometry(BattleAtmosphereGraphic graphic)
        {
            MethodInfo populate = typeof(BattleAtmosphereGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(VertexHelper) }, null);
            using (var vertices = new VertexHelper())
            {
                populate.Invoke(graphic, new object[] { vertices });
                var stream = new List<UIVertex>();
                vertices.GetUIVertexStream(stream);
                return stream;
            }
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
