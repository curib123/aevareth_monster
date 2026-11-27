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
                Sprite ornament = RequireAsset<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Frames/frame_legendary.png");
                Sprite wanderer = RequireAsset<Sprite>(Art + "/wanderer.png");
                Sprite wayfarer = RequireAsset<Sprite>(Art + "/wayfarer.png");
                Sprite leafkit = RequireAsset<Sprite>(Art + "/leafkit.png");
                Sprite aquafin = RequireAsset<Sprite>(Art + "/aquafin.png");
                Sprite flampio = RequireAsset<Sprite>(Art + "/flampio.png");
                Font headingFont = RequireAsset<Font>(Art + "/Fonts/Cinzel.ttf");
                Sprite gradient = RequireAsset<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Backgrounds/readability_gradient.png");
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
            RenderPreviewsTo(output);
        }

        internal static void RenderPreviewsTo(string output)
        {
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
                RenderCollectionPreviews(canvas, output);
                Debug.Log("Aevareth Home previews exported to " + output);
            }
            finally
            {
                RestoreScenes(previous);
            }
        }

        internal static void RenderCollectionPreviews(Canvas canvas, string output, string prefix = "companions")
        {
            CompanionCollectionView collection = canvas.GetComponentInChildren<CompanionCollectionView>(true);
            if (collection == null) return;
            MonsterDefinition[] catalog = LoadMonsterCatalog();
            var session = new WorldSession();
            MapDefinition previewMap = ScriptableObject.CreateInstance<MapDefinition>();
            previewMap.hideFlags = HideFlags.HideAndDontSave;
            previewMap.Id = "collection-preview";
            previewMap.Nodes = new[] {
                new MapNodeDefinition { Id = "camp", Trigger = NodeTrigger.Wild, Level = 5, NeighborNodeIds = new[] { "rest" } },
                new MapNodeDefinition { Id = "rest", NeighborNodeIds = new[] { "camp" } }
            };
            try
            {
                // Capture at level five without a bound trainee so the starter remains at level one.
                // This in-memory fixture never opens a player save or creates AppRoot.
                session.SelectMap(previewMap);
                foreach (MonsterDefinition monster in catalog)
                {
                    if (monster == null || monster.Id == "leafkit") continue;
                    previewMap.EncounterPool = new[] { monster };
                    if (session.VisitNode(previewMap, "camp", 0) != NodeVisitResult.Battle ||
                        !session.ResolveEncounter(true, true))
                        throw new InvalidOperationException("Could not prepare the in-memory collection preview.");
                    session.TryBeginTravel(previewMap, "rest"); session.ArriveAtNode();
                    session.TryBeginTravel(previewMap, "camp"); session.ArriveAtNode();
                }
                var codex = canvas.GetComponentInChildren<MonsterCodexView>(true);
                collection.Open(session, "leafkit", catalog, null, null,
                    (id, closed) => codex != null && codex.OpenDetail(session, "leafkit", id, closed));
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, prefix + "-portrait.png"));
                RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, prefix + "-tall.png"));
                RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, prefix + "-tablet.png"));
                RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, prefix + "-editor-wide.png"));
                if (collection.TryOpenTraining("leafkit"))
                {
                    typeof(MonsterCodexView).GetMethod("ShowMonsterTab",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                        .Invoke(codex,new object[]{2});
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, prefix + "-training-growth-portrait.png"), codex.ApplyLayout);
                    codex.SetTab(true);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, prefix + "-training-skills-portrait.png"), codex.ApplyLayout);
                    codex.Close();
                }
            }
            finally
            {
                collection.Close();
                UnityEngine.Object.DestroyImmediate(previewMap);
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
            MonsterDefinition[] catalog = LoadMonsterCatalog();
            string starterTitle = catalog.FirstOrDefault(monster => monster.Id == "leafkit")?.GetFormName(1) ?? "Companion";
            Text starterName = Label("StarterName", safe, starterTitle, 40, headingFont, true);
            Text bondLabel = Label("Bond", safe, "A new adventure. A lasting bond.", 29);
            bondLabel.color = new Color(0.85f, 0.80f, 0.69f);

            Image editImage = NativeButton("EditPartyButton", safe, "EDIT ADVENTURER", false, out Button edit);
            Image companionsImage = NativeButton("CompanionsButton", safe, "COMPANIONS", false, out Button companions);
            Image exploreImage = NativeButton("ExploreButton", safe, "EXPLORE THE REALM", true, out Button explore);
            Image titleImage = NativeButton("ReturnToTitleButton", safe, "RETURN TO TITLE", false, out Button returnToTitle);
            Text error = Label("Error", safe, string.Empty, 23);
            error.color = new Color(1f, 0.77f, 0.67f);
            CompanionCollectionView collection = BuildCollection(canvasRect, headingFont, ornament,
                out RectTransform collectionPanel);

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
            Set(layout, "_companionsButton", companionsImage.rectTransform);
            Set(layout, "_exploreButton", exploreImage.rectTransform);
            Set(layout, "_returnToTitleButton", titleImage.rectTransform);
            Set(layout, "_errorLabel", error.rectTransform);
            Set(layout, "_collectionPanel", collectionPanel);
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
            Set(screen, "_companionsButton", companions);
            Set(screen, "_exploreButton", explore);
            Set(screen, "_returnToTitleButton", returnToTitle);
            Set(screen, "_errorLabel", error);
            Set(screen, "_collectionView", collection);
            SerializedProperty catalogProperty = screen.FindProperty("_monsterCatalog");
            catalogProperty.arraySize = catalog.Length;
            for (int i = 0; i < catalog.Length; i++)
                catalogProperty.GetArrayElementAtIndex(i).objectReferenceValue = catalog[i];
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
            SanctuarySceneBuilder.Upgrade(canvas, catalog, collectionPanel);
            EnsureFolder(Root + "/Scenes/Home");
            FantasyUiStyle.ApplyToScene(scene);
            HomeHubSceneBuilder.Upgrade(canvas, catalog, headingFont);
            MonsterRestSceneBuilder.Upgrade(canvas);
            EditorSceneManager.SaveScene(scene, HomePath);
        }

        internal static CompanionCollectionView BuildCollection(RectTransform canvas, Font headingFont,
            Sprite ornament, out RectTransform panel)
        {
            Image blocker = CreateImage("CompanionCollectionModal", canvas, null);
            Stretch(blocker.rectTransform);
            blocker.color = new Color(0.005f, 0.015f, 0.035f, 0.90f);
            blocker.raycastTarget = true;
            CompanionCollectionView view = blocker.gameObject.AddComponent<CompanionCollectionView>();
            Image panelBorder = CreateImage("CompanionCollectionPanel", blocker.rectTransform, null);
            panelBorder.color = Gold;
            panelBorder.raycastTarget = true;
            panel = panelBorder.rectTransform;
            Image face = CreateImage("Panel Interior", panel, null);
            Inset(face.rectTransform, 2f);
            face.color = new Color(0.025f, 0.055f, 0.105f, 1f);
            Image frame = CreateImage("Engraved Frame", panel, ornament);
            Inset(frame.rectTransform, 4f);
            frame.type = Image.Type.Sliced;
            frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = 5f;
            frame.color = new Color(1f, 1f, 1f, 0.65f);
            Text title = Label("CompanionCollectionTitle", panel, "Your companions", 54, headingFont);
            Region(title.rectTransform, 0.06f, 0.87f, 0.94f, 0.94f);
            Text summary = Label("CompanionCollectionSummary", panel, "YOUR COLLECTION", 22);
            summary.color = Gold;
            Region(summary.rectTransform, 0.06f, 0.82f, 0.94f, 0.86f);
            Text subtitle = Label("Collection Introduction", panel, "Choose a travelling companion, or train any friend.", 26);
            subtitle.color = new Color(0.79f, 0.83f, 0.89f);
            Region(subtitle.rectTransform, 0.06f, 0.77f, 0.94f, 0.81f);

            Image scrollFace = CreateImage("CompanionCollectionScroll", panel, null);
            Region(scrollFace.rectTransform, 0.05f, 0.21f, 0.95f, 0.75f);
            scrollFace.color = new Color(0.015f, 0.035f, 0.07f, 0.7f);
            scrollFace.raycastTarget = true;
            ScrollRect scroll = scrollFace.gameObject.AddComponent<ScrollRect>();
            Image viewport = CreateImage("Viewport", scrollFace.rectTransform, null);
            Region(viewport.rectTransform, 0f, 0f, 0.965f, 1f);
            viewport.color = new Color(0f, 0f, 0f, 0f);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = CreateRect("CompanionCollectionContent", viewport.rectTransform);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            VerticalLayoutGroup stack = content.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(4, 4, 4, 4);
            stack.spacing = 14f;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;
            scroll.decelerationRate = 0.12f;

            Image scrollbarTrack = CreateImage("Collection Scrollbar", scrollFace.rectTransform, null);
            Region(scrollbarTrack.rectTransform, 0.98f, 0f, 1f, 1f);
            scrollbarTrack.color = new Color(Gold.r, Gold.g, Gold.b, 0.15f);
            scrollbarTrack.raycastTarget = true;
            Scrollbar scrollbar = scrollbarTrack.gameObject.AddComponent<Scrollbar>();
            Image handle = CreateImage("Handle", scrollbarTrack.rectTransform, null);
            Stretch(handle.rectTransform);
            handle.color = Gold;
            handle.raycastTarget = true;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = scrollbar;

            Image rowImage = CreateImage("Companion Row Template", content, null);
            rowImage.color = Gold;
            rowImage.raycastTarget = true;
            LayoutElement rowSize = rowImage.gameObject.AddComponent<LayoutElement>();
            rowSize.preferredHeight = 292f;
            rowSize.minHeight = 292f;
            Button row = rowImage.gameObject.AddComponent<Button>();
            Image rowFace = CreateImage("Row Interior", rowImage.rectTransform, null);
            Inset(rowFace.rectTransform, 2f);
            rowFace.color = new Color(0.055f, 0.095f, 0.16f, 1f);
            row.targetGraphic = rowFace;
            ColorBlock rowColors = row.colors;
            rowColors.highlightedColor = rowColors.selectedColor = new Color(1.5f, 1.4f, 1.2f);
            rowColors.pressedColor = new Color(1.8f, 1.65f, 1.3f);
            row.colors = rowColors;
            Image portrait = CreateImage("Portrait", rowImage.rectTransform, null);
            portrait.preserveAspect = true;
            Region(portrait.rectTransform, 0.025f, 0.06f, 0.275f, 0.94f);
            Text name = Label("Name", rowImage.rectTransform, "Companion", 35, headingFont);
            Region(name.rectTransform, 0.30f, 0.78f, 0.96f, 0.96f);
            name.alignment = TextAnchor.MiddleLeft;
            Text element = Label("Element", rowImage.rectTransform, "LAND", 21, null, true);
            Region(element.rectTransform, 0.30f, 0.64f, 0.96f, 0.78f);
            element.alignment = TextAnchor.MiddleLeft;
            Text stats = Label("Stats", rowImage.rectTransform, "HP 60    ATK 12\nXP 0 / 40", 27);
            Region(stats.rectTransform, 0.30f, 0.30f, 0.96f, 0.63f);
            stats.alignment = TextAnchor.MiddleLeft;
            Text active = Label("ActiveIndicator", rowImage.rectTransform, "SELECT COMPANION", 20, null, true);
            Region(active.rectTransform, 0.30f, 0.045f, 0.70f, 0.25f);
            active.alignment = TextAnchor.MiddleLeft;
            Image training = NativeButton("TrainButton", rowImage.rectTransform, "TRAIN", false, out _);
            Region(training.rectTransform, 0.73f, 0.035f, 0.96f, 0.25f);
            row.gameObject.SetActive(false);

            Text empty = Label("CompanionCollectionEmpty", panel, string.Empty, 28);
            Region(empty.rectTransform, 0.12f, 0.35f, 0.88f, 0.61f);
            empty.gameObject.SetActive(false);
            Text status = Label("CompanionCollectionStatus", panel, "Choose who travels at your side.", 26);
            Region(status.rectTransform, 0.06f, 0.125f, 0.94f, 0.19f);
            Image closeImage = NativeButton("CloseCompanionsButton", panel, "RETURN TO YOUR PARTY", true, out Button close);
            Region(closeImage.rectTransform, 0.06f, 0.045f, 0.94f, 0.105f);

            var serialized = new SerializedObject(view);
            Set(serialized, "_closeButton", close);
            Set(serialized, "_rowTemplate", row);
            Set(serialized, "_scroll", scroll);
            Set(serialized, "_content", content);
            Set(serialized, "_summary", summary);
            Set(serialized, "_status", status);
            Set(serialized, "_emptyLabel", empty);
            // Monster training is presented by the shared Codex detail view.
            Set(serialized, "_trainingView", null);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            blocker.gameObject.SetActive(false);
            return view;
        }

        private static void Region(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static MonsterDefinition[] LoadMonsterCatalog()
        {
            return AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>)
                .Where(monster => monster != null).OrderBy(monster => monster.Id, StringComparer.Ordinal).ToArray();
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
