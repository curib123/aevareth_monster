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
    /// <summary>Explicit Home authoring; run in an isolated project before applying the validated scene.</summary>
    public static class HomeSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string Art = Root + "/Art/UI/Selection/Enhanced";
        private const string HomePath = Root + "/Scenes/Home/Home.unity";
        private const string CharacterPath = Root + "/Scenes/Character Creation/Character Creation.unity";
        private const string TitlePath = Root + "/Scenes/Onboarding/Onboarding.unity";
        private static readonly Color Gold = new Color(0.91f, 0.79f, 0.53f);
        private static readonly Color Ivory = new Color(0.97f, 0.95f, 0.89f);

        public static void BuildAndRender()
        {
            Build();
            RenderPreviews();
        }

        public static void Build()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Sprite backdrop = RequireAsset<Sprite>(File.Exists(Art + "/medieval-sanctuary.png")
                    ? Art + "/medieval-sanctuary.png" : Art + "/realm-backdrop.png");
                Sprite ornament = RequireAsset<Sprite>(Art + "/ornate-frame.png");
                Sprite wanderer = RequireAsset<Sprite>(Art + "/wanderer.png");
                Sprite wayfarer = RequireAsset<Sprite>(Art + "/wayfarer.png");
                Sprite leafkit = RequireAsset<Sprite>(Art + "/leafkit.png");
                Sprite aquafin = RequireAsset<Sprite>(Art + "/aquafin.png");
                Sprite flampio = RequireAsset<Sprite>(Art + "/flampio.png");
                Font headingFont = RequireAsset<Font>(Art + "/Fonts/Cinzel.ttf");
                Sprite gradient = RequireAsset<Sprite>(Root + "/Art/UI/Onboarding/readability-gradient.png");
                BuildHome(backdrop, ornament, gradient, headingFont, wanderer, wayfarer, leafkit, aquafin, flampio);
                AssetDatabase.SaveAssets();
                Debug.Log("Aevareth Home authored with the saved party and journey navigation.");
            }
            finally
            {
                RestoreScenes(previous);
            }
        }

        public static void RenderPreviews()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output))
                throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");
            output = Path.GetFullPath(output);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Preview output must be outside Assets.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(HomePath, OpenSceneMode.Single);
                Canvas canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
                if (canvas.worldCamera == null) throw new InvalidOperationException("Home canvas has no render camera.");
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "home-portrait.png"));
                RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "home-tall.png"));
                RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "home-tablet.png"));
                RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, "home-editor-wide.png"));
                Debug.Log("Aevareth Home previews exported to " + output);
            }
            finally
            {
                RestoreScenes(previous);
            }
        }

        private static void BuildHome(Sprite backdropArt, Sprite ornament, Sprite gradient, Font headingFont,
            Sprite wanderer, Sprite wayfarer, Sprite leafkit, Sprite aquafin, Sprite flampio)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.orthographic = true;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.02f, 0.04f, 0.09f);
            camera.cullingMask = 1 << 5;
            camera.allowHDR = camera.allowMSAA = false;
            var cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = cameraData.renderShadows = false;

            var canvasObject = new GameObject("Home Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(HomeLayout), typeof(HomeScreen));
            canvasObject.layer = 5;
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            var canvasRect = (RectTransform)canvasObject.transform;

            Image backdrop = CreateImage("Home Realm", canvasRect, backdropArt);
            backdrop.preserveAspect = true;
            Image atmosphere = CreateImage("Atmosphere", canvasRect, null);
            Stretch(atmosphere.rectTransform);
            atmosphere.color = new Color(0.018f, 0.032f, 0.07f, 0.26f);
            Image shade = CreateImage("Readability", canvasRect, gradient);
            Stretch(shade.rectTransform);
            shade.color = new Color(1f, 1f, 1f, 0.58f);
            RectTransform safe = CreateRect("Safe Area", canvasRect);
            Stretch(safe);
            Text eyebrow = Label("Eyebrow", safe, "AEVARETH  /  YOUR PARTY", 23);
            eyebrow.color = Gold;
            Text title = Label("Title", safe, "Your journey awaits", 64, headingFont);
            Text subtitle = Label("Subtitle", safe, "Your next chapter starts here.", 28);
            subtitle.color = new Color(0.79f, 0.83f, 0.89f);
            Image headerRule = CreateImage("Header Gold Rule", subtitle.rectTransform, null);
            headerRule.color = new Color(0.83f, 0.74f, 0.54f, 0.40f);
            headerRule.rectTransform.anchorMin = new Vector2(0.15f, 0f);
            headerRule.rectTransform.anchorMax = new Vector2(0.85f, 0f);
            headerRule.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            headerRule.rectTransform.sizeDelta = new Vector2(0f, 2f);

            Image partyPanel = CreateImage("Saved Party Panel", safe, null);
            partyPanel.color = new Color(0.72f, 0.65f, 0.49f, 0.60f);
            Image interior = CreateImage("Card Interior", partyPanel.rectTransform, null);
            Inset(interior.rectTransform, 2f);
            interior.color = new Color(0.045f, 0.085f, 0.16f, 0.95f);
            Image panelShade = CreateImage("Party Atmosphere", partyPanel.rectTransform, gradient);
            Stretch(panelShade.rectTransform);
            panelShade.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            panelShade.color = new Color(0.42f, 0.53f, 0.78f, 0.24f);
            Image frame = CreateImage("Engraved Fantasy Frame", partyPanel.rectTransform, ornament);
            Inset(frame.rectTransform, 1f);
            frame.type = Image.Type.Sliced;
            frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = 4f;
            frame.color = new Color(1f, 1f, 1f, 0.90f);
            Image divider = CreateImage("Party Gold Divider", partyPanel.rectTransform, null);
            divider.color = new Color(0.88f, 0.78f, 0.56f, 0.25f);
            divider.rectTransform.anchorMin = new Vector2(0.5f, 0.12f);
            divider.rectTransform.anchorMax = new Vector2(0.5f, 0.88f);
            divider.rectTransform.anchoredPosition = Vector2.zero;
            divider.rectTransform.sizeDelta = new Vector2(1f, 0f);
            Image characterPortrait = CreateImage("Character Portrait", safe, wanderer);
            characterPortrait.preserveAspect = true;
            Image starterPortrait = CreateImage("Starter Portrait", safe, leafkit);
            starterPortrait.preserveAspect = true;
            Text characterName = Label("CharacterName", safe, "Wanderer", 40, headingFont, true);
            Text starterName = Label("StarterName", safe, "Leafkit", 40, headingFont, true);
            Text bondLabel = Label("Bond", safe, "A new adventure. A lasting bond.", 29);
            bondLabel.color = new Color(0.85f, 0.80f, 0.69f);

            Image editImage = NativeButton("EditPartyButton", safe, "EDIT PARTY", true, out Button edit);
            Image titleImage = NativeButton("ReturnToTitleButton", safe, "RETURN TO TITLE", false, out Button returnToTitle);
            Text error = Label("Error", safe, string.Empty, 23);
            error.color = new Color(1f, 0.77f, 0.67f);

            var layout = new SerializedObject(canvasObject.GetComponent<HomeLayout>());
            Set(layout, "_background", backdrop.rectTransform);
            Set(layout, "_safeArea", safe);
            Set(layout, "_eyebrow", eyebrow.rectTransform);
            Set(layout, "_title", title.rectTransform);
            Set(layout, "_subtitle", subtitle.rectTransform);
            Set(layout, "_partyPanel", partyPanel.rectTransform);
            Set(layout, "_characterPortrait", characterPortrait.rectTransform);
            Set(layout, "_starterPortrait", starterPortrait.rectTransform);
            Set(layout, "_characterName", characterName.rectTransform);
            Set(layout, "_starterName", starterName.rectTransform);
            Set(layout, "_bondLabel", bondLabel.rectTransform);
            Set(layout, "_editPartyButton", editImage.rectTransform);
            Set(layout, "_returnToTitleButton", titleImage.rectTransform);
            Set(layout, "_errorLabel", error.rectTransform);
            layout.ApplyModifiedPropertiesWithoutUndo();

            var screen = new SerializedObject(canvasObject.GetComponent<HomeScreen>());
            Set(screen, "_characterName", characterName);
            Set(screen, "_starterName", starterName);
            Set(screen, "_identityLabel", subtitle);
            Set(screen, "_characterPortrait", characterPortrait);
            Set(screen, "_starterPortrait", starterPortrait);
            Set(screen, "_wandererSprite", wanderer);
            Set(screen, "_wayfarerSprite", wayfarer);
            Set(screen, "_leafkitSprite", leafkit);
            Set(screen, "_aquafinSprite", aquafin);
            Set(screen, "_flampioSprite", flampio);
            Set(screen, "_editPartyButton", edit);
            Set(screen, "_returnToTitleButton", returnToTitle);
            Set(screen, "_errorLabel", error);
            screen.FindProperty("_characterScenePath").stringValue = CharacterPath;
            screen.FindProperty("_titleScenePath").stringValue = TitlePath;
            screen.ApplyModifiedPropertiesWithoutUndo();

            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(JourneyInputModule))
                .GetComponent<EventSystem>();
            ConfigureInput(events.GetComponent<InputSystemUIInputModule>());
            events.GetComponent<InputSystemUIInputModule>().deselectOnBackgroundClick = false;
            events.firstSelectedGameObject = edit.gameObject;
            Canvas.ForceUpdateCanvases();
            canvasObject.GetComponent<HomeLayout>().ApplyLayout();
            Canvas.ForceUpdateCanvases();
            EnsureFolder(Root + "/Scenes/Home");
            EditorSceneManager.SaveScene(scene, HomePath);
        }

        private static T RequireAsset<T>(string path) where T : UnityEngine.Object
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Required Home artwork is missing.", path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Required Home asset could not be loaded: " + path);
            return asset;
        }

        private static Text Label(string name, Transform parent, string content, int size, Font font = null, bool bold = false)
        {
            Text text = CreateText(name, parent, content, size, bold ? FontStyle.Bold : FontStyle.Normal);
            text.color = Ivory;
            text.resizeTextMinSize = size >= 40 ? 18 : 12;
            if (font != null) text.font = font;
            return text;
        }

        private static Image NativeButton(string name, Transform parent, string caption, bool primary, out Button button)
        {
            Image border = CreateImage(name, parent, null);
            border.color = primary ? Gold : new Color(0.71f, 0.66f, 0.53f, 0.55f);
            border.raycastTarget = true;
            Image face = CreateImage("Button Face", border.rectTransform, null);
            Inset(face.rectTransform, primary ? 2f : 1f);
            face.color = primary ? Ivory : new Color(0.03f, 0.055f, 0.105f, 0.93f);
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
            Text label = Label("Label", border.rectTransform, caption, 32, null, true);
            label.rectTransform.anchorMin = new Vector2(0.10f, 0.18f);
            label.rectTransform.anchorMax = new Vector2(0.90f, 0.82f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            if (primary)
            {
                label.color = new Color(0.13f, 0.17f, 0.23f);
                label.GetComponent<Shadow>().enabled = false;
                foreach (float side in new[] { 0f, 1f })
                {
                    Image diamond = CreateImage("Gold Diamond Detail", border.rectTransform, null);
                    diamond.color = Gold;
                    diamond.rectTransform.anchorMin = diamond.rectTransform.anchorMax = new Vector2(side, 0.5f);
                    diamond.rectTransform.anchoredPosition = new Vector2(side == 0f ? 27f : -27f, 0f);
                    diamond.rectTransform.sizeDelta = new Vector2(11f, 11f);
                    diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                }
            }
            return border;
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
            if (property == null) throw new InvalidOperationException("Serialized Home field missing: " + name);
            property.objectReferenceValue = value;
        }
    }
}
