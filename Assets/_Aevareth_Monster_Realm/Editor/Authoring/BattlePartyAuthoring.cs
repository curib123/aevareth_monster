using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
                fields.ApplyModifiedPropertiesWithoutUndo(); sheet.gameObject.SetActive(false);
                screenFields.FindProperty("_partyView").objectReferenceValue = view;
                screenFields.FindProperty("_switchButton").objectReferenceValue = launcher;
                screenFields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The battle scene could not be saved.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Updates only the existing four authored cards without rebuilding the battle screen.</summary>
        [MenuItem("Tools/Aevareth/Battle/Tune Party Cards")]
        public static void TunePartyCards()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var trackSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TrackPath);
            var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
            if (trackSprite == null || fillSprite == null) throw new InvalidOperationException("The existing progress bar sprites are missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattlePartyView>(true)).Single();
                var slots = new SerializedObject(view).FindProperty("_slots");
                if (slots == null || slots.arraySize != 4) throw new InvalidOperationException("The existing four party cards are required.");
                var cards = new CardReferences[4];
                for (int i = 0; i < cards.Length; i++)
                {
                    var slot = slots.GetArrayElementAtIndex(i);
                    cards[i] = new CardReferences {
                        Button = slot.FindPropertyRelative("Button").objectReferenceValue as Button,
                        Portrait = slot.FindPropertyRelative("Portrait").objectReferenceValue as Image,
                        Element = slot.FindPropertyRelative("Element").objectReferenceValue as Image,
                        Fill = slot.FindPropertyRelative("HpFill").objectReferenceValue as Image,
                        Name = slot.FindPropertyRelative("Name").objectReferenceValue as Text,
                        Health = slot.FindPropertyRelative("Health").objectReferenceValue as Text,
                        Status = slot.FindPropertyRelative("Status").objectReferenceValue as Text };
                    ValidateCard(cards[i]);
                }
                foreach (var card in cards)
                    ConfigureCard(card.Button, card.Portrait, card.Element, card.Name, card.Health, card.Status, card.Fill, trackSprite, fillSprite);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The tuned battle scene could not be saved.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private sealed class CardReferences
        {
            public Button Button;
            public Image Portrait, Element, Fill;
            public Text Name, Health, Status;
        }

        private static void ValidateCard(CardReferences card)
        {
            if (card.Button == null || card.Portrait == null || card.Element == null || card.Fill == null ||
                card.Name == null || card.Health == null || card.Status == null || card.Fill.transform.parent == null ||
                card.Fill.transform.parent.GetComponent<Image>() == null || card.Fill.transform.parent.parent != card.Button.transform ||
                card.Portrait.transform.parent != card.Button.transform || card.Element.transform.parent != card.Button.transform ||
                card.Name.transform.parent != card.Button.transform || card.Health.transform.parent != card.Button.transform || card.Status.transform.parent != card.Button.transform)
                throw new InvalidOperationException("The existing party card hierarchy or bindings have changed.");
        }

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
    }
}
