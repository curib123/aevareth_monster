using System;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit startup asset authoring. Run only in an isolated validation project:
    /// -executeMethod Aevareth.Editor.StartupSceneBuilder.Build
    /// No initializer runs this builder on import or in the user's active scene.
    /// </summary>
    public static class StartupSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string Art = Root + "/Art/UI/Onboarding";
        private const string BootstrapPath = Root + "/Scenes/Bootstrap/Bootstrap.unity";
        private const string OnboardingPath = Root + "/Scenes/Onboarding/Onboarding.unity";
        private const string MainMenuPath = Root + "/Scenes/Main Menu/Main Menu.unity";
        private const string CharacterPath = Root + "/Scenes/Character Creation/Character Creation.unity";
        private const string StarterPath = Root + "/Scenes/Starter Selection/Starter Selection.unity";
        private const string HomePath = Root + "/Scenes/Home/Home.unity";
        private const string AppRootPath = Root + "/Prefabs/Core/AppRoot.prefab";
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";
        private const string GradientPath = Art + "/readability-gradient.png";

        public static void BuildAndRender()
        {
            string output = GetPreviewOutputDirectory();
            Build();
            RenderPreviewsToDirectory(output);
        }

        public static void Build()
        {
            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EnsureFolder(Root + "/Scenes/Onboarding");
                EnsureFolder(Art);
                Sprite cover = ImportSprite(Art + "/onboarding-cover.png");
                Sprite emblem = ImportSprite(Art + "/Aevareth Monster Realm Crystal Emblem.png");
                Sprite gradient = BuildGradient();
                BuildAppRoot();
                BuildBootstrap();
                BuildOnboarding(cover, emblem, gradient);
                ConfigureBuildScenes();
                AssetDatabase.SaveAssets();
                Debug.Log("Aevareth startup assets authored: Bootstrap → Onboarding → Character → Starter → Home.");
            }
            finally
            {
                RestoreScenes(previousScenes);
            }
        }

        public static void RenderPreviews()
        {
            RenderPreviewsToDirectory(GetPreviewOutputDirectory());
        }

        private static string GetPreviewOutputDirectory()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output))
                output = Path.Combine(Application.dataPath, "..", "Logs", "StartupPreviews");
            output = Path.GetFullPath(output);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Preview output must be outside Assets.");

            Directory.CreateDirectory(output);
            return output;
        }

        private static void RenderPreviewsToDirectory(string output)
        {
            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(OnboardingPath, OpenSceneMode.Single);
                Canvas canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
                Camera camera = canvas.worldCamera;
                if (camera == null)
                    throw new InvalidOperationException("Onboarding canvas has no render camera.");
                RenderPreview(canvas, camera, 1080, 1920, Path.Combine(output, "onboarding-portrait.png"));
                RenderPreview(canvas, camera, 1920, 1080, Path.Combine(output, "onboarding-landscape.png"));
                Debug.Log($"Aevareth native UI previews exported to {output}");
            }
            finally
            {
                RestoreScenes(previousScenes);
            }
        }

        public static void BuildTitle()
        {
            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildOnboarding(AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/onboarding-cover.png"),
                    AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/Aevareth Monster Realm Crystal Emblem.png"),
                    AssetDatabase.LoadAssetAtPath<Sprite>(GradientPath));
                AssetDatabase.SaveAssets();
            }
            finally
            {
                RestoreScenes(previousScenes);
            }
        }

        private static void BuildAppRoot()
        {
            GameObject root = new GameObject("AppRoot", typeof(AppRoot));
            try
            {
                PrefabUtility.SaveAsPrefabAsset(root, AppRootPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildBootstrap()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BootstrapController bootstrap = new GameObject("Bootstrap", typeof(BootstrapController))
                .GetComponent<BootstrapController>();
            AppRoot prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AppRootPath).GetComponent<AppRoot>();
            SerializedObject fields = new SerializedObject(bootstrap);
            fields.FindProperty("_appRootPrefab").objectReferenceValue = prefab;
            fields.FindProperty("_onboardingScenePath").stringValue = OnboardingPath;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, BootstrapPath);
        }

        private static void BuildOnboarding(Sprite cover, Sprite emblem, Sprite gradient)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.015f, 0.03f, 0.07f, 1f);
            camera.cullingMask = 1 << 5;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            UniversalAdditionalCameraData cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;

            GameObject canvasObject = new GameObject("Onboarding Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(OnboardingLayout), typeof(OnboardingScreen));
            canvasObject.layer = 5;
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            Image background = CreateImage("Cover", canvasRect, cover);
            background.preserveAspect = true;
            Image tint = CreateImage("Cover Tint", canvasRect, null);
            Stretch(tint.rectTransform);
            tint.color = new Color(0.025f, 0.055f, 0.10f, 0.07f);
            Image topGradient = CreateImage("Top Readability Gradient", canvasRect, gradient);
            Band(topGradient.rectTransform, 0.47f, 1f);
            topGradient.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            topGradient.color = new Color(1f, 1f, 1f, 0.52f);
            Image bottomGradient = CreateImage("Bottom Readability Gradient", canvasRect, gradient);
            Band(bottomGradient.rectTransform, 0f, 0.35f);
            bottomGradient.color = new Color(1f, 1f, 1f, 0.90f);

            RectTransform safeArea = CreateRect("Safe Area", canvasRect);
            Stretch(safeArea);
            Image logo = CreateImage("Crystal Emblem", safeArea, emblem);
            logo.preserveAspect = true;
            Text tagline = CreateText("Tagline", safeArea, "A realm of wonder. A bond like no other.", 31, FontStyle.Normal);
            tagline.resizeTextMinSize = 20;
            tagline.color = new Color(0.97f, 0.95f, 0.89f);
            string headingFontPath = Root + "/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf";
            if (File.Exists(headingFontPath))
            {
                AssetDatabase.ImportAsset(headingFontPath, ImportAssetOptions.ForceSynchronousImport);
                Font headingFont = AssetDatabase.LoadAssetAtPath<Font>(headingFontPath);
                if (headingFont != null) tagline.font = headingFont;
            }
            foreach (bool above in new[] { true, false })
            {
                Image rule = CreateImage(above ? "Upper Gold Rule" : "Lower Gold Rule", tagline.rectTransform, null);
                rule.color = new Color(0.91f, 0.79f, 0.53f, 0.65f);
                rule.rectTransform.anchorMin = new Vector2(0.28f, above ? 1f : 0f);
                rule.rectTransform.anchorMax = new Vector2(0.72f, above ? 1f : 0f);
                rule.rectTransform.anchoredPosition = new Vector2(0f, above ? 12f : -12f);
                rule.rectTransform.sizeDelta = new Vector2(0f, 1.5f);
            }

            Image buttonImage = CreateImage("BeginJourneyButton", safeArea, null);
            buttonImage.color = new Color(0.91f, 0.79f, 0.53f);
            buttonImage.raycastTarget = true;
            Image buttonFace = CreateImage("Ivory Button Face", buttonImage.rectTransform, null);
            Stretch(buttonFace.rectTransform);
            buttonFace.rectTransform.offsetMin = new Vector2(2f, 2f);
            buttonFace.rectTransform.offsetMax = new Vector2(-2f, -2f);
            buttonFace.color = new Color(0.97f, 0.95f, 0.89f);
            foreach (float side in new[] { 0.045f, 0.955f })
            {
                Image diamond = CreateImage("Gold Diamond Detail", buttonImage.rectTransform, null);
                diamond.color = new Color(0.91f, 0.79f, 0.53f);
                diamond.rectTransform.anchorMin = diamond.rectTransform.anchorMax = new Vector2(side, 0.5f);
                diamond.rectTransform.anchoredPosition = Vector2.zero;
                diamond.rectTransform.sizeDelta = new Vector2(14f, 14f);
                diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            Button button = buttonImage.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonFace;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.87f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.84f, 0.80f, 0.71f);
            colors.disabledColor = new Color(0.65f, 0.67f, 0.70f, 0.70f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            Text label = CreateText("Label", buttonImage.rectTransform, "CONTINUE", 40, FontStyle.Bold);
            label.color = new Color(0.13f, 0.17f, 0.23f);
            label.GetComponent<Shadow>().enabled = false;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0.16f, 0.27f);
            labelRect.anchorMax = new Vector2(0.84f, 0.73f);
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;

            Text errorLabel = CreateText("Journey Error", safeArea, string.Empty, 24, FontStyle.Normal);
            errorLabel.color = new Color(1f, 0.78f, 0.68f);
            errorLabel.rectTransform.anchorMin = new Vector2(0.08f, 0.005f);
            errorLabel.rectTransform.anchorMax = new Vector2(0.92f, 0.04f);
            errorLabel.rectTransform.offsetMin = errorLabel.rectTransform.offsetMax = Vector2.zero;

            SerializedObject layout = new SerializedObject(canvasObject.GetComponent<OnboardingLayout>());
            layout.FindProperty("_background").objectReferenceValue = background.rectTransform;
            layout.FindProperty("_safeArea").objectReferenceValue = safeArea;
            layout.FindProperty("_emblem").objectReferenceValue = logo.rectTransform;
            layout.FindProperty("_tagline").objectReferenceValue = tagline.rectTransform;
            layout.FindProperty("_beginButton").objectReferenceValue = buttonImage.rectTransform;
            layout.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject screen = new SerializedObject(canvasObject.GetComponent<OnboardingScreen>());
            screen.FindProperty("_beginButton").objectReferenceValue = button;
            screen.FindProperty("_characterScenePath").stringValue = CharacterPath;
            screen.FindProperty("_beginLabel").objectReferenceValue = label;
            screen.FindProperty("_errorLabel").objectReferenceValue = errorLabel;
            screen.ApplyModifiedPropertiesWithoutUndo();

            EventSystem events = new GameObject("EventSystem", typeof(EventSystem), typeof(JourneyInputModule))
                .GetComponent<EventSystem>();
            events.firstSelectedGameObject = button.gameObject;
            InputSystemUIInputModule module = events.GetComponent<InputSystemUIInputModule>();
            ConfigureInput(module);
            module.deselectOnBackgroundClick = false;

            Canvas.ForceUpdateCanvases();
            canvasObject.GetComponent<OnboardingLayout>().ApplyLayout();
            Canvas.ForceUpdateCanvases();
            EditorSceneManager.SaveScene(scene, OnboardingPath);
        }

        internal static void ConfigureInput(InputSystemUIInputModule module)
        {
            InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (actions == null || actions.FindActionMap("UI") == null)
                throw new InvalidOperationException("The existing InputSystem_Actions asset must have its UI map.");
            InputActionReference[] references = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath)
                .OfType<InputActionReference>()
                .Where(reference => !reference.hideFlags.HasFlag(HideFlags.HideInHierarchy)).ToArray();
            InputActionReference Find(string name) => references.First(reference => reference.action != null &&
                reference.action.actionMap.name == "UI" && reference.action.name == name);
            module.actionsAsset = actions;
            module.point = Find("Point");
            module.move = Find("Navigate");
            module.submit = Find("Submit");
            module.cancel = Find("Cancel");
            module.leftClick = Find("Click");
            module.rightClick = Find("RightClick");
            module.middleClick = Find("MiddleClick");
            module.scrollWheel = Find("ScrollWheel");
            module.trackedDevicePosition = Find("TrackedDevicePosition");
            module.trackedDeviceOrientation = Find("TrackedDeviceOrientation");
        }

        internal static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject child = new GameObject(name, typeof(RectTransform));
            child.layer = 5;
            child.transform.SetParent(parent, false);
            return child.GetComponent<RectTransform>();
        }

        internal static Image CreateImage(string name, Transform parent, Sprite sprite)
        {
            RectTransform rect = CreateRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.useSpriteMesh = false;
            image.raycastTarget = false;
            return image;
        }

        internal static Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style)
        {
            RectTransform rect = CreateRect(name, parent);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 22;
            text.resizeTextMaxSize = fontSize;
            text.supportRichText = false;
            text.raycastTarget = false;
            Shadow shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.01f, 0.025f, 0.06f, 0.9f);
            shadow.effectDistance = new Vector2(1.5f, -2f);
            return text;
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Band(RectTransform rect, float bottom, float top)
        {
            rect.anchorMin = new Vector2(0f, bottom);
            rect.anchorMax = new Vector2(1f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static Sprite ImportSprite(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("Supplied onboarding artwork is missing.", path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite BuildGradient()
        {
            Texture2D texture = new Texture2D(2, 256, TextureFormat.RGBA32, false);
            try
            {
                for (int y = 0; y < texture.height; y++)
                {
                    float t = 1f - y / 255f;
                    Color color = new Color(0.012f, 0.024f, 0.055f, Mathf.SmoothStep(0f, 0.82f, t));
                    texture.SetPixel(0, y, color);
                    texture.SetPixel(1, y, color);
                }
                texture.Apply();
                File.WriteAllBytes(GradientPath, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
            return ImportSprite(GradientPath);
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
        }

        internal static void RestoreScenes(SceneSetup[] previousScenes)
        {
            // A fresh batch editor can have no loaded scene; that is not a valid restoration setup.
            if (previousScenes.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
            else
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static void ConfigureBuildScenes()
        {
            string[] startupPaths = { BootstrapPath, OnboardingPath, CharacterPath, StarterPath, HomePath, MainMenuPath };
            if (!File.Exists(MainMenuPath))
                throw new FileNotFoundException("The existing Main Menu scene is missing.", MainMenuPath);
            EditorBuildSettings.scenes = startupPaths.Select(path => new EditorBuildSettingsScene(path, true))
                .Concat(EditorBuildSettings.scenes.Where(scene => !startupPaths.Contains(scene.path)))
                .GroupBy(scene => scene.path).Select(group => group.First()).ToArray();
        }

        internal static void RenderPreview(Canvas canvas, Camera camera, int width, int height, string path)
        {
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            bool scalerEnabled = scaler.enabled;
            float previousScale = canvas.scaleFactor;
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D capture = null;
            try
            {
                target.Create();
                camera.targetTexture = target;
                camera.aspect = width / (float)height;
                scaler.enabled = false;
                // MatchWidthOrHeight=0.5 uses the geometric mean of the two scale ratios.
                canvas.scaleFactor = Mathf.Sqrt(width / scaler.referenceResolution.x * height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                canvas.GetComponent<OnboardingLayout>()?.ApplyLayout();
                canvas.GetComponent<ChoiceSelectionLayout>()?.ApplyLayout();
                canvas.GetComponent<HomeLayout>()?.ApplyLayout();
                canvas.GetComponent<PortraitFrame>()?.ApplyLayout();
                // PreviewMap can populate text at the Editor viewport's smaller scale.
                // Invalidate those meshes after applying the capture scale for crisp export.
                foreach (Text text in canvas.GetComponentsInChildren<Text>())
                {
                    text.cachedTextGenerator.Invalidate();
                    text.SetAllDirty();
                }
                Canvas.ForceUpdateCanvases();
                if (GraphicsSettings.currentRenderPipeline == null)
                    camera.Render();
                else
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                capture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                capture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                capture.Apply();
                File.WriteAllBytes(path, capture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = previousTarget;
                camera.ResetAspect();
                canvas.scaleFactor = previousScale;
                scaler.enabled = scalerEnabled;
                if (capture != null)
                    Object.DestroyImmediate(capture);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
