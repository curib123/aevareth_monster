using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationReviewRegressionTests
    {
        [TestCase("The Refuge Beneath the Roots: The Evidence","The Evidence")]
        [TestCase("The Refuge Beneath the Roots: The First Road","The First Road")]
        [TestCase("The Refuge Beneath the Roots: The Mechanism","The Mechanism")]
        [TestCase("Act I: The Rangers' Broken Circle: Hear the Witness","Hear the Witness")]
        public void ShortStoryHeadingsKeepTheActionThatDistinguishesTheNextEvent(string title,string expected)
        {
            var compact=typeof(AdventureFieldView).GetMethod("CompactStopTitle",BindingFlags.Static|BindingFlags.NonPublic);
            Assert.That(compact.Invoke(null,new object[]{title}),Is.EqualTo(expected));
        }

        [Test] public void IdleFooterIsCompactAndFeedbackExpandsOnlyWhileNeeded()
        {
            var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity",OpenSceneMode.Additive);
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map=UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
                var session=new WorldSession();session.SelectMap(map);
                typeof(WorldMapScreen).GetField("_session",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(screen,session);
                screen.PreviewMap(map);
                var field=screen.GetComponentInChildren<AdventureFieldView>(true);field.ApplyLayout();
                var footer=(RectTransform)typeof(AdventureFieldView).GetField("_feedbackRoot",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(field);
                var viewport=field.Scroll.viewport;
                float idle=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,footer).size.y;
                Assert.That(idle,Is.LessThanOrEqualTo(viewport.rect.height*.15f),"The idle location strip must leave most of the field available to play.");
                field.ShowFeedback("Your progress could not be saved. Check the device's available storage, then retry this journey action. Your earlier progress and companions are preserved.");
                field.ApplyLayout();Canvas.ForceUpdateCanvases();
                float expanded=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,footer).size.y;
                Assert.That(expanded,Is.GreaterThan(idle),"Recovery feedback must retain readable space.");
                var camera=(AdventureFieldCamera)typeof(AdventureFieldView).GetField("_camera",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(field);
                Rect safe=(Rect)typeof(AdventureFieldCamera).GetField("_safeArea",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(camera);
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,footer);
                Assert.That(safe.yMin,Is.GreaterThan(bounds.max.y-viewport.rect.yMin));
                field.ShowFeedback("");field.ApplyLayout();
                Assert.That(RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,footer).size.y,Is.EqualTo(idle).Within(.1f));
            }
            finally{EditorSceneManager.CloseScene(scene,true);}
        }

        [TestCase(150f)][TestCase(3050f)]
        public void GuidedBoundaryCoversTheViewportWhenTheAvatarStillFitsSafely(float x)
        {
            var root=new GameObject("Guided coverage",typeof(RectTransform),typeof(ScrollRect));
            try
            {
                var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1080,1920);
                var content=new GameObject("Terrain",typeof(RectTransform)).GetComponent<RectTransform>();
                content.SetParent(viewport,false);content.anchorMin=content.anchorMax=content.pivot=Vector2.zero;content.sizeDelta=new Vector2(3200,5800);
                var scroll=root.GetComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;
                var camera=root.AddComponent<AdventureFieldCamera>();camera.Configure(scroll);
                camera.FocusGuided(new Vector2(x,2500),new Vector2(x,2500),true);
                Assert.That(content.anchoredPosition.x,Is.InRange(1080-3200*content.localScale.x,0),"Avoid an unnecessary dark gutter at an otherwise safe boundary.");
                float heroX=content.anchoredPosition.x+x*content.localScale.x;
                Assert.That(heroX,Is.InRange(45f,1035f));
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
