using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillPresentationAssetTests
    {
        private static IEnumerable<TestCaseData> SkillCases()
        {
            foreach (BattleSkill skill in BattleSkills.All)
                yield return new TestCaseData(skill.Id).SetName("ActualPrefabGeometry_" + skill.Id);
        }


        private static List<UIVertex> Geometry(BattleSkillGraphic graphic)
        {
            MethodInfo populate = typeof(BattleSkillGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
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

        [TestCase(MapElement.Fire)]
        [TestCase(MapElement.Electric)]
        [TestCase(MapElement.Ice)]
        [TestCase(MapElement.Light)]
        public void UltimateStrikeRisesAboveTheDefenderInsteadOfReusingASmallProjectile(MapElement element)
        {
            var root = new GameObject("Ultimate strike", typeof(RectTransform), typeof(Canvas));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080f, 1920f);
                var graphic = new GameObject("Effect", typeof(RectTransform), typeof(BattleSkillGraphic))
                    .GetComponent<BattleSkillGraphic>();
                graphic.transform.SetParent(root.transform, false);
                graphic.rectTransform.sizeDelta = new Vector2(1080f, 1920f);
                Canvas.ForceUpdateCanvases();
                graphic.Present(element, SkillKind.Ranged, new Vector2(315f, 1040f),
                    new Vector2(805f, 1335f), 0.56f, 350, false, false);
                float defenderY = graphic.rectTransform.rect.yMin + 1335f;
                float highestVisiblePoint = Geometry(graphic).Where(vertex => vertex.color.a >= 32)
                    .Max(vertex => vertex.position.y);
                Assert.That(highestVisiblePoint, Is.GreaterThan(defenderY + 180f),
                    "The finisher needs a distinct target-centered elemental strike.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void FinishersRemainBoundedForReversePointBlankAndReducedMotionCasts()
        {
            var root = new GameObject("Finisher boundaries", typeof(RectTransform), typeof(Canvas));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080f, 1920f);
                var graphic = new GameObject("Effect", typeof(RectTransform), typeof(BattleSkillGraphic))
                    .GetComponent<BattleSkillGraphic>();
                graphic.transform.SetParent(root.transform, false);
                graphic.rectTransform.sizeDelta = new Vector2(1080f, 1920f);
                Canvas.ForceUpdateCanvases();
                Vector2[] points = { new Vector2(805f, 1335f), new Vector2(315f, 1040f), new Vector2(12f, 1900f) };
                foreach (MapElement element in Elements.All)
                    for (int position = 0; position < points.Length; position++)
                        for (int variation = 0; variation < 3; variation++)
                            foreach (float phase in new[] { 0.17f, 0.40f, 0.53f, 0.78f })
                            {
                                Vector2 from = points[position];
                                Vector2 to = position == 2 ? from : points[1 - position];
                                graphic.Present(element, SkillKind.Ranged, from, to, phase, 350,
                                    variation == 1, variation == 2);
                                List<UIVertex> mesh = Geometry(graphic);
                                Assert.That(mesh.Count, Is.InRange(3, 12000), element + " phase " + phase);
                                Rect bounds = graphic.rectTransform.rect;
                                foreach (UIVertex vertex in mesh)
                                {
                                    Assert.That(Finite(vertex.position.x) && Finite(vertex.position.y), Is.True);
                                    Assert.That(vertex.position.x, Is.InRange(bounds.xMin, bounds.xMax));
                                    Assert.That(vertex.position.y, Is.InRange(bounds.yMin, bounds.yMax));
                                }
                            }
                graphic.ResetEffect();
                Assert.That(Geometry(graphic), Is.Empty);
            }
            finally { Object.DestroyImmediate(root); }
        }

    }
}
