using System;
using System.IO;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object=UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicit resource-only authoring. Existing scenes, canonical art and Data are not rewritten.</summary>
    public static partial class FirstJourneySceneBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        private const string ExperiencePath=Root+"Resources/Aevareth/UI/FirstJourneyExperience.prefab";
        private static readonly (int width,int height,string name)[] Sizes={(1080,1920,"portrait"),(1080,2400,"tall"),(1536,2048,"tablet"),(1920,1080,"wide")};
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
            BattleTransitionAuthoring.Configure(root);
            PrefabUtility.SaveAsPrefabAsset(root,Root+"Resources/Aevareth/UI/GildedLoading.prefab");return root;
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
