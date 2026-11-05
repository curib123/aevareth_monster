using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class MonsterIdleMotionPlayTests
    {
        [UnityTest]
        public IEnumerator PaddedBodyAndOverriddenGroundRemainFixedDuringActualMeshBreathing()
        {
            var policy = MonsterStageSizing.Load();
            Assert.That(policy, Is.Not.Null);
            var originalAdjustments = policy.SpriteAdjustments;
            bool reduced = AevarethUiPreferences.ReducedMotion;
            float previousTimeScale = Time.timeScale;
            var canvas = new GameObject("Padded idle canvas", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var root = new GameObject("Padded monster art", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            root.transform.SetParent(canvas.transform, false);
            var texture = new Texture2D(20, 30, TextureFormat.RGBA32, false);
            var pixels = new Color32[600];
            for (int y = 6; y < 24; y++) for (int x = 2; x < 15; x++) pixels[y * 20 + x] = new Color32(200, 150, 100, 255);
            texture.SetPixels32(pixels); texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, 20, 30), new Vector2(.5f, .5f));
            var image = root.GetComponent<Image>();
            Rect visible = new Rect(.1f, .2f, .65f, .6f);
            try
            {
                AevarethUiPreferences.ReducedMotion = false;
                for (int scenario = 0; scenario < 2; scenario++)
                {
                    Vector2 contact = scenario == 0 ? new Vector2(.425f, .2f) : new Vector2(.35f, .28f);
                    policy.SpriteAdjustments = originalAdjustments.Concat(new[] { new MonsterStageSizing.SpriteAdjustment
                    {
                        Sprite = sprite, OverrideVisibleBounds = true, VisibleBounds = visible,
                        OverrideGroundContact = scenario == 1, GroundContact = contact
                    } }).ToArray();
                    policy.InvalidateCache();
                    MonsterSilhouetteLayout.Fit(image, sprite, visible, new Vector2(160, 90), new Vector2(180, 160));
                    var idle = root.GetComponent<MonsterIdleMotion>() ?? root.AddComponent<MonsterIdleMotion>();
                    yield return null;
                    typeof(MonsterIdleMotion).GetField("_phase", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(idle, Mathf.PI * .5f - Time.unscaledTime * Mathf.PI * .5f);
                    Time.timeScale = 0f;
                    var rect = image.rectTransform;
                    Rect drawn = rect.rect;
                    Vector2 grounded = drawn.min + Vector2.Scale(drawn.size, contact);
                    Vector3 worldGround = rect.TransformPoint(grounded);
                    Vector3 position = rect.localPosition, scale = rect.localScale;
                    using (var vertices = Quad(drawn))
                    {
                        var before = ReadQuad(vertices);
                        idle.ModifyMesh(vertices);
                        var after = ReadQuad(vertices);
                        Vector3 contactAfter = Vector3.Lerp(Vector3.Lerp(after[0].position, after[3].position, contact.x),
                            Vector3.Lerp(after[1].position, after[2].position, contact.x), contact.y);
                        Assert.That(Vector3.Distance(rect.TransformPoint(contactAfter), worldGround), Is.LessThan(.0002f),
                            scenario == 0 ? "Transparent bottom/side padding must not move the feet." : "The artist's ground override must remain fixed.");
                        Assert.That(after[2].position.y, Is.GreaterThan(before[2].position.y), "The mesh must actually breathe in PlayMode.");
                        for (int vertex = 0; vertex < 4; vertex++)
                        {
                            Assert.That(after[vertex].uv0, Is.EqualTo(before[vertex].uv0));
                            Assert.That(after[vertex].color, Is.EqualTo(before[vertex].color));
                        }
                    }
                    Assert.That(rect.localPosition, Is.EqualTo(position));
                    Assert.That(rect.localScale, Is.EqualTo(scale));
                    // Rect.center's .1f + .65f / 2 differs from the .425f literal by one float ULP.
                    Assert.That(rect.pivot.x, Is.EqualTo(contact.x).Within(.0000001f));
                    Assert.That(rect.pivot.y, Is.EqualTo(contact.y).Within(.0000001f));
                    idle.SetMotionEnabled(false);
                    using (var vertices = Quad(drawn)) { idle.ModifyMesh(vertices); AssertQuadUnchanged(vertices, drawn); }
                    idle.SetMotionEnabled(true);
                    AevarethUiPreferences.ReducedMotion = true;
                    using (var vertices = Quad(drawn)) { idle.ModifyMesh(vertices); AssertQuadUnchanged(vertices, drawn); }
                    AevarethUiPreferences.ReducedMotion = false;
                    idle.enabled = false;
                    using (var vertices = Quad(drawn)) { idle.ModifyMesh(vertices); AssertQuadUnchanged(vertices, drawn); }
                    idle.enabled = true;
                }
            }
            finally
            {
                policy.SpriteAdjustments = originalAdjustments; policy.InvalidateCache();
                Time.timeScale = previousTimeScale; AevarethUiPreferences.ReducedMotion = reduced;
                Object.Destroy(canvas); Object.Destroy(sprite); Object.Destroy(texture);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator IdleBreathPreservesGroundAndUvAndStopsForPreferencesAndPooling()
        {
            bool reduced=AevarethUiPreferences.ReducedMotion;
            float previousTimeScale=Time.timeScale;
            var canvas=new GameObject("Idle canvas",typeof(RectTransform),typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var root=new GameObject("Monster art",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            root.transform.SetParent(canvas.transform,false);
            ((RectTransform)root.transform).sizeDelta=new Vector2(100,100);
            var texture=new Texture2D(2,2);
            var sprite=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            var image=root.GetComponent<Image>();image.sprite=sprite;
            try
            {
                AevarethUiPreferences.ReducedMotion=false;
                var idle=root.AddComponent<MonsterIdleMotion>();
                yield return null;
                typeof(MonsterIdleMotion).GetField("_phase",BindingFlags.Instance|BindingFlags.NonPublic)
                    .SetValue(idle,Mathf.PI*.5f-Time.unscaledTime*Mathf.PI*.5f);
                Time.timeScale=0f;
                var position=root.transform.localPosition;var scale=root.transform.localScale;
                using(var vertices=Quad())
                {
                    idle.ModifyMesh(vertices);
                    var bottom=UIVertex.simpleVert;var top=UIVertex.simpleVert;
                    vertices.PopulateUIVertex(ref bottom,0);vertices.PopulateUIVertex(ref top,2);
                    Assert.That(bottom.position.y,Is.EqualTo(0f).Within(.0001f));
                    Assert.That(top.position.y,Is.GreaterThan(100f));
                    Assert.That(top.uv0,Is.EqualTo(new Vector4(1,1,0,0)));
                    Assert.That(top.color,Is.EqualTo(new Color32(200,150,100,255)));
                }
                Assert.That(root.transform.localPosition,Is.EqualTo(position));Assert.That(root.transform.localScale,Is.EqualTo(scale));
                idle.SetMotionEnabled(false);
                using(var vertices=Quad()) { idle.ModifyMesh(vertices);AssertTopUnchanged(vertices); }
                idle.SetMotionEnabled(true);
                AevarethUiPreferences.ReducedMotion=true;
                using(var vertices=Quad()) { idle.ModifyMesh(vertices);AssertTopUnchanged(vertices); }
                AevarethUiPreferences.ReducedMotion=false;
                image.enabled=false;
                using(var vertices=Quad()) { idle.ModifyMesh(vertices);AssertTopUnchanged(vertices); }
            }
            finally
            {
                Time.timeScale=previousTimeScale;AevarethUiPreferences.ReducedMotion=reduced;
                Object.Destroy(canvas);Object.Destroy(sprite);Object.Destroy(texture);
            }
            yield return null;
        }

        private static VertexHelper Quad()
        {
            return Quad(new Rect(0, 0, 100, 100));
        }

        private static VertexHelper Quad(Rect bounds)
        {
            var helper=new VertexHelper();
            var quad=new UIVertex[4];
            for(int i=0;i<quad.Length;i++) { quad[i]=UIVertex.simpleVert;quad[i].color=new Color32(200,150,100,255); }
            quad[0].position=new Vector3(bounds.xMin,bounds.yMin);quad[1].position=new Vector3(bounds.xMin,bounds.yMax);
            quad[2].position=new Vector3(bounds.xMax,bounds.yMax);quad[3].position=new Vector3(bounds.xMax,bounds.yMin);
            quad[1].uv0=new Vector4(0,1,0,0);quad[3].uv0=new Vector4(1,0,0,0);
            quad[2].uv0=new Vector4(1,1,0,0);
            helper.AddUIVertexQuad(quad);return helper;
        }

        private static void AssertTopUnchanged(VertexHelper vertices)
        {
            var vertex=UIVertex.simpleVert;vertices.PopulateUIVertex(ref vertex,2);
            Assert.That(vertex.position,Is.EqualTo(new Vector3(100,100,0)));
        }

        private static UIVertex[] ReadQuad(VertexHelper vertices)
        {
            var result = new UIVertex[4];
            for (int i = 0; i < result.Length; i++) vertices.PopulateUIVertex(ref result[i], i);
            return result;
        }

        private static void AssertQuadUnchanged(VertexHelper vertices, Rect bounds)
        {
            using (var expected = Quad(bounds))
            {
                var before = ReadQuad(expected); var after = ReadQuad(vertices);
                for (int i = 0; i < before.Length; i++) Assert.That(after[i].position, Is.EqualTo(before[i].position));
            }
        }
    }
}
