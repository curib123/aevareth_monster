using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static Aevareth.Editor.BattleHudArtworkAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Updates only the existing Character Creation presentation; identity and save owners remain unchanged.</summary>
    public static class CharacterSelectionAuthoring
    {
        public const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";
        public const string DisclosureName = "Character Choice Notice";
        public const string DisclosureText = "Look, name and age are permanent for this journey.";
        public const string HeadingRuleName = "Character Heading Rule";

        [MenuItem("Tools/Aevareth/Project/Author Character Selection")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var theme = CommerceUiTheme.Load();
            Require(theme != null && theme.Paper != null && theme.Heading != null && theme.Body != null,
                "The existing Victory paper and fonts are required.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();
                if (Upgrade(screen, theme))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException("Could not save the Character Creation presentation.");
                }
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
            Debug.Log("CHARACTER_SELECTION verified the saved presentation; existing character identities and gameplay are preserved.");
        }

        public static void ApplyBatch() => Apply();

        internal static bool Upgrade(ChoiceSelectionScreen screen, CommerceUiTheme theme)
        {
            Require(screen != null && theme != null && theme.Paper != null && theme.Heading != null && theme.Body != null,
                "The existing character screen and Victory theme are required.");
            var screenFields = new SerializedObject(screen);
            Require(screenFields.FindProperty("_isCharacterSelection").boolValue, "This tool only authors Character Creation.");
            var layout = screen.GetComponent<ChoiceSelectionLayout>();
            Require(layout != null, "The existing selection layout is required.");
            var layoutFields = new SerializedObject(layout);
            var safe = Read<RectTransform>(layoutFields, "_safeArea");
            var gilded = Read<GildedLayout>(layoutFields, "_gildedLayout");
            Require(layoutFields.FindProperty("_keyboardHidden") != null, "The current keyboard presentation support is required.");
            var buttons = ReadArray<Button>(screenFields, "_choiceButtons");
            var portraits = ReadArray<Image>(screenFields, "_choicePortraits");
            var panels = ReadArray<Image>(screenFields, "_choicePanels");
            var borders = ReadArray<Image>(screenFields, "_choiceBorders");
            var checks = ReadArray<GameObject>(screenFields, "_gildedChecks");
            var states = ReadArray<Text>(screenFields, "_choiceStateLabels");
            var names = ReadArray<RectTransform>(layoutFields, "_names");
            var ids = screenFields.FindProperty("_choiceIds");
            Require(ids.arraySize == 2 && ids.GetArrayElementAtIndex(0).stringValue == "wanderer" &&
                ids.GetArrayElementAtIndex(1).stringValue == "wayfarer", "The two existing adventurer identities are required.");
            Require(new[] { buttons.Length, portraits.Length, panels.Length, borders.Length, checks.Length, states.Length, names.Length }.All(count => count == 2),
                "Both existing character cards and their selection bindings are required.");
            Require(portraits.All(portrait => portrait.sprite != null), "Keep both existing character paintings.");
            var back = Read<Button>(screenFields, "_backButton");
            var confirm = Read<Button>(screenFields, "_confirmButton");
            var nameInput = Read<InputField>(screenFields, "_nameInput");
            var ageInput = Read<InputField>(screenFields, "_ageInput");
            var title = Read<RectTransform>(layoutFields, "_title");
            var step = Read<RectTransform>(layoutFields, "_eyebrow");
            var identity = Read<RectTransform>(layoutFields, "_identityPanel");
            var nameLabel = Read<RectTransform>(layoutFields, "_nameLabel");
            var ageLabel = Read<RectTransform>(layoutFields, "_ageLabel");
            var error = Read<RectTransform>(layoutFields, "_errorLabel");
            var form = new[] { identity, nameLabel, ageLabel, (RectTransform)nameInput.transform,
                (RectTransform)ageInput.transform, (RectTransform)confirm.transform, error };
            Require(form.All(rect => rect.parent == safe) && buttons.All(button => button.transform.parent == safe),
                "Keep the authored form and character cards as Safe Area siblings for keyboard layout.");

            var existing = safe.Find(DisclosureName);
            if (existing != null)
            {
                ValidateAuthored(screenFields, layoutFields, theme, safe, gilded, form);
                return UseBackArrow(back);
            }

            foreach (string name in new[] { "Gilded Heading Divider", "Gilded Setup Header Rule", "Gilded Step Left", "Gilded Step Right", "Gilded Step Line" })
                Hide(safe, name);
            UseBackArrow(back);
            foreach (string field in new[] { "_subtitle", "_detailPanel", "_detailTitle", "_detailDescription", "_stepOrnament", "_headerRule" })
                (layoutFields.FindProperty(field).objectReferenceValue as Component)?.gameObject.SetActive(false);
            SetText(title.GetComponent<Text>(), theme.Heading, 50, TextAnchor.MiddleCenter, "Your adventurer");
            SetText(step.GetComponent<Text>(), theme.Body, 32, TextAnchor.MiddleCenter, "1 / 2");
            var rule = ResultRule(HeadingRuleName, safe, 0f, 0f, 1f, CommerceUi.Gold, 4f);

            for (int i = 0; i < buttons.Length; i++)
            {
                var card = buttons[i].transform;
                foreach (string name in new[] { "Portrait Atmosphere", "Engraved Fantasy Frame", "Gilded Character Frame", "Card Gold Rule", "Type", "Selection State", "Element Accent" })
                    Hide(card, name);
                borders[i].sprite = null; borders[i].color = Color.clear; borders[i].enabled = true; borders[i].raycastTarget = true;
                panels[i].sprite = theme.Paper; panels[i].type = Image.Type.Simple; panels[i].color = Color.white;
                panels[i].raycastTarget = false; CommerceUi.Region(panels[i].rectTransform, 0f, 0f, 1f, 1f);
                CommerceUi.Region(portraits[i].rectTransform, .035f, .14f, .965f, .94f);
                portraits[i].preserveAspect = true; portraits[i].color = Color.white; portraits[i].raycastTarget = false;
                CommerceUi.Region(names[i], .035f, .025f, .965f, .12f);
                SetText(names[i].GetComponent<Text>(), theme.Heading, 36, TextAnchor.MiddleCenter);
                var selection = checks[i].transform;
                Require(selection.parent == card, "The existing selection check must belong to its character card.");
                var frame = selection.GetComponent<Image>();
                if (frame != null) { frame.enabled = false; frame.raycastTarget = false; }
                ResultOutline(selection, CommerceUi.Gold);
                var check = selection.Find("Gilded Selection Check")?.GetComponent<Image>();
                Require(check != null && check.sprite != null, "The existing character selection check artwork is required.");
                check.color = CommerceUi.Ink; check.raycastTarget = false;
                CommerceUi.Region(check.rectTransform, .82f, .88f, .96f, .96f);
                check.transform.SetAsLastSibling();
                // Selection state labels remain bound because the existing presenter owns the check visibility.
                states[i].gameObject.SetActive(false);
            }
            screenFields.FindProperty("_gilded").boolValue = true;
            screenFields.FindProperty("_selectedColor").colorValue = Color.clear;
            screenFields.FindProperty("_idleColor").colorValue = Color.clear;
            screenFields.FindProperty("_selectedPanelColor").colorValue = Color.white;
            screenFields.FindProperty("_idlePanelColor").colorValue = Color.white;

            Paper(identity.GetComponent<Image>(), theme, false);
            ConfigureInput(nameInput, theme); ConfigureInput(ageInput, theme);
            SetText(nameLabel.GetComponent<Text>(), theme.Body, 36, TextAnchor.MiddleLeft, "Name");
            SetText(ageLabel.GetComponent<Text>(), theme.Body, 36, TextAnchor.MiddleLeft, "Age");
            var notice = CommerceUi.Text(DisclosureName, safe, DisclosureText, theme, 0f, 0f, 1f, 1f, 30);
            SetText(notice, theme.Body, 30, TextAnchor.MiddleCenter);
            SetText(error.GetComponent<Text>(), theme.Body, 32, TextAnchor.MiddleCenter);
            error.GetComponent<Text>().color = new Color(.57f, .16f, .12f);
            Paper(confirm.image, theme, true);
            foreach (Transform child in confirm.transform)
                if (child.name == "Gold Diamond Detail") child.gameObject.SetActive(false);
            confirm.targetGraphic = confirm.image; confirm.transition = Selectable.Transition.ColorTint; confirm.spriteState = default;
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = colors.selectedColor = new Color(.96f, .92f, .83f);
            confirm.colors = colors;
            SetText(Read<Text>(screenFields, "_confirmLabel"), theme.Heading, 48, TextAnchor.MiddleCenter, "Save & continue");

            Link(back, null, buttons[0], null, buttons[0]);
            Link(buttons[0], null, buttons[1], back, nameInput);
            Link(buttons[1], buttons[0], null, back, ageInput);
            Link(nameInput, null, ageInput, buttons[0], confirm);
            Link(ageInput, nameInput, null, buttons[1], confirm);
            Link(confirm, nameInput, ageInput, nameInput, null);

            var placements = new SerializedObject(gilded);
            Place(placements, (RectTransform)back.transform, new Rect(40, 32, 132, 132));
            Place(placements, step, new Rect(350, 52, 241, 48));
            Place(placements, title, new Rect(176, 174, 590, 84));
            Place(placements, rule, new Rect(304, 280, 333, 4));
            for (int i = 0; i < buttons.Length; i++)
                Place(placements, (RectTransform)buttons[i].transform, new Rect(60 + i * 422, 340, 402, 710));
            Place(placements, identity, new Rect(52, 1090, 837, 312));
            Place(placements, nameLabel, new Rect(90, 1110, 500, 44));
            Place(placements, ageLabel, new Rect(672, 1110, 180, 44));
            Place(placements, (RectTransform)nameInput.transform, new Rect(71, 1170, 557, 144));
            Place(placements, (RectTransform)ageInput.transform, new Rect(654, 1170, 216, 144));
            Place(placements, notice.rectTransform, new Rect(78, 1334, 785, 52));
            Place(placements, error, new Rect(70, 1418, 801, 60));
            Place(placements, (RectTransform)confirm.transform, new Rect(52, 1498, 837, 144));
            placements.ApplyModifiedPropertiesWithoutUndo();
            var hidden = new[] { buttons[0].gameObject, buttons[1].gameObject, back.gameObject, step.gameObject,
                title.gameObject, rule.gameObject, notice.gameObject,
                (layoutFields.FindProperty("_subtitle").objectReferenceValue as Component)?.gameObject }.Where(item => item != null).ToArray();
            var hiddenProperty = layoutFields.FindProperty("_keyboardHidden");
            hiddenProperty.arraySize = hidden.Length;
            for (int i = 0; i < hidden.Length; i++) hiddenProperty.GetArrayElementAtIndex(i).objectReferenceValue = hidden[i];
            layoutFields.ApplyModifiedPropertiesWithoutUndo(); screenFields.ApplyModifiedPropertiesWithoutUndo();
            layout.ApplyLayout();
            ValidateAuthored(new SerializedObject(screen), new SerializedObject(layout), theme, safe, gilded, form);
            return true;
        }

        private static bool UseBackArrow(Button back)
        {
            var medallion = back.transform.Find("Gilded Back Medallion");
            if (medallion == null) return false;
            var arrow = FantasyUiStyle.Sprite("Icons/Navigation/nav_back.png");
            Require(arrow != null, "The shared Back arrow is required.");
            var face = back.GetComponent<Image>();
            face.sprite = arrow;
            face.color = Color.white;
            var mask = back.GetComponent<Mask>();
            if (mask != null) Object.DestroyImmediate(mask);
            Object.DestroyImmediate(medallion.gameObject);
            return true;
        }

        private static void ValidateAuthored(SerializedObject screen, SerializedObject layout, CommerceUiTheme theme,
            RectTransform safe, GildedLayout gilded, RectTransform[] form)
        {
            var notice = safe.Find(DisclosureName)?.GetComponent<Text>();
            var rule = safe.Find(HeadingRuleName) as RectTransform;
            Require(notice != null && notice.font == theme.Body && !string.IsNullOrWhiteSpace(notice.text) && rule != null,
                "The existing migration marker is incomplete; preserve the scene and repair its presentation bindings.");
            Require(screen.FindProperty("_gilded").boolValue && ReadArray<Image>(screen, "_choicePanels").All(image => image.sprite == theme.Paper),
                "The authored character cards must retain the Victory paper.");
            foreach (var check in ReadArray<GameObject>(screen, "_gildedChecks"))
                Require(new[] { "Top", "Bottom", "Left", "Right" }.All(edge => check.transform.Find("Result " + edge + " Edge")?.GetComponent<Image>() != null) &&
                    check.transform.Find("Gilded Selection Check")?.GetComponent<Image>() != null,
                    "Each existing character selection marker needs its stroke and check.");
            foreach (string field in new[] { "_nameInput", "_ageInput" })
            {
                var input = Read<InputField>(screen, field);
                Require(input.shouldHideMobileInput && input.image.sprite == theme.Paper && input.textComponent.font == theme.Body,
                    "Identity inputs must retain the in-game text field and Victory styling.");
            }
            Require(Read<Button>(screen, "_confirmButton").image.sprite == theme.Paper &&
                Read<Text>(screen, "_confirmLabel").font == theme.Heading, "The primary action must retain the Victory styling.");
            var hidden = ReadArray<GameObject>(layout, "_keyboardHidden");
            Require(hidden.Contains(notice.gameObject) && ReadArray<Button>(screen, "_choiceButtons").All(button => hidden.Contains(button.gameObject)),
                "The keyboard presentation must hide the character choices and permanence copy.");
            Require(hidden.Distinct().Count() == hidden.Length, "Keyboard visibility bindings must be unique so their active states restore correctly.");
            Require(hidden.All(item => item.transform != safe && form.All(control => control != item.transform && !control.IsChildOf(item.transform))),
                "Keyboard visibility must never hide the identity form or its owner.");
            var fields = new SerializedObject(gilded);
            var targets = ReadArray<RectTransform>(fields, "_targets");
            Require(Read<RectTransform>(fields, "_root") == safe && fields.FindProperty("_placements").arraySize == targets.Length && form.All(targets.Contains) &&
                targets.Contains(notice.rectTransform) && targets.Contains(rule), "The saved layout placements are incomplete.");
        }

        private static void ConfigureInput(InputField input, CommerceUiTheme theme)
        {
            Paper(input.image, theme, true);
            input.shouldHideMobileInput = true;
            input.caretColor = CommerceUi.Ink;
            SetText(input.textComponent, theme.Body, 48, TextAnchor.MiddleLeft);
            input.textComponent.resizeTextForBestFit = false;
            CommerceUi.Region(input.textComponent.rectTransform, .045f, .08f, .955f, .92f);
            if (input.placeholder is Text placeholder)
            {
                SetText(placeholder, theme.Body, 48, TextAnchor.MiddleLeft);
                placeholder.color = new Color(CommerceUi.Ink.r, CommerceUi.Ink.g, CommerceUi.Ink.b, .65f);
                placeholder.resizeTextForBestFit = false;
                CommerceUi.Region(placeholder.rectTransform, .045f, .08f, .955f, .92f);
            }
        }

        private static void Paper(Image image, CommerceUiTheme theme, bool outline)
        {
            Require(image != null, "An existing control paper surface is missing.");
            Hide(image.transform, "Gilded Ornament"); Hide(image.transform, "Gilded Frame");
            image.sprite = theme.Paper; image.type = Image.Type.Simple; image.color = Color.white;
            if (outline) ResultOutline(image.transform, CommerceUi.Gold);
        }

        private static void SetText(Text text, Font font, int size, TextAnchor alignment, string caption = null)
        {
            Require(text != null, "An existing text binding is missing.");
            ResultText(text, font, size, alignment);
            if (caption != null) text.text = caption;
        }

        private static void Link(Selectable control, Selectable left, Selectable right, Selectable up, Selectable down) =>
            control.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left,
                selectOnRight = right, selectOnUp = up, selectOnDown = down };

        private static void Hide(Transform parent, string name) => parent.Find(name)?.gameObject.SetActive(false);

        private static T Read<T>(SerializedObject fields, string name) where T : Object
        {
            var value = fields.FindProperty(name)?.objectReferenceValue as T;
            Require(value != null, "Missing binding: " + name);
            return value;
        }

        private static T[] ReadArray<T>(SerializedObject fields, string name) where T : Object
        {
            var property = fields.FindProperty(name);
            Require(property != null && property.isArray, "Missing array: " + name);
            var values = Enumerable.Range(0, property.arraySize).Select(index => property.GetArrayElementAtIndex(index).objectReferenceValue as T).ToArray();
            Require(values.All(value => value != null), "An authored reference is missing in " + name);
            return values;
        }

        private static void Place(SerializedObject fields, RectTransform target, Rect reference)
        {
            var targets = fields.FindProperty("_targets"); var placements = fields.FindProperty("_placements");
            Require(targets != null && placements != null && targets.arraySize == placements.arraySize, "The existing placement arrays must match.");
            int index = 0;
            while (index < targets.arraySize && targets.GetArrayElementAtIndex(index).objectReferenceValue != target) index++;
            if (index == targets.arraySize) { targets.arraySize++; placements.arraySize++; }
            targets.GetArrayElementAtIndex(index).objectReferenceValue = target;
            placements.GetArrayElementAtIndex(index).rectValue = reference;
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("Character selection: " + message); }
    }
}
