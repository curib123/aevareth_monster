using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Explicit selection-scene authoring; run in an isolated project, then copy validated assets.</summary>
    public static class JourneySceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string Art = Root + "/Art/UI/Selection/Enhanced";
        private const string CharacterPath = Root + "/Scenes/Character Creation/Character Creation.unity";
        private const string StarterPath = Root + "/Scenes/Starter Selection/Starter Selection.unity";
        private const string HomePath = Root + "/Scenes/Home/Home.unity";
        private const string OnboardingPath = Root + "/Scenes/Onboarding/Onboarding.unity";
        private static readonly Color Selected = new Color(0.91f, 0.79f, 0.53f);
        private static readonly Color Idle = new Color(0.56f, 0.61f, 0.69f, 0.44f);
        private static readonly Color Ivory = new Color(0.97f, 0.95f, 0.89f);
        private static readonly Color SelectedPanel = new Color(0.07f, 0.12f, 0.22f, 0.96f);
        private static readonly Color IdlePanel = new Color(0.035f, 0.065f, 0.13f, 0.90f);
        private static readonly Color Parchment = new Color(0.91f, 0.84f, 0.68f);
        private static readonly Color Ink = new Color(0.22f, 0.16f, 0.11f);

        public static void BuildAndRender()
        {
            Build();
            StartupSceneBuilder.RenderPreviews();
            RenderPreviews();
        }

        public static void Build()
        {
            StartupSceneBuilder.Build();
            ConfigurePortraitOnly();
            BuildSelectionsAndHome();
        }

        /// <summary>Regenerates only selection and Home assets without touching the opening flow.</summary>
        public static void BuildSelectionsAndHomeAndRender()
        {
            StartupSceneBuilder.BuildTitle();
            BuildSelectionsAndHome();
            StartupSceneBuilder.RenderPreviews();
            RenderPreviews();
        }

        private static void BuildSelectionsAndHome()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string sanctuary = Art + "/medieval-sanctuary.png";
                Sprite background = ImportSprite(File.Exists(sanctuary) ? sanctuary : Art + "/realm-backdrop.png");
                Sprite wanderer = ImportSprite(Art + "/wanderer.png");
                Sprite wayfarer = ImportSprite(Art + "/wayfarer.png");
                Sprite ornament = ImportOrnament("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Frames/frame_legendary.png");
                Font headingFont = ImportHeadingFont(Art + "/Fonts/Cinzel.ttf");
                Sprite gradient = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Backgrounds/readability_gradient.png");
                BuildSelection(true, background, ornament, gradient, headingFont, new[] { wanderer, wayfarer });
                BuildSelection(false, background, ornament, gradient, headingFont,
                    new[] { ImportSprite(Art + "/leafkit.png"), ImportSprite(Art + "/aquafin.png"),
                        ImportSprite(Art + "/flampio.png") });
                HomeSceneBuilder.Build();
                AssetDatabase.SaveAssets();
                Debug.Log("Aevareth character, starter selection, and Home scenes authored.");
            }
            finally
            {
                RestoreScenes(previous);
            }
        }

        public static void RenderPreviews()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");
            output = Path.GetFullPath(output);
            string assetRoot = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assetRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Preview output must be outside Assets.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (bool character in new[] { true, false })
                {
                    var scene = EditorSceneManager.OpenScene(character ? CharacterPath : StarterPath, OpenSceneMode.Single);
                    Canvas canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
                    string prefix = character ? "characters" : "starters";
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, prefix + "-portrait.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, prefix + "-tall.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, prefix + "-tablet.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, prefix + "-editor-wide.png"));
                }
                HomeSceneBuilder.RenderPreviews();
                Debug.Log("Aevareth selection and Home previews exported to " + output);
            }
            finally
            {
                RestoreScenes(previous);
            }
        }

        private static void ConfigurePortraitOnly()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
        }

        private static Sprite ImportOrnament(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new FileNotFoundException("Generated ornament is missing.", path);
            return sprite; // Keep the generated importer's authored nine-slice borders.
        }

        private static Font ImportHeadingFont(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Fantasy heading font is missing.", path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (font == null) throw new InvalidOperationException("Fantasy heading font could not be imported: " + path);
            return font;
        }

        private static void BuildSelection(bool character, Sprite background, Sprite ornament, Sprite gradient,
            Font headingFont, Sprite[] portraits)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.02f, 0.04f, 0.09f);
            camera.cullingMask = 1 << 5;
            camera.allowHDR = camera.allowMSAA = false;
            var cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = cameraData.renderShadows = false;

            var canvasObject = new GameObject(character ? "Character Selection Canvas" : "Starter Selection Canvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster),
                typeof(ChoiceSelectionLayout), typeof(ChoiceSelectionScreen));
            canvasObject.layer = 5;
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            var canvasRect = (RectTransform)canvasObject.transform;

            Image backdrop = CreateImage("Selection Realm", canvasRect, background);
            backdrop.preserveAspect = true;
            Image tint = CreateImage("Atmosphere", canvasRect, null);
            Stretch(tint.rectTransform);
            tint.color = new Color(0.018f, 0.032f, 0.07f, 0.26f);
            Image shade = CreateImage("Readability", canvasRect, gradient);
            Stretch(shade.rectTransform);
            shade.color = new Color(1, 1, 1, 0.58f);
            RectTransform effects = CreateRect("Sanctuary Light and Runes", canvasRect);
            Stretch(effects);
            var safe = CreateRect("Safe Area", canvasRect);
            Stretch(safe);
            CanvasGroup entranceGroup = safe.gameObject.AddComponent<CanvasGroup>();
            CreateAtmosphere(effects, entranceGroup);
            Text eyebrow = TextNode("Step", safe,
                character ? "01  /  02   \u00b7   YOUR ADVENTURER" : "02  /  02   \u00b7   YOUR FIRST BOND", 23);
            eyebrow.color = Selected;
            Text title = TextNode("Title", safe, character ? "Choose your adventurer" : "Choose your companion", 64);
            title.font = headingFont;
            Text subtitle = TextNode("Subtitle", safe,
                character ? "Choose a face. Write the first line of your legend."
                    : "Three kindred spirits await your first bond.", 28);
            subtitle.color = new Color(0.79f, 0.83f, 0.89f);
            Image headerRule = CreateImage("Header Gold Rule", safe, null);
            headerRule.color = new Color(0.83f, 0.74f, 0.54f, 0.40f);
            Image stepOrnament = CreateImage("Chapter Ornament", safe, null);
            stepOrnament.color = new Color(0.91f, 0.79f, 0.53f, 0.85f);
            stepOrnament.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image ornamentInset = CreateImage("Inset", stepOrnament.rectTransform, null);
            Inset(ornamentInset.rectTransform, 4f);
            ornamentInset.color = new Color(0.04f, 0.07f, 0.13f);

            RectTransform carouselViewport = null;
            RectTransform carouselContent = null;
            ScrollRect scrollRect = null;
            CompanionCarousel companionCarousel = null;
            Text swipeHint = null;
            if (!character)
            {
                Image viewportImage = CreateImage("Companion Carousel Viewport", safe, null);
                viewportImage.color = Color.clear;
                viewportImage.raycastTarget = true;
                carouselViewport = viewportImage.rectTransform;
                viewportImage.gameObject.AddComponent<RectMask2D>();
                scrollRect = viewportImage.gameObject.AddComponent<ScrollRect>();
                scrollRect.horizontal = true;
                scrollRect.vertical = false;
                scrollRect.movementType = ScrollRect.MovementType.Clamped;
                scrollRect.inertia = true;
                scrollRect.decelerationRate = 0.08f;
                scrollRect.scrollSensitivity = 72f;
                scrollRect.viewport = carouselViewport;
                carouselContent = CreateRect("Companion Carousel Content", carouselViewport);
                scrollRect.content = carouselContent;
                companionCarousel = viewportImage.gameObject.AddComponent<CompanionCarousel>();
                swipeHint = TextNode("Swipe to Choose", safe, "\u2039   SWIPE TO CHOOSE   \u203a", 23);
                swipeHint.color = Selected;
            }

            string[] ids = character ? new[] { "wanderer", "wayfarer" } : new[] { "leafkit", "aquafin", "flampio" };
            string[] names = character ? new[] { "Wanderer", "Wayfarer" } : ids.Select(id =>
                AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/" + id + ".asset")?.DisplayName ?? id).ToArray();
            string[] types = character ? new[] { "ADVENTURER", "ADVENTURER" } : new[] { "GRASS", "WATER", "FIRE" };
            Color[] typeColors = character ? new[] { Selected, Selected }
                : new[] { new Color(0.68f, 0.88f, 0.63f), new Color(0.57f, 0.83f, 0.96f),
                    new Color(1f, 0.68f, 0.46f) };
            var cards = new RectTransform[ids.Length];
            var artRects = new RectTransform[ids.Length];
            var nameRects = new RectTransform[ids.Length];
            var typeRects = new RectTransform[ids.Length];
            var stateRects = new RectTransform[ids.Length];
            var buttons = new Button[ids.Length];
            var borders = new Image[ids.Length];
            var states = new Text[ids.Length];
            var panelImages = new Image[ids.Length];
            var portraitImages = new Image[ids.Length];
            var ornamentImages = new Image[ids.Length];
            var accentImages = new Image[ids.Length];
            var rules = new RectTransform[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                Image border = CreateImage((character ? "CharacterChoice_" : "StarterChoice_") + ids[i],
                    character ? safe : carouselContent, null);
                border.color = i == 0 ? Selected : Idle;
                border.raycastTarget = true;
                cards[i] = border.rectTransform;
                borders[i] = border;
                Button choiceButton = border.gameObject.AddComponent<Button>();
                choiceButton.targetGraphic = border;
                choiceButton.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                buttons[i] = choiceButton;
                Image panel = CreateImage("Card Interior", cards[i], null);
                Inset(panel.rectTransform, 2f);
                panel.color = i == 0 ? SelectedPanel : IdlePanel;
                panelImages[i] = panel;
                Image artGlow = CreateImage("Portrait Atmosphere", cards[i], gradient);
                Stretch(artGlow.rectTransform);
                artGlow.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
                artGlow.color = character ? new Color(0.42f, 0.53f, 0.78f, 0.24f)
                    : new Color(typeColors[i].r, typeColors[i].g, typeColors[i].b, 0.18f);
                Image portrait = CreateImage("Portrait", cards[i], portraits[i]);
                portrait.preserveAspect = true;
                portrait.color = i == 0 ? Color.white : new Color(0.89f, 0.92f, 0.98f, 0.86f);
                artRects[i] = portrait.rectTransform;
                portraitImages[i] = portrait;
                Image frame = CreateImage("Engraved Fantasy Frame", cards[i], ornament);
                Inset(frame.rectTransform, 1f);
                frame.type = Image.Type.Sliced;
                frame.fillCenter = false;
                frame.pixelsPerUnitMultiplier = 4f;
                frame.color = new Color(1f, 1f, 1f, i == 0 ? 0.96f : 0.48f);
                ornamentImages[i] = frame;
                Image accent = CreateImage("Element Accent", cards[i], null);
                accent.color = typeColors[i];
                accent.color = new Color(accent.color.r, accent.color.g, accent.color.b, i == 0 ? 1f : 0.46f);
                accent.rectTransform.anchorMin = new Vector2(0.25f, 1f);
                accent.rectTransform.anchorMax = new Vector2(0.75f, 1f);
                accent.rectTransform.pivot = new Vector2(0.5f, 1f);
                accent.rectTransform.anchoredPosition = new Vector2(0f, -3f);
                accent.rectTransform.sizeDelta = new Vector2(0f, 3f);
                accentImages[i] = accent;
                Image rule = CreateImage("Card Gold Rule", cards[i], null);
                rule.color = new Color(0.88f, 0.78f, 0.56f, 0.25f);
                rules[i] = rule.rectTransform;
                Text name = TextNode("Name", cards[i], names[i], character ? 40 : 44, true);
                name.font = headingFont;
                nameRects[i] = name.rectTransform;
                Text type = TextNode("Type", cards[i], types[i], character ? 23 : 26);
                type.color = typeColors[i];
                typeRects[i] = type.rectTransform;
                Text state = TextNode("Selection State", cards[i], i == 0 ? "SELECTED" : "SELECT", 23, true);
                state.resizeTextMinSize = 8;
                state.color = i == 0 ? Selected : new Color(0.68f, 0.74f, 0.83f);
                states[i] = state;
                stateRects[i] = state.rectTransform;
                // Focus is separate from the border that marks the chosen option.
                Image focus = CreateImage("Keyboard and Pointer Focus", cards[i], null);
                Stretch(focus.rectTransform);
                focus.canvasRenderer.SetColor(Color.clear);
                choiceButton.targetGraphic = focus;
                var focusColors = choiceButton.colors;
                focusColors.normalColor = Color.clear;
                focusColors.highlightedColor = new Color(0.98f, 0.90f, 0.69f, 0.06f);
                focusColors.selectedColor = new Color(0.98f, 0.90f, 0.69f, 0.09f);
                focusColors.pressedColor = new Color(0.98f, 0.90f, 0.69f, 0.16f);
                focusColors.disabledColor = Color.clear;
                focusColors.fadeDuration = 0.1f;
                choiceButton.colors = focusColors;
            }

            Image identityPanel = null;
            Text nameLabel = null;
            Text ageLabel = null;
            InputField nameInput = null;
            InputField ageInput = null;
            if (character)
            {
                identityPanel = CreateImage("Adventurer Identity Parchment", safe, null);
                identityPanel.color = Selected;
                Image parchment = CreateImage("Parchment", identityPanel.rectTransform, null);
                Inset(parchment.rectTransform, 2f);
                parchment.color = Parchment;
                Image identityFrame = CreateImage("Engraved Parchment Frame", identityPanel.rectTransform, ornament);
                Inset(identityFrame.rectTransform, 1f);
                identityFrame.type = Image.Type.Sliced;
                identityFrame.fillCenter = false;
                identityFrame.pixelsPerUnitMultiplier = 5f;
                identityFrame.color = new Color(0.54f, 0.39f, 0.20f, 0.55f);
                nameLabel = TextNode("Name Label", safe, "NAME", 25, true);
                ageLabel = TextNode("Age Label", safe, "AGE", 25, true);
                foreach (Text label in new[] { nameLabel, ageLabel })
                {
                    label.color = Ink;
                    label.alignment = TextAnchor.MiddleLeft;
                    label.GetComponent<Shadow>().enabled = false;
                }
                nameInput = CreateIdentityInput("CharacterNameInput", safe, "Your name", false);
                ageInput = CreateIdentityInput("CharacterAgeInput", safe, "Age", true);
            }

            Image detailPanel = CreateImage("Selected Choice Detail Panel", safe, null);
            detailPanel.color = new Color(0.75f, 0.66f, 0.48f, 0.48f);
            Image detailInterior = CreateImage("Interior", detailPanel.rectTransform, null);
            Inset(detailInterior.rectTransform, 1f);
            detailInterior.color = new Color(0.025f, 0.047f, 0.10f, 0.95f);
            CreateCornerDetail(detailPanel.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -18f), 8f, Selected);
            CreateCornerDetail(detailPanel.rectTransform, new Vector2(1f, 0f), new Vector2(-18f, 18f), 8f, Selected);
            Text detailTitle = TextNode("Selection Title", safe, character ? names[0] : names[0] + " \u00b7 Grass", 34, true);
            detailTitle.font = headingFont;
            Text detailDescription = TextNode("Selection Description", safe,
                character ? "A fearless heart, drawn to the light beyond the horizon."
                    : "A playful forest spirit. Small paws, boundless courage.", 28);
            detailDescription.color = new Color(0.78f, 0.83f, 0.90f);
            Image confirmImage = CreateNativeButton("ConfirmSelectionButton", safe, true, out Button confirm);
            Text confirmLabel = TextNode("Label", confirmImage.rectTransform,
                character ? "SAVE & CONTINUE" : "BEGIN TOGETHER", 34, true);
            confirmLabel.color = new Color(0.13f, 0.17f, 0.23f);
            confirmLabel.GetComponent<Shadow>().enabled = false;
            confirmLabel.rectTransform.anchorMin = new Vector2(0.10f, 0.18f);
            confirmLabel.rectTransform.anchorMax = new Vector2(0.90f, 0.82f);
            confirmLabel.rectTransform.offsetMin = confirmLabel.rectTransform.offsetMax = Vector2.zero;
            Image backImage = CreateNativeButton("BackButton", safe, false, out Button back);
            Text backLabel = TextNode("Label", backImage.rectTransform, "\u2039  BACK", 25);
            Stretch(backLabel.rectTransform);
            Text error = TextNode("Error", safe, "", 23);
            error.color = new Color(1, 0.77f, 0.67f);

            var layout = new SerializedObject(canvasObject.GetComponent<ChoiceSelectionLayout>());
            layout.FindProperty("_isCharacterSelection").boolValue = character;
            Set(layout, "_background", backdrop.rectTransform);
            Set(layout, "_safeArea", safe);
            Set(layout, "_eyebrow", eyebrow.rectTransform);
            Set(layout, "_title", title.rectTransform);
            Set(layout, "_subtitle", subtitle.rectTransform);
            Set(layout, "_headerRule", headerRule.rectTransform);
            Set(layout, "_stepOrnament", stepOrnament.rectTransform);
            Set(layout, "_backButton", backImage.rectTransform);
            Set(layout, "_detailPanel", detailPanel.rectTransform);
            Set(layout, "_detailTitle", detailTitle.rectTransform);
            Set(layout, "_detailDescription", detailDescription.rectTransform);
            Set(layout, "_confirmButton", confirmImage.rectTransform);
            Set(layout, "_errorLabel", error.rectTransform);
            Set(layout, "_identityPanel", identityPanel != null ? identityPanel.rectTransform : null);
            Set(layout, "_nameLabel", nameLabel != null ? nameLabel.rectTransform : null);
            Set(layout, "_ageLabel", ageLabel != null ? ageLabel.rectTransform : null);
            Set(layout, "_nameInput", nameInput != null ? (RectTransform)nameInput.transform : null);
            Set(layout, "_ageInput", ageInput != null ? (RectTransform)ageInput.transform : null);
            Set(layout, "_carouselViewport", carouselViewport);
            Set(layout, "_carouselContent", carouselContent);
            Set(layout, "_swipeHint", swipeHint != null ? swipeHint.rectTransform : null);
            SetArray(layout, "_cards", cards);
            SetArray(layout, "_portraits", artRects);
            SetArray(layout, "_names", nameRects);
            SetArray(layout, "_types", typeRects);
            SetArray(layout, "_states", stateRects);
            SetArray(layout, "_cardRules", rules);
            layout.ApplyModifiedPropertiesWithoutUndo();

            var screen = new SerializedObject(canvasObject.GetComponent<ChoiceSelectionScreen>());
            screen.FindProperty("_isCharacterSelection").boolValue = character;
            SerializedProperty choiceIds = screen.FindProperty("_choiceIds");
            choiceIds.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++) choiceIds.GetArrayElementAtIndex(i).stringValue = ids[i];
            SetArray(screen, "_choiceButtons", buttons);
            SetArray(screen, "_choiceBorders", borders);
            SetArray(screen, "_choiceStateLabels", states);
            SetArray(screen, "_choicePortraits", portraitImages);
            SetArray(screen, "_choicePanels", panelImages);
            SetArray(screen, "_choiceOrnaments", ornamentImages);
            SetArray(screen, "_choiceAccents", accentImages);
            SerializedProperty accents = screen.FindProperty("_choiceAccentColors");
            accents.arraySize = typeColors.Length;
            for (int i = 0; i < typeColors.Length; i++)
                accents.GetArrayElementAtIndex(i).colorValue = typeColors[i];
            Set(screen, "_confirmButton", confirm);
            Set(screen, "_confirmLabel", confirmLabel);
            Set(screen, "_backButton", back);
            Set(screen, "_detailTitle", detailTitle);
            Set(screen, "_detailDescription", detailDescription);
            Set(screen, "_errorLabel", error);
            Set(screen, "_nameInput", nameInput);
            Set(screen, "_ageInput", ageInput);
            Set(screen, "_companionCarousel", companionCarousel);
            screen.FindProperty("_nextScenePath").stringValue = character ? StarterPath : Root + "/Scenes/World Map/World Map.unity";
            screen.FindProperty("_backScenePath").stringValue = character ? OnboardingPath : CharacterPath;
            screen.FindProperty("_selectedColor").colorValue = Selected;
            screen.FindProperty("_idleColor").colorValue = Idle;
            screen.FindProperty("_selectedPanelColor").colorValue = SelectedPanel;
            screen.FindProperty("_idlePanelColor").colorValue = IdlePanel;
            screen.ApplyModifiedPropertiesWithoutUndo();

            if (companionCarousel != null)
            {
                var carousel = new SerializedObject(companionCarousel);
                Set(carousel, "_scrollRect", scrollRect);
                Set(carousel, "_selectionScreen", canvasObject.GetComponent<ChoiceSelectionScreen>());
                SetArray(carousel, "_cards", cards);
                SetArray(carousel, "_portraits", artRects);
                carousel.ApplyModifiedPropertiesWithoutUndo();
                companionCarousel.AuthorNavigationHints();
            }

            EventSystem events = new GameObject("EventSystem", typeof(EventSystem), typeof(JourneyInputModule)).GetComponent<EventSystem>();
            ConfigureInput(events.GetComponent<InputSystemUIInputModule>());
            events.GetComponent<InputSystemUIInputModule>().deselectOnBackgroundClick = false;
            events.firstSelectedGameObject = buttons[0].gameObject;
            Canvas.ForceUpdateCanvases();
            canvasObject.GetComponent<ChoiceSelectionLayout>().ApplyLayout();
            Canvas.ForceUpdateCanvases();
            FantasyUiStyle.ApplyToScene(scene);
            EditorSceneManager.SaveScene(scene, character ? CharacterPath : StarterPath);
        }

        private static InputField CreateIdentityInput(string name, Transform parent, string placeholder, bool age)
        {
            Image border = CreateImage(name, parent, null);
            border.color = new Color(0.56f, 0.41f, 0.22f);
            border.raycastTarget = true;
            Image face = CreateImage("Parchment Input Face", border.rectTransform, null);
            Inset(face.rectTransform, 2f);
            face.color = new Color(1f, 0.96f, 0.85f);
            Text value = TextNode("Text", border.rectTransform, string.Empty, 34);
            value.alignment = TextAnchor.MiddleLeft;
            value.color = Ink;
            value.GetComponent<Shadow>().enabled = false;
            Stretch(value.rectTransform);
            value.rectTransform.offsetMin = new Vector2(22f, 10f);
            value.rectTransform.offsetMax = new Vector2(-22f, -10f);
            Text hint = TextNode("Placeholder", border.rectTransform, placeholder, 30);
            hint.alignment = TextAnchor.MiddleLeft;
            hint.color = new Color(0.40f, 0.31f, 0.21f, 0.70f);
            hint.fontStyle = FontStyle.Italic;
            hint.GetComponent<Shadow>().enabled = false;
            Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(22f, 10f);
            hint.rectTransform.offsetMax = new Vector2(-22f, -10f);
            InputField input = border.gameObject.AddComponent<InputField>();
            input.targetGraphic = face;
            input.textComponent = value;
            input.placeholder = hint;
            input.contentType = age ? InputField.ContentType.IntegerNumber : InputField.ContentType.Standard;
            input.lineType = InputField.LineType.SingleLine;
            // uGUI changes the preset to Custom here, retaining Integer validation with a NumberPad.
            input.keyboardType = age ? TouchScreenKeyboardType.NumberPad : TouchScreenKeyboardType.Default;
            input.characterLimit = age ? 3 : 24;
            input.customCaretColor = true;
            input.caretColor = Ink;
            input.selectionColor = new Color(0.52f, 0.38f, 0.16f, 0.26f);
            input.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            ColorBlock colors = input.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.89f);
            colors.selectedColor = new Color(1f, 0.99f, 0.95f);
            colors.pressedColor = new Color(0.94f, 0.88f, 0.74f);
            colors.disabledColor = new Color(0.78f, 0.76f, 0.69f, 0.78f);
            input.colors = colors;
            return input;
        }

        private static void CreateAtmosphere(RectTransform effects, CanvasGroup entranceGroup)
        {
            var motes = new Image[28];
            for (int i = 0; i < motes.Length; i++)
            {
                Image mote = CreateImage("Drifting Sanctuary Mote " + (i + 1), effects, null);
                mote.color = i % 4 == 0 ? new Color(0.66f, 0.83f, 1f, 0.40f)
                    : new Color(1f, 0.86f, 0.52f, 0.52f);
                mote.rectTransform.anchorMin = mote.rectTransform.anchorMax = Vector2.zero;
                mote.rectTransform.anchoredPosition = new Vector2(50f + (i * 347f) % 980f,
                    180f + (i * 521f) % 1600f);
                float size = 4f + i % 4 * 1.5f;
                mote.rectTransform.sizeDelta = new Vector2(size, size);
                mote.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                motes[i] = mote;
            }

            var rings = new RectTransform[2];
            for (int ring = 0; ring < rings.Length; ring++)
            {
                RectTransform orbit = CreateRect("Sanctuary Rune Orbit " + (ring + 1), effects);
                orbit.anchorMin = orbit.anchorMax = new Vector2(0.5f, ring == 0 ? 0.61f : 0.35f);
                orbit.anchoredPosition = Vector2.zero;
                float diameter = ring == 0 ? 840f : 590f;
                orbit.sizeDelta = Vector2.one * diameter;
                for (int segment = 0; segment < 32; segment++)
                {
                    float angle = (segment * 360f / 32f + ring * 5.625f) * Mathf.Deg2Rad;
                    Image line = CreateImage("Rune Segment " + (segment + 1), orbit, null);
                    line.color = new Color(0.95f, 0.80f, 0.48f, ring == 0 ? 0.19f : 0.14f);
                    line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    line.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * diameter * 0.5f;
                    line.rectTransform.sizeDelta = new Vector2(diameter * Mathf.PI / 32f * 0.62f, 2f);
                    line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
                }
                rings[ring] = orbit;
            }
            var atmosphere = new SerializedObject(effects.gameObject.AddComponent<SelectionAtmosphere>());
            SetArray(atmosphere, "_motes", motes);
            SetArray(atmosphere, "_rings", rings);
            Set(atmosphere, "_entranceGroup", entranceGroup);
            atmosphere.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Text TextNode(string name, Transform parent, string text, int size, bool bold = false)
        {
            Text label = CreateText(name, parent, text, size, bold ? FontStyle.Bold : FontStyle.Normal);
            label.color = Ivory;
            // Wide Editor views contain a reduced portrait composition; text must fit its scaled bounds.
            label.resizeTextMinSize = size >= 40 ? 18 : 12;
            return label;
        }

        private static Image CreateNativeButton(string name, Transform parent, bool primary, out Button button)
        {
            Image border = CreateImage(name, parent, null);
            border.color = primary ? Selected : new Color(0.71f, 0.66f, 0.53f, 0.45f);
            border.raycastTarget = true;
            Image face = CreateImage("Button Face", border.rectTransform, null);
            Inset(face.rectTransform, primary ? 2f : 1f);
            face.color = primary ? Ivory : new Color(0.03f, 0.055f, 0.105f, 0.87f);
            button = border.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = primary ? new Color(1f, 0.97f, 0.87f) : new Color(1.25f, 1.25f, 1.25f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.84f, 0.80f, 0.71f);
            colors.disabledColor = new Color(0.65f, 0.67f, 0.70f, 0.70f);
            colors.fadeDuration = 0.1f;
            button.colors = colors;
            if (primary)
            {
                CreateCornerDetail(border.rectTransform, new Vector2(0f, 0.5f), new Vector2(27f, 0f), 11f, Selected);
                CreateCornerDetail(border.rectTransform, new Vector2(1f, 0.5f), new Vector2(-27f, 0f), 11f, Selected);
            }
            return border;
        }

        private static void CreateCornerDetail(Transform parent, Vector2 anchor, Vector2 position, float size, Color color)
        {
            Image diamond = CreateImage("Gold Diamond Detail", parent, null);
            diamond.color = color;
            diamond.rectTransform.anchorMin = diamond.rectTransform.anchorMax = anchor;
            diamond.rectTransform.anchoredPosition = position;
            diamond.rectTransform.sizeDelta = new Vector2(size, size);
            diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        private static void Inset(RectTransform rect, float amount)
        {
            Stretch(rect);
            rect.offsetMin = new Vector2(amount, amount);
            rect.offsetMax = new Vector2(-amount, -amount);
        }

        private static void Set(SerializedObject target, string name, UnityEngine.Object value)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null) throw new InvalidOperationException("Serialized field missing: " + name);
            property.objectReferenceValue = value;
        }

        private static void SetArray<T>(SerializedObject target, string name, T[] values) where T : UnityEngine.Object
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null) throw new InvalidOperationException("Serialized array missing: " + name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
