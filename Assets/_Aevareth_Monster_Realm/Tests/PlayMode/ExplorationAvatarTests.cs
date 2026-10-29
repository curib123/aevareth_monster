using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class ExplorationAvatarTests
    {
        [Test]
        public void UnreadableAtlasUsesBakedUiHullWithoutOverridingSpriteGeometry()
        {
            var texture = new Texture2D(512,512);
            texture.Apply(false,true);
            var root = new GameObject("Unreadable avatar regression",typeof(RectTransform));
            try
            {
                var image = new GameObject("Portrait",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(ExplorationAvatarMesh)).GetComponent<Image>();
                image.transform.SetParent(root.transform,false);
                var avatar = root.AddComponent<ExplorationAvatarView>();
                var frames = Enumerable.Range(0,24).Select(index=>new ExplorationAvatarFrame {
                    Pixels=new Rect(200,200,166,256), Pivot=new Vector2(.53f,.03f),
                    Outline=new[] { new Vector2(83,0), new Vector2(166,256),new Vector2(0,256) }
                }).ToArray();
                avatar.ConfigureAssets(image,texture,frames,256,texture,frames,256,null,null,128);
                avatar.Configure("wanderer");
                var hull=image.GetComponent<BaseMeshEffect>();
                Assert.That(hull,Is.Not.Null,"The baked pose hull belongs in uGUI, so runtime textures remain unreadable.");
                using(var mesh=new VertexHelper())
                {
                    hull.ModifyMesh(mesh);
                    Assert.That(mesh.currentVertCount,Is.EqualTo(3));
                    Assert.That(mesh.currentIndexCount,Is.EqualTo(3));
                    var vertex=new UIVertex(); mesh.PopulateUIVertex(ref vertex,0);
                    Assert.That(vertex.position.y,Is.EqualTo(-128*.03f).Within(.01f));
                    Assert.That(vertex.uv0.x,Is.InRange(200f/512,366f/512));
                    Assert.That(vertex.uv0.y,Is.EqualTo(200f/512).Within(.001f));
                }
                Assert.That(image.rectTransform.sizeDelta.y,Is.EqualTo(128));
                Assert.That(texture.isReadable,Is.False);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(texture); }
        }

        [TestCase("wanderer")]
        [TestCase("wayfarer")]
        public void CroppedPoseMeshesUsePixelCoordinatesAndKeepTheFullGroundedSilhouette(string character)
        {
            var texture = new Texture2D(512, 512);
            var root = new GameObject("Avatar mesh regression", typeof(RectTransform));
            try
            {
                var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ExplorationAvatarMesh)).GetComponent<Image>();
                portrait.transform.SetParent(root.transform, false);
                var avatar = root.AddComponent<ExplorationAvatarView>();
                var frames = Enumerable.Range(0, 24).Select(index => new ExplorationAvatarFrame
                {
                    Pixels = new Rect(200, 200, 166, 256), Pivot = new Vector2(0.53f, 0.03f),
                    Outline = new[] { Vector2.zero, new Vector2(166, 0), new Vector2(166, 256), new Vector2(0, 256) }
                }).ToArray();
                avatar.ConfigureAssets(portrait, texture, frames, 256f, texture, frames, 256f, null, null, 128f);
                avatar.Configure(character);
                foreach (NodeFacing facing in new[] { NodeFacing.Forward, NodeFacing.Backward, NodeFacing.Left, NodeFacing.Right })
                {
                    avatar.SetFacing(facing);
                    Sprite sprite = portrait.sprite;
                    Assert.That(sprite, Is.Not.Null);
                    Assert.That(sprite.vertices.Max(vertex => vertex.x) - sprite.vertices.Min(vertex => vertex.x),
                        Is.EqualTo(1.66f).Within(0.001f));
                    Assert.That(sprite.vertices.Max(vertex => vertex.y) - sprite.vertices.Min(vertex => vertex.y),
                        Is.EqualTo(2.56f).Within(0.001f));
                    Assert.That(portrait.rectTransform.sizeDelta.y, Is.EqualTo(128f).Within(0.01f));
                    Assert.That(portrait.rectTransform.pivot, Is.EqualTo(frames[0].Pivot));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
