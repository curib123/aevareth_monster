using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object=UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicit resource-only authoring. Existing scenes, canonical art and Data are not rewritten.</summary>
    public static class FirstJourneySceneBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        private const string ExperiencePath=Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab";
        private static readonly (int width,int height,string name)[] Sizes={(1080,1920,"portrait"),(1080,2400,"tall"),(1536,2048,"tablet"),(1920,1080,"wide")};
        /// <summary>Updates only the existing introduction. Tutorial/loading assets and scene files stay untouched.</summary>
        public static void BuildIntroductionAndRender()
        {
            if(PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")throw new InvalidOperationException("Use the disposable validation project/save identity.");
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrWhiteSpace(output)||Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Set preview output outside Assets.");
            if(AssetDatabase.LoadAssetAtPath<GameObject>(ExperiencePath)==null)throw new InvalidOperationException("The existing experience resource is required; do not replace its tutorial.");
            Directory.CreateDirectory(output);var contents=PrefabUtility.LoadPrefabContents(ExperiencePath);
            try
            {
                var introduction=contents.GetComponentInChildren<JourneyIntroductionView>(true);
                if(introduction==null)throw new InvalidOperationException("The experience must retain its introduction component and binding.");
                AuthorIntroduction(introduction);introduction.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(contents,ExperiencePath);
            }
            finally{PrefabUtility.UnloadPrefabContents(contents);}
            var preview=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ExperiencePath));
            bool reduced=AevarethUiPreferences.ReducedMotion;
            try
            {
                var introduction=preview.GetComponentInChildren<JourneyIntroductionView>(true);introduction.gameObject.SetActive(true);
                void Frame(float progress)=>typeof(JourneyIntroductionView).GetMethod("RenderFrame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(introduction,new object[]{progress});
                Render(preview.GetComponent<Canvas>(),output,"intro-lantern-road",()=>Frame(.25f));
                AevarethUiPreferences.ReducedMotion=true;Render(preview.GetComponent<Canvas>(),output,"intro-reduced-motion",()=>Frame(.65f));
                introduction.ShowSaveError("Your introduction could not be saved. Your choices are safe. Retry to continue.");
                Render(preview.GetComponent<Canvas>(),output,"intro-save-recovery",null);
            }
            finally{AevarethUiPreferences.ReducedMotion=reduced;Object.DestroyImmediate(preview);}
            Debug.Log("First Journey: only the existing introduction was updated; tutorial, loading, scene indices and save checkpoints are preserved.");
        }
        public static void BuildAndRender()
        {
            if(PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")throw new InvalidOperationException("Use the disposable validation project/save identity.");
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrWhiteSpace(output)||Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Set preview output outside Assets.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++){var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Preserve modified loaded scenes before explicit authoring.");}
            Directory.CreateDirectory(output);var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var loading=BuildLoadingResource();Render(loading.GetComponent<Canvas>(),output,"01-loading",()=>loading.SendMessage("SetPreviewProgress",.56f));Object.DestroyImmediate(loading);
                var experience=BuildExperienceResource();var canvas=experience.GetComponent<Canvas>();
                var intro=experience.GetComponentInChildren<JourneyIntroductionView>(true);intro.gameObject.SetActive(true);
                void Frame(float progress)=>typeof(JourneyIntroductionView).GetMethod("RenderFrame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(intro,new object[]{progress});
                Render(canvas,output,"02-opening-title",()=>Frame(.04f));
                Render(canvas,output,"03-opening-prologue",()=>Frame(.32f));
                bool reduced=AevarethUiPreferences.ReducedMotion;
                try{AevarethUiPreferences.ReducedMotion=true;Render(canvas,output,"04-opening-reduced-motion",()=>Frame(.45f));}
                finally{AevarethUiPreferences.ReducedMotion=reduced;}
                intro.gameObject.SetActive(false);
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                var sceneArt=CreateImage("Preview Only Existing Field",canvas.transform,map.ExplorationArt);Stretch(sceneArt.rectTransform);sceneArt.transform.SetAsFirstSibling();sceneArt.raycastTarget=false;
                var guide=map.Nodes.FirstOrDefault(n=>n.Id=="keeper")?.Portrait;
                var tutorial=experience.GetComponentInChildren<FirstWorldTutorialView>(true);
                tutorial.Present(0,"Aelia","Leafkit",guide,null);Render(canvas,output,"05-tutorial-welcome",null);
                tutorial.Present(3,"Aelia","Leafkit",guide,null);Render(canvas,output,"06-tutorial-finish",null);
                Object.DestroyImmediate(experience);AssetDatabase.SaveAssets();
                Debug.Log("First Journey: loading and one-time introduction/tutorial resources authored; seven scenes and all Data preserved.");
            }
            finally{if(previous.Any(s=>s.isLoaded&&s.isActive&&!string.IsNullOrEmpty(s.path)))EditorSceneManager.RestoreSceneManagerSetup(previous);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }
        internal static GameObject BuildLoadingResource()
        {
            var canvas=CanvasRoot("Gilded Loading",32000);var root=canvas.gameObject;
            var view=root.AddComponent<GildedLoadingScreen>();var fade=root.AddComponent<CanvasGroup>();Set(view,"_fade",fade);
            var backdrop=CreateImage("Loading Backdrop",root.transform,null);Stretch(backdrop.rectTransform);backdrop.color=GildedArtBuilder.Ink;backdrop.raycastTarget=true;
            var safe=CreateRect("Loading Portrait",root.transform);
            var paper=CreateImage("Loading Paper",safe,GildedArtBuilder.Sprite("Paper"));Stretch(paper.rectTransform);
            var illustration=CreateImage("Loading Illustration",safe,GildedArtBuilder.Sprite("TitleArt"));illustration.raycastTarget=true;
            var label=Text("Loading Progress Label",safe,"Loading · 0%",30,true);label.alignment=TextAnchor.MiddleCenter;
            var track=CreateImage("Loading Progress Track",safe,null);track.color=new Color(.09f,.20f,.22f);
            var rim=track.gameObject.AddComponent<Outline>();rim.effectColor=GildedArtBuilder.Gold;rim.effectDistance=new Vector2(1.5f,1.5f);
            var fill=CreateImage("Loading Progress Fill",track.transform,GildedArtBuilder.Sprite("Paper"));Stretch(fill.rectTransform);fill.color=GildedArtBuilder.Gold;fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;fill.fillOrigin=0;fill.fillAmount=0;
            var shine=CreateImage("Loading Progress Shine",track.transform,null);shine.color=new Color(1,.94f,.69f,.9f);shine.rectTransform.anchorMin=shine.rectTransform.anchorMax=new Vector2(0,.5f);shine.rectTransform.sizeDelta=new Vector2(9,20);shine.rectTransform.localRotation=Quaternion.Euler(0,0,45);shine.raycastTarget=false;
            Set(view,"_progressFill",fill);Set(view,"_progressLabel",label);Set(view,"_progressMarker",shine.rectTransform);
            Layout(canvas,safe,(illustration.rectTransform,new Rect(0,0,941,1450)),(label.rectTransform,new Rect(80,1454,781,70)),(track.rectTransform,new Rect(80,1547,781,16)));
            Canvas.ForceUpdateCanvases();root.GetComponent<GildedLayout>().ApplyLayout();Canvas.ForceUpdateCanvases();
            PrefabUtility.SaveAsPrefabAsset(root,Root+"Resources/Aevareth/UI/GildedLoading.prefab");return root;
        }
        private static GameObject BuildExperienceResource()
        {
            var canvas=CanvasRoot("First Journey Experience",31000);var root=canvas.gameObject;var flow=root.AddComponent<FirstJourneyFlow>();
            var safe=CreateRect("First Journey Portrait",root.transform);
            var introRoot=CreateRect("Lantern Road Introduction",root.transform);Stretch(introRoot);
            var intro=introRoot.gameObject.AddComponent<JourneyIntroductionView>();AuthorIntroduction(intro);

            var tutorialRoot=CreateRect("First World Tutorial",root.transform);Stretch(tutorialRoot);var tutorial=tutorialRoot.gameObject.AddComponent<FirstWorldTutorialView>();
            var shade=CreateImage("Tutorial Input Veil",tutorialRoot,null);Stretch(shade.rectTransform);shade.color=new Color(.015f,.05f,.06f,.38f);shade.raycastTarget=true;
            var tutorialSafe=CreateRect("Tutorial Portrait",tutorialRoot);var panel=GildedArtBuilder.Surface("Tutorial Dialogue Panel",tutorialSafe);panel.raycastTarget=true;
            var guide=CreateImage("Tutorial Lira Portrait",panel.transform,null);Region(guide.rectTransform,.07f,.64f,.32f,.94f);guide.preserveAspect=true;guide.raycastTarget=false;Set(tutorial,"_guide",guide);
            var speaker=Text("Tutorial Speaker",panel.transform,"Lira",45,true);Region(speaker.rectTransform,.37f,.79f,.89f,.92f);speaker.alignment=TextAnchor.MiddleLeft;
            var step=Text("Tutorial Page",panel.transform,"1 / 4",24);Region(step.rectTransform,.73f,.68f,.91f,.77f);Set(tutorial,"_step",step);
            var body=Text("Tutorial Dialogue",panel.transform,string.Empty,32);Region(body.rectTransform,.08f,.27f,.92f,.64f);body.alignment=TextAnchor.UpperLeft;body.lineSpacing=1.18f;Set(tutorial,"_body",body);
            var error=Text("Tutorial Save Error",panel.transform,string.Empty,23,false,new Color(.61f,.20f,.14f));Region(error.rectTransform,.08f,.19f,.92f,.27f);Set(tutorial,"_error",error);
            var next=Primary("TutorialContinueButton",panel.transform,"Continue");Region((RectTransform)next.transform,.075f,.055f,.925f,.18f);Set(tutorial,"_continue",next);Set(tutorial,"_continueLabel",next.GetComponentInChildren<Text>());
            next.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=next,selectOnDown=next,selectOnLeft=next,selectOnRight=next};
            Layout(tutorial,tutorialSafe,(panel.rectTransform,new Rect(48,929,845,690)));
            Set(flow,"_introduction",intro);Set(flow,"_tutorial",tutorial);
            introRoot.gameObject.SetActive(false);tutorialRoot.gameObject.SetActive(false);Layout(canvas,safe);
            PrefabUtility.SaveAsPrefabAsset(root,Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab");return root;
        }
        private static void AuthorIntroduction(JourneyIntroductionView intro)
        {
            var root=(RectTransform)intro.transform;root.name="Lantern Road Introduction";Stretch(root);
            var fade=root.GetComponent<CanvasGroup>()??root.gameObject.AddComponent<CanvasGroup>();fade.alpha=1;Set(intro,"_fade",fade);
            var night=root.Find("Cinematic Night")?.GetComponent<Image>()??root.Find("Lantern Road Backdrop")?.GetComponent<Image>();
            if(night==null)night=CreateImage("Lantern Road Backdrop",root,null);
            night.name="Lantern Road Backdrop";Stretch(night.rectTransform);night.color=GildedArtBuilder.Ink;night.raycastTarget=true;night.transform.SetAsFirstSibling();
            var stars=root.Find("Cinematic Stars");if(stars!=null)stars.gameObject.SetActive(false);
            var safe=root.Find("Cinematic Portrait") as RectTransform;if(safe==null)safe=CreateRect("Cinematic Portrait",root);
            var paper=safe.Find("Lantern Road Paper")?.GetComponent<Image>();if(paper==null)paper=CreateImage("Lantern Road Paper",safe,GildedArtBuilder.Sprite("Paper"));
            Stretch(paper.rectTransform);paper.type=Image.Type.Sliced;paper.color=Color.white;paper.raycastTarget=false;paper.transform.SetAsFirstSibling();
            var illustration=safe.Find("Lantern Road Illustration")?.GetComponent<Image>();if(illustration==null)illustration=CreateImage("Lantern Road Illustration",safe,GildedArtBuilder.Sprite("TitleArt"));
            illustration.sprite=GildedArtBuilder.Sprite("TitleArt");illustration.preserveAspect=true;illustration.raycastTarget=false;
            var title=safe.Find("Cinematic Title") as RectTransform;if(title==null)title=CreateRect("Cinematic Title",safe);
            var titleFade=title.GetComponent<CanvasGroup>()??title.gameObject.AddComponent<CanvasGroup>();titleFade.alpha=1;titleFade.blocksRaycasts=false;Set(intro,"_titleFade",titleFade);
            foreach(string legacy in new[]{"Cinematic Aevareth","Cinematic Subtitle","Cinematic Gold Rule"}){var child=title.Find(legacy);if(child!=null)child.gameObject.SetActive(false);}
            var chapter=title.Find("Cinematic Chapter")?.GetComponent<Text>();if(chapter==null)chapter=Text("Cinematic Chapter",title,"The lantern road",50,true);
            chapter.text="The lantern road";GildedArtBuilder.Format(chapter,50,true,GildedArtBuilder.Ink);Stretch(chapter.rectTransform);chapter.gameObject.SetActive(true);
            var storyRoot=safe.Find("Cinematic Crawl Window") as RectTransform;if(storyRoot==null)storyRoot=CreateRect("Cinematic Crawl Window",safe);
            var crawlFade=storyRoot.GetComponent<CanvasGroup>()??storyRoot.gameObject.AddComponent<CanvasGroup>();crawlFade.alpha=1;crawlFade.blocksRaycasts=false;Set(intro,"_crawlFade",crawlFade);
            var crawl=storyRoot.GetComponentInChildren<JourneyCrawlText>(true);if(crawl!=null)crawl.gameObject.SetActive(false);
            Set(intro,"_crawl",crawl);
            var story=storyRoot.Find("Cinematic Readable Story")?.GetComponent<Text>();if(story==null)story=Text("Cinematic Readable Story",storyRoot,JourneyIntroductionView.Prologue,40);
            story.text=JourneyIntroductionView.Prologue;GildedArtBuilder.Format(story,40,false,GildedArtBuilder.Ink);story.resizeTextForBestFit=false;story.alignment=TextAnchor.MiddleCenter;story.lineSpacing=1.2f;story.verticalOverflow=VerticalWrapMode.Truncate;Region(story.rectTransform,.02f,.02f,.98f,.98f);story.gameObject.SetActive(true);Set(intro,"_stillText",story);
            var next=safe.Find("IntroductionContinueButton")?.GetComponent<Button>();if(next==null)next=Primary("IntroductionContinueButton",safe,"Continue");
            GildedArtBuilder.Format(next.GetComponentInChildren<Text>(),42,true,new Color(.96f,.89f,.68f));Set(intro,"_continue",next);
            next.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=next,selectOnDown=next,selectOnLeft=next,selectOnRight=next};
            var failure=safe.Find("Journey Save Recovery")?.GetComponent<Image>();if(failure==null)failure=GildedArtBuilder.Surface("Journey Save Recovery",safe);
            var failureBody=failure.transform.Find("Journey Save Error")?.GetComponent<Text>();if(failureBody==null)failureBody=Text("Journey Save Error",failure.transform,string.Empty,36);
            GildedArtBuilder.Format(failureBody,36);Region(failureBody.rectTransform,.08f,.36f,.92f,.84f);
            var retry=failure.transform.Find("Retry Journey Save")?.GetComponent<Button>();if(retry==null)retry=Primary("Retry Journey Save",failure.transform,"Retry");Region((RectTransform)retry.transform,.08f,.08f,.92f,.28f);
            Set(intro,"_failure",failure.gameObject);Set(intro,"_error",failureBody);Set(intro,"_retry",retry);failure.gameObject.SetActive(false);
            var settings=new SerializedObject(intro);settings.FindProperty("_titleSeconds").floatValue=0;settings.FindProperty("_crawlSeconds").floatValue=7.6f;settings.FindProperty("_fadeSeconds").floatValue=.4f;settings.ApplyModifiedPropertiesWithoutUndo();
            Layout(intro,safe,(illustration.rectTransform,new Rect(55,35,831,775)),(title,new Rect(60,825,821,110)),(storyRoot,new Rect(70,965,801,360)),((RectTransform)next.transform,new Rect(110,1370,721,132)),(failure.rectTransform,new Rect(65,760,811,650)));
        }
        private static Canvas CanvasRoot(string name,int order)
        {
            var root=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.layer=5;
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=order;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1080,1920);scaler.matchWidthOrHeight=.5f;return canvas;
        }
        private static Text Text(string name,Transform parent,string content,int size,bool heading=false,Color? tint=null)
        {var text=CreateText(name,parent,content,size,FontStyle.Normal);GildedArtBuilder.Format(text,size,heading,tint);text.raycastTarget=false;text.alignment=TextAnchor.MiddleCenter;return text;}
        private static Button Primary(string name,Transform parent,string caption)
        {var face=GildedArtBuilder.Surface(name,parent,"ButtonBorder",true);face.raycastTarget=true;var button=face.gameObject.AddComponent<Button>();var text=Text("Caption",face.transform,caption,35,true);Stretch(text.rectTransform);GildedArtBuilder.Primary(button,caption);return button;}
        private static void Region(RectTransform rect,float left,float bottom,float right,float top)=>SanctuaryUi.Region(rect,left,bottom,right,top);
        private static void Set(Object owner,string name,Object value){var fields=new SerializedObject(owner);fields.FindProperty(name).objectReferenceValue=value;fields.ApplyModifiedPropertiesWithoutUndo();}
        private static void Layout(Component owner,RectTransform safe,params (RectTransform target,Rect placement)[] slots)
        {
            var layout=owner.GetComponent<GildedLayout>()??owner.gameObject.AddComponent<GildedLayout>();var fields=new SerializedObject(layout);
            fields.FindProperty("_root").objectReferenceValue=safe;fields.FindProperty("_canvas").objectReferenceValue=owner.GetComponentInParent<Canvas>();fields.FindProperty("_fitSafeArea").boolValue=true;
            SanctuaryUi.Array(fields,"_targets",slots.Select(s=>s.target).ToArray());var rects=fields.FindProperty("_placements");rects.arraySize=slots.Length;for(int i=0;i<slots.Length;i++)rects.GetArrayElementAtIndex(i).rectValue=slots[i].placement;fields.ApplyModifiedPropertiesWithoutUndo();layout.ApplyLayout();
        }
        private static void Render(Canvas canvas,string output,string prefix,Action frame)
        {
            var cameraRoot=new GameObject("First Journey Preview Camera",typeof(Camera));var camera=cameraRoot.GetComponent<Camera>();camera.orthographic=true;camera.transform.position=new Vector3(0,0,-10);camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=GildedArtBuilder.Ink;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            try{foreach(var size in Sizes)RenderPreview(canvas,camera,size.width,size.height,Path.Combine(output,prefix+"-"+size.name+".png"),()=>{foreach(var layout in canvas.GetComponentsInChildren<GildedLayout>())layout.ApplyLayout();frame?.Invoke();});}
            finally{canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;Object.DestroyImmediate(cameraRoot);}
        }
    }
}
