using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterGroundingTests
    {
        [TestCase(.13f, .22f, .65f, .60f)]
        [TestCase(.32f, .05f, .45f, .90f)]
        public void PaddedSilhouettesKeepTheirFeetOnTheGroundWhileBreathing(float x, float y, float w, float h)
        {
            var texture = new Texture2D(100, 150);
            var sprite = Sprite.Create(texture, new Rect(0,0,100,150), Vector2.one * .5f);
            var go = new GameObject("Resident", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                var type = typeof(SanctuaryScreen).Assembly.GetType("Aevareth.UI.MonsterSilhouetteLayout");
                Assert.That(type, Is.Not.Null, "Farm residents need alpha-aware grounding.");
                var fit = type.GetMethod("Fit", BindingFlags.Public | BindingFlags.Static);
                Assert.That(fit, Is.Not.Null);
                var image = go.GetComponent<Image>();
                Rect visible = new Rect(x,y,w,h); Vector2 ground = new Vector2(170,90);
                fit.Invoke(null, new object[] { image, sprite, visible, ground, new Vector2(200,180), MonsterSizeContext.Interface });
                RectTransform rect = image.rectTransform;
                rect.localScale = new Vector3(.98f,1.02f,1);
                Vector2 feet = rect.TransformPoint(new Vector2((visible.center.x-rect.pivot.x)*rect.rect.width,
                    (visible.yMin-rect.pivot.y)*rect.rect.height));
                Assert.That(Vector2.Distance(feet,ground), Is.LessThan(.01f));
                Assert.That(rect.rect.width * w, Is.LessThanOrEqualTo(200.01f));
                Assert.That(rect.rect.height * h, Is.LessThanOrEqualTo(180.01f));
                Assert.That(rect.rect.width/rect.rect.height, Is.EqualTo(100f/150).Within(.0001));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
        }
    }
}
