using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmCameraBoundaryTests
    {
        [TestCase(0f)] [TestCase(3200f)]
        public void EdgeSubjectsHaveBoundedCameraGuttersInsteadOfClippingBehindChrome(float x)
        {
            var go=new GameObject("Camera edge contract",typeof(RectTransform),typeof(ScrollRect));
            try
            {
                var view=go.GetComponent<RectTransform>();view.sizeDelta=new Vector2(1080,1920);
                var content=new GameObject("Terrain",typeof(RectTransform)).GetComponent<RectTransform>();content.SetParent(view,false);content.anchorMin=content.anchorMax=content.pivot=Vector2.zero;content.sizeDelta=new Vector2(3200,5800);
                var scroll=go.GetComponent<ScrollRect>();scroll.viewport=view;scroll.content=content;
                var camera=go.AddComponent<AdventureFieldCamera>();camera.Configure(scroll);camera.FocusPair(new Vector2(x,2500),new Vector2(x,2650),true);
                float screenX=content.anchoredPosition.x+x*content.localScale.x;
                Assert.That(screenX,Is.InRange(45f,1035f));
                Assert.That(content.anchoredPosition.x,Is.InRange(Mathf.Min(0f,1080-3200*content.localScale.x)-135.1f,135.1f));
            }
            finally{Object.DestroyImmediate(go);}
        }
    }
}
