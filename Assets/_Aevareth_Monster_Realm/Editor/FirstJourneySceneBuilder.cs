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
        private static readonly Color Gold=new Color(.94f,.79f,.42f);
        private static readonly (int width,int height,string name)[] Sizes={(1080,1920,"portrait"),(1080,2400,"tall"),(1536,2048,"tablet"),(1920,1080,"wide")};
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
                Render(canvas,output,"03-opening-crawl",()=>Frame(.32f));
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
            var introRoot=CreateRect("Unskippable Introduction",root.transform);Stretch(introRoot);var intro=introRoot.gameObject.AddComponent<JourneyIntroductionView>();var fade=introRoot.gameObject.AddComponent<CanvasGroup>();Set(intro,"_fade",fade);
            var night=CreateImage("Cinematic Night",introRoot,null);Stretch(night.rectTransform);night.color=new Color(.007f,.016f,.029f);night.raycastTarget=true;
            var stars=CreateRect("Cinematic Stars",introRoot);Stretch(stars);stars.gameObject.AddComponent<JourneyStarfield>().raycastTarget=false;
            var introSafe=CreateRect("Cinematic Portrait",introRoot);
            var title=CreateRect("Cinematic Title",introSafe);var titleFade=title.gameObject.AddComponent<CanvasGroup>();titleFade.blocksRaycasts=false;Set(intro,"_titleFade",titleFade);
            var wordmark=Text("Cinematic Aevareth",title,"A E V A R E T H",68,true,Gold);Region(wordmark.rectTransform,.03f,.54f,.97f,.82f);
            var subtitle=Text("Cinematic Subtitle",title,"MONSTER REALM",27,true,Gold);Region(subtitle.rectTransform,.08f,.42f,.92f,.54f);
            var rule=CreateImage("Cinematic Gold Rule",title,null);rule.color=Gold;Region(rule.rectTransform,.20f,.36f,.80f,.363f);
            var chapter=Text("Cinematic Chapter",title,"Concord of the Ten Realms",38,true,Gold);Region(chapter.rectTransform,.04f,.10f,.96f,.30f);
            var crawlRoot=CreateRect("Cinematic Crawl Window",introSafe);crawlRoot.gameObject.AddComponent<RectMask2D>();var crawlFade=crawlRoot.gameObject.AddComponent<CanvasGroup>();crawlFade.blocksRaycasts=false;Set(intro,"_crawlFade",crawlFade);
            var crawlObject=new GameObject("Cinematic Story Crawl",typeof(RectTransform),typeof(CanvasRenderer),typeof(JourneyCrawlText));crawlObject.layer=5;crawlObject.transform.SetParent(crawlRoot,false);
            var crawl=crawlObject.GetComponent<JourneyCrawlText>();Stretch(crawl.rectTransform);crawl.font=GildedArtBuilder.Heading;crawl.fontSize=40;crawl.fontStyle=FontStyle.Normal;crawl.lineSpacing=1.27f;crawl.alignment=TextAnchor.UpperCenter;crawl.horizontalOverflow=HorizontalWrapMode.Wrap;crawl.verticalOverflow=VerticalWrapMode.Overflow;crawl.color=Gold;crawl.text=JourneyIntroductionView.OpeningStory;crawl.raycastTarget=false;Set(intro,"_crawl",crawl);
            var still=Text("Cinematic Readable Story",crawlRoot,string.Empty,37,false,Gold);Region(still.rectTransform,.10f,.14f,.90f,.78f);still.lineSpacing=1.35f;Set(intro,"_stillText",still);
            var failure=GildedArtBuilder.Surface("Journey Save Recovery",introSafe);var failureBody=Text("Journey Save Error",failure.transform,string.Empty,30);Region(failureBody.rectTransform,.08f,.36f,.92f,.84f);
            var retry=Primary("Retry Journey Save",failure.transform,"Retry");Region((RectTransform)retry.transform,.08f,.08f,.92f,.28f);Set(intro,"_failure",failure.gameObject);Set(intro,"_error",failureBody);Set(intro,"_retry",retry);failure.gameObject.SetActive(false);
            Layout(intro,introSafe,(title,new Rect(58,340,825,690)),(crawlRoot,new Rect(55,165,831,1330)),(failure.rectTransform,new Rect(68,550,805,550)));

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
