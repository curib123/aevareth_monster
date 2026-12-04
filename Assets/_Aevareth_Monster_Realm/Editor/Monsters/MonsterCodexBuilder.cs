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
using static Aevareth.Editor.SanctuaryUi;

namespace Aevareth.Editor
{
    internal static class MonsterCodexBuilder
    {
        private const string SkillCardPrefabPath="Assets/_Aevareth_Monster_Realm/Prefabs/UI/Skills/AevarethElementalSkillCard.prefab";
        internal static void LimitStageButtons()
        {
            foreach (string name in new[] { "Home/Home", "World Map/World Map" })
            {
                string path = "Assets/_Aevareth_Monster_Realm/Scenes/" + name + ".unity";
                string before = File.ReadAllText(path);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var fields = new SerializedObject(view);
                var buttons = fields.FindProperty("_forms");
                var artwork = fields.FindProperty("_monsterFormArt");
                int activeStages = MonsterGrowth.MaxEvolutionStage;
                if (buttons.arraySize == activeStages && artwork.arraySize == activeStages) continue;
                if (buttons.arraySize < activeStages || buttons.arraySize != artwork.arraySize)
                    throw new InvalidOperationException("Missing or mismatched Codex stages in " + name);
                for (int i = activeStages; i < buttons.arraySize; i++)
                {
                    var button = buttons.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                    if (button == null || button.name != "CodexForm_" + (i + 1))
                        throw new InvalidOperationException("Unexpected Codex stage control in " + name);
                    button.gameObject.SetActive(false);
                }
                buttons.arraySize = artwork.arraySize = activeStages;
                fields.ApplyModifiedPropertiesWithoutUndo();
                MonsterStageSizingAuthoring.SaveOnlySceneFields(scene, before, "_forms", "_monsterFormArt", "m_IsActive");
            }
        }

        [MenuItem("Tools/Aevareth/Author Shared Monster Details (Validation Only)")]
        public static void AuthorTrainingActions()
        {
            CommerceShellBuilder.Guard();
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach(string path in new[]{"Home/Home","World Map/World Map"})
                {
                    var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
                    var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(view);
                    if(data.FindProperty("_skillsTab").objectReferenceValue!=null)continue;
                    var detail=(GameObject)data.FindProperty("_detail").objectReferenceValue;
                    var button=CommerceUi.Button("CodexTrainButton",detail.transform,"Train & skills",CommerceUiTheme.Load(),0,0,1,1,null);
                    data.FindProperty("_skillsTab").objectReferenceValue=button;data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                }
            }
            finally{if(setup.Any(item=>item.isLoaded&&item.isActive))EditorSceneManager.RestoreSceneManagerSetup(setup);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }
        internal static MonsterCodexView Build(RectTransform canvas,MonsterDefinition[] catalog)
        {
            var skillTemplate=AssetDatabase.LoadAssetAtPath<GameObject>(SkillCardPrefabPath)?.GetComponent<SkillCardPanel>();
            if(skillTemplate==null)throw new InvalidOperationException("The authored elemental skill card prefab is missing: "+SkillCardPrefabPath);
            Image root=CreateImage("Monster Codex Screen",canvas,null);Stretch(root.rectTransform);root.color=new Color(.006f,.012f,.035f,.99f);root.raycastTarget=true;
            root.gameObject.SetActive(false);
            var view=root.gameObject.AddComponent<MonsterCodexView>();
            var frame=CreateRect("Codex Portrait",root.transform);Place(frame,540,960,1080,1920);
            var surface=frame.gameObject.AddComponent<CanvasGroup>();
            var shell=frame.gameObject.AddComponent<CelestialPanelGraphic>();shell.Shape=CelestialPanelShape.Shell;shell.raycastTarget=true;
            var library=CreateRect("Codex Library",frame);Stretch(library);
            Text title=Label("CodexTitle",library,"Monster Codex",62,true);title.alignment=TextAnchor.MiddleLeft;
            Text progress=Label("CodexProgress",library,"0 / 50 discovered",25);progress.alignment=TextAnchor.MiddleLeft;
            Image track=CreateImage("Discovery Track",library,null);track.color=new Color(.12f,.18f,.31f);
            Image fill=CreateImage("Discovery Fill",track.transform,null);Stretch(fill.rectTransform);fill.color=Gold;fill.rectTransform.anchorMax=new Vector2(0,1);
            InputField search=Search(library);
            Button clear=Button("CodexClearSearch",library,"\u00d7");clear.GetComponentInChildren<Text>().fontSize=44;
            Button filterToggle=Button("CodexFilterToggle",library,string.Empty);
            for(int i=0;i<3;i++)
            {
                Image stroke=CreateImage("Filter Icon Stroke "+i,filterToggle.transform,null);stroke.color=Gold;stroke.raycastTarget=false;
                float half=(.28f-i*.085f);Region(stroke.rectTransform,.5f-half,.69f-i*.19f,.5f+half,.74f-i*.19f);
            }
            RectTransform filterPanel=CreateRect("Codex Filter Panel",library);
            Dropdown element=Filter("CodexElementFilter",filterPanel,new[]{"All elements"}.Concat(Elements.All.Select(Elements.DisplayName)).ToArray());
            Dropdown discovery=Filter("CodexDiscoveryFilter",filterPanel,new[]{"All discoveries","Discovered","Owned","Undiscovered"});
            filterPanel.gameObject.SetActive(false);
            Text results=Label("CodexResults",library,"50 field entries",23);results.color=new Color(.68f,.75f,.89f);results.alignment=TextAnchor.MiddleLeft;
            ScrollRect monsterScroll=CardScroll("Codex Monster Scroll",library);
            var cards=new MonsterCodexCard[catalog.Length];
            for(int i=0;i<cards.Length;i++)
            {
                MonsterCardPanel panel=CelestialPanelBuilder.CreateMonster(monsterScroll.content,"CodexEntry_"+i,catalog);
                var card=panel.gameObject.AddComponent<MonsterCodexCard>();
                var fields=new SerializedObject(card);Set(fields,"_button",panel.Button);Set(fields,"_art",panel.Portrait);Set(fields,"_panel",panel);fields.ApplyModifiedPropertiesWithoutUndo();cards[i]=card;
            }
            Text empty=Label("CodexEmptyState",library,"No field entries found.\nTry another name, element or discovery filter.",34);empty.gameObject.SetActive(false);
            Button close=Button("CodexCloseButton",library,"BACK");
            var detail=CreateRect("Codex Details",frame);Stretch(detail);
            Button detailBack=Button("CodexDetailBack",detail,"\u00d7");detailBack.GetComponentInChildren<Text>().fontSize=58;
            Text detailTitle=Label("CodexDetailTitle",detail,"Monster",64,true);detailTitle.alignment=TextAnchor.MiddleLeft;
            Text detailElement=Label("CodexDetailElement",detail,string.Empty,26);detailElement.alignment=TextAnchor.MiddleLeft;detailElement.color=Gold;
            Image circle=CreateImage("Portrait Disc",detail,AdventureUiBuilder.Circle);circle.color=new Color(.035f,.075f,.14f,.8f);
            var runeRoot=CreateRect("Codex Alchemy",detail);var runes=runeRoot.gameObject.AddComponent<ProgressionCelebrationGraphic>();runes.raycastTarget=false;
            Image monsterArt=CreateImage("CodexMonsterArt",detail,null);monsterArt.raycastTarget=false;
            Button backArt=Button("CodexBackArtButton",detail,"VIEW BACK");
            Button train=CommerceUi.Button("CodexTrainButton",detail,"Train & skills",CommerceUiTheme.Load(),0,0,1,1,null);
            Text formLabel=Label("CodexFormLabel",detail,string.Empty,24);
            var forms=new Button[MonsterGrowth.MaxEvolutionStage];for(int i=0;i<forms.Length;i++){forms[i]=Button("CodexForm_"+(i+1),detail,"STAGE "+(i+1));forms[i].GetComponentInChildren<Text>().fontSize=22;}
            Text body=Label("CodexDetailBody",detail,string.Empty,26);body.alignment=TextAnchor.MiddleCenter;body.horizontalOverflow=HorizontalWrapMode.Wrap;
            Text stats=Label("CodexDetailStats",detail,string.Empty,27);stats.alignment=TextAnchor.MiddleCenter;
            Text equippedLabel=Label("CodexEquippedLabel",detail,"EQUIPPED",26,true);equippedLabel.alignment=TextAnchor.MiddleLeft;equippedLabel.color=Gold;
            RectTransform equippedRoot=CreateRect("Codex Equipped Skills",detail);
            var equippedPanels=new SkillCardPanel[4];
            for(int i=0;i<equippedPanels.Length;i++)equippedPanels[i]=InstantiateSkillCard(skillTemplate,equippedRoot,"Codex Equipped Slot "+(i+1),true);
            Text skillLabel=Label("CodexSkillLibraryLabel",detail,"SKILL LIBRARY \u00b7 120",26,true);skillLabel.alignment=TextAnchor.MiddleLeft;skillLabel.color=Gold;
            ScrollRect skillScroll=CardScroll("Codex Skill Library",detail);
            var skillPanels=new SkillCardPanel[SkillLearning.MaximumSavedProgressionSkills];
            for(int i=0;i<skillPanels.Length;i++)skillPanels[i]=InstantiateSkillCard(skillTemplate,skillScroll.content,"CodexSkill_"+(i+1),false);
            Text reference=Label("CodexReferenceHint",detail,"Read-only archive \u00b7 Learn and equip from Companions",21);reference.color=new Color(.68f,.75f,.89f);
            var serialized=new SerializedObject(view);
            Set(serialized,"_frame",frame);Set(serialized,"_library",library.gameObject);Set(serialized,"_detail",detail.gameObject);Set(serialized,"_surface",surface);
            Set(serialized,"_search",search);Set(serialized,"_element",element);Set(serialized,"_discovery",discovery);
            Set(serialized,"_filterToggle",filterToggle);Set(serialized,"_filterPanel",filterPanel.gameObject);
            Array(serialized,"_cards",cards);Array(serialized,"_forms",forms);Array(serialized,"_catalog",catalog);
            var maps=AssetDatabase.FindAssets("t:MapDefinition",new[]{AdventureUiBuilder.Root+"/Data/Adventure"}).Select(guid=>AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).OrderBy(map=>map.Id,StringComparer.Ordinal).ToArray();
            Array(serialized,"_maps",maps);
            Set(serialized,"_progress",progress);Set(serialized,"_empty",empty);Set(serialized,"_resultLabel",results);Set(serialized,"_progressFill",fill.rectTransform);
            Set(serialized,"_close",close);Set(serialized,"_clear",clear);Set(serialized,"_detailBack",detailBack);Set(serialized,"_backArt",backArt);
            Set(serialized,"_skillsTab",train);
            Set(serialized,"_monsterArt",monsterArt);Set(serialized,"_detailTitle",detailTitle);Set(serialized,"_detailElement",detailElement);Set(serialized,"_formLabel",formLabel);Set(serialized,"_detailBody",body);Set(serialized,"_detailScroll",skillScroll);Set(serialized,"_monsterScroll",monsterScroll);Set(serialized,"_runes",runes);
            Set(serialized,"_stats",stats);Set(serialized,"_equippedLabel",equippedLabel);Set(serialized,"_equippedRoot",equippedRoot);Array(serialized,"_equippedPanels",equippedPanels);Array(serialized,"_skillPanels",skillPanels);
            Sprite[] sprites=catalog.SelectMany(m=>new[]{m.Front,m.Back}.Concat(m.EvolutionFront).Concat(m.EvolutionBack)).Where(sprite=>sprite!=null).Distinct().ToArray();
            Array(serialized,"_sprites",sprites);var bounds=serialized.FindProperty("_visibleRects");bounds.arraySize=sprites.Length;for(int i=0;i<sprites.Length;i++)bounds.GetArrayElementAtIndex(i).rectValue=FantasyUiStyle.VisibleRect(sprites[i]);
            serialized.ApplyModifiedPropertiesWithoutUndo();detail.gameObject.SetActive(false);return view;
        }
        private static SkillCardPanel InstantiateSkillCard(SkillCardPanel template,Transform parent,string name,bool compact)
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(template.gameObject,parent);
            if(instance==null)throw new InvalidOperationException("Could not instantiate the authored elemental skill card prefab.");
            instance.name=name;
            ((RectTransform)instance.transform).sizeDelta=compact?new Vector2(448,150):new Vector2(920,220);
            return instance.GetComponent<SkillCardPanel>();
        }
        private static ScrollRect CardScroll(string name,Transform parent)
        {
            Image face=CreateImage(name,parent,null);face.color=new Color(.008f,.018f,.042f,.55f);face.raycastTarget=true;
            ScrollRect scroll=face.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.scrollSensitivity=65;scroll.movementType=ScrollRect.MovementType.Clamped;
            RectTransform viewport=CreateRect("Viewport",face.transform);Stretch(viewport);viewport.offsetMax=new Vector2(-26,0);viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content=CreateRect("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=Vector2.zero;
            Image track=CreateImage("Codex Scrollbar",face.transform,null);Region(track.rectTransform,.985f,0,1,1);track.color=new Color(.13f,.19f,.31f);
            RectTransform slide=CreateRect("Sliding Area",track.transform);Stretch(slide);
            Image handle=CreateImage("Handle",slide,null);Stretch(handle.rectTransform);handle.color=Gold;
            Scrollbar bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.handleRect=handle.rectTransform;bar.targetGraphic=handle;
            scroll.viewport=viewport;scroll.content=content;scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;
            HideScrollIndicators(scroll);
            return scroll;
        }
        internal static void HideScrollIndicators(ScrollRect scroll)
        {
            if(scroll==null||scroll.verticalScrollbar==null)
                throw new InvalidOperationException("The Codex scroll view is missing its authored scrollbar.");
            var bar=scroll.verticalScrollbar;
            foreach(var graphic in bar.GetComponentsInChildren<Graphic>(true))
            {
                graphic.enabled=false;
                graphic.raycastTarget=false;
            }
            bar.interactable=false;
            var navigation=bar.navigation;navigation.mode=Navigation.Mode.None;bar.navigation=navigation;
        }
        private static Image Panel(string name,Transform parent)
        {
            Image edge=CreateImage(name,parent,null);edge.color=new Color(.32f,.43f,.59f,.9f);edge.raycastTarget=true;
            Image face=CreateImage("Surface",edge.transform,null);Stretch(face.rectTransform);face.rectTransform.offsetMin=Vector2.one*2;face.rectTransform.offsetMax=-Vector2.one*2;
            face.color=new Color(.035f,.067f,.12f,.96f);face.raycastTarget=false;return edge;
        }
        private static Button Button(string name,Transform parent,string caption)
        {
            Image edge=Panel(name,parent);var button=edge.gameObject.AddComponent<Button>();button.targetGraphic=edge;
            Text label=Label("Label",edge.transform,caption,26);Region(label.rectTransform,.06f,.10f,.94f,.90f);
            FocusColors(button);return button;
        }
        private static void FocusColors(Selectable control)
        {
            ColorBlock colors=control.colors;colors.normalColor=Color.white;
            colors.highlightedColor=new Color(1.45f,1.4f,1.25f);colors.selectedColor=new Color(1.8f,1.65f,1.3f);
            colors.pressedColor=new Color(.7f,.8f,.95f);colors.fadeDuration=.08f;control.colors=colors;
        }
        private static InputField Search(RectTransform parent)
        {
            Image face=Panel("CodexSearch",parent);var text=Label("Value",face.transform,string.Empty,31);Region(text.rectTransform,.04f,.13f,.95f,.87f);text.alignment=TextAnchor.MiddleLeft;
            var hint=Label("Placeholder",face.transform,"Search discovered monsters...",29);Region(hint.rectTransform,.04f,.13f,.95f,.87f);hint.alignment=TextAnchor.MiddleLeft;hint.color=new Color(.59f,.73f,.69f);
            var input=face.gameObject.AddComponent<InputField>();input.textComponent=text;input.placeholder=hint;input.targetGraphic=face;input.characterLimit=64;input.customCaretColor=true;input.caretColor=Gold;FocusColors(input);return input;
        }
        private static Dropdown Filter(string name,RectTransform parent,string[] options)
        {
            Image face=Panel(name,parent);var dropdown=face.gameObject.AddComponent<CodexDropdown>();dropdown.targetGraphic=face;FocusColors(dropdown);
            Text caption=Label("Caption",face.transform,options[0],27);Region(caption.rectTransform,.05f,.1f,.88f,.9f);caption.alignment=TextAnchor.MiddleLeft;dropdown.captionText=caption;
            Text arrow=Label("Arrow",face.transform,"v",26);Region(arrow.rectTransform,.88f,.1f,.98f,.9f);
            Image template=Panel("Template",face.transform);template.rectTransform.anchorMin=Vector2.zero;template.rectTransform.anchorMax=new Vector2(1,0);template.rectTransform.pivot=new Vector2(.5f,1);template.rectTransform.anchoredPosition=new Vector2(0,-5);template.rectTransform.sizeDelta=new Vector2(0,850);
            var scroll=template.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=45;
            var viewport=CreateRect("Viewport",template.transform);Stretch(viewport);viewport.gameObject.AddComponent<RectMask2D>();
            var content=CreateRect("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(0,76);
            Image item=CreateImage("Item",content,null);item.color=Teal;item.raycastTarget=true;item.rectTransform.anchorMin=new Vector2(0,1);item.rectTransform.anchorMax=Vector2.one;item.rectTransform.pivot=Vector2.one*.5f;item.rectTransform.anchoredPosition=new Vector2(0,-38);item.rectTransform.sizeDelta=new Vector2(0,76);
            var toggle=item.gameObject.AddComponent<Toggle>();toggle.targetGraphic=item;
            Image check=CreateImage("Checkmark",item.transform,null);Region(check.rectTransform,.03f,.30f,.07f,.70f);check.color=Gold;toggle.graphic=check;
            Text itemLabel=Label("Item Label",item.transform,"Element",26);Region(itemLabel.rectTransform,.10f,.1f,.97f,.9f);itemLabel.alignment=TextAnchor.MiddleLeft;
            scroll.viewport=viewport;scroll.content=content;dropdown.template=template.rectTransform;dropdown.itemText=itemLabel;dropdown.ClearOptions();dropdown.AddOptions(options.ToList());template.gameObject.SetActive(false);return dropdown;
        }
    }
}
