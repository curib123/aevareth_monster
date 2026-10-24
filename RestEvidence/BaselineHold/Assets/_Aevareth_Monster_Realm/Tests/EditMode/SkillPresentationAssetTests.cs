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

        [TestCaseSource(nameof(SkillCases))]
        public void ActualPrefabRemainsFiniteBoundedAndReusableAtEveryCastPhase(string skillId)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            Assert.That(catalog, Is.Not.Null);
            BattleSkill skill = BattleSkills.Find(skillId);
            BattleSkillPresentation prefab = catalog.Find(skillId);
            Assert.That(prefab, Is.Not.Null, skillId);
            var root = new GameObject("Actual skill prefab geometry", typeof(RectTransform), typeof(Canvas));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080f, 1920f);
                BattleSkillPresentation instance = Object.Instantiate(prefab, root.transform, false);
                RectTransform rect = instance.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                rect.localScale = Vector3.one;
                Canvas.ForceUpdateCanvases();
                Assert.That(instance.Artwork, Is.SameAs(prefab.Artwork));
                Assert.That(instance.GetComponentsInChildren<Image>(true).Any(image => image.sprite == prefab.Artwork),
                    Is.True, "The tested prefab must include its authored rune image.");
                Assert.That(instance.Graphic.raycastTarget, Is.False);
                Vector3 firstChargeCenter = Vector3.zero;
                for (int direction = 0; direction < 2; direction++)
                {
                    Vector2 from = direction == 0 ? new Vector2(315f, 1040f) : new Vector2(805f, 1335f);
                    Vector2 target = direction == 0 ? new Vector2(805f, 1335f) : new Vector2(315f, 1040f);
                    Vector2 to = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield ? from : target;
                    foreach (float phase in new[] { 0.17f, 0.40f, 0.56f, 0.78f })
                    {
                        instance.Sample(from, to, instance.LocalTime(phase), false, false);
                        Assert.That(instance.Graphic.From, Is.EqualTo(from));
                        Assert.That(instance.Graphic.To, Is.EqualTo(to));
                        List<UIVertex> stream = Geometry(instance.Graphic);
                        Assert.That(stream.Count, Is.InRange(3, 12000), skillId + " phase " + phase);
                        bool visible = false;
                        Vector3 center = Vector3.zero;
                        Rect bounds = instance.Graphic.rectTransform.rect;
                        foreach (UIVertex vertex in stream)
                        {
                            Vector3 point = vertex.position;
                            if (!Finite(point.x) || !Finite(point.y) || !Finite(point.z))
                                Assert.Fail(skillId + " produced a non-finite vertex at " + phase);
                            if (point.x < bounds.xMin - 1f || point.x > bounds.xMax + 1f ||
                                point.y < bounds.yMin - 1f || point.y > bounds.yMax + 1f)
                                Assert.Fail(skillId + " escaped the arena bounds at " + phase + ": " + point);
                            visible |= vertex.color.a > 16;
                            center += point;
                        }
                        Assert.That(visible, Is.True, skillId + " needs visible native geometry at " + phase);
                        if (phase == 0.17f)
                        {
                            center /= stream.Count;
                            if (direction == 0) firstChargeCenter = center;
                            else Assert.That(Vector3.Distance(firstChargeCenter, center), Is.GreaterThan(100f),
                                "Reusing a prefab must move its charge to the new caster.");
                        }
                    }
                    instance.ResetEffect();
                    Assert.That(Geometry(instance.Graphic), Is.Empty, "Reset must remove the previous cast mesh.");
                    instance.gameObject.SetActive(false);
                    Assert.That(Geometry(instance.Graphic), Is.Empty, "Disabled pooled prefabs must remain clear.");
                    instance.gameObject.SetActive(true);
                    Assert.That(root.GetComponentsInChildren<BattleSkillPresentation>(true), Has.Length.EqualTo(1));
                    Assert.That(root.GetComponentInChildren<BattleSkillPresentation>(), Is.SameAs(instance));
                }
            }
            finally { Object.DestroyImmediate(root); }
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

        [Test]
        public void EverySkillOwnsAReusablePrefabWithBoundedTimingAndOriginalPhaseAndRecoveryCues()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Count, Is.EqualTo(120));
            var checkedCues = new HashSet<UnityEngine.AudioClip>();
            foreach (BattleSkill skill in BattleSkills.All)
            {
                BattleSkillPresentation prefab = catalog.Find(skill.Id);
                Assert.That(prefab, Is.Not.Null, skill.Id);
                Assert.That(PrefabUtility.IsPartOfPrefabAsset(prefab), Is.True, skill.Id);
                Assert.That(prefab.SkillId, Is.EqualTo(skill.Id));
                Assert.That(prefab.Duration, Is.InRange(1f, 1.6f));
                Assert.That(prefab.Artwork, Is.Not.Null, skill.Id);
                Assert.That(prefab.Graphic, Is.Not.Null, skill.Id);
                Assert.That(prefab.Cues.Count, Is.EqualTo(4));
                foreach (var cue in prefab.Cues.Concat(new[] { prefab.RecoveryCue }))
                {
                    Assert.That(cue, Is.Not.Null, skill.Id);
                    Assert.That(cue.length, Is.InRange(0.15f, 0.65f));
                    Assert.That(AssetDatabase.GetAssetPath(cue), Does.StartWith(ElementalSkillAssetBuilder.AudioRoot));
                    if (!checkedCues.Add(cue)) continue;
                    Assert.That(cue.channels, Is.EqualTo(1));
                    var samples = new float[cue.samples];
                    Assert.That(cue.GetData(samples, 0), Is.True, cue.name);
                    Assert.That(samples.Max(sample => UnityEngine.Mathf.Abs(sample)), Is.InRange(0.02f, 0.65f),
                        "Original cues need audible signal and headroom: " + cue.name);
                    Assert.That(UnityEngine.Mathf.Abs(samples[0]), Is.LessThan(0.01f));
                    Assert.That(UnityEngine.Mathf.Abs(samples[samples.Length - 1]), Is.LessThan(0.01f));
                }
            }
            Assert.That(BattleSkills.All.Select(skill => catalog.Find(skill.Id)).Distinct().Count(), Is.EqualTo(120));
            Assert.That(checkedCues.Count, Is.EqualTo(600));
        }
    }
}
