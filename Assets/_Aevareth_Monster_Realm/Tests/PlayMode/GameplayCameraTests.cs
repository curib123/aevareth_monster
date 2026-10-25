using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class GameplayCameraTests
    {
        private GameObject _root;
        private ScrollRect _scroll;
        private AdventureFieldCamera _camera;
        [SetUp] public void SetUp()
        {
            _root=new GameObject("Camera lifecycle regression",typeof(RectTransform),typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var viewport=new GameObject("Viewport",typeof(RectTransform),typeof(ScrollRect));viewport.transform.SetParent(_root.transform,false);
            var rect=viewport.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1080,1920);
            var content=new GameObject("Terrain",typeof(RectTransform)).GetComponent<RectTransform>();content.SetParent(viewport.transform,false);
            content.anchorMin=content.anchorMax=content.pivot=Vector2.zero;content.sizeDelta=new Vector2(3200,5600);
            _scroll=viewport.GetComponent<ScrollRect>();_scroll.content=content;_scroll.viewport=rect;
            _camera=viewport.AddComponent<AdventureFieldCamera>();_camera.Configure(_scroll);Canvas.ForceUpdateCanvases();
        }
        [TearDown] public void TearDown()=>Object.DestroyImmediate(_root);
        [UnityTest] public IEnumerator AnOutwardCurveKeepsBothTravelSubjectsInsideTheUsableViewport()
        {
            Vector2 start=new Vector2(1600,1800),destination=new Vector2(1600,2500);
            _camera.FocusPair(start,destination,true);float elapsed=0;
            while(elapsed<1.2f)
            {
                elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);float t=Mathf.Clamp01(elapsed/1.2f);
                Vector2 player=Vector2.Lerp(start,destination,t)+Vector2.left*(Mathf.Sin(t*Mathf.PI)*1250);
                _camera.FollowPair(player,destination);yield return null;
                foreach(Vector2 point in new[]{player,destination})
                {
                    Vector2 visible=_scroll.content.anchoredPosition+point*_scroll.content.localScale.x;
                    Assert.That(visible.x,Is.InRange(45f,1035f),"Both the walking avatar and landing must remain tappable/visible through a curve.");
                    Assert.That(visible.y,Is.InRange(300f,1630f));
                }
            }
        }
        [UnityTest] public IEnumerator ReenablingTheCameraResumesItsUnfinishedFrame()
        {
            _camera.Focus(new Vector2(1600,1800),true);_camera.Focus(new Vector2(2450,4200));
            _camera.enabled=false;Vector2 paused=_scroll.content.anchoredPosition;yield return null;
            Assert.That(_scroll.content.anchoredPosition,Is.EqualTo(paused));_camera.enabled=true;
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(Vector2.Distance(paused,_scroll.content.anchoredPosition),Is.GreaterThan(500),"Disabling a view must not discard its pending camera destination.");
        }
    }
}
