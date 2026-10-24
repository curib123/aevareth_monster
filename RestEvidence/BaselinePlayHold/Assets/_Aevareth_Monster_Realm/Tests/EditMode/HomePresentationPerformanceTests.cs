using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class HomePresentationPerformanceTests
    {
        [Test] public void UnchangedHomeFramesDoNotForceCanvasRebuildsThroughTheLegacyLayout()
        {
            var root=new GameObject("Home layout test",typeof(RectTransform),typeof(Canvas));
            try
            {
                var farm=root.AddComponent<SanctuaryScreen>();
                var safe=Rect("Safe",root.transform);var scrollRect=Rect("Scroll",safe);var scroll=scrollRect.gameObject.AddComponent<ScrollRect>();
                var viewport=Rect("Viewport",scrollRect);var terrain=Rect("Terrain",viewport);scroll.viewport=viewport;scroll.content=terrain;
                var fields=new SerializedObject(farm);
                foreach(var pair in new[]{("_safeRoot",safe),("_header",Rect("Header",safe)),("_footer",Rect("Footer",safe)),("_terrain",terrain)})fields.FindProperty(pair.Item1).objectReferenceValue=pair.Item2;
                fields.FindProperty("_scroll").objectReferenceValue=scroll;fields.ApplyModifiedPropertiesWithoutUndo();
                var layout=root.AddComponent<HomeLayout>();layout.ApplyLayout();
                int rebuilds=0;Canvas.WillRenderCanvases listener=()=>rebuilds++;
                Canvas.willRenderCanvases+=listener;
                try
                {
                    var late=typeof(HomeLayout).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);
                    for(int frame=0;frame<4;frame++)late.Invoke(layout,null);
                    Assert.That(rebuilds,Is.Zero,"The farm already owns resize-aware layout; unchanged Home frames must not force another canvas update.");
                }
                finally {Canvas.willRenderCanvases-=listener;}
            }
            finally {Object.DestroyImmediate(root);}
        }
        private static RectTransform Rect(string name,Transform parent)
        {var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);return rect;}
    }
}
