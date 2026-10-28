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

namespace Aevareth.Editor
{
    public static partial class GildedSceneBuilder
    {
        private static void GameplayEnvironment()
        {
            if(PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Gameplay authoring/captures require the disposable validation identity.");
            _output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrWhiteSpace(_output))throw new InvalidOperationException("Set external AEVARETH_PREVIEW_DIR.");
            _output=Path.GetFullPath(_output);
            if((_output+Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Keep captures outside Assets.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            {var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Preserve modified scenes before explicit authoring.");}
            Directory.CreateDirectory(_output);
        }
        public static void CaptureBaseline()
        {
            GameplayEnvironment();var previous=EditorSceneManager.GetSceneManagerSetup();
            try{RenderGameplayStates();}finally{StartupSceneBuilder.RestoreScenes(previous);}
        }
        public static void EnhanceGameplayAndRender()
        {
            GameplayEnvironment();var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(Root+"/Scenes/World Map/World Map.unity");var canvas=SceneCanvas();
                foreach(var node in canvas.GetComponentsInChildren<WorldSelectionNodeView>(true))
                {
                    Set(node,"_gildedElement",node.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Gilded Realm Element"));
                    Set(node,"_gildedFace",node.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Gilded Realm Medallion"));
                    var locked=Read<GameObject>(node,"_gildedLock");if(locked!=null)AdventureUiBuilder.Place((RectTransform)locked.transform,0,0,70,70);
                }
                UpgradeExploration(canvas);UpgradeMapDialogs(canvas);EditorSceneManager.SaveScene(scene);
                scene=EditorSceneManager.OpenScene(Root+"/Scenes/Battle/Battle.unity");canvas=SceneCanvas();UpgradeBattle(canvas);EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();RenderGameplayStates();
            }
            finally{RestoreScenes(previous);}
        }
        private static void UpgradeExploration(Canvas canvas)
        {
            var owner=canvas.GetComponent<WorldMapScreen>();var field=Read<AdventureFieldView>(owner,"_fieldView");var root=(RectTransform)field.transform;
            var worlds=Read<Button>(field,"_worldButton");var codex=Read<Button>(field,"_codexButton");var action=Read<Button>(field,"_exploreButton");var home=Read<Button>(field,"_gildedHomeButton");
            foreach(var b in new[]{worlds,codex,action,home})if(b!=null)b.transform.SetParent(root,false);
            var oldNav=Read<RectTransform>(field,"_navigation");if(oldNav!=null)UnityEngine.Object.DestroyImmediate(oldNav.gameObject);
            RemoveOwned(root,"Gilded Exploration Header");
            Flag(field,"_gilded");
            var header=CelestialChromeBuilder.BuildHeader(root,null,null,null,null,null,false,out _,out _);header.name="Gilded Exploration Header";GildedChromeBuilder.Header(header);
            Set(header,"_wayfarerAvatar",Read<Sprite>(owner,"_wayfarerSprite"));
            var profile=Read<Button>(header,"_avatarButton");var settings=Read<Button>(header,"_settingsButton");
            UnityEditor.Events.UnityEventTools.AddPersistentListener(profile.onClick,owner.GoHomeFromGildedUi);UnityEditor.Events.UnityEventTools.AddPersistentListener(settings.onClick,owner.OpenGildedSettings);
            Set(field,"_gildedHeader",header.transform);Set(field,"_gildedProfileButton",profile);Set(field,"_gildedSettingsButton",settings);
            var navFace=CreateImage("Gilded Field Navigation",root,null);var nav=navFace.gameObject.AddComponent<CelestialNavigation>();
            if(home==null)home=CreateImage("FieldHomeButton",root,null).gameObject.AddComponent<Button>();
            home.onClick=new Button.ButtonClickedEvent();UnityEditor.Events.UnityEventTools.AddPersistentListener(home.onClick,owner.GoHomeFromGildedUi);
            var nf=new SerializedObject(nav);SanctuaryUi.Array(nf,"_buttons",new[]{home,worlds,codex});nf.FindProperty("_codex").objectReferenceValue=Read<MonsterCodexView>(owner,"_gildedCodex");nf.ApplyModifiedPropertiesWithoutUndo();
            GildedChromeBuilder.Dock(nav,1,owner);Flag(nav,"_ownsActions",false);
            Set(field,"_navigation",nav.transform);Set(field,"_gildedHomeButton",home);
            var journal=Read<Button>(field,"_objectiveButton");GildedArtBuilder.StyleSurface(journal.image);
            var caption=journal.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Field Objective Caption");Set(field,"_mapTitle",caption);
            GildedArtBuilder.Format(caption,23,true);SanctuaryUi.Region(caption.rectTransform,.05f,.59f,.95f,.96f);
            var objective=Read<Text>(field,"_objectiveLabel");GildedArtBuilder.Format(objective,28,true);SanctuaryUi.Region(objective.rectTransform,.05f,.04f,.95f,.60f);
            GildedArtBuilder.Primary(Read<Button>(field,"_guideButton"),"Continue");GildedArtBuilder.Primary(action,"Continue");Back(Read<Button>(field,"_returnButton"));
            var compass=Read<RectTransform>(field,"_minimapFrame");compass.GetComponent<Image>().color=GildedArtBuilder.Gold;
            var glass=Read<Image>(field,"_minimapTerrain").transform.parent as RectTransform;
            glass.anchorMin=glass.anchorMax=glass.pivot=Vector2.one*.5f;glass.anchoredPosition=Vector2.zero;glass.sizeDelta=new Vector2(98,98);
            var feedback=Read<RectTransform>(field,"_feedbackRoot");GildedArtBuilder.StyleSurface(feedback.Find("Field Feedback Backplate").GetComponent<Image>());
            var location=Read<Text>(field,"_locationTitle");GildedArtBuilder.Format(location,44,true);SanctuaryUi.Region(location.rectTransform,.04f,.60f,.96f,.98f);
            var status=Read<Text>(field,"_status");GildedArtBuilder.Format(status,42);SanctuaryUi.Region(status.rectTransform,.04f,.04f,.96f,.60f);
            foreach(var plate in field.GetComponentsInChildren<Image>(true).Where(i=>i!=null&&i.name=="Field Location Nameplate").ToArray())GildedArtBuilder.StyleSurface(plate);
            foreach(var label in ReadArray<Text>(field,"_stopLabels"))GildedArtBuilder.Format(label,22,true);
            Layout(field,root,false,(RectOf(header),new Rect(0,0,941,152)),(RectOf(journal),new Rect(25,25,891,170)),
                (RectOf(Read<Button>(field,"_returnButton")),new Rect(25,188,80,80)),(compass,new Rect(806,174,110,110)),
                (RectOf(Read<Button>(field,"_guideButton")),new Rect(160,1500,621,132)),(feedback,new Rect(25,960,891,430)),
                (RectOf(action),new Rect(180,1400,581,82)),(RectOf(nav),new Rect(0,1504,941,168)));
            AdventureFieldBuilder.ConfigureLinearField(field);
        }
        private static void UpgradeMapDialogs(Canvas canvas)
        {
            var owner=canvas.GetComponent<WorldMapScreen>();var modal=Read<GameObject>(owner,"_modalRoot");if(modal==null)return;
            foreach(var image in modal.GetComponentsInChildren<Image>(true).Where(i=>i!=null&&(i.name=="Map Modal Panel"||i.name=="Map Modal Card")).ToArray())GildedArtBuilder.StyleSurface(image);
            foreach(var text in modal.GetComponentsInChildren<Text>(true))GildedArtBuilder.Format(text,text.fontSize,text.name.Contains("Title"));
            foreach(var b in modal.GetComponentsInChildren<Button>(true))GildedArtBuilder.Primary(b,b.GetComponentInChildren<Text>(true)?.text??"Continue");
            // WorldMapLayout still owns placement; this group retains the shared Gilded skin.
            Layout(modal.transform,(RectTransform)modal.transform,false);
        }
        private static void UpgradeBattle(Canvas canvas)
        {
            var screen=canvas.GetComponent<BattleScreen>();var root=(RectTransform)canvas.transform.Find("Portrait Content");
            var style=canvas.GetComponent<GildedBattleView>();if(style==null)style=canvas.gameObject.AddComponent<GildedBattleView>();
            var message=Read<Text>(screen,"_message");message.transform.SetParent(root,false);
            RemoveOwned(root,"Gilded Enemy Readability","Gilded Player Readability","Gilded Battle Feedback");
            var enemy=GildedArtBuilder.Surface("Gilded Enemy Readability",root);var player=GildedArtBuilder.Surface("Gilded Player Readability",root);
            enemy.raycastTarget=player.raycastTarget=false;enemy.transform.SetSiblingIndex(1);player.transform.SetSiblingIndex(2);
            var feedback=GildedArtBuilder.Surface("Gilded Battle Feedback",root);feedback.raycastTarget=false;message.transform.SetParent(feedback.transform,false);
            feedback.transform.SetSiblingIndex(root.Find("Battle Result Overlay").GetSiblingIndex());
            SanctuaryUi.Region(message.rectTransform,.025f,.04f,.975f,.96f);GildedArtBuilder.Format(message,24);
            Set(style,"_content",root);Set(style,"_enemyPlate",enemy);Set(style,"_playerPlate",player);Set(style,"_feedbackPlate",feedback);
            Set(style,"_paper",GildedArtBuilder.Sprite("Paper"));Set(style,"_button",GildedArtBuilder.Sprite("CleanButton"));Set(style,"_headingFont",GildedArtBuilder.Heading);
            Set(style,"_capture",Read<Button>(screen,"_captureButton"));Set(style,"_retreat",Read<Button>(screen,"_retreatButton"));Set(style,"_message",message);
            var result=Read<GameObject>(screen,"_resultPanel");
            foreach(var image in result.GetComponentsInChildren<Image>(true).Where(i=>i!=null&&i.name=="Battle Result Card").ToArray())GildedArtBuilder.StyleSurface(image);
            foreach(var text in result.GetComponentsInChildren<Text>(true))if(text.name=="ResultTitle"||text.name=="ResultDescription")GildedArtBuilder.Format(text,text.fontSize,text.name=="ResultTitle");
            var back=Read<Button>(screen,"_returnButton");GildedArtBuilder.Primary(back,back.GetComponentInChildren<Text>(true)?.text??"Return");
            Set(style,"_return",back);Set(style,"_resultFace",result.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Battle Result Card"));
            var resultButtons=result.GetComponentsInChildren<Button>(true).Where(b=>b!=back).ToArray();
            foreach(var b in resultButtons)GildedArtBuilder.Primary(b,b.GetComponentInChildren<Text>(true)?.text??"Continue");
            var sf=new SerializedObject(style);SanctuaryUi.Array(sf,"_resultLabels",result.GetComponentsInChildren<Text>(true).Where(t=>t.GetComponentInParent<Button>(true)==null).ToArray());SanctuaryUi.Array(sf,"_resultButtons",resultButtons);sf.ApplyModifiedPropertiesWithoutUndo();
            BattleHudStyle.Apply(canvas.transform);style.Apply();
        }
        private static MapDefinition GameplayMap(string id)=>AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"/Data/Adventure/Maps/"+id+".asset");
        private static void RenderGameplayStates()
        {
            EditorSceneManager.OpenScene(Root+"/Scenes/World Map/World Map.unity");var canvas=SceneCanvas();
            var owner=canvas.GetComponent<WorldMapScreen>();var selector=Read<WorldSelectionView>(owner,"_worldSelection");
            var map=GameplayMap("verdant-reach");owner.PreviewWorldSelection(map);RenderSet(canvas,"01-adventure-unknown",selector.ApplyLayout);
            owner.PreviewWorldSelection(GameplayMap("tideglass-coast"));RenderSet(canvas,"02-adventure-locked",selector.ApplyLayout);
            var session=new WorldSession();session.SelectMap(map);
            owner.PreviewMap(map);var field=Read<AdventureFieldView>(owner,"_fieldView");field.ConfigureSession(session);
            field.Open(map,session.GetCurrentNode(map),Read<Sprite>(owner,"_wayfarerSprite"),map.EncounterPool[0]);
            RenderSet(canvas,"03-exploration",field.ApplyLayout);
            var codex=Read<MonsterCodexView>(owner,"_gildedCodex");field.gameObject.SetActive(false);codex.Open(session,"leafkit",null);
            codex.SetFilter(string.Empty,-1,CodexDiscovery.Undiscovered);RenderSet(canvas,"04-codex-unknown",codex.ApplyLayout);codex.Close();
            EditorSceneManager.OpenScene(Root+"/Scenes/Battle/Battle.unity");canvas=SceneCanvas();
            // A Single scene switch can unload assets held only on the managed stack.
            map=GameplayMap("verdant-reach");
            var battle=canvas.GetComponent<BattleScreen>();var player=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"/Data/Adventure/Monsters/flampio.asset");
            battle.PreviewBattle(map,map.EncounterPool[0],player,false,0,10);
            RenderSet(canvas,"05-battle",canvas.GetComponent<BattleStageLayout>().ApplyResponsiveLayout);
            battle.PreviewBattleGrowth(player,MonsterGrowth.ExperienceForLevel(9),MonsterGrowth.ExperienceForLevel(10),200);
            RenderSet(canvas,"06-battle-result",canvas.GetComponent<BattleStageLayout>().ApplyResponsiveLayout);
            var content=(RectTransform)canvas.transform.Find("Portrait Content");
            File.WriteAllLines(Path.Combine(_output,"battle-transform-probe.txt"),content.GetComponentsInChildren<RectTransform>(true)
                .Where(r=>new[]{"Portrait Content","Battle Arena","Battle Skill Panel","BattleMoveButton0","PlayerName","EnemyName","Enemy HP Track","Enemy Front Art","Player Back Art"}.Contains(r.name))
                .Select(r=>r.name+" parent="+r.parent.name+" rect="+r.rect+" pos="+r.anchoredPosition+" scale="+r.localScale+" anchors="+r.anchorMin+"/"+r.anchorMax));
        }
    }
}
