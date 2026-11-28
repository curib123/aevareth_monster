using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static Aevareth.Editor.BattleHudArtworkAuthoring;

namespace Aevareth.Editor
{
    public static partial class CommerceShellBuilder
    {
        public const string HomeDrawIconPath = Root + "/Art/UI/Commerce/Items/home-draw.png";
        public const string HomeDrawButtonName = "Home Draw Button";

        /// <summary>Explicit migration only. Existing screens, gameplay catalogs and player saves are not rebuilt.</summary>
        [MenuItem("Tools/Aevareth/Commerce/Author Home Draw Modal")]
        public static void AuthorHomeDrawModal()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var theme = CommerceUiTheme.Load();
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(HomeDrawIconPath);
            if (theme == null || theme.Paper == null || theme.Heading == null || theme.Body == null || icon == null)
                throw new InvalidOperationException("The Victory theme and imported Home Draw icon are required.");

            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = prefab.GetComponentInChildren<WayfarerDrawView>(true);
                if (view == null) throw new InvalidOperationException("The existing authored Draw Hub is required.");
                if (UpgradeDrawModal(view, theme, icon) && PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath) == null)
                    throw new InvalidOperationException("The Home Draw presentation could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string name in new[] { "Home/Home", "World Map/World Map" })
                {
                    var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + name + ".unity", OpenSceneMode.Single);
                    var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
                    var view = host.GetComponentInChildren<WayfarerDrawView>(true);
                    if (view == null || !view.UsesHomeModal)
                        throw new InvalidOperationException("The scene must inherit the migrated Commerce prefab: " + name);
                    var fields = new SerializedObject(host);
                    Set(fields, "_drawHub", view);
                    var backdrop = view.transform.parent.parent.Find("Home Draw Backdrop");
                    if (backdrop == null) throw new InvalidOperationException("The full-screen Draw backdrop is missing.");
                    Set(fields, "_homeDrawBackdrop", backdrop.gameObject);
                    if (name == "Home/Home")
                    {
                        var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                        Set(fields, "_homeDrawButton", AuthorHomeDrawButton(hub, icon));
                    }
                    else Set(fields, "_homeDrawButton", null);
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException("The Home Draw bindings could not be saved in " + name);
                }
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("HOME_DRAW authored the Home icon and one Victory-style Draw card; Shop entries removed.");
        }

        internal static bool UpgradeDrawModal(WayfarerDrawView view, CommerceUiTheme theme, Sprite icon)
        {
            var fields = new SerializedObject(view);
            if (fields.FindProperty("_usesHomeModal").boolValue) return false;
            var catalog = CommerceCatalog.Load();
            var ticket = catalog?.FindItem(WayfarerDrawCatalog.DrawTicketId)?.Icon;
            var berry = catalog?.FindItem(ItemIds.GrowthBerry)?.Icon;
            var feast = catalog?.FindItem(ItemIds.AstralFeast)?.Icon;
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/leafkit.asset")?.GetFrontForLevel(1);
            if (ticket == null || berry == null || feast == null || monster == null || theme.Coin == null || theme.Crystal == null)
                throw new InvalidOperationException("The existing Draw reward and currency artwork is incomplete.");

            var entry = fields.FindProperty("_shopEntry").objectReferenceValue as Button;
            var oldResult = fields.FindProperty("_result").objectReferenceValue as GameObject;
            if (oldResult != null && !oldResult.transform.IsChildOf(view.transform)) Object.DestroyImmediate(oldResult);
            if (entry != null) Object.DestroyImmediate(entry.gameObject);
            for (int i = view.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(view.transform.GetChild(i).gameObject);
            fields.Update();
            Set(fields, "_shopEntry", null);
            view.name = "Home Draw Modal";
            CommerceUi.Region((RectTransform)view.transform, 0f, 0f, 1f, 1f);
            var dim = view.GetComponent<Image>() ?? view.gameObject.AddComponent<Image>();
            dim.sprite = null; dim.type = Image.Type.Simple; dim.color = Color.clear; dim.raycastTarget = true;
            var backdrop = CommerceUi.Rect("Home Draw Backdrop", view.transform.parent.parent);
            backdrop.SetSiblingIndex(view.transform.parent.GetSiblingIndex());
            var shade = backdrop.gameObject.AddComponent<Image>();
            shade.color = new Color(.01f, .025f, .035f, .62f); shade.raycastTarget = true;
            backdrop.gameObject.SetActive(false);

            var envelope = CommerceUi.Rect("Home Draw Card Envelope", view.transform, .055f, .035f, .945f, .965f);
            var card = CommerceUi.Rect("Home Draw Card", envelope);
            var fit = card.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = .66f;
            var paper = card.gameObject.AddComponent<Image>(); paper.sprite = theme.Paper; paper.color = Color.white;
            ResultOutline(card, CommerceUi.Gold);
            DrawText("Home Draw Title", card, "DRAW", theme, .14f, .905f, .86f, .975f, 54, true).color = new Color(.55f, .36f, .07f);
            ResultRule("Home Draw Title Rule", card, .20f, .895f, .80f, CommerceUi.Gold, 2f);
            var close = CommerceUi.CloseButton("Close Draw Modal", card, theme, .86f, .905f, .98f, .985f, null);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one;
            closeRect.anchoredPosition = new Vector2(-16f, -16f);
            Set(fields, "_back", close);

            var selection = CommerceUi.Rect("Draw Selection", card);
            Set(fields, "_selection", selection.gameObject);
            string[] names = { "Item Draws", "Monster Draws", "Mixed Draws", "Free Daily Spin", "Weekly Special Draw" };
            string[] captions = { "Items", "Monsters", "Mixed", "Daily", "Weekly" };
            Sprite[] icons = { berry, monster, icon, theme.Coin, feast };
            var modes = fields.FindProperty("_modes"); var indicators = fields.FindProperty("_modeIndicators");
            modes.arraySize = indicators.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                float left = .055f + i * .178f;
                var button = DrawIconButton("Draw Mode " + names[i], selection, icons[i], left, .765f, left + .17f, .885f);
                CommerceUi.Region(((Image)button.targetGraphic).rectTransform, .17f, .25f, .83f, .97f);
                DrawText("Draw Mode Caption", button.transform, captions[i], theme, 0f, .01f, 1f, .26f, 25);
                var line = ResultRule("Selected Draw Mode", button.transform, .10f, 0f, .90f, CommerceUi.Gold, 4f);
                line.gameObject.SetActive(i == 0);
                modes.GetArrayElementAtIndex(i).objectReferenceValue = button;
                indicators.GetArrayElementAtIndex(i).objectReferenceValue = line.gameObject;
            }
            Set(fields, "_modeLabel", DrawText("Draw Mode Name", selection, "Items", theme, .08f, .665f, .70f, .735f, 38, true));
            Set(fields, "_details", DrawAction("Draw Details", selection, "Odds", theme, .72f, .645f, .925f, .755f, 28));
            BuildDrawPreviews(selection, fields, theme);

            var payment = CommerceUi.Rect("Draw Payment Choices", selection, .22f, .205f, .78f, .35f);
            Set(fields, "_paymentControls", payment.gameObject);
            var ticketButton = DrawIconButton("Use Draw Tickets", payment, ticket, 0f, 0f, .47f, .82f);
            var crystalButton = DrawIconButton("Use Draw Crystals", payment, theme.Crystal, .53f, 0f, 1f, .82f);
            foreach (var button in new[] { ticketButton, crystalButton })
                CommerceUi.Region(((Image)button.targetGraphic).rectTransform, .10f, .13f, .50f, .94f);
            Set(fields, "_useTicket", ticketButton); Set(fields, "_useCrystals", crystalButton);
            Set(fields, "_tickets", DrawText("Draw Ticket Cost", ticketButton.transform, "1", theme, .52f, .05f, .95f, .95f, 34));
            Set(fields, "_crystals", DrawText("Draw Crystal Cost", crystalButton.transform, "8", theme, .52f, .05f, .95f, .95f, 34));
            Set(fields, "_ticketSelected", ResultRule("Selected Draw Payment", ticketButton.transform, .07f, 0f, .93f, CommerceUi.Gold, 4f).gameObject);
            Set(fields, "_crystalSelected", ResultRule("Selected Draw Payment", crystalButton.transform, .07f, 0f, .93f, CommerceUi.Gold, 4f).gameObject);
            DrawText("Draw Owned Label", payment, "Owned", theme, .09f, .84f, .43f, 1f, 25);
            Set(fields, "_balanceIcon", CommerceUi.Art("Draw Balance Icon", payment, ticket, .45f, .84f, .58f, 1f));
            Set(fields, "_balanceLabel", DrawText("Draw Balance", payment, "0", theme, .60f, .84f, .95f, 1f, 29));
            Set(fields, "_status", DrawText("Draw Status", selection, string.Empty, theme, .075f, .135f, .925f, .195f, 27));
            var draw = DrawAction("Confirm Draw", selection, "Draw", theme, .20f, .015f, .80f, .125f, 44);
            var drawLabel = draw.GetComponentInChildren<Text>(true);
            var contents = CommerceUi.Rect("Draw Action Contents", draw.transform, .04f, .06f, .96f, .94f);
            var layout = contents.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter; layout.spacing = 10f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var costIcon = CommerceUi.Art("Draw Cost Icon", contents, ticket, 0f, 0f, 1f, 1f);
            var iconSize = costIcon.gameObject.AddComponent<LayoutElement>(); iconSize.preferredWidth = iconSize.preferredHeight = 64f;
            var costLabel = DrawText("Draw Cost", contents, "1", theme, 0f, 0f, 1f, 1f, 36);
            var costSize = costLabel.gameObject.AddComponent<LayoutElement>(); costSize.preferredWidth = 54f; costSize.preferredHeight = 66f;
            drawLabel.transform.SetParent(contents, false);
            var labelSize = drawLabel.gameObject.AddComponent<LayoutElement>(); labelSize.preferredWidth = 180f; labelSize.preferredHeight = 66f;
            Set(fields, "_draw", draw); Set(fields, "_drawLabel", drawLabel);
            Set(fields, "_costIcon", costIcon); Set(fields, "_costLabel", costLabel);
            BuildDrawDetails(card, fields, theme);
            BuildHomeDrawResult(card, fields, theme, icon);
            fields.FindProperty("_usesHomeModal").boolValue = true;
            fields.ApplyModifiedPropertiesWithoutUndo();
            ArrangeDrawPreviewAmounts(view);
            view.gameObject.SetActive(false);
            return true;
        }

        private static void BuildDrawPreviews(Transform selection, SerializedObject fields, CommerceUiTheme theme)
        {
            string[] names = { "_previewIcons", "_previewQuantities", "_previewLabels", "_previewBonusIcons", "_previewBonusQuantities" };
            foreach (string name in names) fields.FindProperty(name).arraySize = 6;
            var previews = CommerceUi.Rect("Draw Reward Previews", selection, .07f, .365f, .93f, .635f);
            for (int i = 0; i < 6; i++)
            {
                float left = (i % 3) / 3f, bottom = i < 3 ? .51f : 0f;
                var row = CommerceUi.Rect("Draw Preview " + (i + 1), previews, left, bottom, left + .323f, bottom + .49f);
                fields.FindProperty("_previewIcons").GetArrayElementAtIndex(i).objectReferenceValue = CommerceUi.Art("Draw Preview Icon", row, null, .20f, .34f, .80f, .98f);
                fields.FindProperty("_previewQuantities").GetArrayElementAtIndex(i).objectReferenceValue = DrawText("Draw Preview Quantity", row, string.Empty, theme, .53f, .28f, .96f, .48f, 27);
                fields.FindProperty("_previewLabels").GetArrayElementAtIndex(i).objectReferenceValue = DrawText("Draw Preview Name", row, string.Empty, theme, .02f, 0f, .98f, .28f, 25);
                fields.FindProperty("_previewBonusIcons").GetArrayElementAtIndex(i).objectReferenceValue = CommerceUi.Art("Draw Preview Bonus Icon", row, theme.Coin, .02f, .29f, .18f, .47f);
                fields.FindProperty("_previewBonusQuantities").GetArrayElementAtIndex(i).objectReferenceValue = DrawText("Draw Preview Bonus Quantity", row, string.Empty, theme, .19f, .28f, .53f, .48f, 25);
            }
        }

        private static void BuildDrawDetails(Transform card, SerializedObject fields, CommerceUiTheme theme)
        {
            var panel = CommerceUi.Rect("Draw Details Panel", card);
            Set(fields, "_detailsPanel", panel.gameObject);
            DrawText("Draw Odds Heading", panel, "Reward odds", theme, .10f, .79f, .90f, .875f, 40, true);
            CommerceUi.Scroll("Draw Odds Scroll", panel, .08f, .20f, .92f, .78f, out var content);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false; layout.spacing = 22f;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var odds = DrawText("Draw Odds", content, string.Empty, theme, 0f, 0f, 1f, 1f, 29);
            var minimum = DrawText("Draw Minimum Reward", content, string.Empty, theme, 0f, 0f, 1f, 1f, 27);
            foreach (var text in new[] { odds, minimum })
            { text.alignment = TextAnchor.UpperLeft; text.resizeTextForBestFit = false; text.verticalOverflow = VerticalWrapMode.Overflow; }
            Set(fields, "_odds", odds); Set(fields, "_minimumReward", minimum);
            Set(fields, "_detailsBack", DrawAction("Draw Details Back", panel, "Back", theme, .20f, .015f, .80f, .125f, 40));
            panel.gameObject.SetActive(false);
        }

        private static void BuildHomeDrawResult(Transform card, SerializedObject fields, CommerceUiTheme theme, Sprite icon)
        {
            var state = CommerceUi.Rect("Draw Result Overlay", card);
            Set(fields, "_result", state.gameObject);
            var glow = CommerceUi.Art("Draw Reveal Glow", state, theme.Circle, .18f, .32f, .82f, .80f);
            glow.color = Color.clear; glow.enabled = false; Set(fields, "_revealGlow", glow);
            var waiting = CommerceUi.Rect("Sealed Draw Reward", state, .10f, .28f, .90f, .83f);
            var seal = CommerceUi.Rect("Draw Reward Seal", waiting, .18f, .10f, .82f, .90f);
            CommerceUi.Art("Draw Seal Crest", seal, icon, 0f, 0f, 1f, 1f);
            Set(fields, "_sealedReward", waiting.gameObject); Set(fields, "_sealMotion", seal);
            var revealed = CommerceUi.Rect("Revealed Draw Reward", state, .08f, .24f, .92f, .85f);
            Set(fields, "_revealedReward", revealed.gameObject);
            Set(fields, "_rewardFade", revealed.gameObject.AddComponent<CanvasGroup>());
            Set(fields, "_rewardArt", CommerceUi.Art("Draw Reward Artwork", revealed, null, .10f, .30f, .90f, 1f));
            Set(fields, "_rewardText", DrawText("Draw Reward Text", revealed, string.Empty, theme, .02f, 0f, .98f, .29f, 35, true));
            Set(fields, "_skip", DrawAction("Skip Draw Reveal", state, "Skip", theme, .20f, .015f, .80f, .125f, 40));
            Set(fields, "_done", DrawAction("Close Draw Result", state, "Continue", theme, .20f, .015f, .80f, .125f, 40));
            state.gameObject.SetActive(false);
        }

        private static Button AuthorHomeDrawButton(HomeHubScreen hub, Sprite icon)
        {
            var fields = new SerializedObject(hub);
            var parent = fields.FindProperty("_hub").objectReferenceValue as RectTransform;
            if (parent == null) throw new InvalidOperationException("The Home content root is missing.");
            var existing = parent.Find(HomeDrawButtonName);
            var button = existing != null ? existing.GetComponent<Button>() : null;
            if (existing != null && button == null) throw new InvalidOperationException("The existing Home Draw object is not a button.");
            if (button == null)
            {
                button = DrawIconButton(HomeDrawButtonName, parent, icon, 0f, 0f, 1f, 1f);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, HomeQuickActionStackAuthoring.StackBand.y);
                rect.pivot = new Vector2(0f, 1f); rect.sizeDelta = HomeQuickActionStackAuthoring.ButtonSize;
                rect.anchoredPosition = new Vector2(HomeQuickActionStackAuthoring.RightMargin, 0f);
            }
            var chrome = fields.FindProperty("_chrome");
            if (!Enumerable.Range(0, chrome.arraySize).Any(i => chrome.GetArrayElementAtIndex(i).objectReferenceValue == button))
            {
                int index = chrome.arraySize; chrome.arraySize++;
                chrome.GetArrayElementAtIndex(index).objectReferenceValue = button;
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
            return button;
        }

        /// <summary>
        /// Explicit, additive polish of the saved Draw card: an ink Draw action, a light Odds outline inside its full
        /// touch target, readable captions and percentages, press feedback, short card transitions, and the elemental
        /// reveal effect with a companion element badge. Existing objects and bindings are kept; reruns keep Inspector
        /// tuning. Batch entry: -executeMethod Aevareth.Editor.CommerceShellBuilder.AuthorPremiumDrawPresentation
        /// </summary>
        [MenuItem("Tools/Aevareth/Commerce/Author Premium Draw Presentation")]
        public static void AuthorPremiumDrawPresentation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = prefab.GetComponentInChildren<WayfarerDrawView>(true);
                if (view == null || !view.UsesHomeModal) throw new InvalidOperationException("Apply the Home Draw migration first.");
                bool changed = RestyleDraw(view, CommerceUiTheme.Load());
                changed |= ArrangeDrawPreviewAmounts(view);
                if (!changed)
                {
                    Debug.Log("DRAW_PRESENTATION is already authored; tune it in the Inspector.");
                    return;
                }
                if (PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath) == null)
                    throw new InvalidOperationException("The Draw presentation could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssets();
            Debug.Log("DRAW_PRESENTATION authored the premium Draw card.");
        }

        private static bool ArrangeDrawPreviewAmounts(WayfarerDrawView view)
        {
            var fields = new SerializedObject(view);
            var icons = fields.FindProperty("_previewIcons");
            RectTransform Part(string field, int index) =>
                ((Graphic)fields.FindProperty(field).GetArrayElementAtIndex(index).objectReferenceValue).rectTransform;
            bool changed = false;
            for (int i = 0; i < icons.arraySize; i++)
            {
                var art = Part("_previewIcons", i);
                var quantity = Part("_previewQuantities", i);
                if (quantity.parent != art.parent) continue;
                var bonus = Part("_previewBonusIcons", i);
                var bonusQuantity = Part("_previewBonusQuantities", i);
                var amounts = Row("Draw Preview Amounts", art.parent, .02f, .25f, .98f, .49f, TextAnchor.MiddleCenter);
                CommerceUi.Region(art, .15f, .51f, .85f, .99f);
                CommerceUi.Region(Part("_previewLabels", i), .02f, 0f, .98f, .24f);
                quantity.SetParent(amounts, false);
                bonus.SetParent(amounts, false);
                bonusQuantity.SetParent(amounts, false);
                var coinSize = bonus.gameObject.AddComponent<LayoutElement>();
                coinSize.preferredWidth = coinSize.preferredHeight = 26f;
                changed = true;
            }
            return changed;
        }

        internal static bool RestyleDraw(WayfarerDrawView view, CommerceUiTheme theme)
        {
            var fields = new SerializedObject(view);
            if (fields.FindProperty("_revealEffects").objectReferenceValue != null) return false;
            var card = view.transform.Find("Home Draw Card Envelope/Home Draw Card") as RectTransform;
            if (theme == null || theme.Heading == null || theme.Body == null || card == null)
                throw new InvalidOperationException("The Victory theme or saved Draw card is missing.");
            T Bound<T>(string name) where T : Object
            {
                var value = fields.FindProperty(name).objectReferenceValue as T;
                if (value == null) throw new InvalidOperationException("The Draw view's " + name + " is not bound.");
                return value;
            }
            var ink = CommerceUi.Ink;
            Entrance(card.parent.gameObject);
            Entrance(Bound<GameObject>("_result"), .98f);
            Entrance(Bound<GameObject>("_detailsPanel"), .98f);

            // Modes: captions readable at a glance; the gold underline already marks the choice.
            var modes = fields.FindProperty("_modes");
            for (int i = 0; i < modes.arraySize; i++)
            {
                var mode = (Button)modes.GetArrayElementAtIndex(i).objectReferenceValue;
                var caption = mode.transform.Find("Draw Mode Caption")?.GetComponent<Text>();
                if (caption != null) Body(caption, theme, 26, Fade(ink, .8f));
                Feedback(mode);
            }
            ResultText(Bound<Text>("_modeLabel"), theme.Heading, 40, TextAnchor.MiddleCenter);

            // Odds: a light outline inside the unchanged touch target; focus fills it with a soft gold wash.
            var odds = Bound<Button>("_details");
            odds.image.color = Color.clear;
            var pill = CommerceUi.Rect("Odds Pill", odds.transform, .08f, .24f, .92f, .76f);
            var wash = pill.gameObject.AddComponent<Image>(); wash.raycastTarget = false;
            pill.SetAsFirstSibling();
            foreach (string edge in new[] { "Top", "Bottom", "Left", "Right" })
                odds.transform.Find("Result " + edge + " Edge")?.SetParent(pill, false);
            var oddsLabel = odds.transform.Find("Label");
            if (oddsLabel != null) { oddsLabel.SetParent(pill, false); ResultText(oddsLabel.GetComponent<Text>(), theme.Heading, 30, TextAnchor.MiddleCenter); }
            odds.targetGraphic = wash;
            var oddsColors = ColorBlock.defaultColorBlock;
            oddsColors.normalColor = oddsColors.disabledColor = new Color(1f, 1f, 1f, 0f);
            oddsColors.highlightedColor = oddsColors.selectedColor = Fade(CommerceUi.Gold, .18f);
            oddsColors.pressedColor = Fade(CommerceUi.Gold, .32f);
            odds.colors = oddsColors;
            Feedback(odds, "ui_click");

            // Rewards preview: a quantity badge and the chance under each reward.
            foreach (string array in new[] { "_previewQuantities", "_previewLabels" })
            {
                var texts = fields.FindProperty(array);
                for (int i = 0; i < texts.arraySize; i++)
                {
                    var text = (Text)texts.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (text == null) continue;
                    bool chance = array == "_previewLabels";
                    ResultText(text, theme.Heading, chance ? 28 : 26, chance ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
                    text.color = chance ? CommerceUi.Title : Fade(ink, .85f);
                }
            }
            Feedback(Bound<Button>("_useTicket"), "ui_click");
            Feedback(Bound<Button>("_useCrystals"), "ui_click");
            Body(Bound<Text>("_status"), theme, 27, Fade(ink, .85f));

            // Draw is the screen's one commit action.
            var draw = Bound<Button>("_draw");
            CommitSurface(draw);
            foreach (var text in draw.GetComponentsInChildren<Text>(true)) text.color = CommerceUi.Paper;

            // Reveal: elemental rings and motes behind the seal and reward, and a companion element badge.
            var result = Bound<GameObject>("_result").transform;
            var effectsRect = CommerceUi.Rect("Draw Reveal Effects", result, .02f, .34f, .98f, .94f);
            effectsRect.SetSiblingIndex(1);
            var effects = effectsRect.gameObject.AddComponent<ProgressionCelebrationGraphic>();
            effects.raycastTarget = false;
            effectsRect.gameObject.SetActive(false);
            var badge = CommerceUi.Art("Draw Reward Element", Bound<GameObject>("_revealedReward").transform, null, .04f, .84f, .17f, .99f);
            badge.gameObject.SetActive(false);
            ResultText(Bound<Text>("_rewardText"), theme.Heading, 40, TextAnchor.MiddleCenter);
            Feedback(Bound<Button>("_skip"), "ui_click");
            Feedback(Bound<Button>("_done"), "ui_click");
            Feedback(Bound<Button>("_detailsBack"), "ui_cancel");
            Feedback(Bound<Button>("_back"));

            fields.FindProperty("_revealEffects").objectReferenceValue = effects;
            fields.FindProperty("_rewardElement").objectReferenceValue = badge;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static Button DrawIconButton(string name, Transform parent, Sprite sprite, float left, float bottom, float right, float top)
        {
            var rect = CommerceUi.Rect(name, parent, left, bottom, right, top);
            var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            var art = CommerceUi.Art("Draw Action Icon", rect, sprite, .10f, .10f, .90f, .90f);
            art.raycastTarget = true; button.targetGraphic = art;
            var colors = ColorBlock.defaultColorBlock; colors.pressedColor = new Color(.80f, .82f, .76f);
            colors.disabledColor = new Color(.65f, .65f, .65f, .6f); button.colors = colors;
            return button;
        }

        private static Text DrawText(string name, Transform parent, string value, CommerceUiTheme theme,
            float left, float bottom, float right, float top, int size, bool heading = false)
        {
            var text = CommerceUi.Text(name, parent, value, theme, left, bottom, right, top, size, heading);
            ResultText(text, heading ? theme.Heading : theme.Body, size, TextAnchor.MiddleCenter);
            if (!heading) text.fontStyle = FontStyle.Normal;
            return text;
        }

        private static Button DrawAction(string name, Transform parent, string caption, CommerceUiTheme theme,
            float left, float bottom, float right, float top, int size)
        {
            var button = CommerceUi.Button(name, parent, caption, theme, left, bottom, right, top, null, false, size);
            button.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
            button.image.sprite = theme.Paper; button.image.type = Image.Type.Simple;
            ResultOutline(button.transform, CommerceUi.Gold);
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = colors.selectedColor = new Color(.96f, .92f, .83f); button.colors = colors;
            ResultText(button.GetComponentInChildren<Text>(true), theme.Heading, size, TextAnchor.MiddleCenter);
            return button;
        }
    }
}
