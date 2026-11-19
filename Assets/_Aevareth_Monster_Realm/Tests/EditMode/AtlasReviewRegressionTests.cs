using Aevareth.UI;
using NUnit.Framework;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class AtlasReviewRegressionTests
    {
        [TestCase(typeof(AtlasCircleGraphic))]
        [TestCase(typeof(WorldUnlockGraphic))]
        public void NativeAtlasGraphicsBringTheirRequiredRenderer(System.Type graphicType)
        {
            var root=new GameObject("Graphic dependency", typeof(RectTransform));
            try
            {
                root.AddComponent(graphicType);
                Assert.That(root.GetComponent<CanvasRenderer>(), Is.Not.Null,
                    "A graphic authored on a plain rectangle must be renderable immediately.");
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test]
        public void WorldUnlockReducedFlashKeepsTheSealAndSuppressesTheReleaseRipple()
        {
            var root = new GameObject("Unlock seal", typeof(RectTransform));
            try
            {
                var graphic = root.AddComponent<WorldUnlockGraphic>();
                var populate = typeof(WorldUnlockGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                using var mesh = new VertexHelper();
                graphic.SetFrame(.32f, .4f, .8f, false, false);
                populate.Invoke(graphic, new object[] { mesh });
                int fullRelease = mesh.currentVertCount;
                graphic.SetFrame(.32f, .4f, .8f, false, true);
                populate.Invoke(graphic, new object[] { mesh });
                int reducedRelease = mesh.currentVertCount;
                graphic.SetFrame(.32f, 1f, 0f, true, true);
                populate.Invoke(graphic, new object[] { mesh });
                Assert.That(fullRelease, Is.GreaterThan(reducedRelease));
                Assert.That(reducedRelease, Is.GreaterThan(mesh.currentVertCount));
                Assert.That(mesh.currentVertCount, Is.Positive, "Reduced motion still shows the static seal.");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
