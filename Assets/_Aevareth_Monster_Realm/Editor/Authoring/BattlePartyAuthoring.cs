using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Aevareth.Editor.BattleHudArtworkAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Adds the authored party sheet to the existing Battle scene without rebuilding it.</summary>
    public static class BattlePartyAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string TrackPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/progress_track.png";
        private const string FillPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/progress_fill.png";
        [MenuItem("Tools/Aevareth/Battle/Author Party Selection")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The existing commerce UI theme is missing.");
            var trackSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TrackPath);
            var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
            if (trackSprite == null || fillSprite == null) throw new InvalidOperationException("The existing progress bar sprites are missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var items = screen.GetComponent<BattleItemView>();
                var itemFields = items != null ? new SerializedObject(items) : null;
                var content = itemFields?.FindProperty("_content").objectReferenceValue as RectTransform;
                if (content == null || content.Find("BattleSwitchButton") != null || screen.GetComponent<BattlePartyView>() != null)
                    throw new InvalidOperationException("The battle content is missing or a party sheet already exists.");
                var screenFields = new SerializedObject(screen);
                var icons = screenFields.FindProperty("_monsterElementIcons");
                if (icons == null || icons.arraySize < Aevareth.Adventure.Elements.All.Count) throw new InvalidOperationException("The battle element icons are missing.");
                var launcher = CommerceUi.Button("BattleSwitchButton", content, "SWITCH", theme, 0, 0, 1, 1, null, true, 30);
                var sheet = CommerceUi.Rect("Battle Party Sheet", content);
                var backdrop = sheet.gameObject.AddComponent<Image>(); backdrop.color = new Color(0, 0, 0, .68f); backdrop.raycastTarget = true;
                var face = CommerceUi.Surface("Party Selection Panel", sheet, theme, .06f, .19f, .94f, .83f);
                var title = CommerceUi.Text("Party Selection Title", face.transform, "Choose a companion", theme, .06f, .88f, .8f, .99f, 38, true);
                var close = CommerceUi.CloseButton("Close Party Selection", face.transform, theme, .85f, .87f, .99f, .99f, null);
                var view = screen.gameObject.AddComponent<BattlePartyView>();
                var fields = new SerializedObject(view);
                fields.FindProperty("_sheet").objectReferenceValue = sheet.gameObject;
                fields.FindProperty("_close").objectReferenceValue = close;
                fields.FindProperty("_title").objectReferenceValue = title;
                var savedIcons = fields.FindProperty("_elementIcons"); savedIcons.arraySize = icons.arraySize;
                for (int i = 0; i < icons.arraySize; i++) savedIcons.GetArrayElementAtIndex(i).objectReferenceValue = icons.GetArrayElementAtIndex(i).objectReferenceValue;
                var slots = fields.FindProperty("_slots"); slots.arraySize = 4;
                for (int i = 0; i < 4; i++)
                {
                    int col = i % 2, row = i / 2;
                    float left = .035f + col * .49f, right = left + .46f, top = .86f - row * .37f, bottom = top - .34f;
                    var button = CommerceUi.Button("Party Slot " + (i + 1), face.transform, "", theme, left, bottom, right, top, null, false, 26);
                    var portrait = CommerceUi.Art("Monster Art", button.transform, null, .02f, .20f, .40f, .96f);
                    var element = CommerceUi.Art("Element", button.transform, null, .05f, .03f, .17f, .19f);
                    var name = CommerceUi.Text("Monster Name", button.transform, "", theme, .39f, .66f, .98f, .98f, 27, true);
                    var health = CommerceUi.Text("Monster HP", button.transform, "", theme, .39f, .34f, .98f, .61f, 25);
                    var status = CommerceUi.Text("Monster Status", button.transform, "", theme, .39f, .04f, .98f, .30f, 23);
                    var track = CommerceUi.Surface("HP Track", button.transform, theme, .39f, .29f, .96f, .34f, true);
                    var fill = CommerceUi.Art("HP Fill", track.transform, null, .01f, .08f, .99f, .92f); fill.sprite = theme.Primary;
                    fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.color = new Color(.35f, .72f, .38f); fill.enabled = fill.sprite != null;
                    ConfigureCard(button, portrait, element, name, health, status, fill, trackSprite, fillSprite);
                    var slot = slots.GetArrayElementAtIndex(i);
                    slot.FindPropertyRelative("Button").objectReferenceValue = button;
                    slot.FindPropertyRelative("Portrait").objectReferenceValue = portrait;
                    slot.FindPropertyRelative("Element").objectReferenceValue = element;
                    slot.FindPropertyRelative("HpFill").objectReferenceValue = fill;
                    slot.FindPropertyRelative("Name").objectReferenceValue = name;
                    slot.FindPropertyRelative("Health").objectReferenceValue = health;
                    slot.FindPropertyRelative("Status").objectReferenceValue = status;
                }
                fields.ApplyModifiedPropertiesWithoutUndo();
                ConfigurePicker(view, theme);
                sheet.gameObject.SetActive(false);
                screenFields.FindProperty("_partyView").objectReferenceValue = view;
                screenFields.FindProperty("_switchButton").objectReferenceValue = launcher;
                screenFields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The battle scene could not be saved.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Battle/Tune Party Cards")]
        public static void TunePartyCards() => RedesignPicker();

        private static void ConfigureCard(Button button, Image portrait, Image element, Text name, Text health, Text status,
            Image fill, Sprite trackSprite, Sprite fillSprite)
        {
            var track = fill.transform.parent.GetComponent<Image>();
            CommerceUi.Region(portrait.rectTransform, .04f, .23f, .96f, .90f); portrait.preserveAspect = true;
            CommerceUi.Region(element.rectTransform, .04f, .85f, .16f, .98f);
            // The saved element PNG is a medallion with its own circular face.
            // Author a glyph-only symbol on this same existing art socket,
            // rather than stacking another circle texture around it.
            var elementalGlyph = element.transform.Find("Element Inner Glyph")?.GetComponent<MapElementGraphic>();
            if (elementalGlyph == null)
            {
                var glyphObject = new GameObject("Element Inner Glyph", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(MapElementGraphic));
                glyphObject.layer = element.gameObject.layer;
                glyphObject.transform.SetParent(element.transform, false);
                elementalGlyph = glyphObject.GetComponent<MapElementGraphic>();
            }
            CommerceUi.Region(elementalGlyph.rectTransform, 0f, 0f, 1f, 1f);
            elementalGlyph.Symbol = MapNodeSymbol.Element;
            elementalGlyph.raycastTarget = false;
            element.enabled = false;
            element.raycastTarget = false;
            CommerceUi.Region(name.rectTransform, .17f, .84f, .97f, .99f);
            CommerceUi.Region(health.rectTransform, .08f, .155f, .92f, .255f);
            CommerceUi.Region(track.rectTransform, .08f, .075f, .92f, .155f);
            CommerceUi.Region(status.rectTransform, .08f, .005f, .92f, .075f);
            track.sprite = trackSprite; track.type = Image.Type.Sliced; track.color = Color.white;
            track.preserveAspect = false; track.pixelsPerUnitMultiplier = 3f; track.raycastTarget = false;
            CommerceUi.Region(fill.rectTransform, .02f, .20f, .98f, .80f);
            fill.sprite = fillSprite; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left; fill.fillAmount = 1f;
            fill.color = new Color(.22f, .67f, .35f, 1f); fill.preserveAspect = false; fill.enabled = true; fill.raycastTarget = false;
        }

        [MenuItem("Tools/Aevareth/Battle/Redesign Companion Picker")]
        public static void RedesignPicker()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattlePartyView>(true)).Single();
                if (!ConfigurePicker(view, CommerceUiTheme.Load())) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the companion picker.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static bool ConfigurePicker(BattlePartyView view, CommerceUiTheme theme)
        {
            var fields = new SerializedObject(view);
            var title = (Text)fields.FindProperty("_title").objectReferenceValue;
            var panel = (RectTransform)title.transform.parent;
            if (panel.name == "Companion Picker Header") return false;
            var close = (Button)fields.FindProperty("_close").objectReferenceValue;
            var face = panel.GetComponent<Image>();
            face.sprite = theme.Paper;
            face.color = Color.white;
            panel.parent.GetComponent<Image>().color = new Color(.01f, .025f, .035f, .74f);
            var oldFrame = panel.Find("Gilded Frame");
            if (oldFrame != null) UnityEngine.Object.DestroyImmediate(oldFrame.gameObject);
            CommerceUi.Region(panel, .055f, .5f, .945f, .5f);
            panel.pivot = new Vector2(.5f, .5f);
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 20, 24);
            layout.spacing = 12f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var header = CommerceUi.Rect("Companion Picker Header", panel);
            header.SetAsFirstSibling();
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 112f;
            title.transform.SetParent(header, false);
            CommerceUi.Region(title.rectTransform, .14f, .06f, .86f, 1f);
            ResultText(title, theme.Heading, 48, TextAnchor.MiddleCenter);
            title.color = CommerceUi.Title;
            close.transform.SetParent(header, false);
            CommerceUi.PositionCloseButton(close, .93f, .52f, .93f, .52f);
            ((RectTransform)close.transform).sizeDelta = new Vector2(108f, 108f);
            ResultRule("Companion Picker Title Rule", header, .04f, 0f, .96f, CommerceUi.Gold, 2f);

            var slots = fields.FindProperty("_slots");
            for (int i = 0; i < slots.arraySize; i++)
            {
                var slot = slots.GetArrayElementAtIndex(i);
                var button = (Button)slot.FindPropertyRelative("Button").objectReferenceValue;
                var portrait = (Image)slot.FindPropertyRelative("Portrait").objectReferenceValue;
                var element = (Image)slot.FindPropertyRelative("Element").objectReferenceValue;
                var fill = (Image)slot.FindPropertyRelative("HpFill").objectReferenceValue;
                var name = (Text)slot.FindPropertyRelative("Name").objectReferenceValue;
                var health = (Text)slot.FindPropertyRelative("Health").objectReferenceValue;
                var status = (Text)slot.FindPropertyRelative("Status").objectReferenceValue;
                var row = button.image;
                row.sprite = null;
                row.color = new Color(.78f, .68f, .48f, .28f);
                button.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
                button.gameObject.AddComponent<LayoutElement>().preferredHeight = 148f;
                slot.FindPropertyRelative("Availability").objectReferenceValue = button.gameObject.AddComponent<CanvasGroup>();
                CommerceUi.Region(portrait.rectTransform, .025f, .07f, .245f, .94f);
                CommerceUi.Region(element.rectTransform, .26f, .608f, .322f, .93f);
                CommerceUi.Region(name.rectTransform, .337f, .59f, .96f, .96f);
                CommerceUi.Region(health.rectTransform, .66f, .24f, .96f, .59f);
                CommerceUi.Region(status.rectTransform, .27f, .24f, .65f, .59f);
                CommerceUi.Region(fill.transform.parent as RectTransform, .27f, .13f, .96f, .21f);
                ResultText(name, theme.Heading, 38, TextAnchor.MiddleLeft);
                ResultText(health, theme.Body, 31, TextAnchor.MiddleRight);
                ResultText(status, theme.Body, 28, TextAnchor.MiddleLeft);
                health.fontStyle = status.fontStyle = FontStyle.Normal;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
