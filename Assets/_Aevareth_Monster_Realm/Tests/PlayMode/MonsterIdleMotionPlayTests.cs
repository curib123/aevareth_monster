using System.Collections;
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
            var helper=new VertexHelper();
            var quad=new UIVertex[4];
            for(int i=0;i<quad.Length;i++) { quad[i]=UIVertex.simpleVert;quad[i].color=new Color32(200,150,100,255); }
            quad[0].position=new Vector3(0,0);quad[1].position=new Vector3(0,100);
            quad[2].position=new Vector3(100,100);quad[3].position=new Vector3(100,0);
            quad[2].uv0=new Vector4(1,1,0,0);
            helper.AddUIVertexQuad(quad);return helper;
        }

        private static void AssertTopUnchanged(VertexHelper vertices)
        {
            var vertex=UIVertex.simpleVert;vertices.PopulateUIVertex(ref vertex,2);
            Assert.That(vertex.position,Is.EqualTo(new Vector3(100,100,0)));
        }
    }
}
