using System;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Authors a reusable native overlay. Does not open or save scenes.</summary>
    public static class CompanionTrainingBuilder
    {
        private const string Art = "Assets/_Aevareth_Monster_Realm/Art/UI/Selection/Enhanced";
        private static readonly Color Gold = new Color(.91f, .79f, .53f);
        private static readonly Color Ivory = new Color(.97f, .95f, .89f);
        private static readonly Color Ink = new Color(.035f, .065f, .095f);

        public static CompanionTrainingView Build(RectTransform canvas)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            Font heading = AssetDatabase.LoadAssetAtPath<Font>(Art + "/Fonts/Cinzel.ttf");
            Sprite ornament = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Frames/frame_legendary.png");
            Image blocker = CreateImage("CompanionTrainingModal", canvas, null);
            Stretch(blocker.rectTransform);
            blocker.color = new Color(.005f, .015f, .025f, .94f); blocker.raycastTarget = true;
            var view = blocker.gameObject.AddComponent<CompanionTrainingView>();
            Image border = CreateImage("CompanionTrainingPanel", blocker.rectTransform, null);
            border.color = Gold; border.raycastTarget = true;
            RectTransform panel = border.rectTransform;
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(1000f, 1500f);
            Image face = CreateImage("Panel Interior", panel, null);
            Inset(face.rectTransform, 2f); face.color = Ink;
            Image frame = CreateImage("Engraved Training Frame", panel, ornament);
            Inset(frame.rectTransform, 4f); frame.type = Image.Type.Sliced; frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = 5f; frame.color = new Color(1f, 1f, 1f, .6f);

            RectTransform header = CreateRect("Training Header", panel);
            Image portrait = CreateImage("Training Portrait", header, null);
            portrait.preserveAspect = true; Region(portrait.rectTransform, 0f, 0f, .19f, 1f);
            Text eyebrow = Label("Training Eyebrow", header, "COMPANION TRAINING", 21, null, true);
            eyebrow.color = Gold; Region(eyebrow.rectTransform, .21f, .76f, 1f, 1f);
            Text title = Label("TrainingTitle", header, "Companion training", 44, heading);
            Region(title.rectTransform, .21f, .24f, 1f, .76f);
            Text identity = Label("TrainingIdentity", header, string.Empty, 23);
            identity.color = Gold; Region(identity.rectTransform, .21f, 0f, 1f, .24f);

            RectTransform tabs = CreateRect("Training Tabs", panel);
            Button growthTab = Button("CompanionTrainingGrowthTab", tabs, "GROWTH", out _);
            Region((RectTransform)growthTab.transform, 0f, 0f, .49f, 1f);
            Button skillsTab = Button("CompanionTrainingSkillsTab", tabs, "SKILLS", out _);
            Region((RectTransform)skillsTab.transform, .51f, 0f, 1f, 1f);

            RectTransform equipment = CreateRect("Training Equipment", panel);
            Image equipmentBanner = CreateImage("Training Selected Move Banner", equipment, null);
            Region(equipmentBanner.rectTransform, 0f, .78f, 1f, 1f);
            equipmentBanner.color = new Color(.055f, .085f, .12f);
            Text equipmentHint = Label("TrainingEquipmentHint", equipmentBanner.rectTransform, "YOUR FOUR MOVES", 21, null, true);
            equipmentHint.color = Gold; Region(equipmentHint.rectTransform, .02f, .05f, .98f, .95f);
            var slots = new Button[4]; var slotLabels = new Text[4];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = Button("TrainingSlot" + i, equipment, "SLOT " + (i + 1), out slotLabels[i]);
                slotLabels[i].fontSize = slotLabels[i].resizeTextMaxSize = 23;
                float left = i % 2 == 0 ? 0f : .51f;
                float bottom = i < 2 ? .39f : 0f;
                Region((RectTransform)slots[i].transform, left, bottom, left + .49f, bottom + .34f);
            }
            RectTransform filters = CreateRect("Training Filters", panel);
            InputField search = SearchField(filters);
            Region((RectTransform)search.transform, 0f, .58f, .86f, 1f);
            Button clearSearch = Button("TrainingClearSearch", filters, "CLEAR", out Text clearLabel);
            clearLabel.fontSize = clearLabel.resizeTextMaxSize = 20;
            Region((RectTransform)clearSearch.transform, .88f, .58f, 1f, 1f);
            Button elementFilter = Button("TrainingElementFilter", filters, "ELEMENT: ALL", out Text elementFilterLabel);
            elementFilterLabel.name = "TrainingElementFilterLabel";
            elementFilterLabel.fontSize = elementFilterLabel.resizeTextMaxSize = 23;
            Region((RectTransform)elementFilter.transform, 0f, .16f, .49f, .51f);
            Button knownFilter = Button("TrainingKnownFilter", filters, "SHOW: ALL MOVES", out Text knownFilterLabel);
            knownFilterLabel.name = "TrainingKnownFilterLabel";
            knownFilterLabel.fontSize = knownFilterLabel.resizeTextMaxSize = 23;
            Region((RectTransform)knownFilter.transform, .51f, .16f, 1f, .51f);
            Text resultCount = Label("TrainingSearchCount", filters, BattleSkills.All.Count + " OF " + BattleSkills.All.Count + " MOVES", 18);
            resultCount.color = new Color(.70f, .76f, .81f); resultCount.resizeTextMinSize = 16;
            Region(resultCount.rectTransform, .01f, 0f, .99f, .15f);

            Image scrollFace = CreateImage("CompanionTrainingScroll", panel, null);
            scrollFace.color = new Color(.01f, .025f, .04f, .7f); scrollFace.raycastTarget = true;
            ScrollRect scroll = scrollFace.gameObject.AddComponent<ScrollRect>();
            Image viewport = CreateImage("Viewport", scrollFace.rectTransform, null);
            Region(viewport.rectTransform, 0f, 0f, .975f, 1f);
            viewport.color = Color.clear; viewport.raycastTarget = true; viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = CreateRect("Training Content", viewport.rectTransform);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1f); content.offsetMin = content.offsetMax = Vector2.zero;
            Stack(content, 12f);
            ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport.rectTransform; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55f; scroll.decelerationRate = .12f;
            Image track = CreateImage("Training Scrollbar", scrollFace.rectTransform, null);
            Region(track.rectTransform, .986f, 0f, 1f, 1f); track.color = new Color(Gold.r, Gold.g, Gold.b, .16f);
            track.raycastTarget = true;
            Scrollbar scrollbar = track.gameObject.AddComponent<Scrollbar>();
            Image handle = CreateImage("Handle", track.rectTransform, null); Stretch(handle.rectTransform);
            handle.color = Gold; handle.raycastTarget = true;
            scrollbar.targetGraphic = handle; scrollbar.handleRect = handle.rectTransform;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = scrollbar;

            RectTransform growth = CreateRect("Training Growth", content); Stack(growth, 14f);
            Text points = Label("TrainingPoints", growth, "POINTS AVAILABLE", 31, null, true);
            points.color = Gold; Height(points.gameObject, 68f);
            Text rules = Label("Training Point Rules", growth,
                "Spend one point at a time. Every level after the first grants one point; each new form grants five. HP investment adds only its increase to current HP.", 24);
            Height(rules.gameObject, 110f);
            string[] statNames = { "OFFENCE", "DEFENCE", "HP", "CRITICAL CHANCE" };
            string[] statHints = { "+1 offence per point", "+1 defence per point", "+5 maximum HP per point", "+0.5 percentage point, up to 50%" };
            var statButtons = new Button[4]; var statValues = new Text[4]; var growthInfo = new Button[6];
            for (int i = 0; i < statNames.Length; i++)
            {
                Image row = Card("TrainingStat" + i, growth); Height(row.gameObject, 142f);
                growthInfo[i] = InspectCard(row);
                Text name = Label("TrainingStatName" + i, row.rectTransform, statNames[i], 23, null, true);
                name.color = Gold; Region(name.rectTransform, .035f, .66f, .75f, .94f);
                statValues[i] = Label("TrainingStatValue" + i, row.rectTransform, string.Empty, 30);
                Region(statValues[i].rectTransform, .035f, .31f, .76f, .66f);
                Text hint = Label("TrainingStatHint" + i, row.rectTransform, statHints[i], 22);
                hint.color = new Color(.75f, .8f, .79f); Region(hint.rectTransform, .035f, .06f, .76f, .31f);
                statButtons[i] = Button("TrainingStatAdd" + i, row.rectTransform, "+1", out _, true);
                Region((RectTransform)statButtons[i].transform, .80f, .18f, .965f, .82f);
            }
            Image evolutionCard = Card("Training Evolution Card", growth); Height(evolutionCard.gameObject, 240f);
            growthInfo[4] = InspectCard(evolutionCard);
            Text evolution = Label("TrainingEvolution", evolutionCard.rectTransform, string.Empty, 25);
            Region(evolution.rectTransform, .035f, .07f, .965f, .93f);
            Image passiveCard = Card("Training Passive Card", growth); Height(passiveCard.gameObject, 176f);
            growthInfo[5] = InspectCard(passiveCard);
            Text passive = Label("TrainingPassive", passiveCard.rectTransform, string.Empty, 25);
            Region(passive.rectTransform, .035f, .08f, .965f, .92f);

            RectTransform skills = CreateRect("Training Skill Library", content); Stack(skills, 10f);
            Button template = SkillTemplate(skills);
            template.gameObject.SetActive(false);
            Image emptyState = Card("Training Empty Results", skills); Height(emptyState.gameObject, 210f);
            Text emptyLabel = Label("TrainingSearchEmpty", emptyState.rectTransform, string.Empty, 24);
            Region(emptyLabel.rectTransform, .05f, .40f, .95f, .93f);
            Button resetFilters = Button("TrainingResetFilters", emptyState.rectTransform, "RESET LIBRARY", out _, true);
            Region((RectTransform)resetFilters.transform, .20f, .07f, .80f, .31f);
            emptyState.gameObject.SetActive(false);

            RectTransform footer = CreateRect("Training Footer", panel);
            Text status = Label("TrainingStatus", footer, string.Empty, 25);
            status.resizeTextMinSize = 16;
            Region(status.rectTransform, .01f, .51f, .99f, 1f);
            Button close = Button("CloseCompanionTrainingButton", footer, "RETURN TO COMPANIONS", out _, true);
            Region((RectTransform)close.transform, 0f, 0f, 1f, .43f);

            var serialized = new SerializedObject(view);
            Set(serialized, "_panel", panel); Set(serialized, "_header", header); Set(serialized, "_tabs", tabs);
            Set(serialized, "_equipment", equipment); Set(serialized, "_filters", filters); Set(serialized, "_footer", footer);
            Set(serialized, "_scroll", scroll); Set(serialized, "_content", content);
            Set(serialized, "_growthGroup", growth.gameObject); Set(serialized, "_skillGroup", skills.gameObject);
            Set(serialized, "_title", title); Set(serialized, "_identity", identity); Set(serialized, "_portrait", portrait);
            Set(serialized, "_points", points); Set(serialized, "_evolution", evolution); Set(serialized, "_passive", passive);
            Set(serialized, "_status", status); Set(serialized, "_close", close); Set(serialized, "_growthTab", growthTab);
            Set(serialized, "_skillsTab", skillsTab); Set(serialized, "_equipmentHint", equipmentHint);
            Set(serialized, "_elementFilter", elementFilter); Set(serialized, "_knownFilter", knownFilter);
            Set(serialized, "_elementFilterLabel", elementFilterLabel); Set(serialized, "_knownFilterLabel", knownFilterLabel);
            Set(serialized, "_skillTemplate", template);
            Set(serialized, "_searchInput", search); Set(serialized, "_clearSearch", clearSearch);
            Set(serialized, "_resetFilters", resetFilters); Set(serialized, "_resultCount", resultCount);
            Set(serialized, "_emptyState", emptyState.gameObject); Set(serialized, "_emptyLabel", emptyLabel);
            Set(serialized, "_equipmentBanner", equipmentBanner);
            Set(serialized, "_skillLearningConfirmation", MonsterViewAuthoring.BuildSkillLearningConfirmation(panel, CommerceUiTheme.Load()));
            // Training only needs rune sprites. The battle catalog also pulls all effect
            // prefabs and audio into Home/Map, delaying their cold scene entrances.
            var artwork = new Sprite[BattleSkills.All.Count];
            for (int i = 0; i < artwork.Length; i++)
                artwork[i] = AssetDatabase.LoadAssetAtPath<Sprite>(ElementalSkillAssetBuilder.ArtworkRoot + "/rune_" + BattleSkills.All[i].Id + ".png");
            SetArray(serialized, "_skillArtwork", artwork);
            SetArray(serialized, "_statValues", statValues); SetArray(serialized, "_statButtons", statButtons);
            SetArray(serialized, "_growthInfo", growthInfo);
            SetArray(serialized, "_slotButtons", slots); SetArray(serialized, "_slotLabels", slotLabels);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            view.ApplyLayout();
            blocker.gameObject.SetActive(false);
            return view;
        }

        private static Button SkillTemplate(RectTransform parent)
        {
            Image border = Card("CompanionTrainingSkillTemplate", parent); Height(border.gameObject, 174f);
            border.raycastTarget = true;
            Button button = border.gameObject.AddComponent<Button>();
            button.targetGraphic = border.transform.Find("Interior").GetComponent<Image>();
            Colors(button);
            Sprite circle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/States/state_node.png");
            Image accent = CreateImage("Rune Accent", border.rectTransform, circle);
            RunePosition(accent.rectTransform, 82f); accent.preserveAspect = true;
            accent.color = new Color(Gold.r, Gold.g, Gold.b, .58f);
            Image medallion = CreateImage("Rune Medallion", accent.rectTransform, circle);
            Inset(medallion.rectTransform, 2f); medallion.preserveAspect = true;
            medallion.color = new Color(.025f, .045f, .065f);
            Image rune = CreateImage("Rune", border.rectTransform, null); rune.preserveAspect = true;
            RunePosition(rune.rectTransform, 72f);
            Text name = Label("Name", border.rectTransform, "Move", 27, null, true);
            Region(name.rectTransform, .13f, .74f, .965f, .97f); name.color = Ivory;
            Text meta = Label("Meta", border.rectTransform, string.Empty, 20);
            meta.color = new Color(.73f, .82f, .87f); meta.resizeTextMinSize = 18;
            Region(meta.rectTransform, .13f, .54f, .965f, .74f);
            Text details = Label("Details", border.rectTransform, string.Empty, 22);
            Region(details.rectTransform, .13f, .22f, .965f, .54f);
            Text state = Label("State", border.rectTransform, string.Empty, 18, null, true);
            state.resizeTextMinSize = 17;
            Region(state.rectTransform, .13f, .025f, .75f, .22f);
            Image action = CreateImage("Action", border.rectTransform, null);
            action.color = new Color(Gold.r, Gold.g, Gold.b, .2f);
            Region(action.rectTransform, .77f, .035f, .965f, .21f);
            Text actionLabel = Label("Label", action.rectTransform, "LEARN MOVE", 18, null, true);
            actionLabel.alignment = TextAnchor.MiddleCenter;
            Region(actionLabel.rectTransform, .025f, .05f, .975f, .95f);
            return button;
        }

        private static InputField SearchField(RectTransform parent)
        {
            Image border = CreateImage("TrainingSearchInput", parent, null);
            border.color = new Color(.43f, .50f, .56f); border.raycastTarget = true;
            Image face = CreateImage("Search Interior", border.rectTransform, null);
            Inset(face.rectTransform, 1f); face.color = new Color(.035f, .065f, .095f);
            RectTransform viewport = CreateRect("Search Text Viewport", border.rectTransform);
            Stretch(viewport); viewport.offsetMin = new Vector2(16f, 6f); viewport.offsetMax = new Vector2(-16f, -6f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Text value = Label("TrainingSearchText", viewport, string.Empty, 25); Stretch(value.rectTransform);
            value.resizeTextForBestFit = false;
            Text placeholder = Label("TrainingSearchPlaceholder", viewport, "Find a skill…", 25);
            Stretch(placeholder.rectTransform); placeholder.resizeTextForBestFit = false;
            placeholder.fontStyle = FontStyle.Italic; placeholder.color = new Color(.64f, .71f, .77f);
            InputField field = border.gameObject.AddComponent<InputField>();
            field.targetGraphic = face; field.textComponent = value; field.placeholder = placeholder;
            field.contentType = InputField.ContentType.Standard; field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = 64; field.customCaretColor = true; field.caretColor = Gold;
            field.selectionColor = new Color(Gold.r, Gold.g, Gold.b, .35f);
            return field;
        }

        private static void RunePosition(RectTransform rect, float diameter)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(.0675f, .63f);
            rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(diameter, diameter);
        }

        private static Image Card(string name, Transform parent)
        {
            Image border = CreateImage(name, parent, null); border.color = new Color(Gold.r, Gold.g, Gold.b, .55f);
            Image face = CreateImage("Interior", border.rectTransform, null); Inset(face.rectTransform, 1f);
            face.color = new Color(.055f, .095f, .125f); return border;
        }
        private static Button InspectCard(Image card)
        {
            card.raycastTarget = true;
            Button button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card.transform.Find("Interior").GetComponent<Image>();
            Colors(button); return button;
        }
        private static Button Button(string name, Transform parent, string caption, out Text label, bool primary = false)
        {
            Image border = CreateImage(name, parent, null); border.color = Gold; border.raycastTarget = true;
            Image face = CreateImage("Face", border.rectTransform, null); Inset(face.rectTransform, 2f);
            face.color = primary ? Ivory : new Color(.07f, .115f, .135f);
            Button button = border.gameObject.AddComponent<Button>(); button.targetGraphic = face; Colors(button);
            label = Label("Label", border.rectTransform, caption, 27, null, true);
            label.alignment = TextAnchor.MiddleCenter;
            Region(label.rectTransform, .04f, .10f, .96f, .90f);
            if (primary)
            { label.color = Ink; label.GetComponent<Shadow>().enabled = false; }
            return button;
        }
        private static void Colors(Button button)
        {
            ColorBlock colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1.45f, 1.35f, 1.2f);
            colors.pressedColor = new Color(.85f, .81f, .7f);
            colors.disabledColor = new Color(.54f, .58f, .6f, .75f); colors.fadeDuration = .1f;
            button.colors = colors;
        }
        private static Text Label(string name, Transform parent, string value, int size, Font font = null, bool bold = false)
        {
            Text label = CreateText(name, parent, value, size, bold ? FontStyle.Bold : FontStyle.Normal);
            label.color = Ivory; label.alignment = TextAnchor.MiddleLeft;
            label.resizeTextMinSize = Mathf.Min(20, size); label.resizeTextMaxSize = size;
            if (font != null) label.font = font;
            return label;
        }
        private static void Height(GameObject target, float height)
        { LayoutElement size = target.AddComponent<LayoutElement>(); size.minHeight = size.preferredHeight = height; }
        private static void Stack(RectTransform target, float spacing)
        {
            VerticalLayoutGroup stack = target.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = spacing; stack.padding = new RectOffset(4, 4, 4, 4);
            stack.childControlWidth = stack.childControlHeight = stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
        }
        private static void Region(RectTransform rect, float left, float bottom, float right, float top)
        { rect.anchorMin = new Vector2(left, bottom); rect.anchorMax = new Vector2(right, top); rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static void Inset(RectTransform rect, float amount)
        { Stretch(rect); rect.offsetMin = new Vector2(amount, amount); rect.offsetMax = new Vector2(-amount, -amount); }
        private static void Set(SerializedObject target, string field, UnityEngine.Object value)
        { target.FindProperty(field).objectReferenceValue = value; }
        private static void SetArray<T>(SerializedObject target, string field, T[] values) where T : UnityEngine.Object
        {
            SerializedProperty array = target.FindProperty(field); array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
