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
    /// <summary>Focused, explicit UI authoring. Never imports automatically or touches the main project/save identity.</summary>
    public static class RealmAdventureSceneBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private static readonly string[] Scenes={"Home/Home","World Map/World Map","Battle/Battle","Starter Selection/Starter Selection"};
        private static readonly (int w,int h,string name)[] Sizes={(360,640,"phone"),(1080,1920,"portrait"),(1080,2400,"tall"),(1536,2048,"tablet"),(1920,1080,"wide")};
        private static string _output;
        [MenuItem("Tools/Aevareth/Project/Use Catalog Prism Art in Camp")]
        public static void UseCatalogPrismArtInCamp()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if(PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Close the open Prefab Mode stage before updating the camp prefab.");
            const string path=Root+"/Prefabs/UI/AdventureCampSheet.prefab";
            var catalog=CommerceCatalog.Load();
            if(catalog==null||!catalog.IsValid||AssetDatabase.LoadAssetAtPath<GameObject>(path)==null)
                throw new InvalidOperationException("The existing commerce catalog and camp prefab are required.");
            var prisms=catalog.Items.Where(item=>item!=null&&item.IsPrism).ToArray();
            if(prisms.Length!=Elements.All.Count||prisms.Any(item=>item.Icon==null))
                throw new InvalidOperationException("Each canonical Prism items needs its existing sprite.");
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var buttons=root.GetComponentsInChildren<Button>(true);
                var rows=prisms.Select(item=>new { item, button=buttons.SingleOrDefault(button=>button.name=="Resupply_"+item.Id) }).ToArray();
                if(rows.Any(row=>row.button==null||row.button.GetComponentsInChildren<PrismIconGraphic>(true).Length!=1))
                    throw new InvalidOperationException("The authored camp Prism rows are incomplete.");
                int present=rows.Count(row=>row.button.transform.Find("Resupply Prism Artwork")!=null);
                if(present!=0&&present!=rows.Length)throw new InvalidOperationException("The camp Prism artwork is only partially authored.");
                if(present==rows.Length)
                {
                    if(rows.Any(row=>row.button.transform.Find("Resupply Prism Artwork").GetComponent<Image>()?.sprite!=row.item.Icon ||
                                     row.button.GetComponentInChildren<PrismIconGraphic>(true).gameObject.activeSelf))
                        throw new InvalidOperationException("The existing camp Prism artwork has inconsistent bindings.");
                    return;
                }
                foreach(var row in rows)
                {
                    row.button.GetComponentInChildren<PrismIconGraphic>(true).gameObject.SetActive(false);
                    CommerceUi.Art("Resupply Prism Artwork",row.button.transform,row.item.Icon,.02f,.10f,.33f,.95f);
                }
                if(PrefabUtility.SaveAsPrefabAsset(root,path)==null)throw new InvalidOperationException("Could not save the camp prefab.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [MenuItem("Tools/Aevareth/Remove Home Manual Rest (Validation Only)")]
        public static void RemoveHomeManualRest()
        {
            CommerceShellBuilder.Guard();
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");
                var host=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<RealmAdventureHost>(true)).Single();
                foreach(var button in ReadArray<Button>(host,"_restButtons"))if(button!=null)Object.DestroyImmediate(button.gameObject);
                Array(host,"_restButtons",System.Array.Empty<Button>());
                var hub=host.GetComponent<HomeHubScreen>();Array(hub,"_chrome",ReadArray<Button>(hub,"_chrome").Where(button=>button!=null).ToArray());
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            finally{if(setup.Any(item=>item.isLoaded&&item.isActive))EditorSceneManager.RestoreSceneManagerSetup(setup);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }
        public static void BuildAndRender()
        {
            Guard();var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if(RealmAdventureCatalog.Load()==null||CommerceCatalog.Load()==null)throw new InvalidOperationException("Author the realm and Prism resources before refreshing UI.");
                var mapPaths=AssetDatabase.FindAssets("t:MapDefinition",new[]{Root+"/Data"}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
                foreach(var path in Scenes)
                {
                    var scene=EditorSceneManager.OpenScene(Root+"/Scenes/"+path+".unity");var canvas=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>()).First(c=>c.isRootCanvas);
                    // Resolve definitions after replacing the scene; stack-only asset references can unload.
                    var maps=mapPaths.Select(AssetDatabase.LoadAssetAtPath<MapDefinition>).Where(m=>m!=null).ToArray();
                    if(path.StartsWith("Starter"))UpgradeStarter(canvas);
                    else if(path.StartsWith("Battle"))UpgradeBattle(canvas);
                    else UpgradeAdventureHost(canvas,maps);
                    foreach(var panel in canvas.GetComponentsInChildren<SkillCardPanel>(true))panel.EnsureVisuals();
                    EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                    if(path.StartsWith("Battle"))
                    {
                        var map=maps.First(m=>m.Id=="verdant-reach");var screen=canvas.GetComponent<BattleScreen>();screen.PreviewBattle(map,map.EncounterPool[1],map.EncounterPool[0],true);
                        Render(canvas,"realm-battle",()=>canvas.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout());
                        string fixture=Path.Combine(_output,"prism-preview-world.json");File.WriteAllText(fixture,"{\"version\":12,\"coins\":10000}");
                        var session=new WorldSession(fixture);var commerce=CommerceCatalog.Load();foreach(var item in commerce.Items)if(item.IsPrism)session.TryPurchaseItem(commerce,item.Id,1,"preview-"+item.Id);
                        var drawer=canvas.GetComponent<BattleItemView>();drawer.PreviewPrisms(session,screen.State);drawer.Select(commerce.PrismFor(MapElement.Grass));
                        Render(canvas,"realm-prisms",()=>canvas.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout());drawer.Close();
                    }
                    else Render(canvas,"realm-"+path.Split('/')[0].Replace(" ","-").ToLowerInvariant(),()=>
                    {if(canvas.TryGetComponent<ChoiceSelectionLayout>(out var choice))choice.ApplyLayout();else if(canvas.TryGetComponent<HomeHubScreen>(out var home))home.ApplyLayout();});
                }
                const string prefab=Root+"/Prefabs/UI/Components/AevarethCelestialSkillCard.prefab";
                var contents=PrefabUtility.LoadPrefabContents(prefab);try{contents.GetComponent<SkillCardPanel>().EnsureVisuals();PrefabUtility.SaveAsPrefabAsset(contents,prefab);}finally{PrefabUtility.UnloadPrefabContents(contents);}
                Debug.Log("Realm UI authoring complete: circular skills, native 2x2 battle, ten scrollable Prisms, horizontal starters and real adventure sheets.");
            }
            finally{RestoreScenes(previous);}
        }
        private static void Guard()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/Users/studi/aevareth-sigil-validation"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")throw new InvalidOperationException("Realm UI authoring requires the disposable validation project and save identity.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++){var s=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(s.isLoaded&&s.isDirty&&s.rootCount>0)throw new InvalidOperationException("Preserve all modified loaded scenes before authoring.");}
            _output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");if(string.IsNullOrWhiteSpace(_output))throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");_output=Path.GetFullPath(_output);
            if((_output+Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Keep renders outside Assets.");Directory.CreateDirectory(_output);
        }
        private static void UpgradeBattle(Canvas canvas)
        {
            foreach(var card in canvas.GetComponentsInChildren<BattleSkillCardView>(true))SkillCardPanel.Attach(card.GetComponent<Button>());
            canvas.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();
        }
        private static void UpgradeAdventureHost(Canvas canvas,MapDefinition[] maps)
        {
            var host=canvas.GetComponent<RealmAdventureHost>()??canvas.gameObject.AddComponent<RealmAdventureHost>();
            var home=canvas.GetComponent<HomeScreen>();var world=canvas.GetComponent<WorldMapScreen>();
            Set(host,"_home",home);Set(host,"_worldMap",world);Array(host,"_maps",maps);Array(host,"_monsters",ReadArray<MonsterDefinition>(home!=null?(Object)home:world,"_monsterCatalog"));
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Resources/Aevareth/UI/StoryDialogue.prefab")!=null)StoryDialogueBuilder.AuthorScene(host);
            var theme=CommerceUiTheme.Load();
            if(home!=null)
            {
                var hub=canvas.GetComponent<HomeHubScreen>();var quest=Read<RectTransform>(hub,"_quest");quest.name="Realm Journal Button";
                var journal=quest.GetComponent<Button>()??quest.gameObject.AddComponent<Button>();journal.targetGraphic=quest.GetComponent<Image>();journal.targetGraphic.raycastTarget=true;
                Remove(quest,"Realm Journal Caption");CommerceUi.Text("Realm Journal Caption",quest,"Journal",theme,.05f,.70f,.43f,.98f,23,true);
                var title=Read<Text>(hub,"_gildedQuestTitle");if(title!=null)CommerceUi.Region(title.rectTransform,.05f,.12f,.43f,.70f);
                var plate=Read<RectTransform>(hub,"_nameplate");Remove(plate,"Realm Rest Button");var condition=Read<Text>(hub,"_gildedCondition");if(condition!=null)condition.gameObject.SetActive(false);var background=Read<Image>(hub,"_gildedConditionBackground");if(background!=null)background.gameObject.SetActive(false);
                // Keep the small-phone action at least 44 physical pixels high and clear of every companion name.
                var companionName=Read<Text>(home,"_starterName");if(companionName!=null)CommerceUi.Region(companionName.rectTransform,.06f,.51f,.69f,.94f);
                Array(host,"_journalButtons",new[]{journal});Array(host,"_restButtons",System.Array.Empty<Button>());Set(host,"_navigationAnchor",Read<Button>(home,"_exploreButton"));
                Array(hub,"_chrome",ReadArray<Button>(hub,"_chrome").Where(b=>b!=null).Concat(new[]{journal}).Distinct().ToArray());
            }
            else
            {
                var atlas=Read<WorldSelectionView>(world,"_worldSelection");var controls=Read<CanvasGroup>(atlas,"_controls");Remove(controls.transform,"Realm Journal Button");
                Set(atlas,"_realmJournalButton",null);Array(host,"_journalButtons",new Button[0]);Array(host,"_restButtons",new Button[0]);
                atlas.ApplyLayout();
            }
            CelestialChromeBuilder.AuthorSceneJournal(canvas);
        }
        private static void UpgradeStarter(Canvas canvas)
        {
            var owner=canvas.GetComponent<ChoiceSelectionScreen>();var layout=canvas.GetComponent<ChoiceSelectionLayout>();var safe=Read<RectTransform>(layout,"_safeArea");
            var cards=ReadArray<RectTransform>(layout,"_cards");var monsters=ReadArray<MonsterDefinition>(owner,"_choiceMonsters");
            // Move cards before replacing the owned viewport so repeated authoring preserves every card reference.
            foreach(var card in cards)card.SetParent(safe,false);
            Remove(safe,"Realm Starter Carousel");Remove(safe,"Realm Starter Swipe Hint");
            var viewport=CommerceUi.Rect("Realm Starter Carousel",safe);var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.horizontal=true;scroll.vertical=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.inertia=false;
            var content=CommerceUi.Rect("Horizontal Starter Cards",viewport);scroll.content=content;
            foreach(var card in cards)card.SetParent(content,false);
            var carousel=viewport.gameObject.AddComponent<CompanionCarousel>();Set(carousel,"_scrollRect",scroll);Set(carousel,"_selectionScreen",owner);Array(carousel,"_cards",cards);Array(carousel,"_portraits",new RectTransform[0]);carousel.AuthorNavigationHints();
            var first = monsters.FirstOrDefault();
            string hintText = $"Swipe or use ← → to choose · 1 / {cards.Length}";
            if (first != null) hintText += $"\n{first.GetFormName(1)} · {Elements.DisplayName(first.Element)} selected";
            var hint=CommerceUi.Text("Realm Starter Swipe Hint",safe,hintText,CommerceUiTheme.Load(),0,0,1,1,28);
            Set(owner,"_companionCarousel",carousel);Set(owner,"_carouselHint",hint);Set(layout,"_carouselViewport",viewport);Set(layout,"_carouselContent",content);Set(layout,"_swipeHint",hint.rectTransform);
            var gilded=Read<GildedLayout>(layout,"_gildedLayout");var fields=new SerializedObject(gilded);var targets=fields.FindProperty("_targets");var placements=fields.FindProperty("_placements");
            for(int i=targets.arraySize-1;i>=0;i--)if(cards.Contains(targets.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform)){targets.DeleteArrayElementAtIndex(i);if(targets.arraySize>placements.arraySize-1)targets.DeleteArrayElementAtIndex(i);placements.DeleteArrayElementAtIndex(i);}
            fields.ApplyModifiedPropertiesWithoutUndo();AppendPlacement(gilded,viewport,new Rect(0,420,941,820));AppendPlacement(gilded,hint.rectTransform,new Rect(45,1255,851,92));
            var confirm=Read<Button>(owner,"_confirmButton");var back=Read<Button>(owner,"_backButton");if(back!=null)back.gameObject.SetActive(false);
            for(int i=0;i<cards.Length;i++)
            {
                var card=cards[i].GetComponent<MonsterCardPanel>();SetBool(card,"_starterCarouselCard",true);if(i<monsters.Length){card.Show(monsters[i],1,true,i==0);card.HideHealth();}
                var focus=cards[i].GetComponent<StarterCarouselCard>()??cards[i].gameObject.AddComponent<StarterCarouselCard>();Set(focus,"_owner",owner);var focusFields=new SerializedObject(focus);focusFields.FindProperty("_index").intValue=i;focusFields.ApplyModifiedPropertiesWithoutUndo();
                var button=card.Button;button.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=i>0?cards[i-1].GetComponent<Button>():null,selectOnRight=i+1<cards.Length?cards[i+1].GetComponent<Button>():null,selectOnDown=confirm};
            }
            var nav=confirm.navigation;nav.mode=Navigation.Mode.Explicit;nav.selectOnUp=cards[0].GetComponent<Button>();nav.selectOnLeft=nav.selectOnRight=nav.selectOnDown=null;confirm.navigation=nav;
            layout.ApplyLayout();carousel.FocusChoice(0,true);
        }
        private static void AppendPlacement(GildedLayout layout,RectTransform target,Rect placement)
        {
            if(layout==null)return;var so=new SerializedObject(layout);var ts=so.FindProperty("_targets");var ps=so.FindProperty("_placements");int index=-1;
            for(int i=ts.arraySize-1;i>=0;i--)if(ts.GetArrayElementAtIndex(i).objectReferenceValue==null){ts.DeleteArrayElementAtIndex(i);ps.DeleteArrayElementAtIndex(i);}
            for(int i=0;i<ts.arraySize;i++)if(ts.GetArrayElementAtIndex(i).objectReferenceValue==target){index=i;break;}
            if(index<0){index=ts.arraySize;ts.arraySize++;ps.arraySize=ts.arraySize;}ts.GetArrayElementAtIndex(index).objectReferenceValue=target;ps.GetArrayElementAtIndex(index).rectValue=placement;so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Remove(Transform parent,string name){var found=parent.Find(name);if(found!=null)Object.DestroyImmediate(found.gameObject);}
        private static T Read<T>(Object target,string name)where T:Object=>(T)new SerializedObject(target).FindProperty(name).objectReferenceValue;
        private static T[] ReadArray<T>(Object target,string name)where T:Object{var p=new SerializedObject(target).FindProperty(name);return Enumerable.Range(0,p.arraySize).Select(i=>(T)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();}
        private static void Set(Object target,string name,Object value){var s=new SerializedObject(target);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        private static void SetBool(Object target,string name,bool value){var s=new SerializedObject(target);s.FindProperty(name).boolValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        private static void Array<T>(Object target,string name,T[] values)where T:Object{var s=new SerializedObject(target);var a=s.FindProperty(name);a.arraySize=values.Length;for(int i=0;i<values.Length;i++)a.GetArrayElementAtIndex(i).objectReferenceValue=values[i];s.ApplyModifiedPropertiesWithoutUndo();}
        private static void Render(Canvas canvas,string name,Action layout){foreach(var size in Sizes)RenderPreview(canvas,canvas.worldCamera,size.w,size.h,Path.Combine(_output,name+"-"+size.name+".png"),layout);}
    }
}
