using System;
using System.IO;
using System.Linq;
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
    /// <summary>Explicit, scoped authoring of the approved design. Never runs on import.</summary>
    public static class SigilGallerySceneBuilder
    {
        private const string Root=MonsterCardPanelBuilder.Root;
        public static void BuildAndRender()
        {
            if(PlayerSettings.companyName!="CodexValidation")throw new InvalidOperationException("Use the isolated validation project.");
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrEmpty(output)||Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Set preview output outside Assets.");
            Directory.CreateDirectory(output);var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                MonsterCardPanelBuilder.Build();
                var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");
                var canvas=CanvasIn(scene);UpgradeHome(canvas);
                foreach(var codex in canvas.GetComponentsInChildren<MonsterCodexView>(true))UpgradeCodex(codex);
                EditorSceneManager.SaveScene(scene);
                RenderHome(canvas,output);
                // Codex is the existing Home modal. Its separate scene is an intentional empty placeholder.
                var view=canvas.GetComponentInChildren<MonsterCodexView>(true);
                var catalog=Catalog();string path=Path.Combine(output,"codex-fixture.json");File.WriteAllText(path,"{\"version\":11,\"capturedMonsterIds\":[\"flampio\",\"aquafin\",\"leafkit\"]}");
                view.Open(new WorldSession(path),"flampio",()=>{});RenderSizes(canvas,output,"codex",view.ApplyLayout);
                RenderElements(canvas,output);
                scene=EditorSceneManager.OpenScene(Root+"/Scenes/Starter Selection/Starter Selection.unity");
                canvas=CanvasIn(scene);UpgradeStarter(canvas);EditorSceneManager.SaveScene(scene);
                RenderSizes(canvas,output,"starter",()=>canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout());
                AssetDatabase.SaveAssets();Debug.Log("Sigil Gallery: Home, starter selection, existing Codex modal and shared prefab authored, responsive previews rendered.");
            }
            finally{RestoreScenes(setup);}
        }
        private static Canvas CanvasIn(UnityEngine.SceneManagement.Scene scene)=>scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>(true)).First(c=>c.isRootCanvas);
        private static MonsterDefinition[] Catalog()=>AssetDatabase.FindAssets("t:MonsterDefinition",new[]{Root+"/Data"}).Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        internal static bool Available=>AssetDatabase.LoadAssetAtPath<GameObject>(MonsterCardPanelBuilder.PrefabPath)!=null;

        internal static void UpgradeHome(Canvas canvas)
        {
            if(!Available)return;
            var hub=canvas.GetComponent<HomeHubScreen>();var home=canvas.GetComponent<HomeScreen>();if(hub==null||home==null)return;
            var fields=new SerializedObject(hub);fields.FindProperty("_sigilGallery").boolValue=true;
            foreach(string key in new[]{"_hero","_shadow","_nameplate","_eyebrow","_titleButton"})
            {
                var value=fields.FindProperty(key).objectReferenceValue as Component;
                if(value!=null)value.gameObject.SetActive(false);
            }
            var collection=(RectTransform)fields.FindProperty("_collection").objectReferenceValue;
            var gallery=collection.GetComponent<MonsterRestCollection>();var gf=new SerializedObject(gallery);
            var scroll=(ScrollRect)gf.FindProperty("_scroll").objectReferenceValue;
            var template=(MonsterRestCard)gf.FindProperty("_template").objectReferenceValue;
            Object.DestroyImmediate(template.gameObject);
            var panel=MonsterCardPanelBuilder.Instantiate(scroll.content,"Rest Card Template");
            var le=panel.gameObject.AddComponent<LayoutElement>();le.preferredWidth=le.minWidth=720;le.preferredHeight=le.minHeight=900;
            var card=panel.gameObject.AddComponent<MonsterRestCard>();var cf=new SerializedObject(card);Set(cf,"_panel",panel);cf.ApplyModifiedPropertiesWithoutUndo();
            Set(gf,"_template",card);gf.ApplyModifiedPropertiesWithoutUndo();panel.gameObject.SetActive(false);
            var layout=scroll.content.GetComponent<HorizontalLayoutGroup>();layout.childForceExpandHeight=false;layout.childAlignment=TextAnchor.MiddleLeft;layout.spacing=28;
            var surface=scroll.GetComponent<Image>();surface.color=Color.clear;
            var title=collection.Find("Rest Collection Heading").GetComponent<Text>();title.text="YOUR COMPANIONS";title.fontSize=38;title.resizeTextMaxSize=38;
            title.font=AssetDatabase.LoadAssetAtPath<Font>(Root+"/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");SanctuaryUi.Region(title.rectTransform,.04f,.93f,.96f,1);
            var caption=collection.Find("Automatic Rest Caption").GetComponent<Text>();caption.gameObject.SetActive(true);caption.text="Swipe to browse · tap to select";
            SanctuaryUi.Region(caption.rectTransform,.04f,.89f,.96f,.94f);
            SanctuaryUi.Region(scroll.GetComponent<RectTransform>(),0,0,1,.89f);
            var dock=(RectTransform)fields.FindProperty("_dock").objectReferenceValue;
            var hs=new SerializedObject(home);
            var buttons=new[]{(Button)fields.FindProperty("_homeButton").objectReferenceValue,(Button)fields.FindProperty("_adventureButton").objectReferenceValue,
                (Button)hs.FindProperty("_companionsButton").objectReferenceValue,(Button)hs.FindProperty("_codexButton").objectReferenceValue};
            BuildDock(dock,home,buttons);
            fields.ApplyModifiedPropertiesWithoutUndo();
            // The list retains its management/training data and adds the same panel as its portrait preview.
            var view=home.CollectionView;
            if(view!=null)
            {
                var vf=new SerializedObject(view);var row=(Button)vf.FindProperty("_rowTemplate").objectReferenceValue;
                if(row.GetComponentInChildren<MonsterCardPanel>(true)==null)
                {
                    var preview=MonsterCardPanelBuilder.Instantiate(row.transform,"Shared Companion Preview");
                    SanctuaryUi.Region((RectTransform)preview.transform,.01f,.02f,.25f,.98f);
                    preview.GetComponent<Button>().enabled=false;preview.GetComponent<Image>().raycastTarget=false;
                    row.transform.Find("Portrait").GetComponent<Image>().enabled=false;
                }
            }
            hub.ApplyLayout();
        }

        private static void BuildDock(RectTransform dock,HomeScreen home,Button[] buttons)
        {
            var theme=AssetDatabase.FindAssets("t:AevarethUiTheme").Select(g=>AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(AssetDatabase.GUIDToAssetPath(g))).First();
            string[] names={"Home","Adventure","Monsters","Codex"},ids={"nav_home","nav_map","nav_team","nav_codex"};
            var icons=new Image[4];var discs=new Image[4];var markers=new GameObject[4];var labels=new Text[4];
            var outlines=new Outline[4];
            for(int i=0;i<4;i++)
            {
                Button b=buttons[i];
                foreach(Transform child in b.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                SanctuaryUi.Region((RectTransform)b.transform,i*.25f,.08f,(i+1)*.25f,.96f);
                var face=b.GetComponent<Image>();face.sprite=null;face.color=Color.clear;face.raycastTarget=true;b.transition=Selectable.Transition.None;
                var disc=CreateImage("Active Medallion",b.transform,theme.FindSprite("button_round"));SanctuaryUi.Region(disc.rectTransform,.32f,.35f,.68f,.93f);disc.preserveAspect=true;disc.raycastTarget=false;disc.color=new Color(1,.8f,.32f,.6f);discs[i]=disc;
                var icon=CreateImage("Destination Icon",b.transform,theme.FindSprite(ids[i]));SanctuaryUi.Region(icon.rectTransform,.39f,.45f,.61f,.83f);icon.preserveAspect=true;icon.raycastTarget=false;icons[i]=icon;
                if(i==2){icon.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/UI/MonsterCards/nav-monsters-paw.png");SanctuaryUi.Region(icon.rectTransform,.32f,.36f,.68f,.93f);}
                outlines[i]=icon.gameObject.AddComponent<Outline>();outlines[i].effectColor=new Color(1,.92f,.65f);outlines[i].effectDistance=new Vector2(2,2);outlines[i].enabled=false;
                var label=CreateText("Destination Label",b.transform,names[i],26,FontStyle.Normal);SanctuaryUi.Region(label.rectTransform,.02f,.10f,.98f,.36f);label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;labels[i]=label;
                var marker=CreateImage("Active Destination",b.transform,AdventureUiBuilder.Circle);SanctuaryUi.Region(marker.rectTransform,.20f,.035f,.80f,.06f);marker.color=new Color(1,.82f,.4f);marker.raycastTarget=false;markers[i]=marker.gameObject;
                b.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=buttons[(i+3)%4],selectOnRight=buttons[(i+1)%4],selectOnUp=home.CollectionLowerButton};
            }
            var nav=dock.GetComponent<GameBottomNavigation>()??dock.gameObject.AddComponent<GameBottomNavigation>();var nf=new SerializedObject(nav);
            Set(nf,"_home",home);Array(nf,"_icons",icons);Array(nf,"_medallions",discs);Array(nf,"_markers",markers);Array(nf,"_labels",labels);Array(nf,"_focusOutlines",outlines);nf.ApplyModifiedPropertiesWithoutUndo();nav.Refresh();
        }
        internal static void UpgradeStarter(Canvas canvas)
        {
            if(!Available)return;
            var screen=canvas.GetComponent<ChoiceSelectionScreen>();if(screen==null)return;
            var sf=new SerializedObject(screen);if(sf.FindProperty("_isCharacterSelection").boolValue)return;
            var old=sf.FindProperty("_choiceButtons");var ids=sf.FindProperty("_choiceIds");
            var panels=new MonsterCardPanel[old.arraySize];var buttons=new Button[old.arraySize];var defs=new MonsterDefinition[old.arraySize];
            var catalog=Catalog();
            for(int i=0;i<old.arraySize;i++)
            {
                var previous=(Button)old.GetArrayElementAtIndex(i).objectReferenceValue;var rect=(RectTransform)previous.transform;
                panels[i]=MonsterCardPanelBuilder.Instantiate(rect.parent,previous.name);var next=(RectTransform)panels[i].transform;
                next.anchorMin=rect.anchorMin;next.anchorMax=rect.anchorMax;next.pivot=rect.pivot;next.anchoredPosition=rect.anchoredPosition;next.sizeDelta=rect.sizeDelta;
                buttons[i]=panels[i].GetComponent<Button>();buttons[i].navigation=previous.navigation;
                defs[i]=catalog.First(m=>m.Id==ids.GetArrayElementAtIndex(i).stringValue);panels[i].ShowStarter(defs[i],i==0);
                Object.DestroyImmediate(previous.gameObject);
            }
            Array(sf,"_choiceButtons",buttons);Array(sf,"_choiceBorders",panels.Select(p=>p.GetComponent<Image>()).ToArray());Array(sf,"_choicePanels",panels.Select(p=>p.GetComponent<Image>()).ToArray());
            Array(sf,"_choicePortraits",panels.Select(p=>p.Portrait).ToArray());Array(sf,"_choiceStateLabels",panels.Select(p=>p.StatusLabel).ToArray());
            var confirm=(Button)sf.FindProperty("_confirmButton").objectReferenceValue;
            var back=(Button)sf.FindProperty("_backButton").objectReferenceValue;
            for(int i=0;i<buttons.Length;i++)buttons[i].navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=i>0?buttons[i-1]:back,selectOnRight=i+1<buttons.Length?buttons[i+1]:confirm,selectOnUp=back,selectOnDown=confirm};
            Array(sf,"_choiceOrnaments",new Image[0]);Array(sf,"_choiceAccents",new Image[0]);Array(sf,"_monsterCards",panels);Array(sf,"_starterDefinitions",defs);sf.ApplyModifiedPropertiesWithoutUndo();
            var layout=new SerializedObject(canvas.GetComponent<ChoiceSelectionLayout>());Array(layout,"_cards",panels.Select(p=>(RectTransform)p.transform).ToArray());
            Array(layout,"_portraits",panels.Select(p=>p.Portrait.rectTransform).ToArray());Array(layout,"_names",panels.Select(p=>p.NameLabel.rectTransform).ToArray());
            Array(layout,"_types",panels.Select(p=>p.ElementLabel.rectTransform).ToArray());Array(layout,"_states",panels.Select(p=>p.StatusLabel.rectTransform).ToArray());Array(layout,"_cardRules",new RectTransform[0]);layout.ApplyModifiedPropertiesWithoutUndo();
            var carousel=canvas.GetComponentInChildren<CompanionCarousel>(true);
            if(carousel!=null){var cf=new SerializedObject(carousel);Array(cf,"_cards",panels.Select(p=>(RectTransform)p.transform).ToArray());Array(cf,"_portraits",new RectTransform[0]);cf.ApplyModifiedPropertiesWithoutUndo();}
            canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout();
            var theme=AssetDatabase.FindAssets("t:AevarethUiTheme").Select(g=>AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(AssetDatabase.GUIDToAssetPath(g))).First();
            AevarethUiSkin.Apply(canvas.transform,theme);
            var detail=(Text)sf.FindProperty("_detailTitle").objectReferenceValue;
            if(detail!=null)detail.text=detail.text.Replace("Grass","Land");
        }
        internal static void UpgradeCodex(MonsterCodexView view)
        {
            if(!Available||view==null)return;
            var fields=new SerializedObject(view);var cards=fields.FindProperty("_cards");
            Transform parent=((MonsterCodexCard)cards.GetArrayElementAtIndex(0).objectReferenceValue).transform.parent;
            for(int i=0;i<cards.arraySize;i++){var old=(MonsterCodexCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;if(old!=null)Object.DestroyImmediate(old.gameObject);}
            var next=new MonsterCodexCard[4];
            for(int i=0;i<next.Length;i++)
            {
                var panel=MonsterCardPanelBuilder.Instantiate(parent,"CodexEntry_"+i);var card=panel.gameObject.AddComponent<MonsterCodexCard>();var cf=new SerializedObject(card);
                Set(cf,"_panel",panel);Set(cf,"_button",panel.GetComponent<Button>());Set(cf,"_art",panel.Portrait);Set(cf,"_number",panel.ElementLabel);Set(cf,"_name",panel.NameLabel);Set(cf,"_state",panel.StatusLabel);cf.ApplyModifiedPropertiesWithoutUndo();next[i]=card;
            }
            Array(fields,"_cards",next);fields.ApplyModifiedPropertiesWithoutUndo();
            var close=(Button)fields.FindProperty("_close").objectReferenceValue;close.GetComponentInChildren<Text>().text="BACK HOME";
            view.ApplyLayout();
        }
        private static void RenderHome(Canvas canvas,string output)
        {
            var catalog=Catalog();string path=Path.Combine(output,"home-fixture.json");
            File.WriteAllText(path,"{\"version\":11,\"capturedMonsterIds\":[\"leafkit\",\"aquafin\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":36}]}");
            var session=new WorldSession(path);session.TryUpdateRecovery("flampio",catalog);
            canvas.GetComponentInChildren<MonsterRestCollection>(true).Bind(session,"flampio",catalog);
            RenderSizes(canvas,output,"home",canvas.GetComponent<HomeHubScreen>().ApplyLayout);
        }
        private static void RenderSizes(Canvas canvas,string output,string prefix,Action layout)
        {
            foreach(var size in new[]{(1080,1920,"portrait"),(1080,2400,"tall"),(1536,2048,"tablet"),(1920,1080,"wide")})
                RenderPreview(canvas,canvas.worldCamera,size.Item1,size.Item2,Path.Combine(output,prefix+"-"+size.Item3+".png"),layout);
        }
        private static void RenderElements(Canvas canvas,string output)
        {
            foreach(Transform child in canvas.transform.Cast<Transform>().ToArray())child.gameObject.SetActive(false);
            var board=CreateImage("Ten Element Card Specimen",canvas.transform,null);Stretch(board.rectTransform);board.color=new Color(.02f,.04f,.09f);
            var catalog=Catalog();
            var cards=new MonsterCardPanel[10];
            for(int i=0;i<10;i++)
            {
                var card=MonsterCardPanelBuilder.Instantiate(board.transform,Elements.DisplayName(Elements.All[i]));
                cards[i]=card;
                card.ShowStarter(catalog.First(m=>m.Element==Elements.All[i]),false);
            }
            RenderPreview(canvas,canvas.worldCamera,2400,1400,Path.Combine(output,"ten-elements.png"),()=>
            {
                var size=((RectTransform)canvas.transform).rect.size;
                float width=Mathf.Min((size.x-160)/5,(size.y-100)/2*.8f),height=width*1.25f;
                float start=(size.x-(width*5+24*4))*.5f;
                for(int i=0;i<cards.Length;i++)
                {
                    PortraitResponsiveLayout.Place((RectTransform)cards[i].transform,start+width*.5f+(i%5)*(width+24),size.y*.5f+(i<5?1:-1)*(height*.5f+14),width,height);
                    cards[i].FitPortrait();
                }
            });
        }
        private static void Set(SerializedObject f,string n,Object v)=>MonsterCardPanelBuilder.Set(f,n,v);
        private static void Array<T>(SerializedObject f,string n,T[] values)where T:Object
        {var p=f.FindProperty(n);p.arraySize=values.Length;for(int i=0;i<values.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=values[i];}
    }
}
