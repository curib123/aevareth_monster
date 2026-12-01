using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object=UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicit four-scene UI upgrade; refuses the main Editor and every unsaved scene.</summary>
    public static class CommerceSceneBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private static readonly string[] Scenes={"Home/Home","World Map/World Map","Battle/Battle","Starter Selection/Starter Selection"};
        private static readonly string[] Elements={"01-land","02-water","03-fire","04-air","05-electric","06-ice","07-light","08-dark","09-poison","10-psychic","11-terra","12-dragonic","13-mythic","14-metal","15-crystal","16-wood","17-glass","18-hybrid","19-tech"};
        private static readonly (int w,int h,string name)[] Sizes={(1080,1920,"portrait"),(1080,2400,"tall"),(1536,2048,"tablet"),(1920,1080,"wide")};
        private static string _output;
        public static void BuildAndRender()
        {
            Guard();var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var theme=BuildTheme();var catalog=CommerceCatalog.Load();if(catalog==null)throw new InvalidOperationException("Run the root-owned commerce catalog builder before UI authoring.");
                foreach(var path in Scenes)
                {
                    var scene=EditorSceneManager.OpenScene(Root+"/Scenes/"+path+".unity");var canvas=Canvas();
                    theme=CommerceUiTheme.Load();catalog=CommerceCatalog.Load();
                    if(path.StartsWith("Home")||path.StartsWith("World Map"))UpgradeHost(canvas,theme,catalog);
                    else if(path.StartsWith("Battle"))UpgradeBattle(canvas,theme,catalog);
                    else UpgradeStarter(canvas);
                    EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();RenderApprovedScreens(theme,catalog);
                Debug.Log("Commerce UI: Home, World Map, Battle and Starter upgraded; ten native screen states captured in four host shapes.");
            }
            finally{RestoreScenes(previous);}
        }
        public static void CaptureApprovedScreens()
        {Guard();var previous=EditorSceneManager.GetSceneManagerSetup();try{RenderApprovedScreens(CommerceUiTheme.Load(),CommerceCatalog.Load());}finally{RestoreScenes(previous);}}
        /// <summary>Capture the current authored commerce UI without modifying scenes or production saves.</summary>
        public static void CaptureCurrentCommerceScreens()
        {
            string output=PrepareCapture();
            string fixture=Path.Combine(output,"commerce-preview-world.json");
            File.WriteAllText(fixture,"{\"version\":15,\"coins\":100000,\"crystals\":100000,\"currentMapId\":\"verdant-reach\",\"activeMonsterId\":\"leafkit\",\"seenMonsterIds\":[\"aquafin\"],\"completedNodes\":[\"verdant-reach/guardian\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":10}]}");
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");
                var canvas=Canvas();var host=canvas.GetComponent<CommerceHost>();var home=canvas.GetComponent<HomeScreen>();
                var monsters=ReadArray<MonsterDefinition>(home,"_monsterCatalog");var catalog=CommerceCatalog.Load();
                if(host==null||catalog==null||canvas.worldCamera==null)throw new InvalidOperationException("The authored commerce host, catalog, or camera is missing.");
                var session=new WorldSession(fixture);
                foreach(var item in catalog.Items)
                    if(item!=null&&!session.TryPurchaseItem(catalog,item.Id,item.Id==ItemIds.VitalDraught?5:2,"preview-"+item.Id))
                        throw new InvalidOperationException("Could not seed preview item "+item.Id+": "+session.LastError);
                var profile=new JourneyProfile("wanderer","leafkit","Aelia",21,JourneyOnboardingStage.Complete);
                var heal=catalog.Items.First(item=>item!=null&&item.Effect==ItemEffect.Heal);
                var prism=catalog.PrismFor(MapElement.Grass);
                var monster=monsters.First(item=>item!=null&&item.Id=="aquafin");
                if(prism==null)throw new InvalidOperationException("Grass prism is missing from the catalog.");
                Action<string> capture=name=>
                {
                    foreach(var size in new[]{(w:540,h:960),(w:540,h:1200),(w:660,h:880)})
                        RenderPreview(canvas,canvas.worldCamera,size.w,size.h,Path.Combine(output,name+"-"+size.w+"x"+size.h+".png"),host.ApplyLayout);
                };
                host.Preview(session,profile,0);capture("inventory-list");
                Read<Button>(host.InventoryView,"_inventorySort").onClick.Invoke();capture("inventory-quantity");
                host.InventoryView.ShowCategory(InventoryShopView.CatalogCategory.Growth);capture("inventory-category-growth");
                host.InventoryView.ShowCategory(InventoryShopView.CatalogCategory.All);
                host.InventoryView.SelectItem(heal);capture("inventory-heal");
                host.InventoryView.SelectItem(prism);capture("inventory-prism");host.Close();
                host.Preview(session,profile,1);capture("shop-items");
                host.InventoryView.ShowCategory(InventoryShopView.CatalogCategory.Capture);capture("shop-category-prisms");
                host.InventoryView.ShowCategory(InventoryShopView.CatalogCategory.All);
                host.InventoryView.SelectItem(catalog.Items.First(item=>item!=null&&item.PriceCurrency==Currency.Crystals));capture("shop-crystal-price");
                host.InventoryView.CancelSelection();
                host.InventoryView.SelectItem(prism);capture("shop-prism");
                host.InventoryView.ChangeQuantity(1);host.InventoryView.ConfirmPurchase();capture("shop-confirm");host.Close();
                host.Preview(session,profile,2);capture("shop-monsters");
                host.InventoryView.SelectMonster(monster);capture("shop-monster-detail");host.Close();
                host.Preview(session,profile,5);capture("draw-selection");host.Close();
                host.Preview(session,profile,3);capture("identity");host.Close();
                host.Preview(session,profile,4);capture("settings");
                var help=host.GetComponentsInChildren<Button>(true).Single(button=>button.name=="How to Play"&&button.gameObject.activeInHierarchy);
                help.onClick.Invoke();capture("settings-help");host.Close();
            }
            finally{RestoreScenes(previous);}
        }
        /// <summary>Captures the Inventory's companion list for growth food and the training seed. Companions at different stages show that each row follows its current form.</summary>
        public static void CaptureCompanionItemTargets()
        {
            string output=PrepareCapture();
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");
                var canvas=Canvas();var host=canvas.GetComponent<CommerceHost>();var catalog=CommerceCatalog.Load();
                if(host==null||catalog==null||canvas.worldCamera==null)throw new InvalidOperationException("The authored commerce host, catalog, or camera is missing.");
                int Experience(int level)=>MonsterGrowth.ExperienceForLevel(level);
                string fixture=Path.Combine(output,"companion-items-world.json");
                File.WriteAllText(fixture,"{\"version\":"+WorldSession.CurrentSaveVersion+",\"inventory\":[{\"itemId\":\""+ItemIds.GrowthBerry+"\",\"count\":3},{\"itemId\":\""+ItemIds.TrainingResetSeed+"\",\"count\":1}],"+
                    "\"capturedMonsterIds\":[\"aquafin\",\"anviljack\",\"flampio\",\"barkhart\"],\"monsterExperience\":["+
                    "{\"monsterId\":\"leafkit\",\"experience\":"+(Experience(GameBalance.Current.EvolutionTwo)-1)+"},{\"monsterId\":\"aquafin\",\"experience\":"+Experience(30)+"},"+
                    "{\"monsterId\":\"anviljack\",\"experience\":"+Experience(55)+"},{\"monsterId\":\"flampio\",\"experience\":"+MonsterGrowth.MaxExperience+"},"+
                    "{\"monsterId\":\"barkhart\",\"experience\":"+Experience(3)+"}],\"statAllocations\":[{\"monsterId\":\"aquafin\",\"offence\":4,\"hp\":2}]}");
                var session=new WorldSession(fixture);
                var profile=new JourneyProfile("wanderer","leafkit","Aelia",21,JourneyOnboardingStage.Complete);
                Action<string> capture=name=>
                {
                    foreach(var size in new[]{(w:540,h:960),(w:540,h:1200),(w:660,h:880)})
                        RenderPreview(canvas,canvas.worldCamera,size.w,size.h,Path.Combine(output,name+"-"+size.w+"x"+size.h+".png"),host.ApplyLayout);
                };
                host.Preview(session,profile,0);
                var inventory=host.InventoryView;var open=Read<Button>(inventory,"_monsterItemOpen");
                inventory.SelectItem(catalog.FindItem(ItemIds.GrowthBerry));open.onClick.Invoke();capture("companion-growth");
                host.GetComponentsInChildren<Button>(true).First(button=>button.name=="Inventory Item Target leafkit").onClick.Invoke();capture("companion-growth-selected");
                host.Close();
                host.Preview(session,profile,0);
                inventory.SelectItem(catalog.FindItem(ItemIds.TrainingResetSeed));open.onClick.Invoke();capture("companion-reset");
                host.Close();
            }
            finally{RestoreScenes(previous);}
        }
        private static string PrepareCapture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string token=Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrWhiteSpace(token)||!token.All(c=>(c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||c=='-'||c=='_')||string.IsNullOrWhiteSpace(output))
                throw new InvalidOperationException("Set a safe AEVARETH_TEST_SESSION and a preview output directory.");
            output=Path.GetFullPath(output);
            string assets=Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if((output.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar).StartsWith(assets,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Preview output must be outside Assets.");
            if(Directory.Exists(output)&&Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Use an empty preview output directory.");
            Directory.CreateDirectory(output);
            return output;
        }
        private static void Guard()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/Users/studi/aevareth-sigil-validation"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Commerce authoring requires C:/Users/studi/aevareth-sigil-validation and its disposable validation save identity.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++){var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Preserve every modified loaded scene before authoring.");}
            _output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");if(string.IsNullOrWhiteSpace(_output))throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");_output=Path.GetFullPath(_output);
            if((_output+Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Capture evidence must remain outside Assets.");Directory.CreateDirectory(_output);
        }
        private static CommerceUiTheme BuildTheme()
        {
            EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");
            const string path=Root+"/Resources/Aevareth/UI/CommerceUiTheme.asset";var theme=AssetDatabase.LoadAssetAtPath<CommerceUiTheme>(path);
            if(theme==null){theme=ScriptableObject.CreateInstance<CommerceUiTheme>();AssetDatabase.CreateAsset(theme,path);}
            theme.Heading=GildedArtBuilder.Heading;theme.Body=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");theme.Paper=GildedArtBuilder.Sprite("Paper");theme.Border=GildedArtBuilder.Sprite("PanelBorder");theme.Primary=GildedArtBuilder.Sprite("CleanButton");theme.Terrace=GildedArtBuilder.Sprite("Terrace");
            theme.Coin=GildedArtBuilder.Sprite("CoinIcon");theme.Bag=GildedArtBuilder.Sprite("BagIcon");theme.Gear=GildedArtBuilder.Sprite("SettingsIcon");theme.Circle=AdventureUiBuilder.Circle;theme.Dock=new[]{AevarethUiRuntime.ResolveTheme().FindSprite("nav_home"),AevarethUiRuntime.ResolveTheme().FindSprite("nav_map"),AevarethUiRuntime.ResolveTheme().FindSprite("nav_codex")};
            theme.Elements=Elements.Select(name=>AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/UI/Commerce/ElementBackgrounds/"+name+".png")).ToArray();
            if(theme.Elements.Any(sprite=>sprite==null))throw new InvalidOperationException("Import all approved elemental backgrounds as independent sprites before authoring.");
            var codex=Canvas().GetComponentInChildren<MonsterCodexView>(true);theme.MonsterSprites=ReadArray<Sprite>(codex,"_sprites");var bounds=new SerializedObject(codex).FindProperty("_visibleRects");theme.MonsterVisibleRects=Enumerable.Range(0,bounds.arraySize).Select(i=>bounds.GetArrayElementAtIndex(i).rectValue).ToArray();
            var home=Canvas().GetComponent<HomeScreen>();theme.Wanderer=Read<Sprite>(home,"_wandererSprite");theme.Wayfarer=Read<Sprite>(home,"_wayfarerSprite");EditorUtility.SetDirty(theme);AssetDatabase.SaveAssets();return theme;
        }
        private static void UpgradeHost(Canvas canvas,CommerceUiTheme theme,CommerceCatalog catalog)
        {
            var home=canvas.GetComponent<HomeScreen>();var world=canvas.GetComponent<WorldMapScreen>();var owner=(Object)home??world;
            var host=canvas.GetComponent<CommerceHost>()??canvas.gameObject.AddComponent<CommerceHost>();Set(host,"_home",home);Set(host,"_worldMap",world);Set(host,"_theme",theme);Set(host,"_catalog",catalog);
            var monsters=ReadArray<MonsterDefinition>(owner,"_monsterCatalog");var maps=world!=null?ReadArray<MapDefinition>(world,"_maps"):AssetDatabase.FindAssets("t:MapDefinition",new[]{Root+"/Data"}).Select(guid=>AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).Where(map=>map!=null).ToArray();
            Array(host,"_monsters",monsters);Array(host,"_maps",maps);Set(owner,"_commerceHost",host);
            CommerceShellBuilder.Author(host);
            if(home!=null)Set(home,"_editPartyButton",null);
            foreach(var training in canvas.GetComponentsInChildren<CompanionTrainingView>(true))UpgradeTraining(canvas,training,host,home,world);
            foreach(var header in canvas.GetComponentsInChildren<CelestialHeader>(true))WireHeader(header,host,world);
            CelestialChromeBuilder.AuthorSceneJournal(canvas);
            foreach(var codex in canvas.GetComponentsInChildren<MonsterCodexView>(true))
            {
                foreach(var panel in codex.LibraryRoot.GetComponentsInChildren<MonsterCardPanel>(true))Flag(panel,"_commerceCodexGrid",true);
                foreach(var name in new[]{"_close","_search","_clear","_filterToggle","_element","_discovery","_filterPanel"}){var obj=Read<Object>(codex,name);if(obj is Component c)c.gameObject.SetActive(false);else if(obj is GameObject g)g.SetActive(false);}
                codex.ApplyLayout();
            }
        }
        private static void UpgradeTraining(Canvas canvas,CompanionTrainingView view,CommerceHost host,HomeScreen home,WorldMapScreen world)
        {
            Flag(view,"_commercePresentation",true);var panel=Read<RectTransform>(view,"_panel");
            foreach(var child in panel.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Commerce Training Header"||t.name=="Commerce Training Dock").ToArray())if(child!=null)Object.DestroyImmediate(child.gameObject);
            var header=CelestialChromeBuilder.BuildHeader(panel,home,null,null,null,null,true,out _,out _);header.name="Commerce Training Header";GildedChromeBuilder.Header(header);Set(view,"_commerceHeader",header.transform);
            var dock=CreateRect("Commerce Training Dock",panel);var navigation=dock.gameObject.AddComponent<CelestialNavigation>();
            var buttons=new Button[3];for(int i=0;i<3;i++)buttons[i]=CreateImage("Training Destination "+i,dock,null).gameObject.AddComponent<Button>();
            Array(navigation,"_buttons",buttons);Set(navigation,"_home",home);Set(navigation,"_worldMap",world);Set(navigation,"_training",view);
            var codex=home!=null?Read<MonsterCodexView>(home,"_codexView"):Read<MonsterCodexView>(world,"_gildedCodex");Set(navigation,"_codex",codex);
            var collection=home!=null?home.CollectionView:Read<CompanionCollectionView>(world,"_collectionView");Set(navigation,"_collection",collection);Flag(navigation,"_ownsActions",true);GildedChromeBuilder.Dock(navigation,0,world);Set(view,"_commerceDock",dock);view.AuthorCommercePresentation();
        }
        private static void WireHeader(CelestialHeader header,CommerceHost host,WorldMapScreen world)
        {
            Set(header,"_commerceHost",host);Set(header,"_wayfarerAvatar",CommerceUiTheme.Load()?.Wayfarer);var avatar=Read<Button>(header,"_avatarButton");var gear=Read<Button>(header,"_settingsButton");var bag=header.GetComponentsInChildren<Button>(true).Single(button=>button.name.EndsWith("Celestial Inventory Bag",StringComparison.Ordinal));
            Set(header,"_bagButton",bag);
            Flag(header,"_ownsSettingsAction",true);
            foreach(var button in new[]{avatar,gear,bag})for(int i=button.onClick.GetPersistentEventCount()-1;i>=0;i--)UnityEditor.Events.UnityEventTools.RemovePersistentListener(button.onClick,i);
            var crystal=Read<Text>(header,"_crystalBalance");if(crystal!=null)CommerceUi.Region((RectTransform)crystal.transform.parent,.47f,.20f,.65f,.82f);
            var coins=Read<Text>(header,"_coinBalance");if(coins!=null)CommerceUi.Region((RectTransform)coins.transform.parent,.25f,.20f,.43f,.82f);
            if(world!=null)
            {
                var selector=header.GetComponentInParent<WorldSelectionView>();if(selector!=null)Set(selector,"_gildedBagButton",bag);
            }
            header.RefreshBalances();
        }
        private static void UpgradeBattle(Canvas canvas,CommerceUiTheme theme,CommerceCatalog catalog)
        {
            var owner=canvas.GetComponent<BattleScreen>();var content=(RectTransform)canvas.transform.Find("Portrait Content");var old=content.Find("BattleItemsButton");if(old!=null)Object.DestroyImmediate(old.gameObject);
            var button=CommerceUi.Button("BattleItemsButton",content,"Items",theme,.35f,.04f,.65f,.12f,null,true,32);
            Set(owner,"_itemButton",button);Set(canvas.GetComponentInChildren<BattleSkillPanel>(true),"_itemButton",button);var view=canvas.GetComponent<BattleItemView>()??canvas.gameObject.AddComponent<BattleItemView>();Set(view,"_owner",owner);Set(view,"_launcher",button);Set(view,"_content",content);Set(view,"_theme",theme);Set(view,"_catalog",catalog);view.Author();
            canvas.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();
        }
        private static void UpgradeStarter(Canvas canvas)
        {
            var screen=canvas.GetComponent<ChoiceSelectionScreen>();var back=Read<Button>(screen,"_backButton");if(back!=null)back.gameObject.SetActive(false);
            foreach(var nav in canvas.GetComponentsInChildren<Selectable>(true)){var n=nav.navigation;if(n.selectOnUp==back)n.selectOnUp=null;if(n.selectOnDown==back)n.selectOnDown=null;if(n.selectOnLeft==back)n.selectOnLeft=null;if(n.selectOnRight==back)n.selectOnRight=null;nav.navigation=n;}
        }
        private static Canvas Canvas()=>UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Canvas>()).First(canvas=>canvas.isRootCanvas);
        private static T Read<T>(Object target,string name) where T:Object => target!=null?(T)new SerializedObject(target).FindProperty(name).objectReferenceValue:null;
        private static T[] ReadArray<T>(Object target,string name) where T:Object {var p=new SerializedObject(target).FindProperty(name);return Enumerable.Range(0,p.arraySize).Select(i=>(T)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();}
        private static void Set(Object target,string name,Object value){var s=new SerializedObject(target);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        private static void Flag(Object target,string name,bool value){var s=new SerializedObject(target);s.FindProperty(name).boolValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        private static void Array<T>(Object target,string name,T[] values)where T:Object{var s=new SerializedObject(target);SanctuaryUi.Array(s,name,values);s.ApplyModifiedPropertiesWithoutUndo();}
        private static void Render(Canvas canvas,string prefix,Action layout)
        {foreach(var size in Sizes)RenderPreview(canvas,canvas.worldCamera,size.w,size.h,Path.Combine(_output,prefix+"-"+size.name+".png"),layout);}
        private static void RenderApprovedScreens(CommerceUiTheme theme,CommerceCatalog catalog)
        {
            EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");var canvas=Canvas();var host=canvas.GetComponent<CommerceHost>();var home=canvas.GetComponent<HomeScreen>();var monsters=ReadArray<MonsterDefinition>(home,"_monsterCatalog");var maps=ReadArray<MapDefinition>(host,"_maps");
            theme=CommerceUiTheme.Load();catalog=CommerceCatalog.Load();
            if(theme==null||catalog==null)throw new InvalidOperationException("Author the commerce resources before captures.");
            string fixtureFolder=Path.Combine(Path.GetTempPath(),"AevarethCommercePreview",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixtureFolder);
            string fixture=Path.Combine(fixtureFolder,"world.json");File.WriteAllText(fixture,"{\"version\":11,\"coins\":1000,\"currentMapId\":\"verdant-reach\",\"activeMonsterId\":\"leafkit\",\"seenMonsterIds\":[\"aquafin\"],\"completedNodes\":[\"verdant-reach/guardian\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":10}]}");
            var session=new WorldSession(fixture);if(!session.InitializeCompanionSkills("leafkit",monsters))throw new InvalidOperationException("Preview skill seed: "+session.LastError);
            foreach(var item in catalog.Items)
            {
                bool purchased=false;
                // Windows indexing can briefly hold the authoring fixture; retry the same idempotent receipt.
                for(int attempt=0;attempt<3&&!purchased;attempt++){if(attempt>0)System.Threading.Thread.Sleep(100);purchased=session.TryPurchaseItem(catalog,item.Id,item.Effect==ItemEffect.Heal?3:item.Effect==ItemEffect.Capture?2:1,"preview-"+item.Id);}
                if(!purchased)throw new InvalidOperationException("Preview item "+item.Id+": "+session.LastError+" (fixture "+fixture+")");
            }
            File.Copy(fixture,Path.Combine(_output,"commerce-preview-world.json"),true);
            var profile=new JourneyProfile("wanderer","leafkit","Aelia",21,JourneyOnboardingStage.Complete);
            for(int page=0;page<3;page++)
            {
                host.Preview(session,profile,page);if(page<2)host.InventoryView.SelectItem(catalog.Items.First());else host.InventoryView.SelectMonster(monsters.First(m=>m.Id=="aquafin"));
                Render(canvas,new[]{"01-inventory","02-shop-items","03-shop-monsters"}[page],host.ApplyLayout);host.Close();
            }
            host.Preview(session,profile,3);Render(canvas,"05-avatar-identity",host.ApplyLayout);host.Close();
            host.Preview(session,profile,4);Render(canvas,"08-settings",host.ApplyLayout);host.Close();
            var codex=Read<MonsterCodexView>(home,"_codexView");
            if(!codex.OpenDetail(session,"leafkit","leafkit",null))throw new InvalidOperationException("The monster details preview is unavailable.");
            typeof(MonsterCodexView).GetMethod("ShowMonsterTab",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(codex,new object[]{2});Render(canvas,"06-monster-growth",codex.ApplyLayout);
            codex.SetTab(true);Render(canvas,"07-monster-skills",codex.ApplyLayout);codex.Close();
            codex.Open(session,"leafkit",null);Render(canvas,"10-codex",codex.ApplyLayout);codex.Close();
            EditorSceneManager.OpenScene(Root+"/Scenes/Starter Selection/Starter Selection.unity");canvas=Canvas();Render(canvas,"09-starter-selection",canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout);
            EditorSceneManager.OpenScene(Root+"/Scenes/Battle/Battle.unity");canvas=Canvas();catalog=CommerceCatalog.Load();var player=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"/Data/Adventure/Monsters/flampio.asset");var enemy=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"/Data/Adventure/Monsters/leafkit.asset");var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"/Data/Adventure/Maps/verdant-reach.asset");
            canvas.GetComponent<BattleScreen>().PreviewBattle(map,enemy,player,false);var battle=new BattleState(player,enemy,false,0);var items=canvas.GetComponent<BattleItemView>();items.Preview(session,battle);items.Select(catalog.Items.Last());Render(canvas,"04-battle-items",()=>{canvas.GetComponent<PortraitFrame>()?.ApplyLayout();canvas.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();});items.Close();
        }
    }
}
