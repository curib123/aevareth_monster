using System.Collections.Generic;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The passage transition: the vortex hides the screen only at full cover and never leaves a stray veil.</summary>
    public sealed class PortalTransitionTests
    {
        private static readonly Vector2 Size = new Vector2(1080f, 1920f);
        private GameObject _host;
        private PortalVortexGraphic _vortex;

        [SetUp] public void SetUp()
        {
            _host = new GameObject("Portal vortex test", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortalVortexGraphic));
            ((RectTransform)_host.transform).sizeDelta = Size;
            _vortex = _host.GetComponent<PortalVortexGraphic>();
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_host);

        private List<UIVertex> Mesh(bool veilInside, float extent, Vector2 center, float glow = 1f, float sparkle = 1f, float spin = 1.3f)
        {
            _vortex.SetFrame(new PortalVortexGraphic.Frame
            {
                VeilInside = veilInside, Extent = extent, Spin = spin, Glow = glow, Sparkle = sparkle, Time = 2.1f,
                Center = center, Element = new Color(.2f, .6f, 1f)
            });
            var populate = typeof(PortalVortexGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(VertexHelper) }, null);
            using (var helper = new VertexHelper())
            {
                populate.Invoke(_vortex, new object[] { helper });
                var stream = new List<UIVertex>();
                helper.GetUIVertexStream(stream);
                return stream;
            }
        }

        // The strongest veil alpha at a point: the largest interpolated alpha among the triangles that contain it.
        private static float Cover(List<UIVertex> stream, Vector2 point)
        {
            float best = 0f;
            for (int i = 0; i + 2 < stream.Count; i += 3)
            {
                Vector2 a = stream[i].position, b = stream[i + 1].position, c = stream[i + 2].position;
                float denominator = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(denominator) < 1e-6f) continue;
                float u = ((b.y - c.y) * (point.x - c.x) + (c.x - b.x) * (point.y - c.y)) / denominator;
                float v = ((c.y - a.y) * (point.x - c.x) + (a.x - c.x) * (point.y - c.y)) / denominator;
                float w = 1f - u - v;
                if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
                best = Mathf.Max(best, (u * stream[i].color.a + v * stream[i + 1].color.a + w * stream[i + 2].color.a) / 255f);
            }
            return best;
        }

        private static IEnumerable<Vector2> Probes()
        {
            yield return Vector2.zero;
            foreach (float x in new[] { -540f, -270f, 270f, 540f })
                foreach (float y in new[] { -960f, -480f, 480f, 960f })
                    yield return new Vector2(x * .999f, y * .999f);
            yield return new Vector2(0f, 959f);
            yield return new Vector2(-539f, 0f);
        }

        private static readonly Vector2[] Centers = { Vector2.zero, new Vector2(-400f, -700f), new Vector2(480f, 860f), new Vector2(120f, -300f) };

        [Test] public void ClosingStartsEmptyAndEndsFullyOpaqueFromAnyPortalPosition()
        {
            foreach (var center in Centers)
            {
                Assert.That(Mesh(true, 0f, center), Is.Empty, "Nothing shows before the portal blooms.");
                var covered = Mesh(true, 1f, center);
                foreach (var probe in Probes())
                    Assert.That(Cover(covered, probe), Is.GreaterThan(.99f), "Full cover must hide " + probe + " with the portal at " + center);
            }
        }

        [Test] public void OpeningStartsFullyOpaqueAndEndsEmpty()
        {
            foreach (var center in Centers)
            {
                var covered = Mesh(false, 0f, center);
                foreach (var probe in Probes())
                    Assert.That(Cover(covered, probe), Is.GreaterThan(.99f), "The unwind starts from full cover: " + probe);
                Assert.That(Mesh(false, 1f, center), Is.Empty, "Nothing stays once the destination is revealed.");
            }
        }

        [Test] public void MidwayTheVortexCoversOnlyItsOwnSideOfTheCircle()
        {
            var center = Vector2.zero;
            var closing = Mesh(true, .35f, center, sparkle: 0f);
            Assert.That(Cover(closing, center), Is.GreaterThan(.99f), "The bloom covers its own centre.");
            Assert.That(Cover(closing, new Vector2(520f, 940f)), Is.LessThan(.05f), "A young bloom leaves the far corner visible.");
            var opening = Mesh(false, .35f, center, sparkle: 0f);
            Assert.That(Cover(opening, center), Is.LessThan(.05f), "The hole shows the destination at its centre.");
            Assert.That(Cover(opening, new Vector2(520f, 940f)), Is.GreaterThan(.99f), "The old veil still hugs the corners.");
        }

        [Test] public void NonFiniteFramesAreCleanedAndEveryVertexStaysFinite()
        {
            foreach (bool inside in new[] { true, false })
            {
                var stream = Mesh(inside, float.NaN, new Vector2(float.NaN, 10f), float.PositiveInfinity, float.NaN, float.NaN);
                foreach (var vertex in stream)
                {
                    Assert.That(float.IsNaN(vertex.position.x) || float.IsInfinity(vertex.position.x) ||
                        float.IsNaN(vertex.position.y) || float.IsInfinity(vertex.position.y), Is.False);
                }
            }
            for (float extent = 0f; extent <= 1.0001f; extent += .125f)
                foreach (bool inside in new[] { true, false })
                    foreach (var vertex in Mesh(inside, extent, new Vector2(200f, -300f), 1f, 1f, extent * 9f))
                        Assert.That(float.IsNaN(vertex.position.x + vertex.position.y), Is.False, "extent " + extent);
        }

        [Test] public void TheMeshStaysSmallEnoughForAPhone()
        {
            Assert.That(Mesh(true, .6f, Vector2.zero).Count, Is.LessThan(12000), "Triangle vertices per frame.");
        }

        [Test] public void TheSavedOverlayIsAuthoredAboveTheArrivalCardAndBelowTheLoadingScreen()
        {
            var prefab = Resources.Load<GameObject>("Aevareth/UI/PortalTransition");
            Assert.That(prefab, Is.Not.Null, "Run Tools/Aevareth/Platformer/Author Portal Transition.");
            var canvas = prefab.GetComponent<Canvas>();
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.InRange(31001, 31999), "Above the arrival card (31000), below the loading screen (32000).");
            Assert.That(prefab.GetComponent<GraphicRaycaster>(), Is.Not.Null, "The cover must block touches.");
            var presenter = prefab.GetComponent<PortalTransitionPresenter>();
            Assert.That(presenter, Is.Not.Null);
            var fields = new UnityEditor.SerializedObject(presenter);
            var vortex = (PortalVortexGraphic)fields.FindProperty("_vortex").objectReferenceValue;
            Assert.That(vortex, Is.Not.Null);
            Assert.That(vortex.raycastTarget, Is.True);
            Assert.That(vortex.transform.parent, Is.SameAs(prefab.transform));
            Assert.That(fields.FindProperty("_fade").objectReferenceValue, Is.SameAs(prefab.GetComponent<CanvasGroup>()));
        }
    }
}
