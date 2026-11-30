using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class AdaptiveAdsAuthoring
    {
        /// <summary>Saved-screen camera fixtures, never SDK impressions or live gameplay evidence.</summary>
        public static void Capture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession) throw new InvalidOperationException("Use a scoped closed batch Editor.");
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs/AdsAdaptive-20261130/camera"));
            Directory.CreateDirectory(output);
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/leafkit.asset");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
            string fixture = Path.Combine(JourneySavePaths.DirectoryPath, "ads-camera-world.json");
            Directory.CreateDirectory(JourneySavePaths.DirectoryPath);
            File.WriteAllText(fixture, "{\"version\":15,\"coins\":250,\"crystals\":40}");
            var world = new WorldSession(fixture);
            var profile = new JourneyProfile("wanderer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Complete);
            var homeScene = EditorSceneManager.OpenPreviewScene(AdsDevelopmentAuthoring.HomePath);
            try
            {
                var home = homeScene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeScreen>(true)).Single();
                var canvas = home.GetComponent<Canvas>(); canvas.worldCamera.scene = homeScene;
                var hub = home.GetComponent<HomeHubScreen>();
                var portrait = Read<Image>(home, "_starterPortrait"); portrait.sprite = monster.GetFrontForStage(1); portrait.enabled = true;
                Read<Text>(home, "_starterName").text = monster.DisplayName;
                var catalogData = new SerializedObject(home).FindProperty("_monsterCatalog");
                var catalog = Enumerable.Range(0, catalogData.arraySize).Select(i => catalogData.GetArrayElementAtIndex(i).objectReferenceValue as MonsterDefinition).ToArray();
                foreach (var gallery in home.GetComponentsInChildren<MonsterRestCollection>(true)) gallery.Bind(world, "leafkit", catalog);
                hub.RefreshParty(world, monster); hub.ShowHome();
                var homeOffer = home.GetComponentsInChildren<AdRewardButton>(true).Single(button => button.name == "Home Optional Ad Reward");
                Sample(homeOffer, "AD  +25", CommerceUiTheme.Load().Coin);
                Render(canvas, "home", hub.ApplyLayout);
                Read<GameObject>(homeOffer, "_content").SetActive(false);
                var commerce = home.GetComponent<CommerceHost>();
                foreach (int page in new[] { 0, 1, 5 })
                {
                    commerce.Preview(world, profile, page);
                    var name = page == 0 ? "inventory" : page == 1 ? "shop" : "draw";
                    var view = commerce.GetComponentsInChildren<AdRewardButton>(true).First(button =>
                        button.gameObject.activeInHierarchy && button.name == (page == 5 ? "Draw Optional Ad Ticket" : "Menu Optional Ad Reward"));
                    var item = CommerceCatalog.Load().FindItem(page == 0 ? ItemIds.Prism(monster.Element) : WayfarerDrawCatalog.DrawTicketId);
                    Sample(view, page == 1 ? "AD  +10" : "AD  +1", page == 1 ? CommerceUiTheme.Load().Coin : item.Icon);
                    Render(canvas, name, commerce.ApplyLayout);
                    if (page == 1)
                    {
                        var banner = commerce.GetComponent<AdBannerSlot>();
                        banner.Container.gameObject.SetActive(true);
                        banner.Container.sizeDelta = new Vector2(0, 184);
                        Read<Text>(banner, "_mockLabel").gameObject.SetActive(true);
                        typeof(AdBannerSlot).GetProperty("ReservedPixels").SetValue(banner, 106f);
                        Render(canvas, "shop-banner", () =>
                        {
                            banner.Container.sizeDelta = new Vector2(0, 106f / Mathf.Max(.01f, canvas.scaleFactor));
                            commerce.ApplyLayout();
                        });
                        typeof(AdBannerSlot).GetProperty("ReservedPixels").SetValue(banner, 0f);
                        banner.Container.gameObject.SetActive(false);
                    }
                    commerce.Close();
                }
                var periodic = home.GetComponentInChildren<PeriodicRewardsView>(true);
                periodic.Preview(world);
                var gift = home.GetComponentsInChildren<AdRewardButton>(true).Single(button => button.name == "Periodic Optional Ad Reward");
                Sample(gift, "AD  +5", CommerceUiTheme.Load().Coin);
                Render(canvas, "daily-weekly", hub.ApplyLayout);
            }
            finally { EditorSceneManager.ClosePreviewScene(homeScene); }
            var battleScene = EditorSceneManager.OpenPreviewScene(Root + "/Scenes/Battle/Battle.unity");
            try
            {
                var screen = battleScene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>(); canvas.worldCamera.scene = battleScene;
                screen.PreviewBattle(map, monster, monster, false);
                screen.PreviewResultModal(monster, 1, true);
                Sample(screen.GetComponentInChildren<AdRewardButton>(true), "AD  +12 · +3 EXP", CommerceUiTheme.Load().Coin);
                Render(canvas, "victory", () => { screen.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout(); });
            }
            finally { EditorSceneManager.ClosePreviewScene(battleScene); }
            File.WriteAllText(Path.Combine(output, "evidence.txt"), "Native saved-screen camera fixtures. No network, live gameplay or device evidence.\n21 images; normal actions and optional ad previews; three viewports.\n");
            Debug.Log("ADAPTIVE_ADS_CAMERA_PREVIEWS " + output);

            void Render(Canvas canvas, string name, Action layout)
            {
                foreach (var size in new[] { new Vector2Int(540, 960), new Vector2Int(540, 1200), new Vector2Int(660, 880) })
                    StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, size.x, size.y, Path.Combine(output, name + "-" + size.x + "x" + size.y + ".png"), layout);
            }
        }
        private static void Sample(AdRewardButton button, string caption, Sprite icon)
        {
            Read<GameObject>(button, "_content").SetActive(true);
            Read<Text>(button, "_label").text = caption;
            Read<Image>(button, "_icon").sprite = icon;
            var data = new SerializedObject(button);
            var normal = Read<RectTransform>(button, "_normalAction");
            if (normal != null)
            {
                var min = data.FindProperty("_normalWithAdMin").vector2Value; var max = data.FindProperty("_normalWithAdMax").vector2Value;
                CommerceUi.Region(normal, min.x, min.y, max.x, max.y);
            }
        }
    }
}
