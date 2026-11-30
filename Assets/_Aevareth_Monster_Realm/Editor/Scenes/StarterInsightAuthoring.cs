using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Aevareth.Editor.BattleHudArtworkAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Explicitly authors the existing starter carousel and its optional, same-screen details presentation.</summary>
    public static class StarterInsightAuthoring
    {
        public const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity";
        public const string FirstWorldPath = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset";
        public const string RecommendedStarter = "leafkit";
        public const string PanelName = "Starter Insight Panel", RibbonName = "Recommended Ribbon";
        public const string DisclosureName = "Starter Choice Notice", DisclosureText = "Your starter choice is permanent.";
        public const string DetailsButtonName = "Starter Details Button", CloseButtonName = "Starter Details Close";
        private static readonly string[] StatLabels = { "HP", "Offence", "Defence", "Critical" };
        private static readonly Color Muted = new Color(.43f, .31f, .12f);
        // GildedLayout owns these editable 941 x 1672 reference placements.
        private static readonly Rect CarouselPlacement = new Rect(0, 292, 941, 910);
        private static readonly Rect PanelPlacement = new Rect(45, 292, 851, 1320);
        private static readonly Rect HintPlacement = new Rect(125, 1224, 170, 144);

        [MenuItem("Tools/Aevareth/Onboarding/Author Starter Stats, Skills and Recommendation")]
        public static void Author()
        {
            RequireBatchSession();
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (UpgradeScene(scene))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene, ScenePath))
                        throw new InvalidOperationException("Could not save the starter presentation.");
                }
                Debug.Log("AEVARETH_STARTER_INSIGHT: compact selection and optional details verified.");
            }
            finally
            {
                if (previous != null && previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }

        public static void ApplyBatch() => Author();

        [MenuItem("Tools/Aevareth/Onboarding/Hide Starter Carousel Arrows")]
        public static void HideCarouselArrows()
        {
            RequireBatchSession();
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var carousel = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CompanionCarousel>(true)).Single();
                Require(carousel.PreviousArrow != null && carousel.NextArrow != null, "The existing starter arrows are required.");
                var fields = new SerializedObject(carousel);
                fields.FindProperty("_showNavigationArrows").boolValue = false;
                fields.ApplyModifiedPropertiesWithoutUndo();
                carousel.ApplyNavigationHints();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the starter arrow visibility.");
            }
            finally { StartupSceneBuilder.RestoreScenes(previous); }
        }

        internal static bool UpgradeScene(Scene scene)
        {
            Require(scene.IsValid() && scene.isLoaded, "The saved Starter Selection scene must be open.");
            var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();
            // Load after opening the scene, which unloads previously unreferenced assets.
            var theme = CommerceUiTheme.Load();
            var world = AssetDatabase.LoadAssetAtPath<MapDefinition>(FirstWorldPath);
            Require(theme != null && theme.Paper != null && theme.Heading != null && theme.Body != null && world != null,
                "The existing Victory paper, fonts and first world are required.");
            var owner = new SerializedObject(screen);
            var layout = screen.GetComponent<ChoiceSelectionLayout>();
            Require(layout != null && !owner.FindProperty("_isCharacterSelection").boolValue,
                "This tool only authors the existing Starter Selection screen.");
            Require(owner.FindProperty("_starterDetailsPanel") != null, "The current starter details presenter is required.");
            var safe = Read<RectTransform>(layout, "_safeArea");
            var gilded = Read<GildedLayout>(layout, "_gildedLayout");
            var ids = ReadStrings(screen, "_choiceIds");
            var cards = ReadArray<MonsterCardPanel>(screen, "_choiceCards");
            var buttons = ReadArray<Button>(screen, "_choiceButtons");
            Require(safe != null && gilded != null && ids.SequenceEqual(new[] { "leafkit", "aquafin", "flampio" }) &&
                cards.Length == 3 && cards.All(card => card != null && card.Portrait != null && card.Portrait.sprite != null) &&
                buttons.Length == 3 && buttons.All(button => button != null), "The three existing starter cards and artwork are required.");
            var viewport = Read<RectTransform>(layout, "_carouselViewport");
            var hint = Read<Text>(screen, "_carouselHint");
            var confirm = Read<Button>(screen, "_confirmButton");
            var title = Read<RectTransform>(layout, "_title");
            var step = Read<RectTransform>(layout, "_eyebrow");
            var error = Read<RectTransform>(layout, "_errorLabel");
            Require(new[] { viewport, hint != null ? hint.rectTransform : null, confirm != null ? (RectTransform)confirm.transform : null,
                title, step, error }.All(rect => rect != null && rect.parent == safe),
                "The existing carousel, header and footer must remain Safe Area siblings.");

            if (safe.Find(DetailsButtonName) != null || safe.Find(DisclosureName) != null ||
                safe.Find(PanelName + "/Details Portrait") != null || Read<GameObject>(screen, "_starterDetailsPanel") != null)
            {
                ValidateAuthored(screen, theme, safe, gilded);
                return false; // Preserve Inspector tuning; a partial prior migration must fail validation.
            }

            var panel = safe.Find(PanelName) as RectTransform ?? BuildPanel(safe, theme);
            Require(panel.parent == safe, "The existing insight panel must remain under Safe Area.");
            var stats = Enumerable.Range(0, 4).Select(i => Child<Text>(panel, "Stat " + i + "/Value")).ToArray();
            var icons = Enumerable.Range(0, 4).Select(i => Child<Image>(panel, "Opening Move " + i + "/Rune")).ToArray();
            var names = Enumerable.Range(0, 4).Select(i => Child<Text>(panel, "Opening Move " + i + "/Name")).ToArray();
            var levels = Enumerable.Range(0, 4).Select(i => Child<Text>(panel, "Opening Move " + i + "/Level")).ToArray();
            var badges = cards.Select(card => (card.transform.Find(RibbonName) ?? BuildRibbon(card.transform, theme)).gameObject).ToArray();
            foreach (var badge in badges)
            {
                // Keep the existing ribbon and art inside the viewport, including the card's focus scale.
                CommerceUi.Region((RectTransform)badge.transform, .30f, .945f, .70f, 1.005f);
                var caption = Child<Text>(badge.transform, "Caption");
                StyleText(caption, theme.Heading, 32, TextAnchor.MiddleCenter, "RECOMMENDED");
                caption.resizeTextMinSize = 30; caption.color = new Color(.96f, .89f, .68f);
            }
            StyleDetails(panel, theme);
            var portrait = CommerceUi.Art("Details Portrait", panel, cards[0].Portrait.sprite, 0, 0, 1, 1);
            portrait.color = Color.white; portrait.preserveAspect = true; portrait.raycastTarget = false;
            InPanel(portrait.rectTransform, new Rect(44, 26, 190, 190));
            var detailsTitle = CommerceUi.Text("Details Title", panel, "", theme, 0, 0, 1, 1, 46, true);
            StyleText(detailsTitle, theme.Heading, 46, TextAnchor.MiddleLeft);
            InPanel(detailsTitle.rectTransform, new Rect(260, 36, 547, 100));
            var detailsLevel = CommerceUi.Text("Details Level", panel, "", theme, 0, 0, 1, 1, 36);
            StyleText(detailsLevel, theme.Body, 36, TextAnchor.MiddleLeft);
            InPanel(detailsLevel.rectTransform, new Rect(260, 140, 547, 56));
            var close = CommerceUi.Button(CloseButtonName, panel, "Close details", theme, 0, 0, 1, 1, null);
            StyleButton(close, theme, 44, true);
            InPanel((RectTransform)close.transform, new Rect(44, 1162, 763, 144));
            close.navigation = new Navigation { mode = Navigation.Mode.None };

            foreach (string name in new[] { "Gilded Heading Divider", "Gilded Setup Header Rule", "Gilded Step Left", "Gilded Step Right", "Gilded Step Line" })
                Hide(safe, name);
            foreach (string field in new[] { "_subtitle", "_detailPanel", "_detailTitle", "_detailDescription", "_stepOrnament", "_headerRule" })
                Read<Component>(layout, field)?.gameObject.SetActive(false);
            StyleText(title.GetComponent<Text>(), theme.Heading, 50, TextAnchor.MiddleCenter, "Your first companion");
            StyleText(step.GetComponent<Text>(), theme.Body, 32, TextAnchor.MiddleCenter, "2 / 2");
            StyleText(hint, theme.Body, 36, TextAnchor.MiddleCenter);
            var details = CommerceUi.Button(DetailsButtonName, safe, "Details", theme, 0, 0, 1, 1, null, false, 40);
            StyleButton(details, theme, 40, false);
            var notice = CommerceUi.Text(DisclosureName, safe, DisclosureText, theme, 0, 0, 1, 1, 32);
            StyleText(notice, theme.Body, 32, TextAnchor.MiddleCenter); notice.fontStyle = FontStyle.Normal;
            StyleButton(confirm, theme, 48, true);
            StyleText(Read<Text>(screen, "_confirmLabel"), theme.Heading, 48, TextAnchor.MiddleCenter, "Begin together");
            StyleText(error.GetComponent<Text>(), theme.Body, 32, TextAnchor.MiddleCenter);
            error.GetComponent<Text>().color = new Color(.57f, .16f, .12f);
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? buttons[i - 1] : null, selectOnRight = i + 1 < buttons.Length ? buttons[i + 1] : null,
                    selectOnUp = details, selectOnDown = confirm };
            details.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = buttons[0], selectOnDown = confirm };
            confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = buttons[0],
                selectOnLeft = details, selectOnRight = details };

            owner.FindProperty("_recommendedId").stringValue = RecommendedStarter;
            owner.FindProperty("_firstWorld").objectReferenceValue = world;
            owner.FindProperty("_insightAdvice").objectReferenceValue = Child<Text>(panel, "Advice");
            owner.FindProperty("_elementSkill").objectReferenceValue = Child<Text>(panel, "Element Skill");
            owner.FindProperty("_starterDetailsPanel").objectReferenceValue = panel.gameObject;
            owner.FindProperty("_starterDetailsButton").objectReferenceValue = details;
            owner.FindProperty("_starterDetailsCloseButton").objectReferenceValue = close;
            owner.FindProperty("_starterDetailsTitle").objectReferenceValue = detailsTitle;
            owner.FindProperty("_starterDetailsLevel").objectReferenceValue = detailsLevel;
            owner.FindProperty("_starterDetailsPortrait").objectReferenceValue = portrait;
            SetArray(owner, "_statValues", stats); SetArray(owner, "_skillIcons", icons);
            SetArray(owner, "_skillNames", names); SetArray(owner, "_skillLevels", levels);
            SetArray(owner, "_recommendedBadges", badges);
            SetArray(owner, "_starterBrowseOnly", new[] { viewport.gameObject, hint.gameObject, details.gameObject, confirm.gameObject, notice.gameObject });
            owner.ApplyModifiedPropertiesWithoutUndo();

            Place(gilded, step, new Rect(350, 52, 241, 48));
            Place(gilded, title, new Rect(100, 160, 741, 90));
            Place(gilded, viewport, CarouselPlacement);
            Place(gilded, hint.rectTransform, HintPlacement);
            Place(gilded, (RectTransform)details.transform, new Rect(340, 1224, 460, 144));
            Place(gilded, notice.rectTransform, new Rect(60, 1380, 821, 48));
            Place(gilded, error, new Rect(60, 1438, 821, 60));
            Place(gilded, (RectTransform)confirm.transform, new Rect(52, 1510, 837, 144));
            Place(gilded, panel, PanelPlacement);
            // The inspect state replaces the browse content without another overlay or modal.
            panel.SetAsLastSibling(); panel.gameObject.SetActive(false);
            screen.PreviewChoice(Array.IndexOf(ids, RecommendedStarter));
            screen.PreviewStarterDetails(false);
            layout.ApplyLayout();
            ValidateAuthored(screen, theme, safe, gilded);
            return true;
        }

        private static RectTransform BuildPanel(RectTransform safe, CommerceUiTheme theme)
        {
            var panel = CommerceUi.Surface(PanelName, safe, theme).rectTransform;
            CommerceUi.Text("Advice", panel, "", theme, 0, 0, 1, 1, 34);
            for (int i = 0; i < 4; i++)
            {
                var stat = CommerceUi.Rect("Stat " + i, panel);
                CommerceUi.Text("Label", stat, StatLabels[i], theme, 0, 0, 1, 1, 32);
                CommerceUi.Text("Value", stat, "-", theme, 0, 0, 1, 1, 44);
                var move = CommerceUi.Rect("Opening Move " + i, panel);
                CommerceUi.Art("Rune", move, null, 0, 0, 1, 1);
                CommerceUi.Text("Name", move, "-", theme, 0, 0, 1, 1, 36);
                CommerceUi.Text("Level", move, "-", theme, 0, 0, 1, 1, 34);
            }
            CommerceUi.Text("Opening Moves Heading", panel, "", theme, 0, 0, 1, 1, 34);
            CommerceUi.Text("Element Skill", panel, "", theme, 0, 0, 1, 1, 32);
            return panel;
        }

        private static void StyleDetails(RectTransform panel, CommerceUiTheme theme)
        {
            Paper(panel.GetComponent<Image>(), theme); ResultOutline(panel, CommerceUi.Gold);
            for (int i = 0; i < 4; i++)
            {
                var stat = Child<RectTransform>(panel, "Stat " + i);
                InPanel(stat, new Rect(44 + i * 190.75f, 260, 190.75f, 128));
                var label = Child<Text>(stat, "Label"); var value = Child<Text>(stat, "Value");
                CommerceUi.Region(label.rectTransform, 0, .58f, 1, 1);
                CommerceUi.Region(value.rectTransform, 0, 0, 1, .58f);
                StyleText(label, theme.Body, 32, TextAnchor.MiddleCenter, StatLabels[i]); label.fontStyle = FontStyle.Normal;
                StyleText(value, theme.Body, 44, TextAnchor.MiddleCenter);
                var move = Child<RectTransform>(panel, "Opening Move " + i);
                InPanel(move, new Rect(44, 480 + i * 112, 763, 104));
                var icon = Child<Image>(move, "Rune"); var name = Child<Text>(move, "Name"); var level = Child<Text>(move, "Level");
                CommerceUi.Region(icon.rectTransform, 0, .12f, .12f, .88f);
                icon.color = Color.white; icon.preserveAspect = true; icon.raycastTarget = false;
                CommerceUi.Region(name.rectTransform, .16f, .04f, .78f, .96f);
                CommerceUi.Region(level.rectTransform, .80f, .04f, 1, .96f);
                StyleText(name, theme.Body, 36, TextAnchor.MiddleLeft);
                StyleText(level, theme.Body, 34, TextAnchor.MiddleRight); level.color = Muted;
            }
            var heading = Child<Text>(panel, "Opening Moves Heading");
            InPanel(heading.rectTransform, new Rect(44, 414, 763, 46));
            StyleText(heading, theme.Body, 34, TextAnchor.MiddleLeft, "Skills · unlock level");
            var advice = Child<Text>(panel, "Advice");
            InPanel(advice.rectTransform, new Rect(44, 938, 763, 118));
            StyleText(advice, theme.Body, 34, TextAnchor.MiddleLeft); advice.fontStyle = FontStyle.Normal;
            var element = Child<Text>(panel, "Element Skill");
            InPanel(element.rectTransform, new Rect(44, 1072, 763, 72));
            StyleText(element, theme.Body, 32, TextAnchor.MiddleLeft); element.fontStyle = FontStyle.Normal;
        }

        private static Transform BuildRibbon(Transform card, CommerceUiTheme theme)
        {
            var ribbon = CommerceUi.Surface(RibbonName, card, theme, .30f, .945f, .70f, 1.005f, true);
            CommerceUi.Text("Caption", ribbon.transform, "RECOMMENDED", theme, .04f, .06f, .96f, .94f, 32, true);
            ribbon.raycastTarget = false;
            return ribbon.transform;
        }

        private static void ValidateAuthored(ChoiceSelectionScreen screen, CommerceUiTheme theme, RectTransform safe, GildedLayout gilded)
        {
            var panel = Read<GameObject>(screen, "_starterDetailsPanel");
            var details = Read<Button>(screen, "_starterDetailsButton"); var close = Read<Button>(screen, "_starterDetailsCloseButton");
            var title = Read<Text>(screen, "_starterDetailsTitle"); var level = Read<Text>(screen, "_starterDetailsLevel");
            var portrait = Read<Image>(screen, "_starterDetailsPortrait");
            var notice = safe.Find(DisclosureName)?.GetComponent<Text>();
            Require(panel != null && panel.transform == safe.Find(PanelName) && panel.transform.parent == safe && !panel.activeSelf &&
                details != null && details.transform == safe.Find(DetailsButtonName) && close != null && close.transform.IsChildOf(panel.transform) &&
                title != null && level != null && portrait != null && portrait.sprite != null &&
                new Component[] { title, level, portrait }.All(item => item.transform.IsChildOf(panel.transform)) &&
                notice != null && !string.IsNullOrWhiteSpace(notice.text),
                "The compact starter migration is incomplete; repair its existing presentation bindings.");
            Require(panel.GetComponent<Image>()?.sprite == theme.Paper && title.font == theme.Heading && level.font == theme.Body &&
                notice.font == theme.Body && close.image != null && close.image.sprite == theme.Paper &&
                Read<Button>(screen, "_confirmButton").image.sprite == theme.Paper,
                "Starter details and actions must retain the existing Victory paper and typography.");
            foreach (string edge in new[] { "Top", "Bottom", "Left", "Right" })
                Require(panel.transform.Find("Result " + edge + " Edge")?.GetComponent<Image>() != null, "The details outline is incomplete.");
            var browse = ReadArray<GameObject>(screen, "_starterBrowseOnly");
            var layout = screen.GetComponent<ChoiceSelectionLayout>();
            var required = new[] { Read<RectTransform>(layout, "_carouselViewport").gameObject, Read<Text>(screen, "_carouselHint").gameObject,
                details.gameObject, Read<Button>(screen, "_confirmButton").gameObject, notice.gameObject };
            Require(required.All(browse.Contains) && browse.All(item => item != null) && browse.Distinct().Count() == browse.Length &&
                browse.All(item => item.transform.parent == safe && item != panel),
                "Browse visibility must contain unique sibling controls and never hide the details or screen owner.");
            foreach (string field in new[] { "_statValues", "_skillIcons", "_skillNames", "_skillLevels" })
                Require(ReadArray<Component>(screen, field).Length == 4 && ReadArray<Component>(screen, field).All(item => item != null && item.transform.IsChildOf(panel.transform)),
                    "Keep all four existing stat and skill bindings in the details panel.");
            Require(Read<Text>(screen, "_insightAdvice") == Child<Text>(panel.transform, "Advice") &&
                Read<Text>(screen, "_elementSkill") == Child<Text>(panel.transform, "Element Skill") &&
                ReadArray<GameObject>(screen, "_recommendedBadges").Length == 3 &&
                ReadArray<GameObject>(screen, "_recommendedBadges").All(item => item != null),
                "The existing advice and recommendation bindings are required.");
            var targets = ReadArray<RectTransform>(gilded, "_targets");
            Require(Read<RectTransform>(gilded, "_root") == safe && new SerializedObject(gilded).FindProperty("_placements").arraySize == targets.Length &&
                new[] { (RectTransform)panel.transform, (RectTransform)details.transform, notice.rectTransform,
                    Read<RectTransform>(layout, "_carouselViewport"), Read<Text>(screen, "_carouselHint").rectTransform,
                    Read<RectTransform>(layout, "_title"), Read<RectTransform>(layout, "_eyebrow"),
                    Read<RectTransform>(layout, "_errorLabel"), (RectTransform)Read<Button>(screen, "_confirmButton").transform }.All(targets.Contains),
                "The existing safe-area layout must own every compact presentation placement.");
        }

        private static void Paper(Image image, CommerceUiTheme theme)
        {
            Require(image != null, "An existing paper surface is missing.");
            Hide(image.transform, "Gilded Frame"); Hide(image.transform, "Gilded Ornament"); Hide(image.transform, "Gold Diamond Detail");
            image.sprite = theme.Paper; image.type = Image.Type.Simple; image.color = Color.white;
        }

        private static void StyleButton(Button button, CommerceUiTheme theme, int size, bool primary)
        {
            var face = button.image;
            Paper(face, theme);
            var label = button.GetComponentInChildren<Text>(true);
            StyleText(label, theme.Heading, size, TextAnchor.MiddleCenter);
            button.transition = Selectable.Transition.ColorTint; button.spriteState = default;
            var colors = ColorBlock.defaultColorBlock;
            if (primary)
            {
                ResultOutline(button.transform, CommerceUi.Gold); button.targetGraphic = face;
                colors.highlightedColor = colors.selectedColor = new Color(.96f, .92f, .83f);
            }
            else
            {
                face.sprite = null; face.color = Color.clear; button.targetGraphic = label;
                colors.highlightedColor = colors.selectedColor = new Color(.85f, .67f, .30f);
            }
            face.raycastTarget = true; button.colors = colors;
        }

        private static void StyleText(Text text, Font font, int size, TextAnchor alignment, string caption = null)
        {
            Require(text != null, "An existing text binding is missing.");
            ResultText(text, font, size, alignment); text.resizeTextMinSize = Mathf.Max(32, Mathf.RoundToInt(size * .85f));
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            if (caption != null) text.text = caption;
        }

        private static void InPanel(RectTransform target, Rect bounds) =>
            CommerceUi.Region(target, bounds.x / PanelPlacement.width, 1 - bounds.yMax / PanelPlacement.height,
                bounds.xMax / PanelPlacement.width, 1 - bounds.y / PanelPlacement.height);

        private static void Hide(Transform parent, string name) => parent.Find(name)?.gameObject.SetActive(false);
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void RequireBatchSession() => Require(Application.isBatchMode && JourneySavePaths.IsTestSession,
            "Use a closed batch Editor with AEVARETH_TEST_SESSION.");

        private static T Child<T>(Transform root, string path) where T : Component
        {
            var found = root.Find(path); var component = found != null ? found.GetComponent<T>() : null;
            Require(component != null, "Missing " + path + " under " + root.name + ".");
            return component;
        }

        private static T Read<T>(UnityEngine.Object target, string name) where T : UnityEngine.Object =>
            (T)new SerializedObject(target).FindProperty(name).objectReferenceValue;

        private static T[] ReadArray<T>(UnityEngine.Object target, string name) where T : UnityEngine.Object
        {
            var property = new SerializedObject(target).FindProperty(name);
            return Enumerable.Range(0, property.arraySize).Select(i => (T)property.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        }

        private static string[] ReadStrings(UnityEngine.Object target, string name)
        {
            var property = new SerializedObject(target).FindProperty(name);
            return Enumerable.Range(0, property.arraySize).Select(i => property.GetArrayElementAtIndex(i).stringValue).ToArray();
        }

        private static void SetArray(SerializedObject owner, string name, UnityEngine.Object[] values)
        {
            var property = owner.FindProperty(name); property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void Place(GildedLayout layout, RectTransform target, Rect placement)
        {
            Require(target != null, "A starter layout target is missing.");
            var so = new SerializedObject(layout); var targets = so.FindProperty("_targets"); var placements = so.FindProperty("_placements");
            Require(targets.arraySize == placements.arraySize, "The existing reference placements are incomplete.");
            int index = -1;
            for (int i = 0; i < targets.arraySize; i++)
                if (targets.GetArrayElementAtIndex(i).objectReferenceValue == target) { index = i; break; }
            if (index < 0) { index = targets.arraySize; targets.arraySize++; placements.arraySize = targets.arraySize; }
            targets.GetArrayElementAtIndex(index).objectReferenceValue = target;
            placements.GetArrayElementAtIndex(index).rectValue = placement; so.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Onboarding/Render Starter Selection Previews")]
        public static void RenderPreviews()
        {
            RequireBatchSession();
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrEmpty(output) || Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Preview output outside Assets is required.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            ChoiceSelectionScreen screen = null;
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>(); var layout = screen.GetComponent<ChoiceSelectionLayout>();
                ValidateAuthored(screen, CommerceUiTheme.Load(), Read<RectTransform>(layout, "_safeArea"), Read<GildedLayout>(layout, "_gildedLayout"));
                for (int choice = 0; choice < 3; choice++)
                {
                    screen.PreviewStarterDetails(false); screen.PreviewChoice(choice);
                    foreach (var size in new[] { new Vector2Int(540, 960), new Vector2Int(540, 1200), new Vector2Int(660, 880) })
                        foreach (bool details in new[] { false, true })
                        {
                            screen.PreviewStarterDetails(details);
                            StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, size.x, size.y,
                                Path.Combine(output, "starter-" + choice + (details ? "-details" : "") + "-" + size.x + "x" + size.y + ".png"),
                                new Action(layout.ApplyLayout));
                        }
                }
                Debug.Log("AEVARETH_STARTER_PREVIEWS: browse and details for all three starters in " + output);
            }
            finally
            {
                if (screen != null) screen.PreviewStarterDetails(false);
                if (previous != null && previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }
    }
}
