using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring of the daily/weekly rewards: the reward table asset, a "Rewards" tile on Home that mirrors the
    /// Sleep tile, and the rewards panel in the existing gilded parchment style. Idempotent; never runs on import or Play Mode entry.
    /// </summary>
    public static class PeriodicRewardsAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string HomeScenePath = Root + "/Scenes/Home/Home.unity";
        public const string TablePath = Root + "/Resources/" + PeriodicRewardTable.ResourcePath + ".asset";
        private static readonly Vector2 TileSize = new Vector2(220f, 236f), TilePosition = new Vector2(132f, 0f);

        [MenuItem("Tools/Aevareth/Rewards/Author Daily and Weekly Rewards")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            AuthorTable();
            AuthorHome();
            AssetDatabase.SaveAssets();
            Debug.Log("Authored the daily and weekly rewards.");
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.PeriodicRewardsAuthoring.AuthorBatch</summary>
        public static void AuthorBatch() => Author();

        public static void AuthorTable()
        {
            if (AssetDatabase.LoadAssetAtPath<PeriodicRewardTable>(TablePath) != null) return;
            var defaults = PeriodicRewardTable.CreateDefaults();
            if (!defaults.IsValid) throw new InvalidOperationException("The default reward table is invalid.");
            AssetDatabase.CreateAsset(defaults, TablePath);
        }

        private static GameObject NewUi(string name, Transform parent, params Type[] components)
        {
            var go = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray());
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return go;
        }

        public static void AuthorHome()
        {
            var scene = SceneManager.GetSceneByPath(HomeScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Additive);
            try
            {
                var canvasObject = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Home Canvas");
                if (canvasObject == null) throw new InvalidOperationException("The Home scene has no Home Canvas.");
                if (canvasObject.GetComponentInChildren<PeriodicRewardsView>(true) != null) return;
                var theme = CommerceUiTheme.Load();
                var home = canvasObject.GetComponent<HomeScreen>();
                var hubScreen = canvasObject.GetComponent<HomeHubScreen>();
                var hub = canvasObject.transform.Find("Hub Safe Area/Home Hub") as RectTransform;
                if (theme == null || home == null || hubScreen == null || hub == null) throw new InvalidOperationException("The Home scene is incomplete.");
                var rewardsIcon = AssetDatabase.LoadAssetAtPath<Sprite>(HomeIconOnlyControlsAuthoring.RewardsIconPath);
                if (rewardsIcon == null) throw new InvalidOperationException("The imported Home Rewards icon is required.");

                // ---- the tile on Home, mirroring the Sleep tile
                var tile = NewUi("Home Rewards Button", hub, typeof(CanvasRenderer), typeof(Image), typeof(Button));
                var tileRect = (RectTransform)tile.transform;
                tileRect.anchorMin = tileRect.anchorMax = new Vector2(0f, .70f);
                tileRect.pivot = new Vector2(.5f, .5f);
                tileRect.sizeDelta = TileSize; tileRect.anchoredPosition = TilePosition;
                var plate = tile.GetComponent<Image>();
                GildedArtBuilder.StyleSurface(plate); plate.raycastTarget = true;
                var launcher = tile.GetComponent<Button>();
                launcher.targetGraphic = plate; launcher.transition = Selectable.Transition.ColorTint;
                var colors = launcher.colors;
                colors.highlightedColor = colors.selectedColor = new Color(1f, .93f, .78f); colors.pressedColor = new Color(.82f, .75f, .6f);
                launcher.colors = colors;
                CommerceUi.Art("Rewards Icon", tile.transform, rewardsIcon, .16f, .34f, .84f, .94f);
                CommerceUi.Text("Rewards Label", tile.transform, "Rewards", theme, .06f, .06f, .94f, .30f, 40, true);
                var badge = CommerceUi.Art("Rewards Badge", tile.transform, theme.Circle, .68f, .70f, .98f, 1.0f);
                badge.color = new Color(.86f, .62f, .16f);
                CommerceUi.Text("Badge Mark", badge.transform, "!", theme, 0f, 0f, 1f, 1f, 34, true);
                badge.gameObject.SetActive(false);

                // ---- the panel
                var host = NewUi("Home Rewards", canvasObject.transform, typeof(PeriodicRewardsView));
                var hostRect = (RectTransform)host.transform;
                hostRect.anchorMin = Vector2.zero; hostRect.anchorMax = Vector2.one; hostRect.offsetMin = hostRect.offsetMax = Vector2.zero;
                var overlay = CommerceUi.Rect("Rewards Overlay", hostRect, 0, 0, 1, 1);
                var dim = overlay.gameObject.AddComponent<Image>();
                dim.color = new Color(.36f, .27f, .14f, .55f); dim.raycastTarget = true;   // a warm veil, never a black screen
                var panel = CommerceUi.Surface("Rewards Panel", overlay, theme, .05f, .11f, .95f, .89f);
                var p = panel.transform;
                CommerceUi.Text("Rewards Title", p, "Daily Rewards", theme, .08f, .915f, .80f, .985f, 54, true);
                var close = CommerceUi.CloseButton("Close Rewards", p, theme, .86f, .915f, .985f, .985f, null);
                var run = CommerceUi.Text("Run Label", p, "Day 1 of 7", theme, .06f, .862f, .94f, .912f, 34);

                var tiles = new PeriodicRewardsView.DayTile[PeriodicRewardTable.DailyCycleLength];
                var tileObjects = new Image[tiles.Length][];
                for (int i = 0; i < tiles.Length; i++)
                {
                    int row = i < 4 ? 0 : 1, columns = row == 0 ? 4 : 3, column = row == 0 ? i : i - 4;
                    float gap = .02f, width = (.90f - gap * (columns - 1)) / columns, x = .05f + column * (width + gap);
                    float bottom = row == 0 ? .640f : .410f, top = bottom + .215f;
                    var day = CommerceUi.Surface("Day " + (i + 1), p, theme, x, bottom, x + width, top);
                    var label = CommerceUi.Text("Day Label", day.transform, "Day " + (i + 1), theme, .05f, .76f, .95f, .97f, 28, true);
                    var icon = CommerceUi.Art("Reward Icon", day.transform, null, .18f, .34f, .82f, .76f);
                    var amount = CommerceUi.Text("Reward Amount", day.transform, string.Empty, theme, .04f, .04f, .96f, .33f, 24);
                    var highlight = CommerceUi.Art("Today Highlight", day.transform, theme.Border, 0f, 0f, 1f, 1f);
                    highlight.preserveAspect = false; highlight.type = Image.Type.Sliced; highlight.fillCenter = false;
                    highlight.pixelsPerUnitMultiplier = 3f; highlight.color = new Color(1f, .78f, .22f);
                    highlight.gameObject.SetActive(false);
                    var claimed = CommerceUi.Rect("Collected Plate", day.transform, 0f, 0f, 1f, 1f);
                    var veil = claimed.gameObject.AddComponent<Image>();
                    veil.color = new Color(.955f, .921f, .83f, .80f); veil.raycastTarget = false;
                    CommerceUi.Text("Collected Label", claimed, "Collected", theme, .05f, .36f, .95f, .64f, 28, true);
                    claimed.gameObject.SetActive(false);
                    tiles[i] = new PeriodicRewardsView.DayTile { Label = label, Amount = amount, Icon = icon, Highlight = highlight, Plate = day, ClaimedPlate = claimed.gameObject };
                }

                var claimDaily = CommerceUi.Button("Claim Daily Reward", p, "Claim", theme, .14f, .320f, .86f, .395f, null, true, 36);
                var status = CommerceUi.Text("Daily Status", p, string.Empty, theme, .06f, .275f, .94f, .315f, 28);
                var result = CommerceUi.Text("Claim Result", p, string.Empty, theme, .06f, .235f, .94f, .272f, 26);
                var divider = CommerceUi.Rect("Divider", p, .06f, .226f, .94f, .230f).gameObject.AddComponent<Image>();
                divider.color = CommerceUi.Gold; divider.raycastTarget = false;
                CommerceUi.Text("Weekly Title", p, "Weekly Chest", theme, .06f, .170f, .46f, .220f, 38, true);
                var weeklyLabel = CommerceUi.Text("Weekly Progress Label", p, string.Empty, theme, .48f, .170f, .94f, .220f, 28);
                var track = CommerceUi.Rect("Weekly Track", p, .06f, .148f, .94f, .165f);
                var trackImage = track.gameObject.AddComponent<Image>();
                trackImage.color = new Color(.80f, .74f, .60f); trackImage.raycastTarget = false;
                var fill = CommerceUi.Rect("Weekly Fill", track, 0f, 0f, 0f, 1f);
                var fillImage = fill.gameObject.AddComponent<Image>();
                fillImage.color = CommerceUi.Gold; fillImage.raycastTarget = false;
                var weeklyReward = CommerceUi.Text("Weekly Reward", p, string.Empty, theme, .06f, .113f, .94f, .147f, 28);
                var claimWeekly = CommerceUi.Button("Claim Weekly Reward", p, "Open the chest", theme, .14f, .046f, .86f, .112f, null, true, 32);
                var footer = CommerceUi.Text("Rewards Footer", p, string.Empty, theme, .05f, .004f, .95f, .042f, 24);
                overlay.gameObject.SetActive(false);

                // ---- bindings
                var view = host.GetComponent<PeriodicRewardsView>();
                var fields = new SerializedObject(view);
                fields.FindProperty("_home").objectReferenceValue = home;
                fields.FindProperty("_overlay").objectReferenceValue = overlay;
                fields.FindProperty("_launcher").objectReferenceValue = launcher;
                fields.FindProperty("_close").objectReferenceValue = close;
                fields.FindProperty("_claimDaily").objectReferenceValue = claimDaily;
                fields.FindProperty("_claimWeekly").objectReferenceValue = claimWeekly;
                fields.FindProperty("_launcherBadge").objectReferenceValue = badge.gameObject;
                fields.FindProperty("_runLabel").objectReferenceValue = run;
                fields.FindProperty("_status").objectReferenceValue = status;
                fields.FindProperty("_result").objectReferenceValue = result;
                fields.FindProperty("_weeklyLabel").objectReferenceValue = weeklyLabel;
                fields.FindProperty("_weeklyReward").objectReferenceValue = weeklyReward;
                fields.FindProperty("_dailyButtonLabel").objectReferenceValue = claimDaily.GetComponentInChildren<Text>(true);
                fields.FindProperty("_weeklyButtonLabel").objectReferenceValue = claimWeekly.GetComponentInChildren<Text>(true);
                fields.FindProperty("_footer").objectReferenceValue = footer;
                fields.FindProperty("_weeklyFill").objectReferenceValue = fill;
                fields.FindProperty("_coinSprite").objectReferenceValue = theme.Coin;
                var days = fields.FindProperty("_days");
                days.arraySize = tiles.Length;
                for (int i = 0; i < tiles.Length; i++)
                {
                    var element = days.GetArrayElementAtIndex(i);
                    element.FindPropertyRelative("Label").objectReferenceValue = tiles[i].Label;
                    element.FindPropertyRelative("Amount").objectReferenceValue = tiles[i].Amount;
                    element.FindPropertyRelative("Icon").objectReferenceValue = tiles[i].Icon;
                    element.FindPropertyRelative("Highlight").objectReferenceValue = tiles[i].Highlight;
                    element.FindPropertyRelative("Plate").objectReferenceValue = tiles[i].Plate;
                    element.FindPropertyRelative("ClaimedPlate").objectReferenceValue = tiles[i].ClaimedPlate;
                }
                fields.ApplyModifiedPropertiesWithoutUndo();

                var homeFields = new SerializedObject(home);
                homeFields.FindProperty("_rewards").objectReferenceValue = view;
                homeFields.ApplyModifiedPropertiesWithoutUndo();

                // The tile is chrome like the others: it is disabled while another modal owns the screen.
                var hubFields = new SerializedObject(hubScreen);
                var chrome = hubFields.FindProperty("_chrome");
                int index = chrome.arraySize;
                chrome.InsertArrayElementAtIndex(index);
                chrome.GetArrayElementAtIndex(index).objectReferenceValue = launcher;
                hubFields.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Home scene could not be saved.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        public const string ChestSheetPath = Root + "/Art/UI/Adventure/V2/verdant-platformer-chest.png";

        /// <summary>
        /// Explicit, additive restyle of the saved rewards panel into the Victory card language: paper face and gold
        /// hairline, centered title rule, a 4x2 day grid with a featured day 7, icon-and-number rewards, an ink Claim
        /// action, the three-frame weekly chest and a claim burst. Existing objects, names and bindings are kept.
        /// Re-running keeps Inspector tuning. Batch entry: -executeMethod Aevareth.Editor.PeriodicRewardsAuthoring.AuthorVictoryPresentation
        /// </summary>
        [MenuItem("Tools/Aevareth/Rewards/Author Victory Rewards Presentation")]
        public static void AuthorVictoryPresentation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !Aevareth.Core.JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Single);
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PeriodicRewardsView>(true)).Single();
                if (!RestyleRewards(view))
                {
                    Debug.Log("REWARDS_PRESENTATION is already authored; tune it in the Inspector.");
                    return;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Home scene could not be saved.");
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            Debug.Log("REWARDS_PRESENTATION authored the Victory-style rewards panel.");
        }

        internal static bool RestyleRewards(PeriodicRewardsView view)
        {
            var fields = new SerializedObject(view);
            if (fields.FindProperty("_claimEffects").objectReferenceValue != null) return false;
            var theme = CommerceUiTheme.Load();
            var check = AevarethUiRuntime.ResolveTheme()?.FindSprite("state_check");
            var chest = AssetDatabase.LoadAllAssetsAtPath(ChestSheetPath).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            var overlay = fields.FindProperty("_overlay").objectReferenceValue as RectTransform;
            var panel = overlay != null ? overlay.Find("Rewards Panel") as RectTransform : null;
            if (theme == null || theme.Paper == null || theme.Heading == null || theme.Body == null || theme.Coin == null ||
                check == null || panel == null || !new[] { "ChestClosed", "ChestOpening", "ChestOpen" }.All(chest.ContainsKey))
                throw new InvalidOperationException("The rewards panel, Victory theme, check icon or chest frames are missing.");
            var gold = CommerceUi.Gold;

            // The card: the Victory paper face, gold hairline, centered title rule and a short entrance.
            var face = panel.GetComponent<Image>();
            face.sprite = theme.Paper; face.type = Image.Type.Simple; face.color = Color.white; face.preserveAspect = false;
            panel.Find("Gilded Frame")?.gameObject.SetActive(false);
            BattleHudArtworkAuthoring.ResultOutline(panel, gold);
            CommerceShellBuilder.Entrance(panel.gameObject);
            var title = panel.Find("Rewards Title").GetComponent<Text>();
            title.text = "Rewards";
            CommerceUi.Region(title.rectTransform, .14f, .905f, .86f, .975f);
            BattleHudArtworkAuthoring.ResultText(title, theme.Heading, 58, TextAnchor.MiddleCenter);
            title.color = CommerceUi.Title;
            CommerceShellBuilder.TitleRule(panel, "Rewards Title Rule", .896f, gold);
            var run = Field<Text>(fields, "_runLabel");
            CommerceUi.Region(run.rectTransform, .10f, .848f, .90f, .886f);
            CommerceShellBuilder.Body(run, theme, 30, CommerceShellBuilder.Fade(CommerceUi.Ink, .85f));

            // Seven gifts in a 4x2 grid; day 7 is the featured double-width tile that closes the streak.
            var days = fields.FindProperty("_days");
            const float left = .06f, gap = .02f, width = (.88f - 3f * gap) / 4f, height = .202f;
            for (int i = 0; i < days.arraySize; i++)
            {
                var entry = days.GetArrayElementAtIndex(i);
                var plate = (Image)entry.FindPropertyRelative("Plate").objectReferenceValue;
                int row = i < 4 ? 0 : 1, column = row == 0 ? i : i - 4;
                float x = left + column * (width + gap), bottom = row == 0 ? .628f : .408f;
                CommerceUi.Region(plate.rectTransform, x, bottom, i == 6 ? x + 2f * width + gap : x + width, bottom + height);
                plate.sprite = null; plate.type = Image.Type.Simple; plate.color = CommerceShellBuilder.Fade(gold, .12f);
                plate.transform.Find("Gilded Frame")?.gameObject.SetActive(false);

                var label = (Text)entry.FindPropertyRelative("Label").objectReferenceValue;
                CommerceUi.Region(label.rectTransform, .04f, .80f, .96f, .965f);
                BattleHudArtworkAuthoring.ResultText(label, theme.Heading, 26, TextAnchor.MiddleCenter);
                label.color = CommerceShellBuilder.Fade(CommerceUi.Ink, .8f);
                var icon = (Image)entry.FindPropertyRelative("Icon").objectReferenceValue;
                CommerceUi.Region(icon.rectTransform, .14f, .30f, .86f, .79f);
                icon.preserveAspect = true;
                var count = CommerceUi.Text("Reward Count", plate.transform, string.Empty, theme, .56f, .27f, .95f, .40f, 26, true);
                BattleHudArtworkAuthoring.ResultText(count, theme.Heading, 26, TextAnchor.MiddleRight);

                var amountRow = CommerceShellBuilder.Row("Reward Amount Row", plate.transform, .04f, .05f, .96f, .27f, TextAnchor.MiddleCenter);
                var coin = CommerceShellBuilder.SizedArt("Reward Coin", amountRow, theme.Coin, 38f);
                var amount = (Text)entry.FindPropertyRelative("Amount").objectReferenceValue;
                amount.transform.SetParent(amountRow, false);
                CommerceShellBuilder.Number(amount, theme, 30);

                var highlight = (Image)entry.FindPropertyRelative("Highlight").objectReferenceValue;
                highlight.sprite = null; highlight.type = Image.Type.Simple; highlight.preserveAspect = false;
                highlight.color = CommerceShellBuilder.Fade(gold, .22f);
                CommerceUi.Region(highlight.rectTransform, 0f, 0f, 1f, 1f);
                highlight.transform.SetSiblingIndex(0);
                BattleHudArtworkAuthoring.ResultOutline(highlight.transform, gold);
                if (highlight.GetComponent<CanvasGroup>() == null) highlight.gameObject.AddComponent<CanvasGroup>();

                var claimed = (GameObject)entry.FindPropertyRelative("ClaimedPlate").objectReferenceValue;
                claimed.GetComponent<Image>().color = CommerceShellBuilder.Fade(CommerceUi.Paper, .62f);
                claimed.transform.Find("Collected Label")?.gameObject.SetActive(false);
                var mark = CommerceUi.Art("Collected Check", claimed.transform, check, .26f, .34f, .74f, .74f);
                if (claimed.GetComponent<CanvasGroup>() == null) claimed.AddComponent<CanvasGroup>();
                claimed.transform.SetAsLastSibling();

                entry.FindPropertyRelative("Coin").objectReferenceValue = coin;
                entry.FindPropertyRelative("Count").objectReferenceValue = count;
                entry.FindPropertyRelative("Check").objectReferenceValue = mark.rectTransform;
            }

            // Today: one ink Claim action; afterwards the countdown takes its place and the claim line confirms it.
            var claimDaily = Field<Button>(fields, "_claimDaily");
            CommerceUi.Region((RectTransform)claimDaily.transform, .26f, .300f, .74f, .374f);
            CommerceShellBuilder.Commit(claimDaily, theme, 42);
            var status = Field<Text>(fields, "_status");
            CommerceUi.Region(status.rectTransform, .08f, .300f, .92f, .374f);
            CommerceShellBuilder.Body(status, theme, 32, CommerceShellBuilder.Fade(CommerceUi.Ink, .85f));
            var result = Field<Text>(fields, "_result");
            CommerceUi.Region(result.rectTransform, .06f, .252f, .94f, .292f);
            BattleHudArtworkAuthoring.ResultText(result, theme.Heading, 30, TextAnchor.MiddleCenter);
            result.color = CommerceUi.Title;
            var divider = panel.Find("Divider") as RectTransform;
            if (divider != null)
            {
                CommerceUi.Region(divider, .10f, .238f, .90f, .238f);
                divider.sizeDelta = new Vector2(0f, 2f);
                divider.GetComponent<Image>().color = CommerceShellBuilder.Fade(gold, .45f);
            }

            // The weekly chest: its own artwork, a progress track, the contents as icons and one Open action.
            var chestArt = CommerceUi.Art("Weekly Chest Art", panel, chest["ChestClosed"], .04f, .035f, .31f, .228f);
            var weeklyTitle = panel.Find("Weekly Title").GetComponent<Text>();
            weeklyTitle.text = "Weekly Chest";
            CommerceUi.Region(weeklyTitle.rectTransform, .33f, .168f, .62f, .222f);
            BattleHudArtworkAuthoring.ResultText(weeklyTitle, theme.Heading, 34, TextAnchor.MiddleLeft);
            var weeklyLabel = Field<Text>(fields, "_weeklyLabel");
            CommerceUi.Region(weeklyLabel.rectTransform, .58f, .168f, .94f, .222f);
            BattleHudArtworkAuthoring.ResultText(weeklyLabel, theme.Heading, 30, TextAnchor.MiddleRight);
            weeklyLabel.color = CommerceShellBuilder.Fade(CommerceUi.Ink, .85f);
            var track = panel.Find("Weekly Track") as RectTransform;
            CommerceUi.Region(track, .33f, .140f, .94f, .156f);
            track.GetComponent<Image>().color = CommerceUi.Track;
            Field<RectTransform>(fields, "_weeklyFill").GetComponent<Image>().color = CommerceUi.Progress;
            var rewardRow = CommerceShellBuilder.Row("Weekly Reward Row", panel, .33f, .050f, .66f, .128f, TextAnchor.MiddleLeft);
            var weeklyCoin = CommerceShellBuilder.SizedArt("Weekly Reward Coin", rewardRow, theme.Coin, 40f);
            var weeklyReward = Field<Text>(fields, "_weeklyReward");
            weeklyReward.transform.SetParent(rewardRow, false);
            CommerceShellBuilder.Number(weeklyReward, theme, 32);
            var weeklyItem = CommerceShellBuilder.SizedArt("Weekly Reward Item", rewardRow, null, 76f);
            var weeklyCount = CommerceUi.Text("Weekly Reward Count", rewardRow, string.Empty, theme, 0f, 0f, 1f, 1f, 28, true);
            CommerceShellBuilder.Number(weeklyCount, theme, 28);
            var claimWeekly = Field<Button>(fields, "_claimWeekly");
            CommerceUi.Region((RectTransform)claimWeekly.transform, .68f, .048f, .94f, .128f);
            CommerceShellBuilder.Commit(claimWeekly, theme, 38);
            var footer = Field<Text>(fields, "_footer");
            CommerceUi.Region(footer.rectTransform, .05f, .006f, .95f, .036f);
            CommerceShellBuilder.Body(footer, theme, 24, CommerceUi.Notice);
            CommerceShellBuilder.Feedback(Field<Button>(fields, "_close"));

            // One bounded, texture-free burst; the view moves it over the claimed tile or chest.
            var effects = CommerceUi.Rect("Rewards Claim Effects", panel);
            effects.anchorMin = effects.anchorMax = effects.pivot = Vector2.one * .5f;
            effects.sizeDelta = new Vector2(360f, 360f);
            var burst = effects.gameObject.AddComponent<ProgressionCelebrationGraphic>();
            burst.raycastTarget = false;
            effects.SetAsLastSibling();
            effects.gameObject.SetActive(false);

            fields.FindProperty("_claimEffects").objectReferenceValue = burst;
            fields.FindProperty("_weeklyChest").objectReferenceValue = chestArt;
            fields.FindProperty("_chestClosed").objectReferenceValue = chest["ChestClosed"];
            fields.FindProperty("_chestOpening").objectReferenceValue = chest["ChestOpening"];
            fields.FindProperty("_chestOpen").objectReferenceValue = chest["ChestOpen"];
            fields.FindProperty("_weeklyRewardCoin").objectReferenceValue = weeklyCoin;
            fields.FindProperty("_weeklyRewardItem").objectReferenceValue = weeklyItem;
            fields.FindProperty("_weeklyRewardCount").objectReferenceValue = weeklyCount;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static T Field<T>(SerializedObject fields, string name) where T : UnityEngine.Object
        {
            var value = fields.FindProperty(name).objectReferenceValue as T;
            if (value == null) throw new InvalidOperationException("The rewards view's " + name + " is not bound.");
            return value;
        }
    }
}
