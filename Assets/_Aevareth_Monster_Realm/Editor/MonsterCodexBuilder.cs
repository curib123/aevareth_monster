using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using static Aevareth.Editor.SanctuaryUi;

namespace Aevareth.Editor
{
    internal static class MonsterCodexBuilder
    {
        internal static MonsterCodexView Build(RectTransform canvas,MonsterDefinition[] catalog)
        {
            Image root=CreateImage("Monster Codex Screen",canvas,null);Stretch(root.rectTransform);root.color=new Color(.008f,.025f,.03f,.98f);root.raycastTarget=true;
            root.gameObject.SetActive(false);
            var view=root.gameObject.AddComponent<MonsterCodexView>();
            var frame=CreateRect("Codex Portrait",root.transform);Place(frame,540,960,1080,1920);
            var surface=frame.gameObject.AddComponent<CanvasGroup>();
            Image paper=Panel("Field Journal",frame);Stretch(paper.rectTransform);paper.color=Gold;
            paper.transform.Find("Surface").GetComponent<Image>().color=Ink;
            var library=CreateRect("Codex Library",frame);Stretch(library);
            Text eyebrow=Label("CodexEyebrow",library,"AEVARETH  /  THE FIELD JOURNAL",22);Place(eyebrow.rectTransform,425,1830,720,45);eyebrow.alignment=TextAnchor.MiddleLeft;eyebrow.color=Gold;
            Text title=Label("CodexTitle",library,"Monster Codex",64,true);Place(title.rectTransform,500,1735,880,100);title.alignment=TextAnchor.MiddleLeft;
            Text progress=Label("CodexProgress",library,"0 / 50 discovered",28);Place(progress.rectTransform,540,1650,960,55);progress.alignment=TextAnchor.MiddleLeft;
            Image track=CreateImage("Discovery Track",library,null);Place(track.rectTransform,540,1600,950,8);track.color=Teal;
            Image fill=CreateImage("Discovery Fill",track.transform,null);Stretch(fill.rectTransform);fill.color=Gold;fill.rectTransform.anchorMax=new Vector2(0,1);
            InputField search=Search(library);Place(search.GetComponent<RectTransform>(),465,1515,800,90);
            Button clear=Button("CodexClearSearch",library,"RESET");Place((RectTransform)clear.transform,945,1515,150,90);
            Dropdown element=Filter("CodexElementFilter",library,new[]{"All elements"}.Concat(Elements.All.Select(Elements.DisplayName)).ToArray());Place((RectTransform)element.transform,295,1400,460,80);
            Dropdown discovery=Filter("CodexDiscoveryFilter",library,new[]{"All discoveries","Discovered","Owned","Undiscovered"});Place((RectTransform)discovery.transform,785,1400,460,80);
            Text results=Label("CodexResults",library,"50 field entries",23);Place(results.rectTransform,540,1325,950,46);results.color=new Color(.65f,.78f,.73f);
            var cards=new MonsterCodexCard[9];
            for(int i=0;i<9;i++)
            {
                Image face=Panel("CodexEntry_"+i,library,true);Place(face.rectTransform,200+(i%3)*340,1130-(i/3)*320,300,294);
                Button button=face.gameObject.AddComponent<Button>();button.targetGraphic=face.transform.Find("Surface").GetComponent<Image>();
                var card=face.gameObject.AddComponent<MonsterCodexCard>();
                Text number=Label("Codex Number",face.transform,"001 / LAND",19);Place(number.rectTransform,150,267,270,32);number.color=Ink;
                Image art=CreateImage("Codex Portrait",face.transform,null);art.raycastTarget=false;
                Text name=Label("Codex Name",face.transform,"Unknown creature",27,true);Place(name.rectTransform,150,56,280,44);name.color=Ink;
                Text state=Label("Codex State",face.transform,"UNDISCOVERED",17);Place(state.rectTransform,150,20,280,28);state.color=new Color(.22f,.34f,.30f);
                var fields=new SerializedObject(card);Set(fields,"_button",button);Set(fields,"_art",art);Set(fields,"_number",number);Set(fields,"_name",name);Set(fields,"_state",state);fields.ApplyModifiedPropertiesWithoutUndo();cards[i]=card;
            }
            Text empty=Label("CodexEmptyState",library,"No field entries found.\nTry another name, element or discovery filter.",35);Place(empty.rectTransform,540,835,890,220);empty.gameObject.SetActive(false);
            Button previous=Button("CodexPreviousPage",library,"< PREVIOUS");Place((RectTransform)previous.transform,205,285,280,82);
            Button next=Button("CodexNextPage",library,"NEXT >");Place((RectTransform)next.transform,875,285,280,82);
            Text page=Label("CodexPage",library,"PAGE 1 / 6",26);Place(page.rectTransform,540,285,330,80);
            Text hint=Label("CodexHint",library,"A story in every creature. A page for every discovery.\nFind wild monsters across the ten elemental realms.",25);Place(hint.rectTransform,540,153,940,100);hint.color=new Color(.65f,.78f,.73f);
            var detail=CreateRect("Codex Details",frame);Stretch(detail);
            Button detailBack=Button("CodexDetailBack",detail,"< ALL ENTRIES");Place((RectTransform)detailBack.transform,230,1830,330,80);
            Text detailTitle=Label("CodexDetailTitle",detail,"Flampio",64,true);Place(detailTitle.rectTransform,540,1735,950,100);
            Text detailElement=Label("CodexDetailElement",detail,"No. 001 / Fire / Discovered",27);Place(detailElement.rectTransform,540,1650,950,60);detailElement.color=Gold;
            var circle=CreateImage("Portrait Disc",detail,AdventureUiBuilder.Circle);Place(circle.rectTransform,540,1325,570,570);circle.color=Teal;
            var runeRoot=CreateRect("Codex Alchemy",detail);Place(runeRoot,540,1350,600,600);var runes=runeRoot.gameObject.AddComponent<ProgressionCelebrationGraphic>();runes.raycastTarget=false;
            Image monsterArt=CreateImage("CodexMonsterArt",detail,null);monsterArt.raycastTarget=false;
            Button backArt=Button("CodexBackArtButton",detail,"VIEW BACK");Place((RectTransform)backArt.transform,865,1080,250,70);
            Text formLabel=Label("CodexFormLabel",detail,"Stage 1 / Reference Lv. 1",30);Place(formLabel.rectTransform,540,990,950,65);
            var forms=new Button[5];for(int i=0;i<5;i++){forms[i]=Button("CodexForm_"+(i+1),detail,"STAGE "+(i+1));Place((RectTransform)forms[i].transform,160+190*i,885,160,86);forms[i].GetComponentInChildren<Text>().fontSize=23;}
            Button overview=Button("CodexOverviewTab",detail,"FIELD NOTES");Place((RectTransform)overview.transform,300,768,460,76);
            Button skills=Button("CodexSkillsTab",detail,"SKILL REFERENCE");Place((RectTransform)skills.transform,780,768,460,76);
            Image bodyArea=CreateImage("Codex Reading Area",detail,null);Place(bodyArea.rectTransform,530,450,920,510);bodyArea.color=Teal;bodyArea.raycastTarget=true;
            var scroll=bodyArea.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.scrollSensitivity=48;scroll.movementType=ScrollRect.MovementType.Clamped;
            var viewport=CreateRect("Reading Viewport",bodyArea.transform);Stretch(viewport);viewport.offsetMin=new Vector2(25,18);viewport.offsetMax=new Vector2(-25,-18);viewport.gameObject.AddComponent<RectMask2D>();
            Text body=Label("CodexDetailBody",viewport,string.Empty,28);body.resizeTextForBestFit=false;body.alignment=TextAnchor.UpperLeft;body.horizontalOverflow=HorizontalWrapMode.Wrap;body.verticalOverflow=VerticalWrapMode.Overflow;
            var bodyRect=body.rectTransform;bodyRect.anchorMin=new Vector2(0,1);bodyRect.anchorMax=Vector2.one;bodyRect.pivot=new Vector2(.5f,1);bodyRect.offsetMin=bodyRect.offsetMax=Vector2.zero;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.viewport=viewport;scroll.content=bodyRect;
            Button more=Button("CodexReadMore",detail,"SCROLL NOTES / BACK TO TOP");Place((RectTransform)more.transform,540,130,900,78);
            Text reference=Label("CodexReferenceHint",detail,"Read-only previews · your companion and saved progress stay unchanged.",21);Place(reference.rectTransform,540,55,990,45);reference.color=new Color(.65f,.78f,.73f);
            Button close=Button("CodexCloseButton",frame,"BACK TO FARM");Place((RectTransform)close.transform,880,1830,280,80);
            var serialized=new SerializedObject(view);
            Set(serialized,"_frame",frame);Set(serialized,"_library",library.gameObject);Set(serialized,"_detail",detail.gameObject);Set(serialized,"_surface",surface);
            Set(serialized,"_search",search);Set(serialized,"_element",element);Set(serialized,"_discovery",discovery);
            Array(serialized,"_cards",cards);Array(serialized,"_forms",forms);Array(serialized,"_catalog",catalog);
            var maps=AssetDatabase.FindAssets("t:MapDefinition",new[]{AdventureUiBuilder.Root+"/Data/Adventure"}).Select(guid=>AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).OrderBy(map=>map.Id,StringComparer.Ordinal).ToArray();
            Array(serialized,"_maps",maps);
            Set(serialized,"_progress",progress);Set(serialized,"_pageLabel",page);Set(serialized,"_empty",empty);Set(serialized,"_resultLabel",results);Set(serialized,"_progressFill",fill.rectTransform);
            Set(serialized,"_close",close);Set(serialized,"_clear",clear);Set(serialized,"_previous",previous);Set(serialized,"_next",next);Set(serialized,"_detailBack",detailBack);Set(serialized,"_backArt",backArt);Set(serialized,"_overview",overview);Set(serialized,"_skillsTab",skills);Set(serialized,"_readMore",more);
            Set(serialized,"_monsterArt",monsterArt);Set(serialized,"_detailTitle",detailTitle);Set(serialized,"_detailElement",detailElement);Set(serialized,"_formLabel",formLabel);Set(serialized,"_detailBody",body);Set(serialized,"_detailScroll",scroll);Set(serialized,"_runes",runes);
            Sprite[] sprites=catalog.SelectMany(m=>new[]{m.Front,m.Back}.Concat(m.EvolutionFront).Concat(m.EvolutionBack)).Where(s=>s!=null).Distinct().ToArray();
            Array(serialized,"_sprites",sprites);var bounds=serialized.FindProperty("_visibleRects");bounds.arraySize=sprites.Length;for(int i=0;i<sprites.Length;i++)bounds.GetArrayElementAtIndex(i).rectValue=FantasyUiStyle.VisibleRect(sprites[i]);
            serialized.ApplyModifiedPropertiesWithoutUndo();detail.gameObject.SetActive(false);
            if(SigilGallerySceneBuilder.Available)SigilGallerySceneBuilder.UpgradeCodex(view);
            return view;
        }
        private static InputField Search(RectTransform parent)
        {
            Image face=Panel("CodexSearch",parent);var text=Label("Value",face.transform,string.Empty,31);Region(text.rectTransform,.04f,.13f,.95f,.87f);text.alignment=TextAnchor.MiddleLeft;
            var hint=Label("Placeholder",face.transform,"Search discovered monsters...",29);Region(hint.rectTransform,.04f,.13f,.95f,.87f);hint.alignment=TextAnchor.MiddleLeft;hint.color=new Color(.59f,.73f,.69f);
            var input=face.gameObject.AddComponent<InputField>();input.textComponent=text;input.placeholder=hint;input.targetGraphic=face.transform.Find("Surface").GetComponent<Image>();input.characterLimit=64;input.customCaretColor=true;input.caretColor=Gold;return input;
        }
        private static Dropdown Filter(string name,RectTransform parent,string[] options)
        {
            Image face=Panel(name,parent);var dropdown=face.gameObject.AddComponent<CodexDropdown>();dropdown.targetGraphic=face.transform.Find("Surface").GetComponent<Image>();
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
