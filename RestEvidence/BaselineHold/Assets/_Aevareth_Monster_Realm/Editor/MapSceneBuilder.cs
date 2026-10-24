using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Explicit authoring for the reusable region map; never executes on import.</summary>
    public static class MapSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string ScenePath = Root + "/Scenes/World Map/World Map.unity";

        public static void Build(MapDefinition[] maps)
        {
            if (maps == null || maps.Length == 0 || maps[0] == null)
                throw new ArgumentException("The world map scene needs at least one region definition.", nameof(maps));

            // Creating a single scene can unload ScriptableObjects supplied by the caller.
            // Keep stable asset paths across that boundary, then load fresh references.
            var mapPaths = new string[maps.Length];
            for (int i = 0; i < maps.Length; i++)
            {
                if (maps[i] == null)
                    throw new ArgumentException("Every region definition must be assigned.", nameof(maps));
                mapPaths[i] = AssetDatabase.GetAssetPath(maps[i]);
                if (string.IsNullOrWhiteSpace(mapPaths[i]))
                    throw new ArgumentException("Save every region definition as an asset before authoring the map.", nameof(maps));
            }

            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = AdventureUiBuilder.CreateScene("World Map", out Canvas canvas,
                    out RectTransform content, out Image background);
                background.name = "Map Ambient Background";
                background.sprite = null;
                background.preserveAspect = false;
                background.color = AdventureUiBuilder.Navy;
                Sprite wanderer = ImportSprite(Root + "/Art/UI/Adventure/Reference/chibi-map-wanderer.png");
                Sprite wayfarer = ImportSprite(Root + "/Art/UI/Adventure/Reference/chibi-map-wayfarer.png");
                maps = new MapDefinition[mapPaths.Length];
                for (int i = 0; i < maps.Length; i++)
                {
                    maps[i] = AssetDatabase.LoadAssetAtPath<MapDefinition>(mapPaths[i]);
                    if (maps[i] == null)
                        throw new InvalidOperationException("The region could not be reloaded after scene creation: " + mapPaths[i]);
                    if (maps[i].EncounterPool == null || maps[i].EncounterPool.Length == 0)
                        throw new InvalidOperationException("The region needs an encounter pool: " + mapPaths[i]);
                    foreach (MonsterDefinition monster in maps[i].EncounterPool)
                        if (monster == null)
                            throw new InvalidOperationException("The region has an unassigned encounter species: " + mapPaths[i]);
                }
                var screen = canvas.gameObject.AddComponent<WorldMapScreen>();
                var layout = canvas.gameObject.AddComponent<WorldMapLayout>();

                RectTransform headerArtRect = CreateRect("Map Header Sky Environment", content);
                AdventureUiBuilder.Place(headerArtRect, 540, 1693, 1080, 454);
                RawImage headerEnvironment = headerArtRect.gameObject.AddComponent<RawImage>();
                headerEnvironment.raycastTarget = false;

                Image viewportImage = CreateImage("Map Route Viewport", content, null);
                AdventureUiBuilder.Place(viewportImage.rectTransform, 540, 875.5f, 1080, 1181);
                viewportImage.color = Color.clear;
                viewportImage.raycastTarget = true;
                viewportImage.gameObject.AddComponent<RectMask2D>();
                RectTransform routeContent = CreateRect("Map Route Content", viewportImage.transform);
                routeContent.anchorMin = routeContent.anchorMax = Vector2.zero;
                routeContent.pivot = Vector2.zero;
                routeContent.anchoredPosition = Vector2.zero;
                routeContent.sizeDelta = new Vector2(1080, 3240);
                Image routeArt = CreateImage("World Map Environment", routeContent, maps[0].MapArt);
                routeArt.preserveAspect = false;
                AdventureUiBuilder.Place(routeArt.rectTransform, 540, 1620, 1080, 3240);
                Image routeOverlay = CreateImage("Map Route Overlay", routeContent, null);
                Stretch(routeOverlay.rectTransform);
                routeOverlay.color = new Color(0.008f, 0.025f, 0.055f, 0.02f);
                CreateMapAtmosphere(routeContent);
                RectTransform routeLayer = CreateRect("Map Route Layer", routeContent);
                routeLayer.anchorMin = routeLayer.anchorMax = Vector2.zero;
                routeLayer.pivot = Vector2.zero;
                routeLayer.anchoredPosition = Vector2.zero;
                routeLayer.sizeDelta = new Vector2(1080, 3240);
                RectTransform playerAvatar = CreateRect("Player Map Avatar", routeContent);
                playerAvatar.anchorMin = playerAvatar.anchorMax = Vector2.zero;
                playerAvatar.pivot = new Vector2(0.5f, 0.5f);
                playerAvatar.anchoredPosition = new Vector2(500, 140);
                playerAvatar.sizeDelta = Vector2.one;
                Image playerPortrait = CreateImage("Player Character Portrait", playerAvatar, wanderer);
                playerPortrait.preserveAspect = true;
                playerPortrait.rectTransform.anchorMin = playerPortrait.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                playerPortrait.rectTransform.anchoredPosition = new Vector2(0, 90);
                playerPortrait.rectTransform.sizeDelta = new Vector2(180, 180);
                ScrollRect routeScroll = viewportImage.gameObject.AddComponent<ScrollRect>();
                routeScroll.viewport = viewportImage.rectTransform;
                routeScroll.content = routeContent;
                routeScroll.horizontal = false;
                routeScroll.vertical = true;
                routeScroll.movementType = ScrollRect.MovementType.Clamped;
                routeScroll.inertia = true;
                routeScroll.decelerationRate = 0.1f;
                routeScroll.scrollSensitivity = 70f;
                var scrollInput = new SerializedObject(viewportImage.gameObject.AddComponent<MapScrollInput>());
                Set(scrollInput, "_screen", screen);
                scrollInput.ApplyModifiedPropertiesWithoutUndo();

                Sprite gradient = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Backgrounds/readability_gradient.png");
                Image topShade = CreateImage("Map Header Readability", content, gradient);
                AdventureUiBuilder.Place(topShade.rectTransform, 540, 1650, 1080, 540);
                topShade.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
                topShade.color = new Color(1, 1, 1, 0.82f);
                Image bottomShade = CreateImage("Map Footer Readability", content, gradient);
                AdventureUiBuilder.Place(bottomShade.rectTransform, 540, 180, 1080, 360);
                bottomShade.color = new Color(1, 1, 1, 0.72f);

                RectTransform brand = CreateBrand(content);
                Image header = RoundedPanel("Region Header", content, 540, 1520, 1020, 88,
                    new Color(0.015f, 0.065f, 0.10f, 0.90f));
                Text title = AdventureUiBuilder.Label("RegionTitle", header.transform,
                    maps[0].DisplayName, 510, 59, 760, 44, 38);
                Text eyebrow = AdventureUiBuilder.Label("MapEyebrow", header.transform,
                    "World I", 510, 22, 760, 27, 22);
                eyebrow.color = new Color(0.90f, 0.95f, 0.95f);
                Text subtitle = AdventureUiBuilder.Label("RegionSubtitle", header.transform,
                    maps[0].Subtitle, 510, 27, 760, 30, 20);
                subtitle.enabled = false;
                Text progress = AdventureUiBuilder.Label("RegionProgress", header.transform,
                    string.Empty, 510, 27, 760, 30, 20);
                progress.enabled = false;
                Button previousRegion = RoundedButton("PreviousRegionButton", header.transform,
                    "<", 60, 44, 80, 64, false);
                Button nextRegion = RoundedButton("NextRegionButton", header.transform,
                    ">", 960, 44, 80, 64, false);

                MapAdventureHud hud = CreateHud(content, screen, wanderer, headerEnvironment, out RectTransform profileHud,
                    out RectTransform navigation, out Button home);
                Image caption = RoundedPanel("Map Journey Caption", content, 540, 230, 940, 90,
                    new Color(0.015f, 0.065f, 0.10f, 0.80f));
                Text journeyTitle = AdventureUiBuilder.Label("Journey Invitation", caption.transform,
                    "A new journey awaits", 470, 62, 860, 34, 28);
                journeyTitle.color = new Color(1f, 0.96f, 0.80f);
                Text feedback = AdventureUiBuilder.Label("MapFeedback", caption.transform,
                    "Choose a connected stop to continue your journey.", 470, 25, 870, 32, 23);

                RectTransform templates = CreateRect("Map Templates", content);
                templates.gameObject.SetActive(false);
                MapNodeView nodeTemplate = CreateNodeTemplate(templates);
                Image dotTemplate = CreateImage("Route Dot Template", templates, AdventureUiBuilder.Circle);
                dotTemplate.color = AdventureUiBuilder.Gold;
                AdventureUiBuilder.Place(dotTemplate.rectTransform, 0, 0, 13, 13);

                GameObject[] legacyMapObjects = content.Cast<Transform>().Select(child => child.gameObject).ToArray();
                WorldSelectionView worldSelection = WorldSelectionBuilder.Build(content, maps, wanderer);
                RectTransform fieldHost = CreateRect("Full Screen Exploration", content);
                Stretch(fieldHost);
                fieldHost.SetAsLastSibling();
                AdventureFieldView fieldView = AdventureFieldBuilder.Build(fieldHost, screen);

                Image modalOverlay = CreateImage("Map Modal Overlay", content, null);
                Stretch(modalOverlay.rectTransform);
                modalOverlay.color = Color.clear;
                modalOverlay.raycastTarget = true;
                Image modalBackdrop = CreateImage("Adventure Dialogue Environment", modalOverlay.transform,
                    maps[0].ExplorationArt);
                Stretch(modalBackdrop.rectTransform);
                modalBackdrop.preserveAspect = false;
                Image modalShade = CreateImage("Dialogue Atmosphere Shade", modalOverlay.transform, null);
                Stretch(modalShade.rectTransform);
                modalShade.color = new Color(0.008f, 0.025f, 0.045f, 0.22f);
                Image modalPortrait = CreateImage("Map Modal Portrait", modalOverlay.transform, null);
                modalPortrait.preserveAspect = true;
                AdventureUiBuilder.Place(modalPortrait.rectTransform, 540, 1080, 960, 1280);
                Image modalPanel = RoundedPanel("Map Modal Card", modalOverlay.transform,
                    540, 500, 980, 600, new Color(0.012f, 0.055f, 0.11f, 0.94f));
                AddCyanOutline(modalPanel, 2f);
                Image speakerPlate = RoundedPanel("Dialogue Speaker Plaque", modalPanel.transform,
                    285, 570, 490, 70, new Color(0.02f, 0.105f, 0.18f, 0.98f));
                AddCyanOutline(speakerPlate, 1.5f);
                Text modalTitle = AdventureUiBuilder.Label("MapModalTitle", speakerPlate.transform,
                    "A new encounter", 245, 35, 450, 58, 32);
                modalTitle.color = new Color(0.96f, 0.99f, 1f);
                modalTitle.GetComponent<Shadow>().enabled = false;
                Text modalBody = AdventureUiBuilder.Label("MapModalBody", modalPanel.transform,
                    string.Empty, 490, 410, 860, 230, 30);
                modalBody.color = new Color(0.96f, 0.98f, 1f);
                modalBody.GetComponent<Shadow>().enabled = false;
                Button modalContinue = RoundedButton("MapDialogueContinueButton", modalPanel.transform,
                    "CONTINUE", 490, 165, 800, 88, true);
                Button modalBattle = RoundedButton("MapBattleButton", modalPanel.transform,
                    "BEGIN BATTLE", 490, 165, 800, 88, true);
                Button modalLater = RoundedButton("MapMaybeLaterButton", modalPanel.transform,
                    "MAYBE LATER", 490, 65, 800, 72, false);
                Button modalBack = GameBackButtonBuilder.Build(modalOverlay.rectTransform, "DialogueBackButton", new Vector2(80f, 1830f));
                UnityEditor.Events.UnityEventTools.AddPersistentListener(modalBack.onClick, screen.MaybeLater);
                modalOverlay.gameObject.SetActive(false);

                Font headingFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
                Sprite ornament = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Frames/frame_legendary.png");
                CompanionCollectionView collection = HomeSceneBuilder.BuildCollection(content, headingFont, ornament,
                    out RectTransform collectionPanel);
                AdventureUiBuilder.Place(collectionPanel, 540, 960, 980, 1740);
                Text collectionReturn = collection.GetComponentsInChildren<Button>(true)
                    .First(button => button.name == "CloseCompanionsButton").GetComponentInChildren<Text>(true);
                if (collectionReturn != null) collectionReturn.text = "BACK TO THE MAP";
                Button collectionBack = GameBackButtonBuilder.Build(collectionPanel, "CollectionGameBackButton", new Vector2(70f, 1660f));
                UnityEditor.Events.UnityEventTools.AddPersistentListener(collectionBack.onClick, collection.Close);

                var serialized = new SerializedObject(screen);
                SetArray(serialized, "_maps", maps);
                SetArray(serialized, "_monsterCatalog", AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).Where(monster => monster != null).ToArray());
                Set(serialized, "_hud", hud);
                Set(serialized, "_fieldView", fieldView);
                WorldUnlockReveal unlock=WorldUnlockBuilder.Build(content);
                Set(serialized, "_worldUnlock", unlock);
                Set(serialized, "_worldSelection", worldSelection);
                SetArray(serialized, "_legacyMapObjects", legacyMapObjects);
                Set(serialized, "_collectionView", collection);
                Set(serialized, "_background", routeArt);
                Set(serialized, "_eyebrow", eyebrow);
                Set(serialized, "_regionTitle", title);
                Set(serialized, "_regionSubtitle", subtitle);
                Set(serialized, "_regionProgress", progress);
                Set(serialized, "_feedbackLabel", feedback);
                Set(serialized, "_previousRegionButton", previousRegion);
                Set(serialized, "_nextRegionButton", nextRegion);
                Set(serialized, "_homeButton", home);
                Set(serialized, "_routeScroll", routeScroll);
                Set(serialized, "_routeContent", routeContent);
                Set(serialized, "_routeLayer", routeLayer);
                Set(serialized, "_playerAvatar", playerAvatar);
                Set(serialized, "_playerPortrait", playerPortrait);
                Set(serialized, "_wandererSprite", wanderer);
                Set(serialized, "_wayfarerSprite", wayfarer);
                Set(serialized, "_nodeTemplate", nodeTemplate);
                Set(serialized, "_dotTemplate", dotTemplate);
                Set(serialized, "_modalRoot", modalOverlay.gameObject);
                Set(serialized, "_modalBackdrop", modalBackdrop);
                Set(serialized, "_modalTitle", modalTitle);
                Set(serialized, "_modalBody", modalBody);
                Set(serialized, "_modalPortrait", modalPortrait);
                Set(serialized, "_modalContinueButton", modalContinue);
                Set(serialized, "_modalBattleButton", modalBattle);
                Set(serialized, "_modalLaterButton", modalLater);
                serialized.FindProperty("_battleScenePath").stringValue = Root + "/Scenes/Battle/Battle.unity";
                serialized.FindProperty("_homeScenePath").stringValue = Root + "/Scenes/Home/Home.unity";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var layoutFields = new SerializedObject(layout);
                Set(layoutFields, "_header", header.rectTransform);
                Set(layoutFields, "_profileHud", profileHud);
                Set(layoutFields, "_brand", brand);
                Set(layoutFields, "_navigation", navigation);
                Set(layoutFields, "_journeyCaption", caption.rectTransform);
                Set(layoutFields, "_routeViewport", viewportImage.rectTransform);
                Set(layoutFields, "_homeButton", (RectTransform)home.transform);
                Set(layoutFields, "_feedbackLabel", feedback.rectTransform);
                Set(layoutFields, "_modalRoot", modalOverlay.rectTransform);
                Set(layoutFields, "_modalPanel", modalPanel.rectTransform);
                layoutFields.ApplyModifiedPropertiesWithoutUndo();

                EventSystem events = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
                if (events != null) events.firstSelectedGameObject = worldSelection.GetComponentsInChildren<Button>(true)
                    .First(button => button.name == "WorldNode_" + maps[0].Id).gameObject;
                canvas.GetComponent<PortraitFrame>().ApplyLayout();
                layout.ApplyLayout();
                screen.PreviewWorldSelection(maps[0]);
                Canvas.ForceUpdateCanvases();
                EnsureFolder(Root + "/Scenes/World Map");
                FantasyUiStyle.ApplyToScene(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                RestoreScenes(previous);
            }
        }

        private static MapNodeView CreateNodeTemplate(RectTransform parent)
        {
            RectTransform root = CreateRect("Location Template", parent);
            root.sizeDelta = Vector2.zero;
            var view = root.gameObject.AddComponent<MapNodeView>();
            Image labelPlate = RoundedPanel("Location Label Plate", root, 0, -39, 300, 44,
                new Color(0.015f, 0.05f, 0.10f, 0.86f));
            Image halo = CreateImage("Current Location Halo", root, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(halo.rectTransform, 0, 0, 136, 48);
            halo.color = new Color(0.46f, 0.96f, 1f, 0.28f);
            halo.enabled = false;

            Image hitArea = CreateImage("MapNode_Template", root, null);
            AdventureUiBuilder.Place(hitArea.rectTransform, 0, 0, 140, 110);
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;
            var button = hitArea.gameObject.AddComponent<Button>();
            Image border = CreateImage("Landing Ring", hitArea.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(border.rectTransform, 70, 55, 90, 32);
            border.color = AdventureUiBuilder.Gold;
            border.raycastTarget = false;
            Image badge = CreateImage("Location Badge", border.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(badge.rectTransform, 45, 16, 80, 23);
            badge.color = new Color(0.96f, 0.73f, 0.35f);
            Image gloss = CreateImage("Jewel Gloss", badge.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(gloss.rectTransform, 35, 17, 52, 6);
            gloss.color = new Color(1f, 1f, 1f, 0.15f);
            button.targetGraphic = badge;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
            colors.selectedColor = new Color(1.25f, 1.25f, 1.25f);
            colors.pressedColor = new Color(0.78f, 0.86f, 0.92f);
            colors.disabledColor = new Color(0.55f, 0.63f, 0.70f, 0.82f);
            colors.fadeDuration = 0.1f;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            Image statusBadge = CreateImage("Location Status Badge", root, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(statusBadge.rectTransform, 0, 45, 44, 44);
            statusBadge.raycastTarget = false;
            RectTransform emblemRect = CreateRect("Location Element Emblem", statusBadge.transform);
            AdventureUiBuilder.Place(emblemRect, 22, 22, 24, 24);
            MapElementGraphic emblem = emblemRect.gameObject.AddComponent<MapElementGraphic>();
            emblem.raycastTarget = false;
            Text glyph = AdventureUiBuilder.Label("Location Glyph", border.transform,
                string.Empty, 45, 16, 70, 24, 20);
            Text title = AdventureUiBuilder.Label("Location Title", root,
                "Camp", 0, -39, 280, 40, 22);
            Text kind = AdventureUiBuilder.Label("Location Kind", root,
                string.Empty, 0, -65, 280, 24, 17);
            Text state = AdventureUiBuilder.Label("Location State", root,
                string.Empty, 0, -65, 280, 24, 16);
            kind.enabled = state.enabled = glyph.enabled = false;
            var fields = new SerializedObject(view);
            Set(fields, "_button", button);
            Set(fields, "_badge", badge);
            Set(fields, "_halo", halo);
            Set(fields, "_labelPlate", labelPlate);
            Set(fields, "_rim", border);
            Set(fields, "_gloss", gloss);
            Set(fields, "_statusBadge", statusBadge);
            Set(fields, "_elementEmblem", emblem);
            Set(fields, "_title", title);
            Set(fields, "_kind", kind);
            Set(fields, "_state", state);
            Set(fields, "_glyph", glyph);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static RectTransform CreateBrand(RectTransform content)
        {
            RectTransform brand = CreateRect("Aevareth Map Brand", content);
            AdventureUiBuilder.Place(brand, 540, 1686, 920, 236);
            Sprite emblemArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Branding/brand_emblem.png");
            Image emblem = CreateImage("Crystal Emblem and Aevareth Wordmark", brand, emblemArt);
            AdventureUiBuilder.Place(emblem.rectTransform, 460, 118, 860, 236);
            emblem.preserveAspect = true;
            emblem.raycastTarget = false;
            return brand;
        }

        private static MapAdventureHud CreateHud(RectTransform content, WorldMapScreen owner, Sprite portrait, RawImage headerEnvironment,
            out RectTransform profile, out RectTransform navigation, out Button home)
        {
            var hud = content.gameObject.AddComponent<MapAdventureHud>();
            Image profilePanel = RoundedPanel("Journey Profile HUD", content, 540, 1860, 1040, 108,
                new Color(0.015f, 0.065f, 0.10f, 0.94f));
            profile = profilePanel.rectTransform;
            Outline profileOutline = profilePanel.gameObject.AddComponent<Outline>();
            profileOutline.effectColor = new Color(0.34f, 0.66f, 0.69f, 0.55f);
            profileOutline.effectDistance = new Vector2(1f, -1f);
            Image portraitRim = CreateImage("Profile Portrait Rim", profile, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(portraitRim.rectTransform, 65, 54, 94, 94);
            portraitRim.color = new Color(0.56f, 0.88f, 0.90f);
            Image portraitMask = CreateImage("Profile Portrait Mask", portraitRim.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(portraitMask.rectTransform, 47, 47, 86, 86);
            portraitMask.color = new Color(0.07f, 0.20f, 0.25f);
            portraitMask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Image profilePortrait = CreateImage("Profile Character Portrait", portraitMask.transform, portrait);
            AdventureUiBuilder.Place(profilePortrait.rectTransform, 43, 17, 130, 170);
            profilePortrait.preserveAspect = true;
            Text characterName = AdventureUiBuilder.Label("Map Character Name", profile,
                "Adventurer", 279, 69, 320, 43, 29);
            characterName.alignment = TextAnchor.MiddleLeft;
            Text profileCaption = AdventureUiBuilder.Label("Journey Profile Caption", profile,
                "YOUR JOURNEY", 279, 30, 320, 30, 18);
            profileCaption.alignment = TextAnchor.MiddleLeft;
            profileCaption.color = new Color(0.70f, 0.83f, 0.85f);
            Image coin = CreateImage("Journey Coin", profile, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(coin.rectTransform, 520, 62, 36, 36);
            coin.color = new Color(1f, 0.81f, 0.33f);
            Image coinInlay = CreateImage("Coin Inlay", coin.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(coinInlay.rectTransform, 18, 18, 25, 25);
            coinInlay.color = new Color(0.88f, 0.58f, 0.17f);
            Text coinCount = AdventureUiBuilder.Label("Map Coin Count", profile, "0", 636, 66, 170, 43, 30);
            Text coinCaption = AdventureUiBuilder.Label("Coin Caption", profile, "COINS", 636, 29, 170, 27, 17);
            coinCaption.color = new Color(0.70f, 0.83f, 0.85f);
            RectTransform progressIcon = CreateRect("Journey Completion Icon", profile);
            AdventureUiBuilder.Place(progressIcon, 800, 63, 34, 34);
            MapElementGraphic star = progressIcon.gameObject.AddComponent<MapElementGraphic>();
            star.Symbol = MapNodeSymbol.Star;
            star.color = new Color(0.96f, 0.88f, 0.59f);
            star.raycastTarget = false;
            Text completion = AdventureUiBuilder.Label("Map Completion Count", profile, "0/9", 920, 66, 180, 43, 30);
            Text completeCaption = AdventureUiBuilder.Label("Completion Caption", profile,
                "LOCATIONS", 920, 29, 180, 27, 17);
            completeCaption.color = new Color(0.70f, 0.83f, 0.85f);

            Image nav = RoundedPanel("Map Bottom Navigation", content, 540, 95, 1040, 150,
                new Color(0.025f, 0.105f, 0.15f, 0.98f));
            navigation = nav.rectTransform;
            Outline navOutline = nav.gameObject.AddComponent<Outline>();
            navOutline.effectColor = new Color(0.44f, 0.70f, 0.71f, 0.75f);
            navOutline.effectDistance = new Vector2(2f, -2f);
            string[] labels = { "Home", "Map", "Explore", "Monsters", "Journal" };
            string[] names = { "MapHomeButton", "MapTabButton", "MapExploreButton", "MapMonstersButton", "MapMoreButton" };
            var buttons = new Button[5];
            var tabLabels = new Text[5];
            var iconImages = new List<Image>[5];
            var selection = new Image[5];
            for (int i = 0; i < buttons.Length; i++)
            {
                float x = 104f + i * 208f;
                Image hit = CreateImage(names[i], navigation, null);
                AdventureUiBuilder.Place(hit.rectTransform, x, 75, 198, 132);
                hit.color = Color.clear;
                hit.raycastTarget = true;
                buttons[i] = hit.gameObject.AddComponent<Button>();
                selection[i] = RoundedPanel("Active Tab", hit.transform, 99, 66, 170, 124,
                    new Color(0.06f, 0.25f, 0.33f, 0.95f));
                selection[i].enabled = i == 1;
                RectTransform icon = CreateRect("Navigation Icon", hit.transform);
                AdventureUiBuilder.Place(icon, 99, 86, 0, 0);
                Color iconColor = i == 1 ? AdventureUiBuilder.Cyan : new Color(0.94f, 0.96f, 0.93f);
                iconImages[i] = CreateNavigationIcon(icon, i, iconColor);
                tabLabels[i] = AdventureUiBuilder.Label("Label", hit.transform, labels[i], 99, 29, 184, 34, 23);
                tabLabels[i].color = iconColor;
                buttons[i].targetGraphic = tabLabels[i];
                ColorBlock colors = buttons[i].colors;
                colors.highlightedColor = colors.selectedColor = new Color(1f, 0.88f, 0.63f);
                colors.pressedColor = new Color(0.48f, 0.88f, 1f);
                colors.disabledColor = new Color(0.60f, 0.68f, 0.69f);
                buttons[i].colors = colors;
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Automatic };
            }
            home = buttons[0];
            var serialized = new SerializedObject(hud);
            Set(serialized, "_owner", owner);
            Set(serialized, "_mapButton", buttons[1]);
            Set(serialized, "_exploreButton", buttons[2]);
            Set(serialized, "_monstersButton", buttons[3]);
            Set(serialized, "_moreButton", buttons[4]);
            Set(serialized, "_characterName", characterName);
            Set(serialized, "_coinCount", coinCount);
            Set(serialized, "_completion", completion);
            Set(serialized, "_profilePortrait", profilePortrait);
            Set(serialized, "_headerEnvironment", headerEnvironment);
            Set(serialized, "_mapSelection", selection[1]);
            Set(serialized, "_exploreSelection", selection[2]);
            Set(serialized, "_mapLabel", tabLabels[1]);
            Set(serialized, "_exploreLabel", tabLabels[2]);
            SetArray(serialized, "_mapIconImages", iconImages[1].ToArray());
            SetArray(serialized, "_exploreIconImages", iconImages[2].ToArray());
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        private static List<Image> CreateNavigationIcon(RectTransform parent, int kind, Color color)
        {
            var images = new List<Image>();
            if (kind == 0)
            {
                images.Add(IconPart("House Roof", parent, 0, 7, 32, 32, color, false, 45));
                images.Add(IconPart("House", parent, 0, -9, 39, 29, color));
                IconPart("Door", parent, 0, -15, 10, 19, AdventureUiBuilder.Navy);
            }
            else if (kind == 1)
            {
                images.Add(IconPart("Map Left Fold", parent, -17, 0, 15, 40, color, false, -7));
                images.Add(IconPart("Map Center Fold", parent, 0, 1, 15, 46, color, false, 7));
                images.Add(IconPart("Map Right Fold", parent, 17, 0, 15, 40, color, false, -7));
            }
            else if (kind == 2)
            {
                images.Add(IconPart("Compass Rim", parent, 0, 0, 49, 49, color, true));
                IconPart("Compass Glass", parent, 0, 0, 41, 41, AdventureUiBuilder.Navy, true);
                images.Add(IconPart("Compass Needle", parent, 0, 0, 14, 32, color, false, -30));
            }
            else if (kind == 3)
            {
                images.Add(IconPart("Paw", parent, 0, -9, 34, 28, color, true));
                for (int i = 0; i < 4; i++)
                    images.Add(IconPart("Paw Toe " + i, parent, -23 + 15 * i,
                        i == 0 || i == 3 ? 12 : 21, 13, 17, color, true));
            }
            else
                for (int i = 0; i < 3; i++) images.Add(IconPart("More Dot " + i,
                    parent, -20 + 20 * i, 0, 11, 11, color, true));
            return images;
        }

        private static Image IconPart(string name, Transform parent, float x, float y, float width,
            float height, Color color, bool circle = false, float rotation = 0f)
        {
            Image part = CreateImage(name, parent, circle ? AdventureUiBuilder.Circle : null);
            AdventureUiBuilder.Place(part.rectTransform, x, y, width, height);
            part.rectTransform.localRotation = Quaternion.Euler(0, 0, rotation);
            part.color = color;
            return part;
        }

        private static Image RoundedPanel(string name, Transform parent, float x, float y, float width,
            float height, Color color)
        {
            Image panel = CreateImage(name, parent,
                AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));
            FantasyUiStyle.Panel(panel,12f);
            panel.color = Color.white;
            AdventureUiBuilder.Place(panel.rectTransform, x, y, width, height);
            return panel;
        }

        private static Button RoundedButton(string name, Transform parent, string text, float x, float y,
            float width, float height, bool primary)
        {
            Image face = RoundedPanel(name, parent, x, y, width, height,
                primary ? new Color(0.025f, 0.16f, 0.25f, 0.97f) : new Color(0.025f, 0.09f, 0.15f, 0.95f));
            AddCyanOutline(face, primary ? 2f : 1f);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            ColorBlock colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(0.65f, 0.94f, 1f);
            colors.pressedColor = new Color(0.28f, 0.70f, 1f);
            colors.disabledColor = new Color(0.55f, 0.62f, 0.64f, 0.72f);
            button.colors = colors;
            Text label = AdventureUiBuilder.Label("Label", face.transform, text,
                width * 0.5f, height * 0.5f, width - 24, height - 12, 29);
            label.color = new Color(0.95f, 0.98f, 1f);
            label.GetComponent<Shadow>().enabled = false;
            return button;
        }

        private static void AddCyanOutline(Image image, float thickness)
        {
            Outline outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.22f, 0.76f, 1f, 0.82f);
            outline.effectDistance = new Vector2(thickness, -thickness);
            outline.useGraphicAlpha = false;
        }

        private static void CreateMapAtmosphere(RectTransform content)
        {
            RectTransform effects = CreateRect("Map Ambient Motes", content);
            Stretch(effects);
            var motes = new Image[24];
            for (int i = 0; i < motes.Length; i++)
            {
                Image mote = CreateImage("Map Mote " + (i + 1), effects, null);
                mote.color = i % 3 == 0 ? new Color(0.35f, 0.87f, 1f, 0.20f)
                    : new Color(1f, 0.83f, 0.49f, 0.20f);
                float size = 4f + i % 4;
                AdventureUiBuilder.Place(mote.rectTransform, 80f + i * 197f % 920f,
                    180f + i * 337f % 1560f, size, size);
                mote.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                motes[i] = mote;
            }
            var fields = new SerializedObject(effects.gameObject.AddComponent<SelectionAtmosphere>());
            SetArray(fields, "_motes", motes);
            fields.FindProperty("_rings").arraySize = 0;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(SerializedObject target, string name, UnityEngine.Object value)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null) throw new InvalidOperationException("Map scene field missing: " + name);
            property.objectReferenceValue = value;
        }

        private static void SetArray<T>(SerializedObject target, string name, T[] values) where T : UnityEngine.Object
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null) throw new InvalidOperationException("Map scene array missing: " + name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
