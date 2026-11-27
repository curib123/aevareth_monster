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
    /// <summary>Explicit farm authoring integrated into the existing Home scene.</summary>
    public static class SanctuarySceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly Color Navy = new Color(0.025f, 0.065f, 0.09f, 0.96f);
        private static readonly Color Gold = new Color(0.91f, 0.79f, 0.53f);
        public static void BuildAndRender()
        {
            HomeSceneBuilder.Build();
            HomeSceneBuilder.RenderPreviews();
        }
        public static void RenderResidentPreviews()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set a preview directory outside Assets.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity",OpenSceneMode.Single);
                Canvas canvas = scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Canvas>()).Single();
                var farm = new SerializedObject(canvas.GetComponent<SanctuaryScreen>());
                string[] ids = { "leafkit","aquafin","flampio" };
                string[] places = { "WILDFLOWER MEADOW","PEARLWATER POND","SUNWARM STABLE" };
                for (int i=0;i<ids.Length;i++)
                {
                    var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/"+ids[i]+".asset");
                    var image = farm.FindProperty("_residents").GetArrayElementAtIndex(i).objectReferenceValue as Image;
                    canvas.GetComponent<SanctuaryScreen>().PlaceResident(i,monster.GetFrontForLevel(1+i*5));
                    var caption = farm.FindProperty("_paddockLabels").GetArrayElementAtIndex(i).objectReferenceValue as Text;
                    int hp = MonsterGrowth.ScaleMaxHp(monster.MaxHp,1+i*5);
                    caption.text = places[i]+"\n"+monster.DisplayName+"  "+hp+"/"+hp+" HP";
                }
                RenderPreview(canvas,canvas.worldCamera,1080,1920,Path.Combine(output,"farm-residents-portrait.png"));
                RenderPreview(canvas,canvas.worldCamera,1920,1080,Path.Combine(output,"farm-residents-wide.png"));
                ((GameObject)farm.FindProperty("_assignmentModal").objectReferenceValue).SetActive(true);
                ((ScrollRect)farm.FindProperty("_assignmentScroll").objectReferenceValue).gameObject.SetActive(false);
                var resident = (Image)farm.FindProperty("_residentPreview").objectReferenceValue;
                resident.gameObject.SetActive(true); resident.enabled = true;
                const int level = 6;
                var sampleMonster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"/Data/Adventure/Monsters/aquafin.asset");
                resident.sprite = sampleMonster.GetFrontForLevel(level);
                var info = (Text)farm.FindProperty("_residentInfo").objectReferenceValue;
                info.gameObject.SetActive(true);
                info.text = $"{sampleMonster.GetFormName(sampleMonster.GetEvolutionStage(level))}  ·  Lv. {level}  ·  HP 86/86";
                ((Text)farm.FindProperty("_assignmentTitle").objectReferenceValue).text = "A companion at home";
                ((Text)farm.FindProperty("_assignmentStatus").objectReferenceValue).text = "Fully recovered. Withdraw your companion when you are ready.";
                ((Button)farm.FindProperty("_withdraw").objectReferenceValue).gameObject.SetActive(true);
                ((Button)farm.FindProperty("_modalRest").objectReferenceValue).gameObject.SetActive(true);
                RenderPreview(canvas,canvas.worldCamera,1080,1920,Path.Combine(output,"farm-recovery-card.png"));
                RenderPreview(canvas,canvas.worldCamera,1920,1080,Path.Combine(output,"farm-recovery-card-wide.png"));
            }
            finally { RestoreScenes(previous); }
        }
        internal static void Upgrade(Canvas canvas, MonsterDefinition[] catalog, RectTransform collectionPanel)
        {
            var root = (RectTransform)canvas.transform;
            var home = canvas.GetComponent<HomeScreen>();
            var farm = canvas.gameObject.AddComponent<SanctuaryScreen>();
            var oldSafe = root.Find("Safe Area");
            var explore = oldSafe.Find("ExploreButton").GetComponent<Button>();
            var companions = oldSafe.Find("CompanionsButton").GetComponent<Button>();
            var edit = oldSafe.Find("EditPartyButton").GetComponent<Button>();
            var title = oldSafe.Find("ReturnToTitleButton").GetComponent<Button>();
            Image tone=CreateImage("Sanctuary Canvas Tone",root,null);Stretch(tone.rectTransform);tone.color=SanctuaryUi.Ink;tone.raycastTarget=false;tone.transform.SetSiblingIndex(1);
            RectTransform safe = CreateRect("Lanternroot Farm", root); Stretch(safe);
            safe.SetSiblingIndex(collectionPanel.parent.GetSiblingIndex());
            Image scrollFace = CreateImage("Farm Exploration", safe, null); Stretch(scrollFace.rectTransform);
            scrollFace.color = Color.white; scrollFace.raycastTarget = true;
            var scroll = scrollFace.gameObject.AddComponent<ScrollRect>();
            var viewport = CreateRect("Farm Viewport", scrollFace.transform); Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform terrain = CreateRect("Farm Terrain", viewport);
            terrain.anchorMin = terrain.anchorMax = terrain.pivot = new Vector2(0.5f, 0.5f);
            terrain.anchoredPosition = Vector2.zero; terrain.sizeDelta = new Vector2(1500, 2250);
            Image landscape = CreateImage("Lanternroot Landscape", terrain, ImportSprite(Root + "/Art/Worlds/V5/lanternroot-sanctuary-v5.png"));
            Stretch(landscape.rectTransform); landscape.raycastTarget = true;
            scroll.viewport = viewport; scroll.content = terrain;
            scroll.horizontal = scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55; scroll.decelerationRate = 0.12f;

            var buttons = new Button[3]; var labels = new Text[3]; var residents = new Image[3];
            Vector2[] points = { new Vector2(.26f, .63f), new Vector2(.79f, .55f), new Vector2(.60f, .80f) };
            string[] names = { "WILDFLOWER MEADOW", "PEARLWATER POND", "SUNWARM STABLE" };
            for (int i = 0; i < 3; i++)
            {
                Image pad = CreateImage("FarmPaddock_" + i, terrain, null);
                pad.color = new Color(0, 0, 0, 0); pad.raycastTarget = true;
                pad.rectTransform.anchorMin = pad.rectTransform.anchorMax = points[i]; pad.rectTransform.sizeDelta = new Vector2(360, 260);
                pad.rectTransform.anchoredPosition = Vector2.zero;
                buttons[i] = pad.gameObject.AddComponent<Button>();
                Image ring = CreateImage("Ground Ring", pad.transform, AdventureUiBuilder.Circle);
                ring.color = new Color(.41f,.72f,.61f,.48f); At(ring.rectTransform, .5f, .5f, 160, 37);
                residents[i] = CreateImage("Resident", pad.transform, null); residents[i].preserveAspect = true;
                At(residents[i].rectTransform, .5f, .68f, 200, 200); residents[i].enabled = false;
                Image plaque = SanctuaryUi.Panel("Paddock Plaque", pad.transform, true);
                At(plaque.rectTransform, .5f, .10f, 350, 110);
                buttons[i].targetGraphic = ring;
                ColorBlock colors = buttons[i].colors;
                colors.normalColor = new Color(.55f,.55f,.55f,1f);
                colors.selectedColor = new Color(1f,1f,1f,1f);
                colors.highlightedColor = colors.selectedColor;
                buttons[i].colors = colors;
                labels[i] = Text("Paddock Name", plaque.transform, names[i] + "\nPlace a companion", 23); Area(labels[i].rectTransform,.04f,.09f,.96f,.91f);
                labels[i].color = SanctuaryUi.Ink;
            }
            Image header = SanctuaryUi.Panel("Farm Header", safe); header.raycastTarget = true;
            Font cinzel = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
            var eyebrow = Text("Farm Eyebrow", header.transform, "AEVARETH  /  YOUR SANCTUARY", 20); Area(eyebrow.rectTransform, .06f, .85f, .72f, .97f); eyebrow.color = SanctuaryUi.Gold;eyebrow.alignment=TextAnchor.MiddleLeft;
            var heading = Text("Farm Title", header.transform, "Lanternroot Farm", 50); heading.font = cinzel; Area(heading.rectTransform, .06f, .58f, .76f, .85f);heading.alignment=TextAnchor.MiddleLeft;
            var objective = Text("Campaign Objective", header.transform, CampaignJournal.Objective(null), 25); Area(objective.rectTransform, .06f, .06f, .94f, .32f);
            objective.alignment = TextAnchor.MiddleLeft;
            foreach (string name in new[] { "CharacterName", "StarterName" })
            {
                Transform label = oldSafe.Find(name); label.SetParent(header.transform,false);
                Area((RectTransform)label,name == "CharacterName" ? .06f : .40f,.39f,name == "CharacterName" ? .37f : .74f,.56f);
                Text text = label.GetComponent<Text>(); text.fontSize = 28; text.resizeTextMaxSize = 28; text.resizeTextMinSize = 20;
                text.color = Gold;
            }
            edit.transform.SetParent(header.transform, false); Area((RectTransform)edit.transform, .78f, .40f, .95f, .59f);
            edit.GetComponentInChildren<Text>().text = "ADVENTURER"; edit.GetComponentInChildren<Text>().fontSize = 22;
            title.transform.SetParent(header.transform, false); Area((RectTransform)title.transform, .78f, .66f, .95f, .86f);
            title.GetComponentInChildren<Text>().text = "TITLE"; title.GetComponentInChildren<Text>().fontSize = 20;

            Image footer = SanctuaryUi.Panel("Farm Navigation", safe); footer.raycastTarget = true;
            explore.transform.SetParent(footer.transform, false); Area((RectTransform)explore.transform, .69f, .66f, .97f, .94f);
            explore.GetComponentInChildren<Text>().text = "EXPLORE";
            companions.transform.SetParent(footer.transform, false); Area((RectTransform)companions.transform, .03f, .66f, .32f, .94f);
            companions.GetComponentInChildren<Text>().fontSize = 26;
            Button codex=SanctuaryUi.Button("MonsterCodexButton",footer.transform,"MONSTER CODEX");Area((RectTransform)codex.transform,.34f,.66f,.67f,.94f);
            Button rest = SanctuaryUi.Button("FarmRestButton", footer.transform, "RECOVER · FREE",true); Area((RectTransform)rest.transform, .03f, .33f, .73f, .59f);
            Button recenter=SanctuaryUi.Button("FarmRecenterButton",footer.transform,"MY FARM");Area((RectTransform)recenter.transform,.75f,.33f,.97f,.59f);
            foreach (Button control in new[] { explore, companions, edit, title })
            {
                Image face=control.GetComponent<Image>();face.color=SanctuaryUi.Gold;
                foreach(Image child in control.GetComponentsInChildren<Image>())if(child.gameObject!=control.gameObject)child.enabled=false;
                Image inset=CreateImage("Sanctuary Button Surface",control.transform,null);Stretch(inset.rectTransform);inset.rectTransform.offsetMin=Vector2.one*2;inset.rectTransform.offsetMax=-Vector2.one*2;inset.color=control==explore?SanctuaryUi.Paper:SanctuaryUi.Teal;inset.raycastTarget=false;inset.transform.SetAsFirstSibling();control.targetGraphic=inset;
                control.GetComponentInChildren<Text>().color=control==explore?SanctuaryUi.Ink:SanctuaryUi.Paper;
            }
            Text status = Text("Farm Status", footer.transform, "Drag or scroll to explore your farm. Select a paddock to place a companion.", 22);
            Area(status.rectTransform, .05f, .03f, .95f, .27f);status.color=new Color(.71f,.83f,.76f);
            oldSafe.gameObject.SetActive(false);
            Button spring = MakeButton("FarmSpringButton", terrain, "HEALING SPRING · FREE", 22);
            At((RectTransform)spring.transform,.5f,.44f,310,74);
            var atmosphere = CreateRect("Farm Fireflies", terrain); Stretch(atmosphere);
            var motes = atmosphere.gameObject.AddComponent<BattleAtmosphereGraphic>(); motes.raycastTarget=false;
            motes.Configure(MapElement.Grass,false);
            var presentation = atmosphere.gameObject.AddComponent<SanctuaryPresentation>(); presentation.Configure(motes);

            Image modal = CreateImage("Farm Assignment Modal", root, null); Stretch(modal.rectTransform);
            modal.color = new Color(0.005f, .015f, .025f, .92f); modal.raycastTarget = true;
            Image panel = SanctuaryUi.Panel("Farm Assignment Panel", modal.transform); panel.raycastTarget = true;
            var assignmentTitle = Text("Farm Assignment Title", panel.transform, "Choose a companion", 44); assignmentTitle.font = cinzel;
            Area(assignmentTitle.rectTransform, .05f, .88f, .95f, .97f);
            Text message = Text("Farm Assignment Status", panel.transform, "Recovery is always free.", 26); Area(message.rectTransform, .05f, .74f, .95f, .87f);
            Image rowScroll = CreateImage("Farm Owned Companions", panel.transform, null); Area(rowScroll.rectTransform, .05f, .27f, .95f, .73f);
            rowScroll.color = new Color(.01f,.025f,.04f,.9f); rowScroll.raycastTarget = true;
            var list = rowScroll.gameObject.AddComponent<ScrollRect>(); list.horizontal = false; list.scrollSensitivity = 55;
            var clip = CreateRect("Farm List Viewport", rowScroll.transform); Stretch(clip); clip.gameObject.AddComponent<RectMask2D>();
            RectTransform rows = CreateRect("Farm List Content", clip); rows.anchorMin = new Vector2(0,1); rows.anchorMax = Vector2.one; rows.pivot = new Vector2(.5f,1);
            var stack = rows.gameObject.AddComponent<VerticalLayoutGroup>(); stack.spacing = 12; stack.padding = new RectOffset(10,10,10,10);
            stack.childControlHeight = stack.childControlWidth = true; stack.childForceExpandHeight = false;
            var fit = rows.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            list.viewport = clip; list.content = rows; list.movementType = ScrollRect.MovementType.Clamped;
            Button template = MakeButton("Farm Companion Template", rows, "Companion", 27);
            template.gameObject.AddComponent<LayoutElement>().preferredHeight = 105; template.gameObject.SetActive(false);
            Image residentPreview = CreateImage("Farm Resident Portrait",panel.transform,null);
            Area(residentPreview.rectTransform,.20f,.45f,.80f,.73f); residentPreview.preserveAspect = true;
            Text residentInfo = Text("Farm Resident Health",panel.transform,string.Empty,29); Area(residentInfo.rectTransform,.05f,.39f,.95f,.45f);
            Button modalRest = MakeButton("FarmModalRestButton",panel.transform,"RECOVER COMPANIONS · FREE",27); Area((RectTransform)modalRest.transform,.06f,.27f,.94f,.37f);
            Button withdraw = MakeButton("FarmWithdrawButton", panel.transform, "WITHDRAW COMPANION", 27); Area((RectTransform)withdraw.transform,.06f,.14f,.94f,.24f);
            Button close = MakeButton("FarmCloseButton", panel.transform, "BACK TO FARM", 27); Area((RectTransform)close.transform,.06f,.02f,.94f,.12f);
            var so = new SerializedObject(farm);
            Set(so,"_safeRoot",safe); Set(so,"_header",header.rectTransform); Set(so,"_footer",footer.rectTransform);
            Set(so,"_collectionPanel",collectionPanel); Set(so,"_assignmentPanel",panel.rectTransform);
            Set(so,"_scroll",scroll); Set(so,"_terrain",terrain); Set(so,"_home",home);
            Set(so,"_assignmentScroll",list);
            Set(so,"_recenter",recenter);
            Set(so,"_spring",spring); Set(so,"_rest",rest); Set(so,"_close",close); Set(so,"_withdraw",withdraw); Set(so,"_assignmentModal",modal.gameObject);
            Set(so,"_modalRest",modalRest); Set(so,"_residentPreview",residentPreview); Set(so,"_residentInfo",residentInfo);
            Set(so,"_rows",rows); Set(so,"_rowTemplate",template); Set(so,"_objective",objective); Set(so,"_status",status);
            Set(so,"_assignmentTitle",assignmentTitle); Set(so,"_assignmentStatus",message);
            Array(so,"_paddocks",buttons); Array(so,"_paddockLabels",labels); Array(so,"_residents",residents); Array(so,"_catalog",catalog);
            so.ApplyModifiedPropertiesWithoutUndo(); modal.gameObject.SetActive(false);
            Sprite[] fronts = catalog.SelectMany(m => new[] {m.Front}.Concat(m.EvolutionFront)).Where(s => s != null).Distinct().ToArray();
            farm.ConfigureSpriteBounds(fronts,fronts.Select(FantasyUiStyle.VisibleRect).ToArray());
            MonsterCodexView codexView=MonsterCodexBuilder.Build(root,catalog);
            var homeFields=new SerializedObject(home);Set(homeFields,"_codexView",codexView);Set(homeFields,"_codexButton",codex);homeFields.ApplyModifiedPropertiesWithoutUndo();
            FantasyUiStyle.ElementCards();
            Canvas.ForceUpdateCanvases(); farm.ApplyLayout(); scroll.normalizedPosition = new Vector2(.5f,.75f);
        }
        private static Text Text(string name, Transform parent, string caption, int size)
        {
            var t = CreateText(name,parent,caption,size,FontStyle.Normal); t.color = new Color(.96f,.94f,.87f);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(18,size-6); t.resizeTextMaxSize = size; return t;
        }
        private static Button MakeButton(string name, Transform parent, string caption, int size)
        {
            Button b=SanctuaryUi.Button(name,parent,caption);b.GetComponentInChildren<Text>().fontSize=size;return b;
        }
        private static void Area(RectTransform r,float x,float y,float right,float top)
        { r.anchorMin = new Vector2(x,y); r.anchorMax = new Vector2(right,top); r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void At(RectTransform r,float x,float y,float w,float h)
        { r.anchorMin = r.anchorMax = new Vector2(x,y); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(w,h); }
        private static void Set(SerializedObject o,string name,UnityEngine.Object value) => o.FindProperty(name).objectReferenceValue = value;
        private static void Array<T>(SerializedObject o,string name,T[] items) where T : UnityEngine.Object
        { var p = o.FindProperty(name); p.arraySize = items.Length; for(int i=0;i<items.Length;i++) p.GetArrayElementAtIndex(i).objectReferenceValue=items[i]; }
    }
}
