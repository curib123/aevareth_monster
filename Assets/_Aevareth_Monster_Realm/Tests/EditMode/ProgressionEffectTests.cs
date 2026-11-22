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
                Assert.That(signatures.Count,Is.EqualTo(Elements.All.Count));
                graphic.SetFrame(MapElement.Fire,.1f,true,true);
                var first=Capture(graphic);
                graphic.SetFrame(MapElement.Fire,.9f,true,true);
                Assert.That(Capture(graphic),Is.EqualTo(first));
                Assert.That(first.Count,Is.LessThan(1500));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(280f, 420f)]
        [TestCase(650f, 650f)]
        public void EvolutionGathersAndReleasesWithinTheAuthoredPortraitSocket(float width, float height)
        {
            var root = new GameObject("Evolution effects", typeof(RectTransform), typeof(CanvasRenderer));
            var graphic = root.AddComponent<ProgressionCelebrationGraphic>();
            graphic.rectTransform.sizeDelta = new Vector2(width, height);
            bool reducedFlash = AevarethUiPreferences.ReducedFlash;
            try
            {
                AevarethUiPreferences.ReducedFlash = false;
                Rect bounds = graphic.rectTransform.rect;
                graphic.SetFrame(MapElement.Fire, .42f, true, false, .55f);
                var gathered = Capture(graphic);
                graphic.SetFrame(MapElement.Fire, .72f, true, false, .55f);
                var released = Capture(graphic);
                Assert.That(gathered, Is.Not.Empty);
                Assert.That(released.Count, Is.GreaterThan(gathered.Count), "Release adds one outward ripple.");
                foreach (Vector3 vertex in released) Assert.That(bounds.Contains(vertex), Is.True, vertex.ToString());

                AevarethUiPreferences.ReducedFlash = true;
                graphic.SetFrame(MapElement.Fire, .72f, true, false, .55f);
                var softer = Capture(graphic);
                Assert.That(softer.Count, Is.EqualTo(gathered.Count), "Elemental motes remain while the bright ripple is disabled.");
                Assert.That(softer, Is.Not.EqualTo(gathered), "Reduced flash keeps the gathering and release motion.");
            }
            finally
            {
                AevarethUiPreferences.ReducedFlash = reducedFlash;
                Object.DestroyImmediate(root);
            }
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
