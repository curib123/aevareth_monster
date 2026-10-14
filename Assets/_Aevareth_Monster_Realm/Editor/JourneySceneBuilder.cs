using System;
using System.IO;
using System.Linq;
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

        public static void BuildAndRender()
        {
            Build();
            StartupSceneBuilder.RenderPreviews();
            RenderPreviews();
        }

        public static void Build()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                StartupSceneBuilder.Build();
                ConfigurePortraitOnly();
                Sprite background = ImportSprite(Art + "/realm-backdrop.png");
                Sprite wanderer = ImportSprite(Art + "/wanderer.png");
                Sprite wayfarer = ImportSprite(Art + "/wayfarer.png");
                Sprite ornament = ImportOrnament(Art + "/ornate-frame.png");
                Font headingFont = ImportHeadingFont(Art + "/Fonts/Cinzel.ttf");
                Sprite gradient = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Onboarding/readability-gradient.png");
                BuildSelection(true, background, ornament, gradient, headingFont, new[] { wanderer, wayfarer });
                BuildSelection(false, background, ornament, gradient, headingFont,
                    new[] { ImportSprite(Art + "/leafkit.png"), ImportSprite(Art + "/aquafin.png"),
                        ImportSprite(Art + "/flampio.png") });
                // The existing Home scaffold intentionally remains empty for this milestone.
                if (!File.Exists(HomePath)) throw new FileNotFoundException("Home scene scaffold is missing.", HomePath);
                AssetDatabase.SaveAssets();
                Debug.Log("Aevareth character and starter selection scenes authored. Home remains empty.");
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
                Debug.Log("Aevareth selection previews exported to " + output);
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
            Sprite sprite = ImportSprite(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            // Preserve corner engraving while letting the transparent center fit any card.
            importer.spriteBorder = new Vector4(sprite.rect.width * 0.22f, sprite.rect.height * 0.18f,
                sprite.rect.width * 0.22f, sprite.rect.height * 0.18f);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
            var safe = CreateRect("Safe Area", canvasRect);
            Stretch(safe);
            Text eyebrow = TextNode("Step", safe,
                character ? "01  /  02   \u00b7   YOUR ADVENTURER" : "02  /  02   \u00b7   YOUR FIRST BOND", 23);
            eyebrow.color = Selected;
            Text title = TextNode("Title", safe, character ? "Choose your adventurer" : "Choose your companion", 64);
            title.font = headingFont;
            Text subtitle = TextNode("Subtitle", safe,
                character ? "A new face. An extraordinary journey." : "Every great adventure begins with a friend.", 28);
            subtitle.color = new Color(0.79f, 0.83f, 0.89f);
            Image headerRule = CreateImage("Header Gold Rule", safe, null);
            headerRule.color = new Color(0.83f, 0.74f, 0.54f, 0.40f);
            Image stepOrnament = CreateImage("Chapter Ornament", safe, null);
            stepOrnament.color = new Color(0.91f, 0.79f, 0.53f, 0.85f);
            stepOrnament.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image ornamentInset = CreateImage("Inset", stepOrnament.rectTransform, null);
            Inset(ornamentInset.rectTransform, 4f);
            ornamentInset.color = new Color(0.04f, 0.07f, 0.13f);

            string[] ids = character ? new[] { "wanderer", "wayfarer" } : new[] { "leafkit", "aquafin", "flampio" };
            string[] names = character ? new[] { "Wanderer", "Wayfarer" } : new[] { "Leafkit", "Aquafin", "Flampio" };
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
                Image border = CreateImage((character ? "CharacterChoice_" : "StarterChoice_") + ids[i], safe, null);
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
                accent.rectTransform.anchorMin = character ? new Vector2(0.25f, 1f) : new Vector2(0f, 0.17f);
                accent.rectTransform.anchorMax = character ? new Vector2(0.75f, 1f) : new Vector2(0f, 0.83f);
                accent.rectTransform.pivot = character ? new Vector2(0.5f, 1f) : new Vector2(0f, 0.5f);
                accent.rectTransform.anchoredPosition = character ? new Vector2(0f, -3f) : new Vector2(3f, 0f);
                accent.rectTransform.sizeDelta = character ? new Vector2(0f, 3f) : new Vector2(3f, 0f);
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

            Image detailPanel = CreateImage("Selected Choice Detail Panel", safe, null);
            detailPanel.color = new Color(0.75f, 0.66f, 0.48f, 0.48f);
            Image detailInterior = CreateImage("Interior", detailPanel.rectTransform, null);
            Inset(detailInterior.rectTransform, 1f);
            detailInterior.color = new Color(0.025f, 0.047f, 0.10f, 0.95f);
            CreateCornerDetail(detailPanel.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -18f), 8f, Selected);
            CreateCornerDetail(detailPanel.rectTransform, new Vector2(1f, 0f), new Vector2(-18f, 18f), 8f, Selected);
            Text detailTitle = TextNode("Selection Title", safe, character ? "Wanderer" : "Leafkit \u00b7 Grass", 34, true);
            detailTitle.font = headingFont;
            Text detailDescription = TextNode("Selection Description", safe,
                character ? "A fearless heart, drawn to the light beyond the horizon."
                    : "A playful forest spirit. Small paws, boundless courage.", 28);
            detailDescription.color = new Color(0.78f, 0.83f, 0.90f);
            Image confirmImage = CreateNativeButton("ConfirmSelectionButton", safe, true, out Button confirm);
            Text confirmLabel = TextNode("Label", confirmImage.rectTransform, character ? "CONTINUE" : "BEGIN TOGETHER", 34, true);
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
            screen.FindProperty("_nextScenePath").stringValue = character ? StarterPath : HomePath;
            screen.FindProperty("_backScenePath").stringValue = character ? OnboardingPath : CharacterPath;
            screen.FindProperty("_selectedColor").colorValue = Selected;
            screen.FindProperty("_idleColor").colorValue = Idle;
            screen.FindProperty("_selectedPanelColor").colorValue = SelectedPanel;
            screen.FindProperty("_idlePanelColor").colorValue = IdlePanel;
            screen.ApplyModifiedPropertiesWithoutUndo();

            EventSystem events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).GetComponent<EventSystem>();
            ConfigureInput(events.GetComponent<InputSystemUIInputModule>());
            events.GetComponent<InputSystemUIInputModule>().deselectOnBackgroundClick = false;
            events.firstSelectedGameObject = buttons[0].gameObject;
            Canvas.ForceUpdateCanvases();
            canvasObject.GetComponent<ChoiceSelectionLayout>().ApplyLayout();
            Canvas.ForceUpdateCanvases();
            EditorSceneManager.SaveScene(scene, character ? CharacterPath : StarterPath);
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
