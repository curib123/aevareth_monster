using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Focused seven-screen authoring, explicitly restricted to the disposable validation identity.</summary>
    public static partial class GildedSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly (int w, int h, string name)[] Sizes = { (1080,1920,"portrait"), (1080,2400,"tall"), (1536,2048,"tablet"), (1920,1080,"wide") };
        private static string _output;

        public static void BuildAndRender()
        {
            if (PlayerSettings.companyName != "CodexValidation" || PlayerSettings.productName != "AevarethExplorationValidated")
                throw new InvalidOperationException("Gilded authoring requires the isolated validation project/save identity.");
            _output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(_output)) throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");
            _output = Path.GetFullPath(_output);
            if ((_output + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Keep review evidence outside Assets.");
            for (int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            {
                var s=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (s.isLoaded && s.isDirty && s.rootCount > 0) throw new InvalidOperationException("Preserve modified scenes before explicit authoring.");
            }
            Directory.CreateDirectory(_output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                GildedArtBuilder.Import();
                BuildLoading();
                var homeScene = EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity");
                var canvas = SceneCanvas();
                var catalog = ReadArray<MonsterDefinition>(canvas.GetComponent<HomeScreen>(), "_monsterCatalog");
                UpgradeHome(canvas, catalog);
                CelestialChromeBuilder.AuthorSceneJournal(canvas);
                EditorSceneManager.SaveScene(homeScene); AssetDatabase.SaveAssets();
                RenderHome(canvas, catalog);

                foreach (bool character in new[] { true, false })
                {
                    var scene = EditorSceneManager.OpenScene(Root + (character ? "/Scenes/Character Creation/Character Creation.unity" : "/Scenes/Starter Selection/Starter Selection.unity"));
                    canvas = SceneCanvas(); UpgradeSetup(canvas, character);
                    EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
                    RenderSet(canvas, character ? "02-character" : "03-starter", canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout);
                }
                var titleScene = EditorSceneManager.OpenScene(Root + "/Scenes/Onboarding/Onboarding.unity");
                canvas=SceneCanvas(); UpgradeTitle(canvas); EditorSceneManager.SaveScene(titleScene); AssetDatabase.SaveAssets();
                RenderSet(canvas,"01-onboarding",canvas.GetComponent<OnboardingLayout>().ApplyLayout);

                var mapScene = EditorSceneManager.OpenScene(Root + "/Scenes/World Map/World Map.unity");
                canvas=SceneCanvas(); UpgradeAtlas(canvas); EditorSceneManager.SaveScene(mapScene); AssetDatabase.SaveAssets();
                var mapScreen=canvas.GetComponent<WorldMapScreen>();
                var maps=ReadArray<MapDefinition>(mapScreen,"_maps");
                var selector=Read<WorldSelectionView>(mapScreen,"_worldSelection");
                mapScreen.PreviewWorldSelection(maps[0]);
                RenderSet(canvas,"07-adventure",selector.ApplyLayout);
                Debug.Log("Gilded Sigil: seven approved screens authored; dynamic controllers, original identities and save rules retained.");
            }
            finally { RestoreScenes(previous); }
        }

        private static Canvas SceneCanvas() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Canvas>()).First(c=>c.isRootCanvas);
        private static T Read<T>(Object target, string name) where T:Object => (T)new SerializedObject(target).FindProperty(name).objectReferenceValue;
        private static T[] ReadArray<T>(Object target,string name) where T:Object
        { var p=new SerializedObject(target).FindProperty(name); return Enumerable.Range(0,p.arraySize).Select(i=>(T)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); }
        private static void Set(Object target,string name,Object value)
        { var s=new SerializedObject(target);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo(); }
        private static void Flag(Object target,string name,bool value=true)
        { var s=new SerializedObject(target);s.FindProperty(name).boolValue=value;s.ApplyModifiedPropertiesWithoutUndo(); }
        private static RectTransform RectOf(Component value)=>value!=null?(RectTransform)value.transform:null;
        private static GildedLayout Layout(Component owner,RectTransform root,bool safe,params (RectTransform rect,Rect placement)[] slots)
        {
            var layout=owner.GetComponent<GildedLayout>()??owner.gameObject.AddComponent<GildedLayout>();
            var fields=new SerializedObject(layout); fields.FindProperty("_root").objectReferenceValue=root;
            fields.FindProperty("_canvas").objectReferenceValue=root.GetComponentInParent<Canvas>();
            fields.FindProperty("_fitSafeArea").boolValue=safe;
            SanctuaryUi.Array(fields,"_targets",slots.Select(p=>p.rect).ToArray());
            var placements=fields.FindProperty("_placements"); placements.arraySize=slots.Length;
            for(int i=0;i<slots.Length;i++)placements.GetArrayElementAtIndex(i).rectValue=slots[i].placement;
            fields.ApplyModifiedPropertiesWithoutUndo();layout.ApplyLayout();return layout;
        }
        private static Text Label(string name,Transform parent,string text,int size=34,bool heading=true)
        {var label=CreateText(name,parent,text,size,FontStyle.Normal);GildedArtBuilder.Format(label,size,heading);return label;}
        private static void Hide(Component value) {if(value!=null)value.gameObject.SetActive(false);}
        private static void Hide(RectTransform root,params string[] names)
        {if(root==null)return;if(names.Length==0){root.gameObject.SetActive(false);return;}foreach(string name in names){var child=root.Find(name);if(child!=null)child.gameObject.SetActive(false);}}
        private static void RemoveOwned(Transform root,params string[] names)
        {foreach(var child in root.GetComponentsInChildren<Transform>(true).Where(t=>t!=root&&names.Contains(t.name)).ToArray())if(child!=null)Object.DestroyImmediate(child.gameObject);}
        private static void RenderSet(Canvas canvas,string prefix,Action layout)
        {
            foreach(var size in Sizes)RenderPreview(canvas,canvas.worldCamera,size.w,size.h,Path.Combine(_output,prefix+"-"+size.name+".png"),layout);
            File.WriteAllLines(Path.Combine(_output,prefix+"-layout.txt"),canvas.GetComponentsInChildren<CelestialNavigation>(true).Select(n=>n.name+" active="+n.gameObject.activeInHierarchy+" pos="+((RectTransform)n.transform).anchoredPosition+" size="+((RectTransform)n.transform).rect.size+" sibling="+n.transform.GetSiblingIndex()+" parent="+n.transform.parent.name));
        }

        private static void StyleCard(MonsterCardPanel panel,bool compact=false)
        {
            RemoveOwned(panel.transform,"Gilded Card Border","Gilded Card Watercolor","Gilded Unknown Sigil");
            Flag(panel,"_gilded");Flag(panel,"_compactGilded",compact);
            foreach(var geometry in panel.GetComponentsInChildren<CelestialPanelGraphic>(true))geometry.Gilded=true;
            Hide((RectTransform)panel.transform,"Celestial Name Band","Name Band Rule");
            foreach(var image in panel.GetComponentsInChildren<Image>(true))
            {
                if(image.name=="Health Readability")image.color=Color.clear;
                if(image.name=="Monster Health Track")image.color=new Color(.65f,.69f,.65f);
            }
            foreach(var text in panel.GetComponentsInChildren<Text>(true))GildedArtBuilder.Format(text,text.fontSize,text.name=="Monster Name"||text.name=="Monster Element");
            var edge=CreateImage("Gilded Card Border",panel.transform,GildedArtBuilder.Sprite("CardBorder"));
            Stretch(edge.rectTransform);edge.type=Image.Type.Sliced;edge.fillCenter=false;edge.raycastTarget=false;edge.pixelsPerUnitMultiplier=3;
            var art=CreateImage("Gilded Card Watercolor",panel.transform,GildedArtBuilder.Sprite("TerraceCard"));Stretch(art.rectTransform);art.color=new Color(1,1,1,.25f);art.transform.SetAsFirstSibling();art.raycastTarget=false;
            edge.transform.SetSiblingIndex(1);
            var unknown=Label("Gilded Unknown Sigil",panel.transform,"?",76);unknown.color=new Color(.94f,.85f,.64f);SanctuaryUi.Region(unknown.rectTransform,.075f,.25f,.225f,.75f);Set(panel,"_gildedUnknownSigil",unknown);
            var selected=Read<GameObject>(panel,"_selected");
            if(selected!=null)
            {
                RemoveOwned(selected.transform,"Gilded Selected Tick");
                var face=selected.GetComponent<Image>();face.sprite=AdventureUiBuilder.Circle;face.type=Image.Type.Simple;face.color=GildedArtBuilder.Gold;face.raycastTarget=false;
                var tick=CreateImage("Gilded Selected Tick",selected.transform,FantasyUiStyle.Sprite("Icons/States/state_check.png"));
                SanctuaryUi.Region(tick.rectTransform,.15f,.15f,.85f,.85f);tick.color=GildedArtBuilder.Ink;tick.preserveAspect=true;tick.raycastTarget=false;
            }
            panel.FitPortrait();
        }
    }
}
