using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    public static class MonsterCardPanelBuilder
    {
        internal const string Root = "Assets/_Aevareth_Monster_Realm";
        public const string PrefabPath = Root + "/Prefabs/UI/MonsterCardPanel.prefab";
        public static void Build()
        {
            if (PlayerSettings.companyName != "CodexValidation") throw new InvalidOperationException("Author shared cards in isolated validation only.");
            string art = Root + "/Art/UI/MonsterCards/";
            foreach (string file in new[] { "sigil-card-shell.png", "sigil-portrait-aura.png", "nav-monsters-paw.png" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(art + file);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.spritePixelsPerUnit = 100;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings); importer.SaveAndReimport();
            }
            var root = CreateImage("MonsterCardPanel", null, AssetDatabase.LoadAssetAtPath<Sprite>(art + "sigil-card-shell.png"));
            root.rectTransform.sizeDelta = new Vector2(540, 675); root.raycastTarget = true;
            var button = root.gameObject.AddComponent<Button>(); button.targetGraphic = root; button.transition = Selectable.Transition.None;
            var focus = root.gameObject.AddComponent<Outline>(); focus.effectColor = new Color(1, .86f, .45f, .9f); focus.effectDistance = new Vector2(3, 3); focus.enabled = false;
            var panel = root.gameObject.AddComponent<MonsterCardPanel>();
            var aura = Image("Elemental Aura", root.transform, AssetDatabase.LoadAssetAtPath<Sprite>(art + "sigil-portrait-aura.png"), .13f, .335f, .87f, .927f);
            var rune = Image("Elemental Watermark", root.transform, null, .25f, .43f, .75f, .83f);
            var portrait = Image("Monster Portrait", root.transform, null, .16f, .33f, .84f, .87f); portrait.preserveAspect = true;
            var emblemDisc = Image("Element Crest", root.transform, AdventureUiBuilder.Circle, .065f, .802f, .265f, .962f); emblemDisc.color = new Color(.78f, .61f, .29f);
            var emblem = Image("Element Emblem", root.transform, null, .075f, .81f, .255f, .954f); emblem.preserveAspect = true;
            Text element = Label("Card Element", root.transform, "Land", 24, .32f, .87f, .69f, .925f);
            Text level = Label("Card Level", root.transform, "Lv. 1", 27, .73f, .82f, .91f, .885f);
            Text name = Label("Card Name", root.transform, "Companion", 43, .13f, .235f, .87f, .308f, true);
            var health = CreateRect("Card Health", root.transform); Stretch(health);
            Text hp = Label("Card HP", health, "HP 72 / 72", 27, .16f, .155f, .84f, .205f);
            var track = Image("Card HP Track", health, AdventureUiBuilder.Circle, .14f, .207f, .86f, .225f); track.color = new Color(.08f, .15f, .23f);
            var fill = Image("Card HP Fill", track.transform, AdventureUiBuilder.Circle, 0, 0, 1, 1); fill.color = new Color(.38f, .92f, .73f); fill.type = UnityEngine.UI.Image.Type.Filled; fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            var shimmer = Image("Card Recovery Shimmer", track.transform, null, 0, 0, 1, 1); shimmer.color = new Color(.7f, 1, .9f, .2f);
            Text status = Label("Card Status", root.transform, "Ready", 28, .14f, .095f, .86f, .15f);
            Text eta = Label("Card ETA", root.transform, "", 22, .12f, .055f, .88f, .095f);
            Text zzz = Label("Card Sleep Zzz", root.transform, "Zzz", 40, .65f, .64f, .9f, .77f); zzz.color = new Color(.92f, .96f, 1);
            var theme = AssetDatabase.FindAssets("t:AevarethUiTheme").Select(g=>AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(AssetDatabase.GUIDToAssetPath(g))).First();
            var levelPlate=Image("Level Plate",root.transform,theme.FindSprite("button_secondary"),.70f,.816f,.93f,.895f);
            levelPlate.transform.SetSiblingIndex(level.transform.GetSiblingIndex());
            var selected = Image("Card Selected", root.transform, theme.FindSprite("state_check"), .73f, .31f, .91f, .454f);
            var fields = new SerializedObject(panel);
            Set(fields,"_levelPlate",levelPlate);
            Set(fields,"_portrait",portrait); Set(fields,"_aura",aura); Set(fields,"_rune",rune); Set(fields,"_emblem",emblem); Set(fields,"_hpFill",fill); Set(fields,"_shimmer",shimmer); Set(fields,"_selected",selected);
            Set(fields,"_name",name); Set(fields,"_element",element); Set(fields,"_level",level); Set(fields,"_hp",hp); Set(fields,"_status",status); Set(fields,"_eta",eta); Set(fields,"_zzz",zzz); Set(fields,"_health",health.gameObject); Set(fields,"_focus",focus);
            var icons = fields.FindProperty("_elementIcons"); icons.arraySize = 10;
            var colors = fields.FindProperty("_elementColors"); colors.arraySize = 10;
            for(int i=0;i<10;i++)
            {
                var e = Elements.All[i]; icons.GetArrayElementAtIndex(i).objectReferenceValue = theme.FindSprite(AevarethUiSkin.ElementIconId(e.ToString()));
                colors.GetArrayElementAtIndex(i).colorValue = e == MapElement.Poison ? new Color(.45f,.85f,.12f) : theme.FindElementColor(e.ToString());
            }
            var catalog = AssetDatabase.FindAssets("t:MonsterDefinition",new[]{Root+"/Data"}).Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            // Bounds are numeric data, not sprite references: using this prefab in starter selection must not load the whole monster library.
            var forms=catalog.SelectMany(m=>Enumerable.Range(1,Math.Max(1,m.EvolutionFront?.Length??0)).Select(stage=>new
                {Key=m.Id+":"+stage,Sprite=m.EvolutionFront!=null&&stage<=m.EvolutionFront.Length?m.EvolutionFront[stage-1]??m.Front:m.Front})).Where(f=>f.Sprite!=null).ToArray();
            var keys = fields.FindProperty("_formKeys"); keys.arraySize=forms.Length;
            var rects = fields.FindProperty("_visibleRects"); rects.arraySize=forms.Length;
            for(int i=0;i<forms.Length;i++){keys.GetArrayElementAtIndex(i).stringValue=forms[i].Key;rects.GetArrayElementAtIndex(i).rectValue=FantasyUiStyle.VisibleRect(forms[i].Sprite);}
            fields.ApplyModifiedPropertiesWithoutUndo();
            panel.ShowStarter(catalog.First(m=>m.Id=="flampio"),false); selected.gameObject.SetActive(false);
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath)); PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath); UnityEngine.Object.DestroyImmediate(root.gameObject);
            AssetDatabase.SaveAssets();
        }
        internal static MonsterCardPanel Instantiate(Transform parent, string name)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);obj.name=name;return obj.GetComponent<MonsterCardPanel>();
        }
        private static Image Image(string name,Transform parent,Sprite sprite,float l,float b,float r,float t)
        {var image=CreateImage(name,parent,sprite);SanctuaryUi.Region(image.rectTransform,l,b,r,t);image.raycastTarget=false;return image;}
        private static Text Label(string name,Transform parent,string value,int size,float l,float b,float r,float t,bool serif=false)
        {
            var text=CreateText(name,parent,value,size,FontStyle.Normal);SanctuaryUi.Region(text.rectTransform,l,b,r,t);
            if(serif)text.font=AssetDatabase.LoadAssetAtPath<Font>(Root+"/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
            text.color=new Color(.97f,.94f,.85f);text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;text.resizeTextForBestFit=true;text.resizeTextMinSize=16;text.resizeTextMaxSize=size;return text;
        }
        internal static void Set(SerializedObject fields,string name,UnityEngine.Object value)=>fields.FindProperty(name).objectReferenceValue=value;
    }
}
