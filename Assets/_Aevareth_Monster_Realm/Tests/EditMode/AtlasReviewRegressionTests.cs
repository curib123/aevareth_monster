using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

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
    }
}
