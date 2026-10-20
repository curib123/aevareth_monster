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
        [TestCase("wanderer")]
        [TestCase("wayfarer")]
        public void CroppedPoseMeshesUsePixelCoordinatesAndKeepTheFullGroundedSilhouette(string character)
        {
            var texture = new Texture2D(512, 512);
            var root = new GameObject("Avatar mesh regression", typeof(RectTransform));
            try
            {
                var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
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
