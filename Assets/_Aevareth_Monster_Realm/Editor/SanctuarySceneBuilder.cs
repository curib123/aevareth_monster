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
                    image.sprite = monster.GetFrontForLevel(1+i*5); image.enabled = true;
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
                resident.sprite = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"/Data/Adventure/Monsters/aquafin.asset").GetFrontForLevel(6);
                var info = (Text)farm.FindProperty("_residentInfo").objectReferenceValue;
                info.gameObject.SetActive(true); info.text = "Aquafin  ·  Lv. 6  ·  HP 86/86";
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
            Image landscape = CreateImage("Lanternroot Landscape", terrain, ImportSprite(Root + "/Art/Worlds/V2/lanternroot-farm.png"));
            Stretch(landscape.rectTransform); landscape.raycastTarget = true;
            scroll.viewport = viewport; scroll.content = terrain;
            scroll.horizontal = scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55; scroll.decelerationRate = 0.12f;

            var buttons = new Button[3]; var labels = new Text[3]; var residents = new Image[3];
            Vector2[] points = { new Vector2(.23f, .68f), new Vector2(.77f, .62f), new Vector2(.53f, .81f) };
            string[] names = { "WILDFLOWER MEADOW", "PEARLWATER POND", "SUNWARM STABLE" };
            for (int i = 0; i < 3; i++)
            {
                Image pad = CreateImage("FarmPaddock_" + i, terrain, null);
                pad.color = new Color(0, 0, 0, 0); pad.raycastTarget = true;
                pad.rectTransform.anchorMin = pad.rectTransform.anchorMax = points[i]; pad.rectTransform.sizeDelta = new Vector2(400, 280);
                pad.rectTransform.anchoredPosition = Vector2.zero;
                buttons[i] = pad.gameObject.AddComponent<Button>();
                Image ring = CreateImage("Ground Ring", pad.transform, AdventureUiBuilder.Circle);
                ring.color = new Color(Gold.r, Gold.g, Gold.b, .65f); At(ring.rectTransform, .5f, .5f, 140, 40);
                residents[i] = CreateImage("Resident", pad.transform, null); residents[i].preserveAspect = true;
                At(residents[i].rectTransform, .5f, .68f, 200, 200); residents[i].enabled = false;
                Image plaque = CreateImage("Paddock Plaque", pad.transform, null); plaque.color = Navy;
                At(plaque.rectTransform, .5f, .22f, 370, 90);
                buttons[i].targetGraphic = ring;
                ColorBlock colors = buttons[i].colors;
                colors.normalColor = new Color(.55f,.55f,.55f,1f);
                colors.selectedColor = new Color(1f,1f,1f,1f);
                colors.highlightedColor = colors.selectedColor;
                buttons[i].colors = colors;
                labels[i] = Text("Paddock Name", plaque.transform, names[i] + "\nPlace a companion", 23); Stretch(labels[i].rectTransform);
                labels[i].color = new Color(.98f, .94f, .82f);
            }
            Image header = CreateImage("Farm Header", safe, null); header.color = Navy; header.raycastTarget = true;
            Font cinzel = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
            var eyebrow = Text("Farm Eyebrow", header.transform, "AEVARETH  /  YOUR SANCTUARY", 20); Area(eyebrow.rectTransform, .04f, .84f, .65f, .98f); eyebrow.color = Gold;
            var heading = Text("Farm Title", header.transform, "Lanternroot Farm", 47); heading.font = cinzel; Area(heading.rectTransform, .04f, .55f, .75f, .84f);
            var objective = Text("Campaign Objective", header.transform, CampaignJournal.Objective(null), 25); Area(objective.rectTransform, .04f, .02f, .96f, .37f);
            objective.alignment = TextAnchor.MiddleLeft;
            foreach (string name in new[] { "CharacterName", "StarterName" })
            {
                Transform label = oldSafe.Find(name); label.SetParent(header.transform,false);
                Area((RectTransform)label,name == "CharacterName" ? .04f : .39f,.38f,name == "CharacterName" ? .37f : .74f,.55f);
                Text text = label.GetComponent<Text>(); text.fontSize = 28; text.resizeTextMaxSize = 28; text.resizeTextMinSize = 20;
                text.color = Gold;
            }
            edit.transform.SetParent(header.transform, false); Area((RectTransform)edit.transform, .76f, .53f, .97f, .78f);
            edit.GetComponentInChildren<Text>().text = "ADVENTURER"; edit.GetComponentInChildren<Text>().fontSize = 22;
            title.transform.SetParent(header.transform, false); Area((RectTransform)title.transform, .76f, .81f, .97f, .97f);
            title.GetComponentInChildren<Text>().text = "TITLE"; title.GetComponentInChildren<Text>().fontSize = 20;

            Image footer = CreateImage("Farm Navigation", safe, null); footer.color = Navy; footer.raycastTarget = true;
            explore.transform.SetParent(footer.transform, false); Area((RectTransform)explore.transform, .68f, .43f, .97f, .95f);
            explore.GetComponentInChildren<Text>().text = "EXPLORE";
            companions.transform.SetParent(footer.transform, false); Area((RectTransform)companions.transform, .35f, .43f, .65f, .95f);
            companions.GetComponentInChildren<Text>().fontSize = 26;
            Button rest = MakeButton("FarmRestButton", footer.transform, "REST AT SPRING", 25); Area((RectTransform)rest.transform, .03f, .43f, .32f, .95f);
            Text status = Text("Farm Status", footer.transform, "Drag or scroll to explore your farm. Select a paddock to place a companion.", 22);
            Area(status.rectTransform, .03f, .03f, .97f, .4f);
            oldSafe.gameObject.SetActive(false);

            Image modal = CreateImage("Farm Assignment Modal", root, null); Stretch(modal.rectTransform);
            modal.color = new Color(0.005f, .015f, .025f, .92f); modal.raycastTarget = true;
            Image panel = CreateImage("Farm Assignment Panel", modal.transform, null); panel.color = Navy; panel.raycastTarget = true;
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
            Button modalRest = MakeButton("FarmModalRestButton",panel.transform,"REST RESIDENTS · FREE",27); Area((RectTransform)modalRest.transform,.06f,.27f,.94f,.37f);
            Button withdraw = MakeButton("FarmWithdrawButton", panel.transform, "WITHDRAW COMPANION", 27); Area((RectTransform)withdraw.transform,.06f,.14f,.94f,.24f);
            Button close = MakeButton("FarmCloseButton", panel.transform, "BACK TO FARM", 27); Area((RectTransform)close.transform,.06f,.02f,.94f,.12f);
            var so = new SerializedObject(farm);
            Set(so,"_safeRoot",safe); Set(so,"_header",header.rectTransform); Set(so,"_footer",footer.rectTransform);
            Set(so,"_collectionPanel",collectionPanel); Set(so,"_assignmentPanel",panel.rectTransform);
            Set(so,"_scroll",scroll); Set(so,"_terrain",terrain); Set(so,"_home",home);
            Set(so,"_assignmentScroll",list);
            Set(so,"_rest",rest); Set(so,"_close",close); Set(so,"_withdraw",withdraw); Set(so,"_assignmentModal",modal.gameObject);
            Set(so,"_modalRest",modalRest); Set(so,"_residentPreview",residentPreview); Set(so,"_residentInfo",residentInfo);
            Set(so,"_rows",rows); Set(so,"_rowTemplate",template); Set(so,"_objective",objective); Set(so,"_status",status);
            Set(so,"_assignmentTitle",assignmentTitle); Set(so,"_assignmentStatus",message);
            Array(so,"_paddocks",buttons); Array(so,"_paddockLabels",labels); Array(so,"_residents",residents); Array(so,"_catalog",catalog);
            so.ApplyModifiedPropertiesWithoutUndo(); modal.gameObject.SetActive(false);
            Canvas.ForceUpdateCanvases(); farm.ApplyLayout(); scroll.normalizedPosition = new Vector2(.5f,.75f);
        }
        private static Text Text(string name, Transform parent, string caption, int size)
        {
            var t = CreateText(name,parent,caption,size,FontStyle.Normal); t.color = new Color(.96f,.94f,.87f);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(18,size-6); t.resizeTextMaxSize = size; return t;
        }
        private static Button MakeButton(string name, Transform parent, string caption, int size)
        {
            Image border = CreateImage(name,parent,null); border.color = Gold; border.raycastTarget = true;
            Button b = border.gameObject.AddComponent<Button>();
            Image fill = CreateImage("Button Face",border.transform,null); Stretch(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(2,2); fill.rectTransform.offsetMax = new Vector2(-2,-2); fill.color = Navy;
            Text t = Text("Label",border.transform,caption,size); Area(t.rectTransform,.04f,.1f,.96f,.9f); return b;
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
