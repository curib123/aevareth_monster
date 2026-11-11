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
    public static partial class GildedSceneBuilder
    {
        // The Atlas uses the Home header placement unchanged (flush with the top edge).
        private static float AtlasHeaderTop => CelestialHeader.ReferencePlacement.y;
        private static float AtlasHeaderHeight => CelestialHeader.ReferencePlacement.height;

        private static void UpgradeAtlas(Canvas canvas)
        {
            var owner=canvas.GetComponent<WorldMapScreen>();var view=Read<WorldSelectionView>(owner,"_worldSelection");
            var root=(RectTransform)view.transform;var controls=Read<CanvasGroup>(view,"_controls");
            RemoveOwned(root,"Celestial Header","Gilded Navigation","Gilded Realm Guide Element");RemoveOwned(canvas.transform,"Gilded Atlas Settings","Monster Codex Screen");
            Flag(view,"_gilded");
            var backing=root.Find("Atlas Portrait Backing").GetComponent<Image>();backing.sprite=GildedArtBuilder.Sprite("Paper");backing.color=Color.white;
            var header=Read<RectTransform>(view,"_chromeHeader");Hide(header,"World Selection Eyebrow","World Selection Invitation");
            var title=header.Find("World Selection Heading").GetComponent<Text>();title.text="Adventure";GildedArtBuilder.Format(title,57,true);
            var appHeader=CelestialChromeBuilder.BuildHeader(controls.transform,null,null,null,null,null,false,out _,out _);GildedChromeBuilder.Header(appHeader);
            Set(view,"_gildedHeader",appHeader.transform);Set(view,"_gildedProfileButton",Read<Button>(appHeader,"_avatarButton"));Set(view,"_gildedSettingsButton",Read<Button>(appHeader,"_settingsButton"));
            Set(appHeader,"_wayfarerAvatar",Read<Sprite>(owner,"_wayfarerSprite"));
            UnityEditor.Events.UnityEventTools.AddPersistentListener(Read<Button>(appHeader,"_avatarButton").onClick,owner.GoHomeFromGildedUi);
            var settingsButton=Read<Button>(appHeader,"_settingsButton");UnityEditor.Events.UnityEventTools.AddPersistentListener(settingsButton.onClick,owner.OpenGildedSettings);
            var oldCompanions=Read<Button>(view,"_companionsButton");Set(view,"_companionsButton",null);if(oldCompanions!=null)Object.DestroyImmediate(oldCompanions.gameObject);
            var oldHome=Read<Button>(view,"_homeButton");Set(view,"_homeButton",null);Hide(oldHome);
            var guide=Read<Image>(view,"_chromeGuide");GildedArtBuilder.StyleSurface(guide);
            Hide((RectTransform)guide.transform,"World Details Eyebrow");Hide(Read<Text>(view,"_description"));Hide(Read<Text>(view,"_status"));Hide(Read<Text>(view,"_discovery"));
            GildedArtBuilder.Format(Read<Text>(view,"_title"),43,true);
            foreach(var name in ReadArray<Text>(view,"_names"))Hide(name);
            StyleAtlasPortraits(view);
            var glyph=CreateImage("Gilded Realm Guide Element",guide.transform,FantasyUiStyle.Sprite("Elements/element_land.png"));
            SanctuaryUi.Region(glyph.rectTransform,.035f,.39f,.19f,.93f);glyph.preserveAspect=true;glyph.color=MapElementGraphic.ElementColor(MapElement.Grass);
            Set(view,"_gildedGuideGlyph",glyph);
            var vf=new SerializedObject(view);SanctuaryUi.Array(vf,"_gildedElements",Elements.All.Select(e=>FantasyUiStyle.Sprite("Elements/element_"+(e==MapElement.Grass?"land":e.ToString().ToLowerInvariant())+".png")).ToArray());vf.ApplyModifiedPropertiesWithoutUndo();
            GildedArtBuilder.Primary(Read<Button>(view,"_enterButton"),"Explore world");
            Hide(Read<Button>(view,"_enterButton"));
            var recenter=Read<Button>(view,"_recenterButton");Back(recenter);
            var recenterGlyph=recenter.GetComponentInChildren<Image>(true);recenter.GetComponent<Image>().sprite=AdventureUiBuilder.Circle;recenter.GetComponent<Image>().color=GildedArtBuilder.Ink;
            var backArt=recenter.transform.Find("Gilded Back Medallion").GetComponent<Image>();backArt.sprite=FantasyUiStyle.Sprite("Icons/States/state_focus.png");backArt.color=GildedArtBuilder.Gold;SanctuaryUi.Region(backArt.rectTransform,.20f,.20f,.80f,.80f);
            GildedArtBuilder.Format(Read<Text>(view,"_feedback"),21);
            foreach(var node in view.GetComponentsInChildren<WorldSelectionNodeView>(true))StyleRealm(node);
            var avatar=Read<Image>(view,"_avatarPortrait");AdventureUiBuilder.Place(avatar.rectTransform,0,44,110,110);
            var settings=BuildAtlasSettings(canvas,owner);Set(owner,"_gildedSettings",settings);
            var catalog=ReadArray<MonsterDefinition>(owner,"_monsterCatalog");
            var guideSprites=catalog.Select(m=>m.Front).Where(s=>s!=null).Distinct().ToArray();vf.Update();SanctuaryUi.Array(vf,"_gildedGuideSprites",guideSprites);
            var guideBounds=vf.FindProperty("_gildedGuideRects");guideBounds.arraySize=guideSprites.Length;for(int i=0;i<guideSprites.Length;i++)guideBounds.GetArrayElementAtIndex(i).rectValue=FantasyUiStyle.VisibleRect(guideSprites[i]);vf.ApplyModifiedPropertiesWithoutUndo();
            var codex=MonsterCodexBuilder.Build((RectTransform)canvas.transform,catalog);Set(owner,"_gildedCodex",codex);
            var codexHeader=CelestialChromeBuilder.BuildHeader(codex.LibraryRoot,null,codex,null,null,null,false,out _,out _);GildedChromeBuilder.Header(codexHeader);
            Set(codexHeader,"_wayfarerAvatar",Read<Sprite>(owner,"_wayfarerSprite"));
            UnityEditor.Events.UnityEventTools.AddPersistentListener(Read<Button>(codexHeader,"_settingsButton").onClick,owner.OpenGildedSettings);
            MakeMapDock(codex.LibraryRoot,owner,codex,2);UpgradeCodex(codex);
            var dock=MakeMapDock(controls.transform,owner,codex,1);Set(view,"_gildedDock",dock.transform);
            vf.Update();SanctuaryUi.Array(vf,"_gildedDestinations",dock.GetComponentsInChildren<Button>(true));vf.ApplyModifiedPropertiesWithoutUndo();
            var layout=Layout(view,root,false,(RectOf(appHeader),new Rect(CelestialHeader.ReferencePlacement.x,AtlasHeaderTop,CelestialHeader.ReferencePlacement.width,AtlasHeaderHeight)));
            var mapTop=new SerializedObject(view);mapTop.FindProperty("_atlasMapTop").floatValue=AtlasHeaderTop+AtlasHeaderHeight;mapTop.ApplyModifiedPropertiesWithoutUndo();
            Set(view,"_gildedLayout",layout);SimplifyAtlas(view);CelestialChromeBuilder.AuthorSceneJournal(canvas);view.ApplyLayout();
        }

        private static void SimplifyAtlas(WorldSelectionView view)
        {
            // Preserve the authored controls and their unrelated bindings, but detach them
            // from the atlas presenter so cinematic transitions cannot show them again.
            var fields=new SerializedObject(view);
            foreach(var entry in new[]{("_chromeHeader", "Atlas Header"), ("_recenterButton", "WorldSelectionRecenterButton")})
            {
                var property=fields.FindProperty(entry.Item1);
                var component=property.objectReferenceValue as Component;
                var target=component!=null?component.transform:view.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==entry.Item2);
                if(target!=null)target.gameObject.SetActive(false);
                property.objectReferenceValue=null;
            }
            var journal=fields.FindProperty("_realmJournalButton");
            var journalButton=journal.objectReferenceValue as Button;
            var header=fields.FindProperty("_gildedHeader").objectReferenceValue as Transform;
            if(journalButton==null||header==null||!journalButton.transform.IsChildOf(header))
            {
                var legacy=journalButton!=null?journalButton.transform:view.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Realm Journal Button");
                if(legacy!=null)legacy.gameObject.SetActive(false);
                journal.objectReferenceValue=null;
            }
            var glyph=fields.FindProperty("_gildedGuideGlyph").objectReferenceValue as Image;
            if(glyph!=null)glyph.gameObject.SetActive(false);
            fields.ApplyModifiedPropertiesWithoutUndo();
            var host=view.GetComponentInParent<RealmAdventureHost>(true);
            if(host!=null)
            {
                var hostFields=new SerializedObject(host);
                SanctuaryUi.Array(hostFields,"_journalButtons",journal.objectReferenceValue!=null?new Object[]{journal.objectReferenceValue}:new Object[0]);
                hostFields.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        [MenuItem("Tools/Aevareth/Project/Simplify Atlas Header")]
        public static void AuthorSimplifiedAtlas()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string path=Root+"/Scenes/World Map/World Map.unity";
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                SimplifyAtlas(view);view.ApplyLayout();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new System.InvalidOperationException("Could not save the simplified atlas.");
            }
            finally{if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        [MenuItem("Tools/Aevareth/Project/Align Atlas Header With Home")]
        public static void AuthorAtlasHeaderInset()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string path=Root+"/Scenes/World Map/World Map.unity";
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                var fields=new SerializedObject(view);
                var header=fields.FindProperty("_gildedHeader").objectReferenceValue as RectTransform;
                var layout=fields.FindProperty("_gildedLayout").objectReferenceValue as GildedLayout;
                if(header==null||layout==null)throw new System.InvalidOperationException("The Atlas header and layout are required.");
                var slots=new SerializedObject(layout).FindProperty("_targets");
                if(!Enumerable.Range(0,slots.arraySize).Any(i=>slots.GetArrayElementAtIndex(i).objectReferenceValue==header))
                    throw new System.InvalidOperationException("The Atlas header must be a layout target.");
                fields.FindProperty("_atlasMapTop").floatValue=AtlasHeaderTop+AtlasHeaderHeight;
                fields.ApplyModifiedPropertiesWithoutUndo();
                layout.SetReferencePlacement(header,new Rect(CelestialHeader.ReferencePlacement.x,AtlasHeaderTop,CelestialHeader.ReferencePlacement.width,AtlasHeaderHeight));
                EditorUtility.SetDirty(layout);
                // Every header in the scene (Atlas and Codex) shares the Home wallet band.
                foreach(var each in scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<CelestialHeader>(true)))
                {
                    var data=new SerializedObject(each);data.FindProperty("_walletBand").vector2Value=CelestialHeader.SharedWalletBand;
                    data.ApplyModifiedPropertiesWithoutUndo();each.RefreshAvatar();
                }
                view.ApplyLayout();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new System.InvalidOperationException("Could not save the Atlas header placement.");
            }
            finally{if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        [MenuItem("Tools/Aevareth/Project/Fix Atlas Portrait Layering")]
        public static void AuthorAtlasPortraitLayering()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string path=Root+"/Scenes/World Map/World Map.unity";
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                var portraits=ReadArray<Image>(view,"_portraits");
                if(portraits.Length!=5||portraits.Any(p=>p==null||p.transform.parent==null))
                    throw new System.InvalidOperationException("The five authored atlas portrait wells are required.");
                var fields=new SerializedObject(view);
                var sprites=fields.FindProperty("_gildedGuideSprites");var bounds=fields.FindProperty("_gildedGuideRects");
                if(sprites==null||bounds==null||sprites.arraySize!=bounds.arraySize)
                    throw new System.InvalidOperationException("The atlas sprite bounds must match their sprite catalog.");
                for(int i=0;i<sprites.arraySize;i++)
                {
                    var sprite=sprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                    if(sprite==null)throw new System.InvalidOperationException("An atlas portrait sprite is missing at index "+i+".");
                    bounds.GetArrayElementAtIndex(i).rectValue=FantasyUiStyle.VisibleRect(sprite);
                }
                fields.ApplyModifiedPropertiesWithoutUndo();
                StyleAtlasPortraits(view);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new System.InvalidOperationException("Could not save the atlas portrait layering.");
            }
            finally{if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        private static CelestialNavigation MakeMapDock(Transform parent,WorldMapScreen owner,MonsterCodexView codex,int active)
        {
            var root=CreateImage("Gilded Navigation",parent,null);var nav=root.gameObject.AddComponent<CelestialNavigation>();
            var buttons=new[]{"HomeButton","AdventureDockButton","MonsterCodexButton"}.Select(n=>CreateImage(parent==codex.LibraryRoot?"Codex "+n:n,root.transform,null).gameObject.AddComponent<Button>()).ToArray();
            var fields=new SerializedObject(nav);SanctuaryUi.Array(fields,"_buttons",buttons);fields.FindProperty("_codex").objectReferenceValue=codex;fields.ApplyModifiedPropertiesWithoutUndo();
            GildedChromeBuilder.Dock(nav,active,owner);return nav;
        }

        private static void StyleRealm(WorldSelectionNodeView node)
        {
            Flag(node,"_gilded");var visual=Read<RectTransform>(node,"_visual");
            RemoveOwned(visual,"Gilded Realm Medallion","Gilded Realm Lock");
            Hide(visual,"World Element Plate","World Island Glow");
            var terrain=Read<RawImage>(node,"_terrain");terrain.enabled=false;
            var ring=Read<Image>(node,"_ring");AdventureUiBuilder.Place(ring.rectTransform,0,0,180,180);
            var face=CreateImage("Gilded Realm Medallion",visual,AdventureUiBuilder.Circle);AdventureUiBuilder.Place(face.rectTransform,0,0,170,170);face.color=GildedArtBuilder.Ink;
            var element=CreateImage("Gilded Realm Element",face.transform,FantasyUiStyle.Sprite("Elements/element_"+(node.Map.Element==MapElement.Grass?"land":node.Map.Element.ToString().ToLowerInvariant())+".png"));Stretch(element.rectTransform);element.rectTransform.offsetMin=Vector2.one*40;element.rectTransform.offsetMax=Vector2.one*-40;element.preserveAspect=true;element.color=MapElementGraphic.ElementColor(node.Map.Element);element.raycastTarget=false;
            Set(node,"_gildedElement",element);Set(node,"_gildedFace",face);
            var locked=CreateImage("Gilded Realm Lock",visual,FantasyUiStyle.Sprite("Icons/States/state_lock.png"));AdventureUiBuilder.Place(locked.rectTransform,0,0,70,70);locked.color=GildedArtBuilder.Gold;locked.preserveAspect=true;Set(node,"_gildedLock",locked.gameObject);
            Read<Text>(node,"_lock").enabled=false;Hide(Read<Text>(node,"_status"));
            AtlasMarkerAuthoring.StyleMarker(node);
        }

        private static GildedSettingsView BuildAtlasSettings(Canvas canvas,WorldMapScreen owner)
        {
            var blocker=CreateImage("Gilded Atlas Settings",canvas.transform,null);Stretch(blocker.rectTransform);blocker.color=new Color(.02f,.08f,.09f,.72f);blocker.raycastTarget=true;blocker.gameObject.SetActive(false);
            var view=blocker.gameObject.AddComponent<GildedSettingsView>();var safe=CreateRect("Settings Portrait",blocker.transform);
            var panel=GildedArtBuilder.Surface("Settings Panel",safe);GildedLayout.Place(panel.rectTransform,new Rect(70,390,801,850),new Vector2(941,1672));
            var heading=Label("Settings Heading",panel.transform,"Settings",50);SanctuaryUi.Region(heading.rectTransform,.08f,.85f,.92f,.97f);
            Toggle Toggle(string name,string caption,float top)
            {
                var face=GildedArtBuilder.Surface(name,panel.transform);SanctuaryUi.Region(face.rectTransform,.08f,top-.11f,.92f,top);face.raycastTarget=true;
                var toggle=face.gameObject.AddComponent<Toggle>();toggle.targetGraphic=face;
                var mark=CreateImage("Check",face.transform,FantasyUiStyle.Sprite("Icons/States/state_check.png"));SanctuaryUi.Region(mark.rectTransform,.04f,.12f,.14f,.88f);mark.preserveAspect=true;mark.color=GildedArtBuilder.Gold;toggle.graphic=mark;
                var label=Label("Caption",face.transform,caption,30,false);SanctuaryUi.Region(label.rectTransform,.20f,.1f,.97f,.9f);label.alignment=TextAnchor.MiddleLeft;return toggle;
            }
            var mute=Toggle("MuteToggle","Mute audio",.80f);var motion=Toggle("MotionToggle","Reduced motion",.64f);var flash=Toggle("FlashToggle","Reduced flashes",.48f);
            var sliderRoot=CreateImage("UI Volume",panel.transform,null);SanctuaryUi.Region(sliderRoot.rectTransform,.10f,.22f,.90f,.29f);sliderRoot.color=new Color(.72f,.70f,.60f);
            var slider=sliderRoot.gameObject.AddComponent<Slider>();var handle=CreateImage("Handle",sliderRoot.transform,AdventureUiBuilder.Circle);handle.color=GildedArtBuilder.Ink;handle.rectTransform.sizeDelta=new Vector2(40,40);slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;slider.minValue=0;slider.maxValue=1;
            var closeFace=GildedArtBuilder.Surface("Close settings",panel.transform,"ButtonBorder",true);SanctuaryUi.Region(closeFace.rectTransform,.08f,.06f,.92f,.18f);
            var close=closeFace.gameObject.AddComponent<Button>();Label("Caption",close.transform,"Close",32);Stretch(close.GetComponentInChildren<Text>().rectTransform);GildedArtBuilder.Primary(close,"Close");
            Set(view,"_owner",owner);Set(view,"_mute",mute);Set(view,"_motion",motion);Set(view,"_flash",flash);Set(view,"_volume",slider);Set(view,"_close",close);
            Layout(view,safe,true,(panel.rectTransform,new Rect(70,390,801,850)));return view;
        }
    }
}
