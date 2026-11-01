using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class ProgressionEffectTests
    {
        [Test] public void CelebrationFadesInAndOutWhileReducedMotionStaysVisible()
        {
            var root=new GameObject("Progression effects",typeof(RectTransform),typeof(CanvasRenderer));
            var graphic=root.AddComponent<ProgressionCelebrationGraphic>();
            try
            {
                graphic.SetFrame(MapElement.Grass,0f,false,false); Assert.That(MaxAlpha(graphic),Is.EqualTo(0));
                graphic.SetFrame(MapElement.Grass,.5f,false,false); Assert.That(MaxAlpha(graphic),Is.GreaterThan(0));
                graphic.SetFrame(MapElement.Grass,1f,false,false); Assert.That(MaxAlpha(graphic),Is.EqualTo(0));
                graphic.SetFrame(MapElement.Grass,0f,false,true); Assert.That(MaxAlpha(graphic),Is.GreaterThan(0));
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test] public void EveryElementHasDistinctBoundedGeometryAndReducedMotionIsStatic()
        {
            var root=new GameObject("Progression effects",typeof(RectTransform),typeof(CanvasRenderer));
            var graphic=root.AddComponent<ProgressionCelebrationGraphic>();
            graphic.rectTransform.sizeDelta=new Vector2(650,650);
            var signatures=new HashSet<string>();
            try
            {
                foreach(MapElement element in Elements.All)
                {
                    graphic.SetFrame(element,.42f,true,false);
                    var vertices=Capture(graphic);
                    Assert.That(vertices.Count,Is.InRange(1,6000),element.ToString());
                    signatures.Add(string.Join(";",vertices));
                }
                Assert.That(signatures.Count,Is.EqualTo(10));
                graphic.SetFrame(MapElement.Fire,.1f,true,true);
                var first=Capture(graphic);
                graphic.SetFrame(MapElement.Fire,.9f,true,true);
                Assert.That(Capture(graphic),Is.EqualTo(first));
                Assert.That(first.Count,Is.LessThan(1500));
            }
            finally { Object.DestroyImmediate(root); }
        }
        private static List<Vector3> Capture(ProgressionCelebrationGraphic graphic)
        {
            using(var vertices=new VertexHelper())
            {
                typeof(ProgressionCelebrationGraphic).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,
                    null,new[]{typeof(VertexHelper)},null).Invoke(graphic,new object[]{vertices});
                var mesh=new Mesh();
                try { vertices.FillMesh(mesh);var result=new List<Vector3>();mesh.GetVertices(result);return result; }
                finally { Object.DestroyImmediate(mesh); }
            }
        }
        private static byte MaxAlpha(ProgressionCelebrationGraphic graphic)
        {
            using(var vertices=new VertexHelper())
            {
                typeof(ProgressionCelebrationGraphic).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,
                    null,new[]{typeof(VertexHelper)},null).Invoke(graphic,new object[]{vertices});
                var mesh=new Mesh();
                try { vertices.FillMesh(mesh); byte max=0; foreach(var color in mesh.colors32) if(color.a>max)max=color.a; return max; }
                finally { Object.DestroyImmediate(mesh); }
            }
        }
    }
}
