using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static class MonsterViewAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Scenes/";

        [MenuItem("Tools/Aevareth/Project/Author Monster Collection Card Actions")]
        public static void AuthorMonsterCollectionCardActions()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The collection card action theme is missing.");
            string[] paths = { Root + "Home/Home.unity", Root + "World Map/World Map.unity" };
            var scenes = new Scene[paths.Length]; var opened = new bool[paths.Length];
            var views = new MonsterCodexView[paths.Length]; var cards = new MonsterCodexCard[paths.Length][];
            try
            {
                // Check both authored screens before changing either one.
                for (int i = 0; i < paths.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(paths[i]);
                    opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Additive);
                    views[i] = scenes[i].GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data = new SerializedObject(views[i]);
                    var frame = data.FindProperty("_frame")?.objectReferenceValue as RectTransform;
                    var library = data.FindProperty("_library")?.objectReferenceValue as GameObject;
                    var detail = data.FindProperty("_detail")?.objectReferenceValue as GameObject;
                    var overlay = data.FindProperty("_removeConfirmRoot")?.objectReferenceValue as GameObject;
                    var notice = data.FindProperty("_libraryPartyNotice");
                    var actionsHeight = data.FindProperty("_collectionActionsHeight");
                    var pool = data.FindProperty("_cards");
                    if (frame == null || library == null || detail == null || overlay == null ||
                        !library.transform.IsChildOf(frame) || !detail.transform.IsChildOf(frame) ||
                        overlay.transform.parent != detail.transform || notice == null || notice.objectReferenceValue != null || actionsHeight == null ||
                        pool == null || pool.arraySize == 0 || library.transform.Find("Collection Party Notice") != null)
                        throw new InvalidOperationException("The monster collection view is incomplete or already authored: " + paths[i]);
                    cards[i] = Enumerable.Range(0, pool.arraySize)
                        .Select(index => pool.GetArrayElementAtIndex(index).objectReferenceValue as MonsterCodexCard).ToArray();
                    if (cards[i].Any(card => card == null || !card.transform.IsChildOf(library.transform)) ||
                        cards[i].Distinct().Count() != cards[i].Length)
                        throw new InvalidOperationException("The monster collection card bindings are incomplete: " + paths[i]);
                    foreach (var card in cards[i])
                    {
                        var cardData = new SerializedObject(card);
                        string[] fields = { "_actions", "_removeButton", "_partyButton", "_partyButtonLabel" };
                        if (card.transform.Find("Collection Card Actions") != null ||
                            fields.Any(name => cardData.FindProperty(name) == null || cardData.FindProperty(name).objectReferenceValue != null))
                            throw new InvalidOperationException("The collection actions are incomplete or already authored: " + card.name);
                    }
                }
                for (int i = 0; i < paths.Length; i++)
                {
                    var data = new SerializedObject(views[i]);
                    var frame = (RectTransform)data.FindProperty("_frame").objectReferenceValue;
                    var library = (GameObject)data.FindProperty("_library").objectReferenceValue;
                    var overlay = (RectTransform)((GameObject)data.FindProperty("_removeConfirmRoot").objectReferenceValue).transform;
                    overlay.SetParent(frame, false); CommerceUi.Region(overlay, 0, 0, 1, 1); overlay.SetAsLastSibling();
                    foreach (var card in cards[i])
                    {
                        var row = CommerceUi.Rect("Collection Card Actions", card.transform);
                        row.anchorMin = new Vector2(0, 0); row.anchorMax = new Vector2(1, 0);
                        row.pivot = new Vector2(.5f, 1); row.anchoredPosition = Vector2.zero;
                        row.sizeDelta = new Vector2(0, 76);
                        var remove = CommerceUi.Button("Collection Remove", row, "Remove", theme, .02f, .04f, .48f, .96f, null, false, 28);
                        var party = CommerceUi.Button("Collection Party Toggle", row, "Equip", theme, .52f, .04f, .98f, .96f, null, true, 28);
                        var label = party.GetComponentInChildren<Text>(true);
                        var cardData = new SerializedObject(card);
                        cardData.FindProperty("_actions").objectReferenceValue = row;
                        cardData.FindProperty("_removeButton").objectReferenceValue = remove;
                        cardData.FindProperty("_partyButton").objectReferenceValue = party;
                        cardData.FindProperty("_partyButtonLabel").objectReferenceValue = label;
                        cardData.ApplyModifiedPropertiesWithoutUndo();
                        row.gameObject.SetActive(false);
                    }
                    var notice = CommerceUi.Text("Collection Party Notice", library.transform, string.Empty, theme, .08f, .105f, .92f, .15f, 26, true);
                    notice.gameObject.SetActive(false);
                    data.FindProperty("_libraryPartyNotice").objectReferenceValue = notice;
                    data.FindProperty("_collectionActionsHeight").floatValue = 76f;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if (!EditorSceneManager.SaveScene(scenes[i])) throw new InvalidOperationException("Could not save " + paths[i]);
                }
            }
            finally { for (int i = scenes.Length - 1; i >= 0; i--) if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Monster Header Actions")]
        public static void AuthorMonsterHeaderActions()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string art="Assets/_Aevareth_Monster_Realm/Art/UI/Generated/";
            var round=AssetDatabase.LoadAssetAtPath<Sprite>(art+"Buttons/button_round.png");
            var danger=AssetDatabase.LoadAssetAtPath<Sprite>(art+"Buttons/button_danger.png");
            var removeIcon=AssetDatabase.LoadAssetAtPath<Sprite>(art+"Icons/Navigation/nav_close.png");
            var equipIcon=AssetDatabase.LoadAssetAtPath<Sprite>(art+"Icons/Stats/stat_plus.png");
            var unequipIcon=AssetDatabase.LoadAssetAtPath<Sprite>(art+"Icons/States/state_check.png");
            var theme=CommerceUiTheme.Load();
            if(round==null||danger==null||removeIcon==null||equipIcon==null||unequipIcon==null||theme==null)
                throw new InvalidOperationException("The monster header action artwork or theme is missing.");
            string[] paths={Root+"Home/Home.unity",Root+"World Map/World Map.unity"};
            var scenes=new Scene[paths.Length];var opened=new bool[paths.Length];var views=new MonsterCodexView[paths.Length];
            string[] fields={"_collectionRemoveButton","_removeConfirmButton","_removeCancelButton","_partyToggleIcon",
                "_partyEquipIcon","_partyUnequipIcon","_removeConfirmRoot","_removeConfirmText"};
            try
            {
                for(int i=0;i<paths.Length;i++)
                {
                    scenes[i]=SceneManager.GetSceneByPath(paths[i]);opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(paths[i],OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);var detail=data.FindProperty("_detail").objectReferenceValue as GameObject;
                    var toggle=data.FindProperty("_partyToggle").objectReferenceValue as Button;
                    var label=data.FindProperty("_partyToggleLabel").objectReferenceValue as Text;
                    if(detail==null||toggle==null||toggle.image==null||label==null||!toggle.transform.IsChildOf(detail.transform)||
                       !label.transform.IsChildOf(toggle.transform)||detail.transform.Find("Monster Remove Confirmation")!=null||
                       toggle.transform.Find("Monster Party Icon")!=null||toggle.transform.parent.Find("Monster Collection Remove")!=null||
                       fields.Any(name=>data.FindProperty(name)==null||data.FindProperty(name).objectReferenceValue!=null))
                        throw new InvalidOperationException("The monster header controls are incomplete or already authored: "+paths[i]);
                }
                for(int i=0;i<paths.Length;i++)
                {
                    var data=new SerializedObject(views[i]);var detail=(GameObject)data.FindProperty("_detail").objectReferenceValue;
                    var toggle=(Button)data.FindProperty("_partyToggle").objectReferenceValue;
                    var label=(Text)data.FindProperty("_partyToggleLabel").objectReferenceValue;
                    Undo.RecordObjects(new UnityEngine.Object[]{views[i],toggle,toggle.image,label.gameObject},"Author Monster Header Actions");
                    toggle.image.sprite=round;toggle.image.type=Image.Type.Simple;toggle.image.preserveAspect=true;toggle.image.color=Color.white;
                    toggle.targetGraphic=toggle.image;label.gameObject.SetActive(false);
                    var partyIcon=CommerceUi.Art("Monster Party Icon",toggle.transform,equipIcon,.22f,.22f,.78f,.78f);
                    Undo.RegisterCreatedObjectUndo(partyIcon.gameObject,"Author Monster Party Icon");
                    var remove=CommerceUi.Rect("Monster Collection Remove",toggle.transform.parent).gameObject.AddComponent<Image>();
                    remove.sprite=round;remove.type=Image.Type.Simple;remove.preserveAspect=true;remove.color=Color.white;
                    var removeButton=remove.gameObject.AddComponent<Button>();removeButton.targetGraphic=remove;
                    CommerceUi.Art("Monster Remove Icon",remove.transform,removeIcon,.25f,.25f,.75f,.75f);
                    remove.gameObject.SetActive(false);Undo.RegisterCreatedObjectUndo(remove.gameObject,"Author Monster Remove Button");
                    var overlay=CommerceUi.Rect("Monster Remove Confirmation",detail.transform);
                    var shade=overlay.gameObject.AddComponent<Image>();shade.color=new Color(.025f,.06f,.07f,.82f);shade.raycastTarget=true;
                    var card=CommerceUi.Surface("Confirmation Card",overlay,theme,.08f,.36f,.92f,.64f);
                    var prompt=CommerceUi.Text("Confirmation Prompt",card.transform,"Remove this monster from your collection?",theme,.08f,.52f,.92f,.9f,40,true);
                    var cancel=CommerceUi.Button("Cancel Monster Removal",card.transform,"Cancel",theme,.08f,.1f,.46f,.4f,null,false,32);
                    var confirm=CommerceUi.Button("Confirm Monster Removal",card.transform,"Remove",theme,.54f,.1f,.92f,.4f,null,true,32);
                    confirm.image.sprite=danger;confirm.image.type=Image.Type.Simple;confirm.image.color=Color.white;
                    overlay.gameObject.SetActive(false);Undo.RegisterCreatedObjectUndo(overlay.gameObject,"Author Monster Remove Confirmation");
                    data.FindProperty("_collectionRemoveButton").objectReferenceValue=removeButton;
                    data.FindProperty("_removeConfirmButton").objectReferenceValue=confirm;
                    data.FindProperty("_removeCancelButton").objectReferenceValue=cancel;
                    data.FindProperty("_partyToggleIcon").objectReferenceValue=partyIcon;
                    data.FindProperty("_partyEquipIcon").objectReferenceValue=equipIcon;
                    data.FindProperty("_partyUnequipIcon").objectReferenceValue=unequipIcon;
                    data.FindProperty("_removeConfirmRoot").objectReferenceValue=overlay.gameObject;
                    data.FindProperty("_removeConfirmText").objectReferenceValue=prompt;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+paths[i]);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        [MenuItem("Tools/Aevareth/Project/Show Full Monster Skill Artwork")]
        public static void ShowFullMonsterSkillArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string[] paths={Root+"Home/Home.unity",Root+"World Map/World Map.unity"};
            var scenes=new Scene[paths.Length];var opened=new bool[paths.Length];
            var artwork=new SkillArtworkView[paths.Length][];
            try
            {
                // Validate both scenes before changing either one.
                for(int i=0;i<paths.Length;i++)
                {
                    scenes[i]=SceneManager.GetSceneByPath(paths[i]);opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(paths[i],OpenSceneMode.Additive);
                    var view=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(view);
                    var equipped=data.FindProperty("_equippedPanels");var library=data.FindProperty("_skillPanels");
                    if(equipped==null||equipped.arraySize!=4||library==null||library.arraySize==0)
                        throw new InvalidOperationException("The shared monster skill cards are incomplete in "+paths[i]);
                    var cards=Enumerable.Range(0,equipped.arraySize).Select(index=>equipped.GetArrayElementAtIndex(index).objectReferenceValue as SkillCardPanel)
                        .Concat(Enumerable.Range(0,library.arraySize).Select(index=>library.GetArrayElementAtIndex(index).objectReferenceValue as SkillCardPanel)).ToArray();
                    if(cards.Any(card=>card==null||!card.transform.IsChildOf(view.transform))||cards.Distinct().Count()!=cards.Length)
                        throw new InvalidOperationException("The shared monster skill card bindings are invalid in "+paths[i]);
                    artwork[i]=cards.Select(card=>new SerializedObject(card).FindProperty("_artwork").objectReferenceValue as SkillArtworkView).ToArray();
                    for(int j=0;j<artwork[i].Length;j++)
                    {
                        var item=artwork[i][j];
                        if(item==null||!item.transform.IsChildOf(cards[j].transform))
                            throw new InvalidOperationException("The skill artwork binding is invalid on "+cards[j].name);
                        var fields=new SerializedObject(item);
                        var icon=fields.FindProperty("_icon").objectReferenceValue as Image;
                        var ring=fields.FindProperty("_ring").objectReferenceValue as Image;
                        var disc=fields.FindProperty("_disc").objectReferenceValue as Image;
                        if(icon==null||ring==null||disc==null||!icon.transform.IsChildOf(item.transform)||
                           !ring.transform.IsChildOf(item.transform)||!disc.transform.IsChildOf(item.transform))
                            throw new InvalidOperationException("The skill artwork hierarchy is incomplete on "+cards[j].name);
                    }
                }
                for(int i=0;i<scenes.Length;i++)
                {
                    foreach(var item in artwork[i])
                    {
                        var fields=new SerializedObject(item);
                        var icon=(Image)fields.FindProperty("_icon").objectReferenceValue;
                        var ring=(Image)fields.FindProperty("_ring").objectReferenceValue;
                        var disc=(Image)fields.FindProperty("_disc").objectReferenceValue;
                        Undo.RecordObjects(new UnityEngine.Object[]{icon,icon.rectTransform,ring.gameObject,disc.gameObject},"Show Full Monster Skill Artwork");
                        ring.gameObject.SetActive(false);disc.gameObject.SetActive(false);
                        CommerceUi.Region(icon.rectTransform,0,0,1,1);icon.preserveAspect=true;
                    }
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+paths[i]);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        [MenuItem("Tools/Aevareth/Project/Enlarge Monster View Tabs")]
        public static void EnlargeMonsterViewTabs()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string[] paths={Root+"Home/Home.unity",Root+"World Map/World Map.unity"};
            var scenes=new Scene[paths.Length];var opened=new bool[paths.Length];var views=new MonsterCodexView[paths.Length];
            try
            {
                for(int i=0;i<paths.Length;i++)
                {
                    scenes[i]=SceneManager.GetSceneByPath(paths[i]);opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(paths[i],OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);var tabs=data.FindProperty("_monsterTabButtons");
                    var labels=data.FindProperty("_monsterTabLabels");
                    if(data.FindProperty("_monsterTabs").objectReferenceValue==null||tabs.arraySize!=3||labels.arraySize!=3||
                       Enumerable.Range(0,3).Any(index=>tabs.GetArrayElementAtIndex(index).objectReferenceValue==null||
                           labels.GetArrayElementAtIndex(index).objectReferenceValue==null))
                        throw new InvalidOperationException("The shared monster tabs are incomplete in "+paths[i]);
                }
                for(int i=0;i<views.Length;i++)
                {
                    Undo.RecordObject(views[i],"Enlarge Monster View Tabs");
                    var data=new SerializedObject(views[i]);
                    data.FindProperty("_monsterTabHeight").floatValue=160f;
                    data.FindProperty("_monsterTabWidthFraction").floatValue=.98f;
                    var labels=data.FindProperty("_monsterTabLabels");
                    for(int j=0;j<labels.arraySize;j++)
                    {
                        var label=(Text)labels.GetArrayElementAtIndex(j).objectReferenceValue;
                        Undo.RecordObject(label,"Enlarge Monster View Tab Label");
                        label.fontSize=36;label.resizeTextMaxSize=36;
                    }
                    data.ApplyModifiedProperties();
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+paths[i]);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        [MenuItem("Tools/Aevareth/Project/Author Dedicated Monster Tabs")]
        public static void AuthorDedicatedMonsterTabs()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string artwork="Assets/_Aevareth_Monster_Realm/Art/UI/MonsterView/";
            string[] ids={"overview","skills","growth"};
            foreach(string id in ids)
            {
                string path=artwork+"monster_tab_"+id+".png";
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(importer==null)throw new InvalidOperationException("Missing monster tab artwork: "+path);
                if(importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single||
                   !importer.alphaIsTransparency||importer.mipmapEnabled||importer.wrapMode!=TextureWrapMode.Clamp||importer.filterMode!=FilterMode.Bilinear)
                {
                    importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                    importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
                    importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;
                    importer.SaveAndReimport();
                }
            }
            var faces=ids.Select(id=>AssetDatabase.LoadAssetAtPath<Sprite>(artwork+"monster_tab_"+id+".png")).ToArray();
            if(faces.Any(face=>face==null))throw new InvalidOperationException("All three dedicated monster tab sprites are required.");
            string[] names={"Home/Home","World Map/World Map"};
            var scenes=new Scene[names.Length];var opened=new bool[names.Length];var views=new MonsterCodexView[names.Length];
            try
            {
                for(int i=0;i<names.Length;i++)
                {
                    string path=Root+names[i]+".unity";scenes[i]=SceneManager.GetSceneByPath(path);
                    opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);var buttons=data.FindProperty("_monsterTabButtons");
                    var markers=data.FindProperty("_monsterTabIndicators");var labels=data.FindProperty("_monsterTabLabels");
                    if(buttons.arraySize!=3||markers.arraySize!=3||labels.arraySize!=3)
                        throw new InvalidOperationException("Three authored monster tabs are required in "+path);
                    for(int j=0;j<3;j++)
                    {
                        var button=(Button)buttons.GetArrayElementAtIndex(j).objectReferenceValue;
                        var marker=markers.GetArrayElementAtIndex(j).objectReferenceValue as GameObject;
                        var label=labels.GetArrayElementAtIndex(j).objectReferenceValue as Text;
                        if(button==null||button.image==null||marker==null||marker.GetComponent<Image>()==null||label==null||
                           !marker.transform.IsChildOf(button.transform)||!label.transform.IsChildOf(button.transform))
                            throw new InvalidOperationException("A monster tab is incomplete in "+path);
                    }
                }
                for(int i=0;i<views.Length;i++)
                {
                    var data=new SerializedObject(views[i]);var buttons=data.FindProperty("_monsterTabButtons");
                    var markers=data.FindProperty("_monsterTabIndicators");var labels=data.FindProperty("_monsterTabLabels");
                    for(int j=0;j<3;j++)
                    {
                        var button=(Button)buttons.GetArrayElementAtIndex(j).objectReferenceValue;
                        button.image.sprite=faces[j];button.image.type=Image.Type.Simple;button.image.preserveAspect=false;
                        button.image.color=Color.white;button.targetGraphic=button.image;
                        var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=Color.white;
                        colors.selectedColor=Color.white;colors.pressedColor=new Color(.82f,.82f,.82f,1f);
                        colors.disabledColor=new Color(.54f,.54f,.54f,.85f);button.colors=colors;
                        foreach(string old in new[]{"Approved Tab Frame","Gilded Frame","Tab Icon"})
                        {var child=button.transform.Find(old);if(child!=null)child.gameObject.SetActive(false);}
                        var label=(Text)labels.GetArrayElementAtIndex(j).objectReferenceValue;
                        label.alignment=TextAnchor.MiddleCenter;label.fontSize=36;label.resizeTextForBestFit=true;
                        label.resizeTextMinSize=22;label.resizeTextMaxSize=36;label.raycastTarget=false;
                        CommerceUi.Region(label.rectTransform,.29f,.16f,.96f,.91f);
                        var marker=((GameObject)markers.GetArrayElementAtIndex(j).objectReferenceValue).GetComponent<Image>();
                        marker.sprite=null;marker.color=new Color(.98f,.79f,.36f,1f);marker.raycastTarget=false;
                        CommerceUi.Region(marker.rectTransform,.32f,.08f,.91f,.12f);marker.transform.SetAsLastSibling();
                    }
                    Array(data,"_monsterTabFaces",faces);
                    data.FindProperty("_monsterTabSelectedColor").colorValue=new Color(1f,.86f,.53f,1f);
                    data.FindProperty("_monsterTabUnselectedColor").colorValue=new Color(.90f,.88f,.79f,1f);
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+scenes[i].path);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        [MenuItem("Tools/Aevareth/Project/Author Home Monster Tap")]
        public static void AuthorHomeMonsterTap()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string path=Root+"Home/Home.unity";
            var scene=SceneManager.GetSceneByPath(path);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var home=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<HomeScreen>(true)).Single();
                var hub=home.GetComponent<HomeHubScreen>();
                if(hub==null)throw new InvalidOperationException("The Home hub is missing.");
                ConfigureHomeMonsterTap(home,hub);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the Home scene.");
            }
            finally{if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        internal static Button ConfigureHomeMonsterTap(HomeScreen home,HomeHubScreen hub)
        {
            var homeData=new SerializedObject(home);var hubData=new SerializedObject(hub);
            var portrait=homeData.FindProperty("_starterPortrait").objectReferenceValue as Image;
            var hero=hubData.FindProperty("_hero").objectReferenceValue as Image;
            var chrome=hubData.FindProperty("_chrome");
            if(portrait==null||portrait!=hero||chrome==null||!portrait.transform.IsChildOf(hub.transform))
                throw new InvalidOperationException("The authored Home monster portrait is incomplete.");
            var button=portrait.GetComponent<Button>();
            if(button==null)
            {
                button=portrait.gameObject.AddComponent<Button>();
                button.transition=Selectable.Transition.None;
            }
            portrait.raycastTarget=true;button.targetGraphic=portrait;
            bool bound=false;
            for(int i=0;i<button.onClick.GetPersistentEventCount();i++)
                if(button.onClick.GetPersistentTarget(i)==home&&button.onClick.GetPersistentMethodName(i)==nameof(HomeScreen.OpenActiveMonsterDetails))bound=true;
            if(!bound)UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,home.OpenActiveMonsterDetails);
            bool included=false;
            for(int i=0;i<chrome.arraySize;i++)if(chrome.GetArrayElementAtIndex(i).objectReferenceValue==button)included=true;
            if(!included){int index=chrome.arraySize;chrome.InsertArrayElementAtIndex(index);chrome.GetArrayElementAtIndex(index).objectReferenceValue=button;}
            hubData.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        [MenuItem("Tools/Aevareth/Project/Remove Superseded Companion Training Screens")]
        public static void RemoveCompanionTrainingScreens()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string[] names={"Home/Home","World Map/World Map"};
            var scenes=new Scene[names.Length];var opened=new bool[names.Length];
            var obsolete=new CompanionTrainingView[names.Length];
            var references=new System.Collections.Generic.List<(Component owner,string path)>[names.Length];
            try
            {
                for(int i=0;i<names.Length;i++)
                {
                    string path=Root+names[i]+".unity";scenes[i]=SceneManager.GetSceneByPath(path);
                    opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                    var roots=scenes[i].GetRootGameObjects();
                    var views=roots.SelectMany(root=>root.GetComponentsInChildren<CompanionTrainingView>(true)).ToArray();
                    if(views.Length>1)throw new InvalidOperationException("Multiple companion training screens in "+path);
                    if(views.Length==0)
                    {
                        if(roots.SelectMany(root=>root.GetComponentsInChildren<Transform>(true)).Any(item=>item.name=="CompanionTrainingModal"))
                            throw new InvalidOperationException("An incomplete companion training screen remains in "+path);
                        continue;
                    }
                    var view=views[0];
                    if(view.name!="CompanionTrainingModal"||view.gameObject.activeSelf)
                        throw new InvalidOperationException("The superseded training screen does not match the expected inactive modal in "+path);
                    obsolete[i]=view;references[i]=new System.Collections.Generic.List<(Component,string)>();
                    foreach(var owner in roots.SelectMany(root=>root.GetComponentsInChildren<Component>(true)))
                    {
                        if(owner==null)throw new InvalidOperationException("A missing component prevents reference verification in "+path);
                        if(owner is Transform||owner.transform.IsChildOf(view.transform))continue;
                        var data=new SerializedObject(owner);var property=data.GetIterator();
                        while(property.Next(true))
                        {
                            if(property.propertyType!=SerializedPropertyType.ObjectReference)continue;
                            var target=property.objectReferenceValue;
                            var targetTransform=target is Component component?component.transform:target is GameObject go?go.transform:null;
                            if(targetTransform==null||!targetTransform.IsChildOf(view.transform))continue;
                            if(!(owner is CompanionCollectionView)||property.propertyPath!="_trainingView"||target!=view)
                                throw new InvalidOperationException("Unexpected reference to the training screen: "+owner.name+"."+property.propertyPath);
                            references[i].Add((owner,property.propertyPath));
                        }
                    }
                }
                for(int i=0;i<names.Length;i++)
                {
                    if(obsolete[i]==null)continue;
                    foreach(var reference in references[i])
                    {
                        Undo.RecordObject(reference.owner,"Remove superseded companion training");
                        var data=new SerializedObject(reference.owner);
                        data.FindProperty(reference.path).objectReferenceValue=null;data.ApplyModifiedPropertiesWithoutUndo();
                    }
                    Undo.DestroyObjectImmediate(obsolete[i].gameObject);
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+scenes[i].path);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        [MenuItem("Tools/Aevareth/Project/Author Monster Element Matchups")]
        public static void AuthorElementMatchups()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null)throw new InvalidOperationException("The shared monster UI theme is missing.");
            string[] names={"Home/Home","World Map/World Map"};
            var scenes=new Scene[names.Length];var opened=new bool[names.Length];
            var codex=new MonsterCodexView[names.Length];
            try
            {
                for(int i=0;i<names.Length;i++)
                {
                    string path=Root+names[i]+".unity";scenes[i]=SceneManager.GetSceneByPath(path);
                    opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                    var roots=scenes[i].GetRootGameObjects();
                    codex[i]=roots.SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var c=new SerializedObject(codex[i]);
                    var growth=(RectTransform)c.FindProperty("_monsterGrowth").objectReferenceValue;
                    if(growth==null||growth.Find("Monster Growth Stats Panel")==null)
                        throw new InvalidOperationException("The authored monster growth controls are incomplete: "+path);
                    foreach(string name in new[]{"Offence","Defence","Hp","Critical"})
                        if(growth.Find("Monster Stat "+name)==null)throw new InvalidOperationException("Missing growth row "+name+" in "+path);
                }
                for(int i=0;i<names.Length;i++)
                {
                    var c=new SerializedObject(codex[i]);
                    var growth=(RectTransform)c.FindProperty("_monsterGrowth").objectReferenceValue;
                    var label=growth.Find("Monster Element Matchups")?.GetComponent<Text>()??
                        CommerceUi.Text("Monster Element Matchups",growth,string.Empty,theme,.04f,.005f,.96f,.145f,24);
                    label.alignment=TextAnchor.MiddleLeft;label.fontSize=label.resizeTextMaxSize=30;label.resizeTextForBestFit=false;
                    label.color=CommerceUi.Ink;
                    label.raycastTarget=false;label.gameObject.SetActive(false);CommerceUi.Region(label.rectTransform,.04f,.005f,.96f,.145f);
                    c.FindProperty("_monsterElementMatchups").objectReferenceValue=label;c.ApplyModifiedPropertiesWithoutUndo();
                    ArrangeGrowthMatchups(growth);
                    var notice=(Text)c.FindProperty("_monsterSkillNotice").objectReferenceValue;
                    if(notice!=null){notice.color=CommerceUi.Ink;notice.alignment=TextAnchor.MiddleLeft;notice.resizeTextForBestFit=false;}

                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+scenes[i].path);
                }
            }
            finally {for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        [MenuItem("Tools/Aevareth/Project/Author Monster Family Overview")]
        public static void AuthorFamilyOverview()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null||theme.Paper==null||theme.Border==null)throw new InvalidOperationException("The monster UI theme is incomplete.");
            string[] names={"Home/Home","World Map/World Map"};
            var scenes=new Scene[names.Length];var opened=new bool[names.Length];
            var views=new MonsterCodexView[names.Length];
            try
            {
                for(int i=0;i<names.Length;i++)
                {
                    string path=Root+names[i]+".unity";scenes[i]=SceneManager.GetSceneByPath(path);
                    opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);
                    var scroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                    var grid=(RectTransform)data.FindProperty("_statsGrid").objectReferenceValue;
                    if(scroll==null||scroll.content==null||grid==null||grid.parent!=scroll.content||grid.Find("Monster Stats Table")==null)
                        throw new InvalidOperationException("The authored overview is incomplete in "+path);
                    foreach(string stat in new[]{"HP","Offence","Defence","Critical"})
                        if(grid.Find("Monster Stat Icon "+stat)==null||grid.Find("Stat "+stat)==null||grid.Find("Stat "+stat+" Value")==null)
                            throw new InvalidOperationException("The overview stat "+stat+" is missing in "+path);
                }
                for(int i=0;i<views.Length;i++)
                {
                    var data=new SerializedObject(views[i]);
                    var scroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                    var grid=(RectTransform)data.FindProperty("_statsGrid").objectReferenceValue;
                    var panel=scroll.content.Find("Monster Family Story Panel") as RectTransform;
                    if(panel==null)panel=CommerceUi.Surface("Monster Family Story Panel",scroll.content,theme).rectTransform;
                    var storyFace=panel.GetComponent<Image>();storyFace.raycastTarget=false;storyFace.type=Image.Type.Sliced;
                    var oldFrame=panel.Find("Gilded Frame");if(oldFrame!=null)oldFrame.gameObject.SetActive(false);
                    string[] elements={"grass","water","fire","air","electric","ice","light","dark","poison","psychic"};
                    var skins=elements.Select(element=>AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Skills/ElementalSkillCard_"+element+".png")).ToArray();
                    if(skins.Any(sprite=>sprite==null))throw new InvalidOperationException("An elemental story frame is missing.");
                    storyFace.sprite=skins[0];
                    var art=AuthorOverviewArt(panel,"Family Story Artwork","Family Story Background",theme.Terrace,.72f,.10f,.96f,.90f,.48f);
                    var heading=panel.Find("Family Story Heading")?.GetComponent<Text>()??CommerceUi.Text("Family Story Heading",panel,"Family Story",theme,.05f,.67f,.95f,.94f,40,true);
                    heading.text="Family Story";heading.alignment=TextAnchor.MiddleLeft;heading.resizeTextForBestFit=false;
                    CommerceUi.Region(heading.rectTransform,.07f,.67f,.70f,.94f);
                    var rule=panel.Find("Family Story Divider")?.GetComponent<Image>()??CommerceUi.Art("Family Story Divider",panel,GildedArtBuilder.Sprite("Divider"),.05f,.62f,.58f,.67f);
                    rule.preserveAspect=false;rule.raycastTarget=false;
                    var story=panel.Find("Monster Family Story")?.GetComponent<Text>()??CommerceUi.Text("Monster Family Story",panel,"",theme,.05f,.10f,.95f,.60f,32);
                    story.alignment=TextAnchor.UpperLeft;story.resizeTextForBestFit=false;story.verticalOverflow=VerticalWrapMode.Overflow;
                    CommerceUi.Region(story.rectTransform,.07f,.10f,.69f,.60f);
                    panel.gameObject.SetActive(false);
                    data.FindProperty("_familyStoryPanel").objectReferenceValue=panel;
                    data.FindProperty("_familyStory").objectReferenceValue=story;
                    data.FindProperty("_familyStoryArt").objectReferenceValue=art;
                    Array(data,"_familyStorySkins",skins);
                    var habitat=scroll.content.Find("Monster Habitat Panel") as RectTransform;
                    if(habitat==null)habitat=CommerceUi.Surface("Monster Habitat Panel",scroll.content,theme).rectTransform;
                    habitat.GetComponent<Image>().raycastTarget=false;
                    var habitatHeading=habitat.Find("Monster Habitat Heading")?.GetComponent<Text>()??CommerceUi.Text("Monster Habitat Heading",habitat,"Habitat",theme,.08f,.72f,.92f,.93f,32,true);
                    habitatHeading.text="Habitat";habitatHeading.alignment=TextAnchor.MiddleLeft;habitatHeading.resizeTextForBestFit=false;
                    var habitatValue=habitat.Find("Monster Habitat")?.GetComponent<Text>()??CommerceUi.Text("Monster Habitat",habitat,"",theme,.08f,.44f,.92f,.70f,30);
                    habitatValue.alignment=TextAnchor.UpperLeft;habitatValue.resizeTextForBestFit=false;habitatValue.verticalOverflow=VerticalWrapMode.Overflow;
                    var habitatArt=AuthorOverviewArt(habitat,"Monster Habitat Artwork","Monster Habitat Background",theme.Terrace,.04f,.04f,.96f,.41f,.72f);
                    habitat.gameObject.SetActive(false);
                    data.FindProperty("_monsterHabitatPanel").objectReferenceValue=habitat;
                    data.FindProperty("_monsterHabitat").objectReferenceValue=habitatValue;
                    data.FindProperty("_monsterHabitatArt").objectReferenceValue=habitatArt;
                    var formLabel=(Text)data.FindProperty("_formLabel").objectReferenceValue;
                    if(formLabel==null)throw new InvalidOperationException("The evolution heading is missing.");
                    var evolutionRule=formLabel.transform.Find("Evolution Divider")?.GetComponent<Image>()??CommerceUi.Art("Evolution Divider",formLabel.transform,GildedArtBuilder.Sprite("Divider"),.40f,.43f,.98f,.58f);
                    evolutionRule.preserveAspect=false;evolutionRule.raycastTarget=false;
                    data.FindProperty("_monsterStatsGridHeight").floatValue=180f;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    string[] stats={"HP","Offence","Defence","Critical"};
                    for(int index=0;index<stats.Length;index++)
                    {
                        int column=index%2,row=index/2;float left=column*.5f,bottom=.5f-row*.5f,top=bottom+.5f;
                        CommerceUi.Region((RectTransform)grid.Find("Monster Stat Icon "+stats[index]),left+.025f,bottom+.08f,left+.095f,top-.08f);
                        CommerceUi.Region((RectTransform)grid.Find("Stat "+stats[index]),left+.12f,bottom,left+.32f,top);
                        CommerceUi.Region((RectTransform)grid.Find("Stat "+stats[index]+" Value"),left+.33f,bottom,left+.475f,top);
                    }
                    var table=grid.Find("Monster Stats Table");
                    var horizontal=table.Find("Monster Stat Divider 1") as RectTransform;
                    var vertical=table.Find("Monster Stat Divider 2") as RectTransform;
                    var old=table.Find("Monster Stat Divider 3") as RectTransform;
                    if(horizontal==null||vertical==null||old==null)throw new InvalidOperationException("The existing overview dividers are incomplete.");
                    CommerceUi.Region(horizontal,.04f,.497f,.96f,.503f);horizontal.gameObject.SetActive(true);
                    CommerceUi.Region(vertical,.4985f,.10f,.5015f,.90f);vertical.gameObject.SetActive(true);old.gameObject.SetActive(false);
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+scenes[i].path);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        private static Image AuthorOverviewArt(RectTransform parent,string slotName,string imageName,Sprite sprite,float left,float bottom,float right,float top,float opacity)
        {
            var image=parent.Find(imageName)?.GetComponent<Image>();
            var slot=parent.Find(slotName) as RectTransform;
            if(slot==null)slot=CommerceUi.Rect(slotName,parent,left,bottom,right,top);
            CommerceUi.Region(slot,left,bottom,right,top);
            if(slot.GetComponent<RectMask2D>()==null)slot.gameObject.AddComponent<RectMask2D>();
            if(image==null)image=slot.Find(imageName)?.GetComponent<Image>();
            if(image==null)image=CommerceUi.Art(imageName,slot,sprite,0,0,1,1);
            if(image.transform.parent!=slot)image.transform.SetParent(slot,false);
            CommerceUi.Region(image.rectTransform,0,0,1,1);
            var fitter=image.GetComponent<AspectRatioFitter>()??image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            if(sprite!=null)fitter.aspectRatio=sprite.rect.width/sprite.rect.height;
            image.color=new Color(1,1,1,opacity);image.raycastTarget=false;slot.SetAsFirstSibling();return image;
        }

        /// <summary>Capture the owned collection and its confirmation with isolated test data.</summary>
        public static void RenderMonsterCollectionActionsPreview()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string token = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(output) ||
                (Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
                    .StartsWith(Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A scoped test session and preview output outside Assets are required.");
            Directory.CreateDirectory(output);
            string fixture = Path.Combine(output, "collection-preview-profile.json");
            if (File.Exists(fixture)) throw new InvalidOperationException("Preview fixture already exists; use a new output directory.");
            File.WriteAllText(fixture, "{\"version\":14,\"activeMonsterId\":\"leafkit\",\"equippedMonsterIds\":[\"leafkit\",\"flampio\"],\"capturedMonsterIds\":[\"aquafin\",\"flampio\"]}");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Home/Home.unity", OpenSceneMode.Single);
                var canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
                var view = canvas.GetComponentInChildren<MonsterCodexView>(true);
                if (view == null || canvas.worldCamera == null) throw new InvalidOperationException("The saved collection view or camera is missing.");
                view.Open(new WorldSession(fixture), "leafkit", null);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var select = typeof(MonsterCodexView).GetMethod("SelectLibraryTab", flags);
                if (select == null) throw new InvalidOperationException("The collection tab is missing.");
                select.Invoke(view, new object[] { true });
                int[] widths = { 540, 540, 660 }; int[] heights = { 960, 1200, 880 };
                for (int i = 0; i < widths.Length; i++)
                    StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, widths[i], heights[i],
                        Path.Combine(output, "collection-" + widths[i] + "x" + heights[i] + ".png"), view.ApplyLayout);
                var reserve = view.GetComponentsInChildren<MonsterCodexCard>(true).Single(card => card.name == "CodexEntry_aquafin");
                if (reserve.RemoveButton == null || !reserve.RemoveButton.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("The collection remove action is not available on the preview reserve.");
                reserve.RemoveButton.onClick.Invoke();
                var confirm = new SerializedObject(view).FindProperty("_removeConfirmRoot").objectReferenceValue as GameObject;
                if (confirm == null || !confirm.activeInHierarchy)
                    throw new InvalidOperationException("The library removal confirmation did not open.");
                StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, 540, 960,
                    Path.Combine(output, "collection-remove-confirm.png"), view.ApplyLayout);
                view.Close();
            }
            finally { StartupSceneBuilder.RestoreScenes(previous); }
        }

        /// <summary>Capture the saved Home and shared monster views with an isolated three-monster fixture.</summary>
        public static void RenderHomeAndMonsterViews()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string sessionToken=Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrWhiteSpace(sessionToken)||string.IsNullOrWhiteSpace(output)||
               (Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar)
                   .StartsWith(Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A scoped test session and preview output outside Assets are required.");
            Directory.CreateDirectory(output);
            string fixture=Path.Combine(output,"preview-profile.json");
            if(File.Exists(fixture))throw new InvalidOperationException("Preview fixture already exists; use a new output directory.");
            File.WriteAllText(fixture,"{\"version\":11,\"activeMonsterId\":\"leafkit\",\"capturedMonsterIds\":[\"aquafin\",\"flampio\"]}");
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(Root+"Home/Home.unity",OpenSceneMode.Single);
                var canvas=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Canvas>()).Single();
                var home=canvas.GetComponent<HomeScreen>();var hub=canvas.GetComponent<HomeHubScreen>();
                var gallery=canvas.GetComponentInChildren<MonsterRestCollection>(true);
                var view=canvas.GetComponentInChildren<MonsterCodexView>(true);
                var catalog=AssetDatabase.FindAssets("t:MonsterDefinition").Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).Where(monster=>monster!=null).ToArray();
                var session=new WorldSession(fixture);var active=catalog.Single(monster=>monster.Id=="leafkit");
                if(home==null||hub==null||gallery==null||view==null||canvas.worldCamera==null||
                   session.GetOwnedMonsters("leafkit",catalog).Count!=3)
                    throw new InvalidOperationException("The saved Home presentation or three-monster fixture is incomplete.");
                var homeData=new SerializedObject(home);
                ((Image)homeData.FindProperty("_starterPortrait").objectReferenceValue).sprite=active.Front;
                ((Text)homeData.FindProperty("_starterName").objectReferenceValue).text=active.DisplayName;
                hub.RefreshParty(session,active);gallery.Bind(session,"leafkit",catalog);hub.ShowHome();
                var scroll=(ScrollRect)new SerializedObject(gallery).FindProperty("_scroll").objectReferenceValue;
                Action<float,string> renderHome=(position,name)=>StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,1080,1920,
                    Path.Combine(output,name),()=>{hub.ApplyLayout();Canvas.ForceUpdateCanvases();scroll.horizontalNormalizedPosition=position;});
                renderHome(0,"home-collection-start.png");renderHome(1,"home-collection-end.png");
                if(!view.OpenDetail(session,"leafkit","leafkit",null))
                    throw new InvalidOperationException("The saved monster view could not be opened.");
                var showTab=typeof(MonsterCodexView).GetMethod("ShowMonsterTab",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                if(showTab==null)throw new InvalidOperationException("The monster view tabs are unavailable.");
                string[] names={"overview","skills","growth"};
                for(int i=0;i<names.Length;i++)
                {
                    showTab.Invoke(view,new object[]{i});
                    StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,1080,1920,Path.Combine(output,"monster-"+names[i]+".png"),view.ApplyLayout);
                    if(i==0)
                    {
                        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                        typeof(MonsterCodexView).GetMethod("RequestCollectionRemoval",flags).Invoke(view,null);
                        StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,1080,1920,Path.Combine(output,"monster-remove-confirm.png"),view.ApplyLayout);
                        typeof(MonsterCodexView).GetMethod("CancelCollectionRemoval",flags).Invoke(view,null);
                    }
                    if(i==1)
                    {
                        var data=new SerializedObject(view);var panels=data.FindProperty("_skillPanels");
                        var locked=Enumerable.Range(0,panels.arraySize)
                            .Select(index=>panels.GetArrayElementAtIndex(index).objectReferenceValue as SkillCardPanel)
                            .Where(panel=>panel!=null&&panel.gameObject.activeSelf&&
                                ((Image)new SerializedObject(panel).FindProperty("_libraryLockIcon").objectReferenceValue).gameObject.activeSelf)
                            .Skip(2).First();
                        var skillScroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                        StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,1080,1920,Path.Combine(output,"monster-skills-locked.png"),
                            ()=>{view.ApplyLayout();Canvas.ForceUpdateCanvases();CommerceUi.Reveal(skillScroll,locked.gameObject);});
                    }
                }
                view.Close();
            }
            finally{StartupSceneBuilder.RestoreScenes(previous);}
        }

        public static void RenderElementMatchupsPreview()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string sessionToken=Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrEmpty(sessionToken)||string.IsNullOrWhiteSpace(output)||
               (Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar)
                   .StartsWith(Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A scoped test session and preview output outside Assets are required.");
            Directory.CreateDirectory(output);
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(Root+"Home/Home.unity",OpenSceneMode.Single);
                var canvas=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Canvas>()).Single();
                var home=canvas.GetComponent<HomeScreen>();var view=canvas.GetComponentInChildren<MonsterCodexView>(true);
                var session=new WorldSession();
                if(home==null||canvas.worldCamera==null||view==null||!view.OpenDetail(session,"leafkit","leafkit",null))
                    throw new InvalidOperationException("The saved Home monster presentation is incomplete.");
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(MonsterCodexView).GetMethod("ShowMonsterTab",flags).Invoke(view,new object[]{2});
                StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,540,960,Path.Combine(output,"monster-growth.png"),view.ApplyLayout);
                view.SetTab(true);
                var skill=BattleSkills.NativeLearnset(MapElement.Fire).First(item=>item.PowerPercent>0&&item.UnlockLevel==40);
                int skillIndex=Enumerable.Range(0,BattleSkills.All.Count).First(i=>BattleSkills.All[i]==skill);
                typeof(MonsterCodexView).GetMethod("ChooseMonsterSkill",flags).Invoke(view,new object[]{skillIndex});
                var data=new SerializedObject(view);var scroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                var notice=(Text)data.FindProperty("_monsterSkillNotice").objectReferenceValue;
                view.ApplyLayout();CommerceUi.Reveal(scroll,notice.gameObject);
                StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,540,960,Path.Combine(output,"monster-skill-details.png"),view.ApplyLayout);
                view.Close();
            }
            finally{StartupSceneBuilder.RestoreScenes(previous);}
        }

        private static void ArrangeGrowthMatchups(RectTransform growth)
        {
            CommerceUi.Region((RectTransform)growth.Find("Monster Growth Stats Panel"),.02f,.15f,.98f,.80f);
            string[] names={"Offence","Defence","Hp","Critical"};
            for(int i=0;i<names.Length;i++)
            {
                float top=.79f-i*.16f;
                CommerceUi.Region((RectTransform)growth.Find("Monster Stat "+names[i]),.04f,top-.16f,.96f,top);
            }
        }

        [MenuItem("Tools/Aevareth/Project/Style Approved Monster View")]
        public static void StyleApprovedMonsterView()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var elements=Elements.All.Select(element=>FantasyUiStyle.Sprite("Elements/element_"+
                (element==MapElement.Grass?"land":element.ToString().ToLowerInvariant())+".png")).ToArray();
            var fade=FantasyUiStyle.Sprite("Backgrounds/readability_gradient.png");
            var flip=ImportMonsterFlipIcon();
            var plus=ImportMonsterPlusIcon();
            string[] names={"Home/Home","World Map/World Map"};
            var scenes=new Scene[names.Length];var opened=new bool[names.Length];
            var views=new MonsterCodexView[names.Length];
            try
            {
                for(int i=0;i<names.Length;i++)
                {
                    string path=Root+names[i]+".unity";scenes[i]=SceneManager.GetSceneByPath(path);
                    opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    StyleApprovedDetail(new SerializedObject(views[i]),plus,true);
                    EnhanceMonsterDetail(new SerializedObject(views[i]),elements,fade,flip,true);
                }
                for(int i=0;i<names.Length;i++)
                {
                    StyleApprovedDetail(new SerializedObject(views[i]),plus,false);
                    EnhanceMonsterDetail(new SerializedObject(views[i]),elements,fade,flip,false);
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+scenes[i].path);
                }
            }
            finally {for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }

        private static Sprite ImportMonsterFlipIcon()
        {
            const string path="Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Navigation/nav_monster_flip.png";
            if(!File.Exists(path))throw new InvalidOperationException("The authored monster flip icon is missing: "+path);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)throw new InvalidOperationException("The monster flip texture could not be imported.");
            if(importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single||!importer.alphaIsTransparency)
            {
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.alphaIsTransparency=true;importer.SaveAndReimport();
            }
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return sprite!=null?sprite:throw new InvalidOperationException("The monster flip sprite could not be loaded.");
        }

        private static Sprite ImportMonsterPlusIcon()
        {
            const string path="Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Stats/stat_plus.png";
            if(!File.Exists(path))throw new InvalidOperationException("The authored monster growth icon is missing: "+path);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)throw new InvalidOperationException("The monster growth icon could not be imported.");
            if(importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single||!importer.alphaIsTransparency)
            {
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.alphaIsTransparency=true;importer.SaveAndReimport();
            }
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return sprite!=null?sprite:throw new InvalidOperationException("The monster growth sprite could not be loaded.");
        }

        private static void EnhanceMonsterDetail(SerializedObject data,Sprite[] elements,Sprite fade,Sprite flip,bool validateOnly)
        {
            var detail=(GameObject)data.FindProperty("_detail").objectReferenceValue;
            var hero=(RectTransform)data.FindProperty("_monsterHeroSlot").objectReferenceValue;
            var title=(Text)data.FindProperty("_detailTitle").objectReferenceValue;
            var metadata=(Text)data.FindProperty("_detailElement").objectReferenceValue;
            var close=(Button)data.FindProperty("_detailBack").objectReferenceValue;
            var flipButton=(Button)data.FindProperty("_backArt").objectReferenceValue;
            var theme=CommerceUiTheme.Load();
            var iconProperty=data.FindProperty("_monsterElementIcon");
            var iconsProperty=data.FindProperty("_monsterElementIcons");
            if(detail==null||hero==null||title==null||metadata==null||close==null||flipButton==null||
               iconProperty==null||iconsProperty==null||elements==null||elements.Length!=Elements.All.Count||
               elements.Any(sprite=>sprite==null)||fade==null||flip==null||theme==null||theme.Circle==null||flipButton.GetComponent<Image>()==null||
               flipButton.GetComponentInChildren<Text>(true)==null)
                throw new InvalidOperationException("The shared monster view is missing an enhancement binding.");
            foreach(var item in new[]{(hero,"Monster Hero Fade Top"),(hero,"Monster Hero Fade Bottom"),
                                      ((RectTransform)detail.transform,"Monster Element Icon"),((RectTransform)flipButton.transform,"Monster Flip Icon"),
                                      ((RectTransform)flipButton.transform,"Monster Flip Backing")})
            {
                var child=item.Item1.Find(item.Item2);
                if(child!=null&&child.GetComponent<Image>()==null)throw new InvalidOperationException("The authored monster view image is invalid: "+item.Item2);
            }
            if(validateOnly)return;

            var shade=hero.Find("Monster Identity Shade");
            if(shade is RectTransform shadeRect)CommerceUi.Region(shadeRect,.03f,.70f,.97f,.99f);
            if(shade!=null)shade.gameObject.SetActive(false);
            AuthorFade(hero,"Monster Hero Fade Top",fade,.66f,1f,true);
            AuthorFade(hero,"Monster Hero Fade Bottom",fade,0f,.20f,false);
            title.alignment=metadata.alignment=TextAnchor.MiddleCenter;
            title.color=metadata.color=Color.white;
            AuthorIdentityShadow(title);AuthorIdentityShadow(metadata);
            var iconTransform=detail.transform.Find("Monster Element Icon");
            var elementIcon=iconTransform!=null?iconTransform.GetComponent<Image>():
                CommerceUi.Art("Monster Element Icon",detail.transform,elements[0],.04f,.80f,.16f,.92f);
            elementIcon.preserveAspect=true;elementIcon.raycastTarget=false;elementIcon.gameObject.SetActive(false);
            iconProperty.objectReferenceValue=elementIcon;iconsProperty.arraySize=elements.Length;
            for(int i=0;i<elements.Length;i++)iconsProperty.GetArrayElementAtIndex(i).objectReferenceValue=elements[i];

            GameCloseButtonGraphic.Author(close);
            foreach(Transform child in flipButton.transform)
                if(child.name!="Label"&&child.name!="Monster Flip Icon"&&child.name!="Monster Flip Backing")child.gameObject.SetActive(false);
            flipButton.GetComponentInChildren<Text>(true).enabled=false;
            var hit=flipButton.GetComponent<Image>();hit.sprite=hit.overrideSprite=null;hit.color=Color.clear;hit.raycastTarget=true;
            var backingTransform=flipButton.transform.Find("Monster Flip Backing");
            var backing=backingTransform!=null?backingTransform.GetComponent<Image>():
                CommerceUi.Art("Monster Flip Backing",flipButton.transform,theme.Circle,.05f,.05f,.95f,.95f);
            backing.sprite=theme.Circle;backing.color=CommerceUi.Ink;backing.preserveAspect=true;backing.raycastTarget=false;
            backing.enabled=true;backing.gameObject.SetActive(true);CommerceUi.Region(backing.rectTransform,.05f,.05f,.95f,.95f);
            backing.transform.SetAsFirstSibling();
            var artTransform=flipButton.transform.Find("Monster Flip Icon");
            var art=artTransform!=null?artTransform.GetComponent<Image>():
                CommerceUi.Art("Monster Flip Icon",flipButton.transform,flip,.15f,.15f,.85f,.85f);
            art.sprite=flip;art.color=Color.white;art.preserveAspect=true;art.raycastTarget=false;art.enabled=true;art.gameObject.SetActive(true);
            CommerceUi.Region(art.rectTransform,.10f,.10f,.90f,.90f);art.transform.SetAsLastSibling();
            flipButton.targetGraphic=art;flipButton.transition=Selectable.Transition.ColorTint;
            var colors=flipButton.colors;colors.normalColor=Color.white;colors.highlightedColor=colors.selectedColor=new Color(1f,.92f,.72f);
            colors.pressedColor=new Color(.72f,.65f,.48f);colors.disabledColor=new Color(.65f,.65f,.65f,.45f);flipButton.colors=colors;
            title.transform.SetAsLastSibling();metadata.transform.SetAsLastSibling();elementIcon.transform.SetAsLastSibling();
            flipButton.transform.SetAsLastSibling();close.transform.SetAsLastSibling();
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorFade(RectTransform hero,string name,Sprite sprite,float bottom,float top,bool invert)
        {
            var child=hero.Find(name);
            var image=child!=null?child.GetComponent<Image>():CommerceUi.Art(name,hero,sprite,0,bottom,1,top);
            image.sprite=sprite;image.color=Color.white;image.preserveAspect=false;image.raycastTarget=false;image.enabled=true;
            image.gameObject.SetActive(true);CommerceUi.Region(image.rectTransform,0,bottom,1,top);
            image.rectTransform.localRotation=Quaternion.Euler(0,0,invert?180f:0f);image.transform.SetAsLastSibling();
        }

        private static void AuthorIdentityShadow(Text text)
        {
            var shadow=text.GetComponent<Shadow>()??text.gameObject.AddComponent<Shadow>();
            shadow.effectColor=new Color(.01f,.02f,.03f,.9f);shadow.effectDistance=new Vector2(1f,-2f);
        }

        private static void StyleApprovedDetail(SerializedObject data,Sprite plus,bool validateOnly)
        {
            var title=(Text)data.FindProperty("_detailTitle").objectReferenceValue;
            var metadata=(Text)data.FindProperty("_detailElement").objectReferenceValue;
            var hero=(RectTransform)data.FindProperty("_monsterHeroSlot").objectReferenceValue;
            var grid=(RectTransform)data.FindProperty("_statsGrid").objectReferenceValue;
            var height=data.FindProperty("_monsterStatsGridHeight");
            var compactPoints=data.FindProperty("_monsterCompactGrowthPoints");
            var growth=(RectTransform)data.FindProperty("_monsterGrowth").objectReferenceValue;
            var points=(Text)data.FindProperty("_monsterGrowthPoints").objectReferenceValue;
            var hp=(RectTransform)data.FindProperty("_monsterHpBar").objectReferenceValue;
            var body=(Text)data.FindProperty("_detailBody").objectReferenceValue;
            var notesProperty=data.FindProperty("_monsterFieldNotesPanel");
            var scroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
            var libraryScroll=(ScrollRect)data.FindProperty("_monsterScroll").objectReferenceValue;
            var theme=CommerceUiTheme.Load();
            if(title==null||metadata==null||hero==null||grid==null||height==null||compactPoints==null||growth==null||points==null||hp==null||
               body==null||notesProperty==null||scroll==null||scroll.content==null||scroll.verticalScrollbar==null||
               libraryScroll==null||libraryScroll.verticalScrollbar==null||plus==null||theme==null||theme.Paper==null||theme.Border==null)
                throw new InvalidOperationException("The authored monster view is incomplete.");
            if(body.transform.parent!=scroll.content||grid.parent!=scroll.content)
                throw new InvalidOperationException("The overview sections must belong to the shared detail scroll content.");
            foreach(var item in new[]{(grid,"Monster Stats Table"),(scroll.content,"Monster Field Notes Panel")})
            {
                var existing=item.Item1.Find(item.Item2);
                if(existing!=null&&existing.GetComponent<Image>()==null)
                    throw new InvalidOperationException("An overview section panel is invalid: "+item.Item2);
            }

            var tabs=data.FindProperty("_monsterTabButtons");
            var indicators=data.FindProperty("_monsterTabIndicators");
            var tabSelected=data.FindProperty("_monsterTabSelected");var tabUnselected=data.FindProperty("_monsterTabUnselected");
            if(tabs==null||tabs.arraySize!=3||indicators==null||indicators.arraySize!=3||tabSelected==null||tabUnselected==null)
                throw new InvalidOperationException("The three monster view tabs and indicators are required.");
            var buttons=new Button[tabs.arraySize];var tabLabels=new Text[tabs.arraySize];var tabIndicators=new Image[tabs.arraySize];
            for(int i=0;i<tabs.arraySize;i++)
            {
                buttons[i]=(Button)tabs.GetArrayElementAtIndex(i).objectReferenceValue;
                if(buttons[i]==null||buttons[i].image==null)throw new InvalidOperationException("A monster view tab is missing.");
                tabLabels[i]=buttons[i].GetComponentInChildren<Text>(true);
                var marker=indicators.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                tabIndicators[i]=marker!=null?marker.GetComponent<Image>():null;
                if(tabLabels[i]==null||tabIndicators[i]==null||!marker.transform.IsChildOf(buttons[i].transform))
                    throw new InvalidOperationException("A monster view tab label or indicator is missing.");
                var tabFrame=buttons[i].transform.Find("Approved Tab Frame");
                if(tabFrame!=null&&tabFrame.GetComponent<Image>()==null)throw new InvalidOperationException("A monster view tab frame is invalid.");
            }
            string[] stats={"HP","Offence","Defence","Critical"};
            var icons=new RectTransform[stats.Length];var labels=new RectTransform[stats.Length];var values=new RectTransform[stats.Length];
            for(int i=0;i<stats.Length;i++)
            {
                icons[i]=grid.Find("Monster Stat Icon "+stats[i]) as RectTransform;
                labels[i]=grid.Find("Stat "+stats[i]) as RectTransform;
                values[i]=grid.Find("Stat "+stats[i]+" Value") as RectTransform;
                if(icons[i]==null||labels[i]==null||values[i]==null)throw new InvalidOperationException("A monster stat row is missing: "+stats[i]);
            }
            string[] growthNames={"Offence","Defence","Hp","Critical"};
            var growthRows=new RectTransform[growthNames.Length];var growthButtons=new Button[growthNames.Length];
            for(int i=0;i<growthRows.Length;i++)
            {
                growthRows[i]=growth.Find("Monster Stat "+growthNames[i]) as RectTransform;
                if(growthRows[i]==null||growthRows[i].Find("Monster Stat Label")==null||growthRows[i].Find("Monster Stat Icon")==null||growthRows[i].GetComponent<Image>()==null)
                    throw new InvalidOperationException("A monster growth row is missing: "+growthNames[i]);
                growthButtons[i]=growthRows[i].Find("Monster Allocate "+growthNames[i])?.GetComponent<Button>();
                if(growthButtons[i]==null||growthButtons[i].GetComponent<Image>()==null)
                    throw new InvalidOperationException("A monster growth control is missing: "+growthNames[i]);
                var face=growthButtons[i].transform.Find("Monster Allocate Face");
                if(face!=null&&face.GetComponent<Image>()==null)throw new InvalidOperationException("A monster growth control face is invalid: "+growthNames[i]);
                var icon=growthButtons[i].transform.Find("Monster Allocate Icon");
                if(icon!=null&&icon.GetComponent<Image>()==null)throw new InvalidOperationException("A monster growth control icon is invalid: "+growthNames[i]);
            }
            var hpTrack=hp.Find("Monster HP Track") as RectTransform;
            if(hpTrack==null||hp.Find("Monster HP Label")==null)
                throw new InvalidOperationException("The monster HP display is incomplete.");
            var hpBorder=hpTrack.Find("Monster HP Border");
            if(hpBorder!=null&&hpBorder.GetComponent<Image>()==null)throw new InvalidOperationException("The monster HP border is invalid.");
            var shade=hero.Find("Monster Identity Shade");
            if(shade==null||shade.GetComponent<Image>()==null||!(shade is RectTransform))
                throw new InvalidOperationException("The monster identity backing is missing.");
            foreach(string panelName in new[]{"Monster Growth Points Panel","Monster Growth Stats Panel"})
            {
                var panel=growth.Find(panelName);
                if(panel!=null&&panel.GetComponent<Image>()==null)throw new InvalidOperationException("A growth panel is invalid: "+panelName);
            }
            var existingHeading=growth.Find("Monster Growth Points Heading");
            if(existingHeading!=null&&existingHeading.GetComponent<Text>()==null)throw new InvalidOperationException("The growth points heading is invalid.");
            if(validateOnly)return;

            title.color=CommerceUi.Ink;metadata.color=CommerceUi.Ink;
            metadata.fontSize=36;metadata.resizeTextForBestFit=true;metadata.resizeTextMinSize=24;metadata.resizeTextMaxSize=36;
            metadata.alignment=TextAnchor.MiddleLeft;metadata.gameObject.SetActive(true);
            title.transform.SetAsLastSibling();metadata.transform.SetAsLastSibling();
            var detailBack=(Button)data.FindProperty("_detailBack").objectReferenceValue;
            if(detailBack!=null)detailBack.transform.SetAsLastSibling();
            var shadeImage=shade.GetComponent<Image>();
            shade.gameObject.SetActive(true);shadeImage.color=new Color(.965f,.94f,.86f,.92f);shadeImage.raycastTarget=false;
            CommerceUi.Region((RectTransform)shade,.025f,.70f,.70f,.99f);
            for(int i=0;i<buttons.Length;i++)
            {
                var icon=buttons[i].transform.Find("Tab Icon");if(icon!=null)icon.gameObject.SetActive(false);
                CommerceUi.Region(tabLabels[i].rectTransform,.04f,.08f,.96f,.92f);
                buttons[i].image.sprite=theme.Paper;
                var marker=tabIndicators[i];marker.sprite=null;marker.color=new Color(.045f,.34f,.22f);
                marker.raycastTarget=false;CommerceUi.Region(marker.rectTransform,.018f,.08f,.982f,.92f);
                marker.transform.SetAsFirstSibling();
                var frame=buttons[i].transform.Find("Approved Tab Frame")?.GetComponent<Image>();
                if(frame==null)frame=CommerceUi.Art("Approved Tab Frame",buttons[i].transform,theme.Border,0,0,1,1);
                frame.sprite=theme.Border;frame.preserveAspect=false;frame.type=Image.Type.Sliced;frame.fillCenter=false;frame.pixelsPerUnitMultiplier=3;frame.raycastTarget=false;
                frame.transform.SetAsLastSibling();
            }
            tabSelected.objectReferenceValue=theme.Paper;tabUnselected.objectReferenceValue=theme.Paper;
            var forms=data.FindProperty("_forms");
            for(int i=0;i<forms.arraySize;i++)
            {
                var form=(Button)forms.GetArrayElementAtIndex(i).objectReferenceValue;
                var label=form!=null?form.GetComponentInChildren<Text>(true):null;
                if(label==null)continue;
                label.alignment=TextAnchor.MiddleCenter;label.fontSize=26;label.resizeTextForBestFit=true;
                label.resizeTextMinSize=20;label.resizeTextMaxSize=26;
                CommerceUi.Region(label.rectTransform,.02f,.04f,.98f,.37f);
            }
            var formLabel=(Text)data.FindProperty("_formLabel").objectReferenceValue;
            var equippedLabel=(Text)data.FindProperty("_equippedLabel").objectReferenceValue;
            var skillLabel=scroll!=null&&scroll.content!=null?scroll.content.Find("CodexSkillLibraryLabel")?.GetComponent<Text>():null;
            StyleReadingText(formLabel,theme,36,true);StyleReadingText(equippedLabel,theme,32,true);
            StyleReadingText(skillLabel,theme,32,true);StyleReadingText(body,theme,32,false);
            AuthorOverviewPanels(grid,scroll.content,body,theme,notesProperty);
            MonsterCodexBuilder.HideScrollIndicators(libraryScroll);
            MonsterCodexBuilder.HideScrollIndicators(scroll);
            for(int i=0;i<stats.Length;i++)
            {
                float top=1f-i*.25f,bottom=top-.25f;
                CommerceUi.Region(icons[i],.02f,bottom+.025f,.10f,top-.025f);
                CommerceUi.Region(labels[i],.13f,bottom,.68f,top);
                CommerceUi.Region(values[i],.72f,bottom,.98f,top);
            }
            var hpFace=hp.GetComponent<Image>();if(hpFace!=null){hpFace.color=Color.clear;hpFace.raycastTarget=false;}
            var hpFrame=hp.Find("Gilded Frame");if(hpFrame!=null)hpFrame.gameObject.SetActive(false);
            var hpBorderImage=hpBorder!=null?hpBorder.GetComponent<Image>():CommerceUi.Art("Monster HP Border",hpTrack,theme.Border,0,0,1,1);
            hpBorderImage.sprite=theme.Border;hpBorderImage.preserveAspect=false;hpBorderImage.type=Image.Type.Sliced;
            hpBorderImage.fillCenter=false;hpBorderImage.pixelsPerUnitMultiplier=3;hpBorderImage.raycastTarget=false;
            CommerceUi.Region(hpBorderImage.rectTransform,0,0,1,1);hpBorderImage.transform.SetAsFirstSibling();

            var pointsPanel=GrowthPanel(growth,"Monster Growth Points Panel",theme,.02f,.82f,.98f,.99f);
            bool hasMatchups=data.FindProperty("_monsterElementMatchups").objectReferenceValue!=null;
            var statsPanel=GrowthPanel(growth,"Monster Growth Stats Panel",theme,.02f,hasMatchups?.15f:.04f,.98f,.80f);
            pointsPanel.SetAsFirstSibling();statsPanel.SetAsFirstSibling();
            var growthFace=growth.GetComponent<Image>();if(growthFace!=null){growthFace.color=Color.clear;growthFace.raycastTarget=false;}
            var growthFrame=growth.Find("Gilded Frame");if(growthFrame!=null)growthFrame.gameObject.SetActive(false);
            var heading=existingHeading!=null?existingHeading.GetComponent<Text>():
                CommerceUi.Text("Monster Growth Points Heading",growth,"Available Points",theme,.07f,.92f,.93f,.98f,30,true);
            heading.text="Available Points";heading.alignment=TextAnchor.MiddleLeft;
            CommerceUi.Region(heading.rectTransform,.07f,.92f,.93f,.98f);
            points.alignment=TextAnchor.MiddleLeft;points.fontSize=52;points.resizeTextForBestFit=true;
            points.resizeTextMinSize=24;points.resizeTextMaxSize=52;
            CommerceUi.Region(points.rectTransform,.07f,.83f,.93f,.92f);
            for(int i=0;i<growthRows.Length;i++)
            {
                float step=hasMatchups?.16f:.185f;float top=.79f-i*step,bottom=top-step;
                CommerceUi.Region(growthRows[i],.04f,bottom,.96f,top);
                var face=growthRows[i].GetComponent<Image>();face.color=Color.clear;face.raycastTarget=false;
                var frame=growthRows[i].Find("Gilded Frame");if(frame!=null)frame.gameObject.SetActive(false);
                var button=growthButtons[i];var hit=button.GetComponent<Image>();
                hit.color=Color.clear;hit.raycastTarget=true;
                var icon=button.transform.Find("Monster Allocate Icon")?.GetComponent<Image>();
                if(icon==null)icon=CommerceUi.Art("Monster Allocate Icon",button.transform,plus,.12f,.12f,.88f,.88f);
                icon.sprite=plus;icon.color=Color.white;icon.preserveAspect=true;icon.raycastTarget=false;
                icon.enabled=true;icon.gameObject.SetActive(true);CommerceUi.Region(icon.rectTransform,.12f,.12f,.88f,.88f);
                icon.rectTransform.localRotation=Quaternion.identity;button.targetGraphic=icon;
                foreach(string oldName in new[]{"Monster Allocate Face","Label"})
                {
                    var obsolete=button.transform.Find(oldName);
                    if(obsolete!=null)UnityEngine.Object.DestroyImmediate(obsolete.gameObject);
                }
                button.transition=Selectable.Transition.ColorTint;
                var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=colors.selectedColor=new Color(.8f,.72f,.48f);
                colors.pressedColor=new Color(.65f,.57f,.37f);colors.disabledColor=new Color(.6f,.6f,.6f,.35f);button.colors=colors;
            }
            height.floatValue=300f;compactPoints.boolValue=true;data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorOverviewPanels(RectTransform grid,RectTransform content,Text body,CommerceUiTheme theme,SerializedProperty notesProperty)
        {
            var table=grid.Find("Monster Stats Table") as RectTransform;
            if(table==null)table=CommerceUi.Surface("Monster Stats Table",grid,theme).rectTransform;
            CommerceUi.Region(table,0,0,1,1);table.GetComponent<Image>().raycastTarget=false;table.SetAsFirstSibling();
            for(int i=1;i<4;i++)
            {
                string name="Monster Stat Divider "+i;
                var divider=table.Find(name)?.GetComponent<Image>();
                if(divider==null)divider=CommerceUi.Rect(name,table).gameObject.AddComponent<Image>();
                float y=i*.25f;CommerceUi.Region(divider.rectTransform,.05f,y-.0015f,.95f,y+.0015f);
                divider.color=new Color(.30f,.31f,.25f,.25f);divider.raycastTarget=false;
            }
            var notes=content.Find("Monster Field Notes Panel") as RectTransform;
            if(notes==null)notes=CommerceUi.Surface("Monster Field Notes Panel",content,theme).rectTransform;
            notes.GetComponent<Image>().raycastTarget=false;
            notes.SetAsFirstSibling();
            notes.gameObject.SetActive(body.gameObject.activeSelf);
            notesProperty.objectReferenceValue=notes;
        }

        private static void StyleReadingText(Text text,CommerceUiTheme theme,int size,bool heading)
        {
            if(text==null)return;
            text.color=CommerceUi.Ink;text.alignment=heading?TextAnchor.MiddleLeft:TextAnchor.UpperLeft;
            text.font=(heading?theme.Heading:theme.Body)??text.font;text.fontSize=size;
            text.resizeTextForBestFit=false;
        }

        private static RectTransform GrowthPanel(RectTransform growth,string name,CommerceUiTheme theme,float left,float bottom,float right,float top)
        {
            var panel=growth.Find(name) as RectTransform;
            if(panel==null)panel=CommerceUi.Surface(name,growth,theme,left,bottom,right,top).rectTransform;
            CommerceUi.Region(panel,left,bottom,right,top);panel.GetComponent<Image>().raycastTarget=false;return panel;
        }

        [MenuItem("Tools/Aevareth/Project/Author Shared Monster View")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null||theme.Elements==null||theme.Elements.Length<10||theme.Elements.Any(sprite=>sprite==null))
                throw new InvalidOperationException("The ten authored elemental backgrounds are required.");
            foreach(string name in new[]{"Home/Home","World Map/World Map"})
            {
                string path=Root+name+".unity";var scene=SceneManager.GetSceneByPath(path);
                bool opened=!scene.IsValid()||!scene.isLoaded;
                if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                try
                {
                    var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(view);var detail=(GameObject)data.FindProperty("_detail").objectReferenceValue;
                    if(detail==null)throw new InvalidOperationException("The shared detail view is missing in "+path);
                    if(data.FindProperty("_monsterPresentation").objectReferenceValue!=null)
                    {
                        PrepareDetail(data,detail,theme);
                        EditorSceneManager.MarkSceneDirty(scene);
                        if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save "+path);
                        continue;
                    }
                    var frame=CommerceUi.Rect("Monster View Presentation",detail.transform);
                    frame.SetAsFirstSibling();
                    var heroSlot=CommerceUi.Rect("Monster Hero Slot",frame,0,.66f,1,1);
                    heroSlot.gameObject.AddComponent<RectMask2D>();
                    var background=CommerceUi.Art("Monster Hero Background",heroSlot,theme.Elements[0],0,0,1,1);
                    var fit=background.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=theme.Elements[0].rect.width/theme.Elements[0].rect.height;
                    var hp=CommerceUi.Surface("Monster HP Bar",frame,theme,.08f,.61f,.92f,.66f);
                    var track=CommerceUi.Rect("Monster HP Track",hp.transform,.13f,.27f,.75f,.73f).gameObject.AddComponent<Image>();track.color=new Color(.12f,.20f,.22f);track.raycastTarget=false;
                    var fill=CommerceUi.Rect("Monster HP Fill",track.transform).gameObject.AddComponent<Image>();fill.color=new Color(.16f,.65f,.47f);fill.raycastTarget=false;
                    CommerceUi.Text("Monster HP Label",hp.transform,"HP",theme,.01f,0,.12f,1,28,true);
                    var hpValue=CommerceUi.Text("Monster HP Value",hp.transform,"",theme,.76f,0,.99f,1,28,true);
                    var tabs=CommerceUi.Rect("Monster View Tabs",frame,.04f,.56f,.96f,.61f);
                    var buttons=new Button[3];string[] captions={"Overview","Skills","Growth"};string[] names={"Monster Overview Tab","Monster Skills Tab","Monster Growth Tab"};
                    for(int i=0;i<buttons.Length;i++)buttons[i]=CommerceUi.Button(names[i],tabs,captions[i],theme,i/3f,0,(i+1)/3f,1,null,true,30);
                    var growth=CommerceUi.Surface("Monster Growth",frame,theme,.04f,.05f,.96f,.55f).rectTransform;
                    var points=CommerceUi.Text("Monster Growth Points",growth,"",theme,.04f,.84f,.96f,.98f,32,true);
                    var values=new Text[4];var allocations=new Button[4];string[] stats={"Offence","Defence","Hp","Critical"};
                    for(int i=0;i<stats.Length;i++)
                    {
                        float top=.82f-i*.18f,bottom=top-.16f;
                        var row=CommerceUi.Surface("Monster Stat "+stats[i],growth,theme,.04f,bottom,.96f,top).rectTransform;
                        CommerceUi.Text("Monster Stat Label",row,stats[i]=="Hp"?"HP":stats[i],theme,.04f,.08f,.43f,.92f,30,true).alignment=TextAnchor.MiddleLeft;
                        values[i]=CommerceUi.Text("Monster Stat Value",row,"",theme,.44f,.08f,.72f,.92f,30,true);
                        allocations[i]=CommerceUi.Button("Monster Allocate "+stats[i],row,"+",theme,.77f,.08f,.98f,.92f,null,true,38);
                    }
                    frame.gameObject.SetActive(false);growth.gameObject.SetActive(false);
                    Set(data,"_monsterPresentation",frame.gameObject);Set(data,"_monsterHeroBackground",background);Array(data,"_monsterHeroBackgrounds",theme.Elements);
                    Set(data,"_monsterHpFill",fill.rectTransform);Set(data,"_monsterHpValue",hpValue);Set(data,"_monsterTabs",tabs);Array(data,"_monsterTabButtons",buttons);
                    Set(data,"_monsterGrowth",growth);Set(data,"_monsterGrowthPoints",points);Array(data,"_monsterGrowthValues",values);Array(data,"_monsterGrowthButtons",allocations);
                    data.ApplyModifiedPropertiesWithoutUndo();PrepareDetail(data,detail,theme);EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save "+path);
                }
                finally {if(opened)EditorSceneManager.CloseScene(scene,true);}
            }
        }
        private static void PrepareDetail(SerializedObject data,GameObject detail,CommerceUiTheme theme)
        {
            if(data.FindProperty("_monsterHeroSlot").objectReferenceValue!=null){EnrichDetail(data,detail,theme);FinalizeDetail(data,theme);return;}
            var presentation=((GameObject)data.FindProperty("_monsterPresentation").objectReferenceValue).transform;
            var hero=presentation.Find("Monster Hero Slot") as RectTransform;
            var hp=presentation.Find("Monster HP Bar") as RectTransform;
            var scroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
            if(hero==null||hp==null||scroll==null||scroll.content==null)throw new InvalidOperationException("The shared monster presentation is incomplete.");
            var root=detail.transform;var content=scroll.content;
            foreach(string name in new[]{"CodexDetailElement","CodexMonsterArt","CodexBackArtButton"})
            {
                var child=root.Find(name)??content.Find(name);
                if(child!=null&&child.parent!=root)child.SetParent(root,false);
            }
            foreach(string name in new[]{"CodexDetailBody","CodexFormLabel","CodexDetailStats","Codex Stats Grid","CodexEquippedLabel","Codex Equipped Skills","CodexSkillLibraryLabel"})
            {
                var child=root.Find(name)??content.Find(name);
                if(child!=null&&child.parent!=content)child.SetParent(content,false);
            }
            var forms=data.FindProperty("_forms");var art=new Image[forms.arraySize];
            for(int i=0;i<forms.arraySize;i++)
            {
                var button=(Button)forms.GetArrayElementAtIndex(i).objectReferenceValue;if(button==null)continue;
                if(button.transform.parent!=content)button.transform.SetParent(content,false);
                var existing=button.transform.Find("Evolution Art");
                art[i]=existing!=null?existing.GetComponent<Image>():CommerceUi.Art("Evolution Art",button.transform,null,.12f,.34f,.88f,.96f);
                var label=button.GetComponentInChildren<Text>(true);
                if(label!=null)CommerceUi.Region(label.rectTransform,.03f,.01f,.97f,.34f);
            }
            foreach(string name in new[]{"Portrait Disc","Codex Alchemy"})
            {var child=root.Find(name)??content.Find(name);if(child!=null)child.gameObject.SetActive(false);}
            var face=scroll.GetComponent<Image>();if(face!=null)face.color=Color.clear;
            var title=(Text)data.FindProperty("_detailTitle").objectReferenceValue;
            var metadata=(Text)data.FindProperty("_detailElement").objectReferenceValue;
            if(title!=null){title.color=Color.white;title.transform.SetAsLastSibling();}
            if(metadata!=null){metadata.color=Color.white;metadata.transform.SetAsLastSibling();}
            var close=(Button)data.FindProperty("_detailBack").objectReferenceValue;if(close!=null)close.transform.SetAsLastSibling();
            var notice=CommerceUi.Text("Monster Skill Notice",content,"",theme,0,0,1,1,30);
            notice.alignment=TextAnchor.MiddleLeft;notice.gameObject.SetActive(false);
            Set(data,"_monsterHeroSlot",hero);Set(data,"_monsterHpBar",hp);Set(data,"_unknownHeroBackground",theme.Terrace);
            Set(data,"_monsterSkillNotice",notice);Array(data,"_monsterFormArt",art);data.ApplyModifiedPropertiesWithoutUndo();
            EnrichDetail(data,detail,theme);
            FinalizeDetail(data,theme);
        }
        private static void FinalizeDetail(SerializedObject data,CommerceUiTheme theme)
        {
            if(data.FindProperty("_monsterTabStyleAuthored").boolValue)return;
            var buttons=data.FindProperty("_monsterTabButtons");var icons=new Image[buttons.arraySize];var labels=new Text[buttons.arraySize];
            for(int i=0;i<buttons.arraySize;i++)
            {
                var button=(Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                icons[i]=button.transform.Find("Tab Icon")?.GetComponent<Image>();labels[i]=button.GetComponentInChildren<Text>(true);
                if(icons[i]==null||labels[i]==null)throw new InvalidOperationException("A monster tab icon or label is missing.");
            }
            var forms=data.FindProperty("_forms");
            for(int i=0;i<forms.arraySize;i++)
            {
                var button=(Button)forms.GetArrayElementAtIndex(i).objectReferenceValue;if(button==null)continue;
                var label=button.GetComponentInChildren<Text>(true);if(label==null)continue;
                label.fontSize=24;label.resizeTextForBestFit=true;label.resizeTextMinSize=18;label.resizeTextMaxSize=24;
                CommerceUi.Region(label.rectTransform,.03f,.01f,.97f,.38f);
            }
            Set(data,"_monsterTabSelected",theme.Primary);Set(data,"_monsterTabUnselected",theme.Paper);
            Array(data,"_monsterTabIcons",icons);Array(data,"_monsterTabLabels",labels);
            data.FindProperty("_monsterTabStyleAuthored").boolValue=true;data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void EnrichDetail(SerializedObject data,GameObject detail,CommerceUiTheme theme)
        {
            var authored=data.FindProperty("_monsterTabIndicators");
            if(authored.arraySize==3&&Enumerable.Range(0,3).All(i=>authored.GetArrayElementAtIndex(i).objectReferenceValue!=null))return;
            var presentation=((GameObject)data.FindProperty("_monsterPresentation").objectReferenceValue).transform;
            var hero=presentation.Find("Monster Hero Slot");
            if(hero.Find("Monster Identity Shade")==null)
            {
                var shade=CommerceUi.Rect("Monster Identity Shade",hero,.015f,.70f,.70f,.99f).gameObject.AddComponent<Image>();
                shade.color=new Color(.015f,.035f,.045f,.75f);shade.raycastTarget=false;
            }
            var buttons=data.FindProperty("_monsterTabButtons");var markers=new GameObject[buttons.arraySize];
            string[] tabSprites={"Navigation/nav_codex.png","Stats/stat_attack.png","Navigation/nav_train.png"};
            for(int i=0;i<buttons.arraySize;i++)
            {
                var button=(Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                var marker=button.transform.Find("Selected Tab Indicator");
                if(marker==null)
                {
                    var line=CommerceUi.Rect("Selected Tab Indicator",button.transform,.15f,.03f,.85f,.10f).gameObject.AddComponent<Image>();
                    line.color=new Color(.96f,.80f,.42f);line.raycastTarget=false;marker=line.transform;
                }
                markers[i]=marker.gameObject;
                if(button.transform.Find("Tab Icon")==null)
                {
                    var icon=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/"+tabSprites[i]);
                    if(icon==null)throw new InvalidOperationException("The shared tab icon is missing: "+tabSprites[i]);
                    CommerceUi.Art("Tab Icon",button.transform,icon,.035f,.18f,.26f,.82f);
                    var label=button.GetComponentInChildren<Text>(true);if(label!=null)CommerceUi.Region(label.rectTransform,.28f,.08f,.98f,.92f);
                }
            }
            Array(data,"_monsterTabIndicators",markers);
            var scroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
            var hint=detail.transform.Find("CodexReferenceHint")??scroll.content.Find("CodexReferenceHint");if(hint!=null)hint.gameObject.SetActive(false);
            var equipped=data.FindProperty("_equippedPanels");
            for(int i=0;i<equipped.arraySize;i++)
            {
                var panel=(SkillCardPanel)equipped.GetArrayElementAtIndex(i).objectReferenceValue;
                if(panel==null)continue;var button=panel.GetComponent<Button>();var colors=button.colors;colors.disabledColor=Color.white;button.colors=colors;
            }
            var grid=(RectTransform)data.FindProperty("_statsGrid").objectReferenceValue;
            string[] stats={"HP","Offence","Defence","Critical"};string[] sprites={"Stats/stat_hp.png","Stats/stat_attack.png","Stats/stat_defense.png","States/state_target.png"};
            for(int i=0;i<stats.Length;i++)
            {
                var label=grid.Find("Stat "+stats[i]) as RectTransform;if(label==null)continue;
                var icon=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/"+sprites[i]);
                if(icon==null)throw new InvalidOperationException("The shared stat icon is missing: "+sprites[i]);
                if(grid.Find("Monster Stat Icon "+stats[i])==null)
                {
                    float left=label.anchorMin.x,bottom=label.anchorMin.y,top=label.anchorMax.y;
                    AddStatIcon(grid,"Monster Stat Icon "+stats[i],icon,theme,left,bottom,left+.075f,top);
                    label.anchorMin=new Vector2(left+.08f,bottom);label.offsetMin=label.offsetMax=Vector2.zero;
                }
                var growth=(RectTransform)data.FindProperty("_monsterGrowth").objectReferenceValue;
                var growthName=stats[i]=="HP"?"Hp":stats[i];var row=growth.Find("Monster Stat "+growthName);
                if(row!=null&&row.Find("Monster Stat Icon")==null)
                {
                    AddStatIcon(row,"Monster Stat Icon",icon,theme,.02f,.08f,.15f,.92f);
                    var growthLabel=row.Find("Monster Stat Label") as RectTransform;if(growthLabel!=null)CommerceUi.Region(growthLabel,.17f,.08f,.43f,.92f);
                }
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void AddStatIcon(Transform parent,string name,Sprite sprite,CommerceUiTheme theme,float left,float bottom,float right,float top)
        {
            var slot=CommerceUi.Rect(name,parent,left,bottom,right,top);
            var disc=CommerceUi.Art("Disc",slot,theme.Circle,0,0,1,1);disc.color=CommerceUi.Ink;
            var aspect=disc.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=1;
            CommerceUi.Art("Symbol",disc.transform,sprite,.16f,.16f,.84f,.84f);
        }
        private static void Set(SerializedObject data,string name,UnityEngine.Object value)=>data.FindProperty(name).objectReferenceValue=value;
        private static void Array<T>(SerializedObject data,string name,T[] values) where T:UnityEngine.Object
        {var property=data.FindProperty(name);property.arraySize=values.Length;for(int i=0;i<values.Length;i++)property.GetArrayElementAtIndex(i).objectReferenceValue=values[i];}
    }
}
