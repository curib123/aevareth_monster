using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class FirstJourneyPresentationTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [Test] public void LoadingUsesTheExactExistingOnboardingBackground()
        {
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(Root+"Scenes/Onboarding/Onboarding.unity");
                var layout=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Aevareth.UI.OnboardingLayout>(true)).Single();
                var background=(RectTransform)new SerializedObject(layout).FindProperty("_background").objectReferenceValue;
                var loading=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/GildedLoading.prefab");
                Assert.That(loading.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Loading Illustration").sprite,Is.SameAs(background.GetComponent<Image>().sprite));
            }
            finally{if(previous.Any(s=>s.isLoaded&&s.isActive&&!string.IsNullOrEmpty(s.path)))EditorSceneManager.RestoreSceneManagerSetup(previous);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }
        [Test] public void LoadingHasANativeHorizontalProgressFill()
        {
            var loading=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/GildedLoading.prefab");
            Assert.That(loading.GetComponentsInChildren<Image>(true).Any(i=>i.name=="Loading Progress Fill"&&i.type==Image.Type.Filled&&i.fillMethod==Image.FillMethod.Horizontal),Is.True);
        }
        [Test] public void IntroAndTutorialResourceRetainsAllSevenSceneIndices()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab"),Is.Not.Null);
            Assert.That(EditorBuildSettings.scenes.Count(s=>s.enabled),Is.EqualTo(7));
        }
        [Test] public void ProgressFillRendersItsActualPartialWidth()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/GildedLoading.prefab");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var fill=instance.GetComponentsInChildren<Image>().Single(i=>i.name=="Loading Progress Fill");fill.fillAmount=.4f;Canvas.ForceUpdateCanvases();
                var mesh=fill.canvasRenderer.GetMesh();Assert.That(mesh,Is.Not.Null);Assert.That(mesh.vertexCount,Is.GreaterThan(0));
                Assert.That(mesh.bounds.size.x,Is.EqualTo(fill.rectTransform.rect.width*.4f).Within(2),"The rendered bar must match progress, rather than always drawing a full quad.");
            }
            finally{Object.DestroyImmediate(instance);}
        }
        [Test] public void EveryCinematicGraphicHasItsRequiredRenderer()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab");
            foreach(var graphic in prefab.GetComponentsInChildren<Graphic>(true))Assert.That(graphic.GetComponent<CanvasRenderer>(),Is.Not.Null,graphic.name);
        }
    }
}
