using System.Linq;
using System.Reflection;
using Aevareth.UI;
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
            var established = new[] { "Bootstrap/Bootstrap", "Onboarding/Onboarding", "Character Creation/Character Creation",
                "Starter Selection/Starter Selection", "Home/Home", "World Map/World Map", "Battle/Battle" };
            Assert.That(EditorBuildSettings.scenes.Where(s=>s.enabled).Take(established.Length).Select(s=>s.path),
                Is.EqualTo(established.Select(path=>Root+"Scenes/"+path+".unity")));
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
        [Test] public void IntroResourceUsesTheExistingFantasyArtAndAStationaryConcisePrologue()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab");
            var intro=prefab.GetComponentInChildren<JourneyIntroductionView>(true);var fields=new SerializedObject(intro);
            Assert.That(intro.TotalDurationSeconds,Is.EqualTo(8).Within(.01f));
            Assert.That(JourneyIntroductionView.Prologue.Split(' ').Length,Is.InRange(30,40));
            Assert.That(JourneyIntroductionView.OpeningStory,Does.Contain("Mira").And.Contain("Lira"),"Full established lore remains available.");
            var image=intro.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Lantern Road Illustration");
            Assert.That(image.sprite,Is.Not.Null);Assert.That(image.preserveAspect,Is.True);
            Assert.That(image.sprite.name,Is.EqualTo("TitleArt"));
            var story=(Text)fields.FindProperty("_stillText").objectReferenceValue;
            Assert.That(story.text,Is.EqualTo(JourneyIntroductionView.Prologue));Assert.That(story.color.r,Is.LessThan(.3f));
            Assert.That(fields.FindProperty("_continue").objectReferenceValue,Is.Not.Null);
            Assert.That(intro.GetComponentsInChildren<JourneyStarfield>(true).All(s=>!s.gameObject.activeSelf),Is.True);
            Assert.That(intro.GetComponentsInChildren<JourneyCrawlText>(true).All(c=>!c.gameObject.activeSelf),Is.True);
        }
        [Test] public void ContinueIsImmediateIdempotentAndRespectsThePresentationGate()
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab"));
            try
            {
                var intro=instance.GetComponentInChildren<JourneyIntroductionView>(true);int completions=0;bool ready=false;
                intro.Play(()=>completions++,()=>ready);intro.Continue();Assert.That(completions,Is.Zero);
                ready=true;intro.Continue();intro.Continue();
                Assert.That(completions,Is.EqualTo(1));Assert.That(intro.HasFinished,Is.True);Assert.That(intro.PlaybackSeconds,Is.Zero);
                intro.Play(()=>completions++,()=>true);
                var fields=new SerializedObject(intro);fields.FindProperty("_titleSeconds").floatValue=4;fields.FindProperty("_crawlSeconds").floatValue=42;fields.FindProperty("_fadeSeconds").floatValue=1.2f;fields.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(intro.TotalDurationSeconds,Is.EqualTo(8),"Legacy prefab timings cannot bring back the long introduction.");
                typeof(JourneyIntroductionView).GetMethod("OnApplicationPause",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(intro,new object[]{true});intro.Continue();Assert.That(completions,Is.EqualTo(1));
                typeof(JourneyIntroductionView).GetMethod("OnApplicationPause",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(intro,new object[]{false});
                typeof(JourneyIntroductionView).GetMethod("OnApplicationFocus",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(intro,new object[]{false});intro.Continue();Assert.That(completions,Is.EqualTo(1));
                typeof(JourneyIntroductionView).GetMethod("OnApplicationFocus",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(intro,new object[]{true});intro.Continue();Assert.That(completions,Is.EqualTo(2));
            }
            finally{Object.DestroyImmediate(instance);}
        }
        [Test] public void ReducedMotionKeepsTheSameReadableStoryStationaryAndSaveRecoveryKeepsRetry()
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab"));
            bool previous=AevarethUiPreferences.ReducedMotion;
            try
            {
                AevarethUiPreferences.ReducedMotion=true;var intro=instance.GetComponentInChildren<JourneyIntroductionView>(true);intro.Play(null,()=>true);
                var story=intro.GetComponentsInChildren<Text>().Single(t=>t.name=="Cinematic Readable Story");Vector2 position=story.rectTransform.anchoredPosition;string text=story.text;
                var render=typeof(JourneyIntroductionView).GetMethod("RenderFrame",BindingFlags.Instance|BindingFlags.NonPublic);render.Invoke(intro,new object[]{.9f});
                Assert.That(story.text,Is.EqualTo(text));Assert.That(story.rectTransform.anchoredPosition,Is.EqualTo(position));
                int retries=0;intro.ShowRecovery("Storage is unavailable.",()=>retries++);
                Assert.That(intro.GetComponentsInChildren<Button>().Any(b=>b.name=="IntroductionContinueButton"),Is.False);
                Assert.That(intro.GetComponentsInChildren<Button>().Any(b=>b.name=="Retry Journey Save"),Is.True);
                typeof(JourneyIntroductionView).GetMethod("Retry",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(intro,null);Assert.That(retries,Is.EqualTo(1));
            }
            finally{AevarethUiPreferences.ReducedMotion=previous;Object.DestroyImmediate(instance);}
        }
        [Test] public void IntroductionClockCountsSlowFramesButExcludesUnavailableIntervals()
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab"));
            try
            {
                var intro=instance.GetComponentInChildren<JourneyIntroductionView>(true);bool ready=true;int completions=0;
                intro.Play(()=>completions++,()=>ready);double start=Time.realtimeSinceStartupAsDouble;
                var advance=typeof(JourneyIntroductionView).GetMethod("AdvancePresentation",BindingFlags.Instance|BindingFlags.NonPublic);
                advance.Invoke(intro,new object[]{start+2});Assert.That(intro.PlaybackSeconds,Is.InRange(1.99f,2.1f),"A slow frame counts its complete active duration.");
                ready=false;advance.Invoke(intro,new object[]{start+5});float held=intro.PlaybackSeconds;
                ready=true;advance.Invoke(intro,new object[]{start+5.2});
                Assert.That(intro.PlaybackSeconds-held,Is.EqualTo(.2f).Within(.01f),"Unavailable time does not advance the prologue.");
                advance.Invoke(intro,new object[]{start+12});intro.Continue();advance.Invoke(intro,new object[]{start+15});
                Assert.That(intro.HasFinished,Is.True);Assert.That(intro.PlaybackSeconds,Is.EqualTo(8));Assert.That(completions,Is.EqualTo(1));
            }
            finally{Object.DestroyImmediate(instance);}
        }
    }
}
