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
    }
}
